using System.Diagnostics;
using System.Text.Json;

namespace OakShore.Coach.SyncDashboard;

internal sealed class Dashboard : Form
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly string slot = Environment.GetEnvironmentVariable("COACH_SYNC_SLOT") is { Length: > 0 } configured
        ? configured.StartsWith("~/", StringComparison.Ordinal) || configured.StartsWith(@"~\", StringComparison.Ordinal)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), configured[2..])
            : configured
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".coach-sync", "sync.lock");
    private readonly string? runner = FindRunner();
    private readonly Button syncNow = new() { Text = "Sync now", AutoSize = true, Padding = new(8, 3, 8, 3) };
    private readonly Label status = new() { AutoSize = true };
    private readonly Label success = new() { AutoSize = true };
    private readonly Label delivery = new() { AutoSize = true };
    private readonly Label contents = new() { AutoSize = true, MaximumSize = new(660, 0) };
    private readonly ListBox runs = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly TextBox log = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical
    };
    private readonly System.Windows.Forms.Timer refresh = new() { Interval = 2000 };
    private Process? manual;
    private string? launchStatus;
    private string[] displayedPaths = [];

    public Dashboard()
    {
        Text = "Coach Sync";
        Size = new(820, 520);
        MinimumSize = new(660, 395);
        Font = new("Segoe UI", 10);
        StartPosition = FormStartPosition.CenterScreen;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(18), ColumnCount = 1, RowCount = 5 };
        for (var index = 0; index < 4; index++)
            layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        Controls.Add(layout);

        var header = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2 };
        header.ColumnStyles.Add(new(SizeType.Percent, 100));
        header.ColumnStyles.Add(new(SizeType.AutoSize));
        header.Controls.Add(new Label { Text = "Sync dashboard", Font = new(Font.FontFamily, 18), AutoSize = true }, 0, 0);
        header.Controls.Add(syncNow, 1, 0);
        layout.Controls.Add(header);
        layout.Controls.Add(status);
        var summary = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 3, RowCount = 2, Margin = new(0, 14, 0, 4) };
        var headings = new[] { "Last successful run", "Last data delivered", "What synced" };
        var values = new[] { success, delivery, contents };
        for (var index = 0; index < headings.Length; index++)
        {
            summary.ColumnStyles.Add(new(SizeType.Percent, 100f / headings.Length));
            summary.Controls.Add(new Label { Text = headings[index], AutoSize = true, Font = new(Font, FontStyle.Bold) }, index, 0);
            summary.Controls.Add(values[index], index, 1);
        }
        summary.SizeChanged += (_, _) =>
        {
            foreach (var label in values)
                label.MaximumSize = new(Math.Max(1, summary.Width / headings.Length - 12), 0);
        };
        layout.Controls.Add(summary);
        layout.Controls.Add(new Label { Text = "Recent runs and local log", AutoSize = true, Margin = new(3, 14, 3, 5) });
        var details = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        details.ColumnStyles.Add(new(SizeType.Percent, 44));
        details.ColumnStyles.Add(new(SizeType.Percent, 56));
        details.RowStyles.Add(new(SizeType.Percent, 100));
        details.Controls.Add(runs, 0, 0);
        details.Controls.Add(log, 1, 0);
        layout.Controls.Add(details);
        runs.AccessibleName = "Recent sync runs";
        log.AccessibleName = "Selected local sync log";
        syncNow.Click += (_, _) => StartSync();
        runs.SelectedIndexChanged += (_, _) => DisplayLog();
        refresh.Tick += (_, _) => RefreshStatus();
        Shown += (_, _) =>
        {
            RefreshStatus();
            refresh.Start();
        };
        FormClosed += (_, _) =>
        {
            refresh.Dispose();
            manual?.Dispose();
        };
    }

    private string HistoryDirectory => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(slot))!, "history");

    private void StartSync()
    {
        if (runner is null || manual is not null || SlotHeld())
        {
            RefreshStatus();
            return;
        }
        try
        {
            var start = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                WorkingDirectory = Path.GetDirectoryName(runner)!,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (var argument in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", runner })
                start.ArgumentList.Add(argument);
            start.Environment["COACH_SYNC_SOURCE"] = "dashboard";
            manual = Process.Start(start);
            launchStatus = null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            launchStatus = "Windows could not start the sync runner.";
        }
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        try
        {
            if (manual is { HasExited: true })
            {
                launchStatus = manual.ExitCode == 0 ? null : "Manual sync stopped. Check the latest local log.";
                manual.Dispose();
                manual = null;
            }
            var busy = manual is not null || SlotHeld();
            var lastSuccess = Read<Run>(Path.Combine(HistoryDirectory, "last-success.json"));
            var lastDelivery = Read<Run>(Path.Combine(HistoryDirectory, "last-delivery.json"));
            status.Text = busy ? "Sync in progress" : launchStatus ?? (runner is null ? "Sync runner unavailable" : "Idle");
            syncNow.Enabled = !busy && runner is not null;
            success.Text = LocalTime(lastSuccess?.FinishedAt) + (lastSuccess is null ? "" : $"\r\n{lastSuccess.Status}");
            delivery.Text = LocalTime(lastDelivery?.Deliveries.LastOrDefault()?.AcceptedAt);
            contents.Text = lastDelivery is null ? "No local delivery recorded" : Summary(lastDelivery.Deliveries);
            RefreshRuns(busy);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            status.Text = "Unable to read local sync status.";
            syncNow.Enabled = false;
        }
    }

    private void RefreshRuns(bool busy)
    {
        var folder = Path.Combine(HistoryDirectory, "runs");
        var recent = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.json").OrderByDescending(path => path, StringComparer.Ordinal)
                .Select(path => (Path: path, Run: Read<Run>(path)))
                .Where(entry => entry.Run is not null && entry.Run.StartedAt >= DateTimeOffset.UtcNow.AddDays(-30))
                .Select((entry, index) => new RunItem(entry.Path, entry.Run!, busy && index == 0)).ToArray()
            : [];
        var selected = runs.SelectedIndex > 0 ? (runs.SelectedItem as RunItem)?.Path : null;
        var paths = recent.Select(item => $"{item.Path}|{item.Caption}").ToArray();
        if (!paths.SequenceEqual(displayedPaths))
        {
            displayedPaths = paths;
            runs.Items.Clear();
            runs.Items.AddRange(recent);
            if (recent.Length > 0)
                runs.SelectedIndex = Math.Max(0, Array.FindIndex(recent, item => item.Path == selected));
        }
        DisplayLog();
    }

    private void DisplayLog()
    {
        if (runs.SelectedItem is not RunItem item || Read<Run>(item.Path) is not { } entry)
        {
            log.Text = "No local runs recorded yet.";
            return;
        }
        var lines = new List<string> { $"{LocalTime(entry.StartedAt)}  {entry.Source} sync started" };
        lines.AddRange(entry.Deliveries.Select(batch =>
            $"{LocalTime(batch.AcceptedAt)}  Coach accepted {batch.Date}\r\n  {Counts(batch.Counts)}"));
        lines.Add(entry.FinishedAt is { } finished
            ? $"{LocalTime(finished)}  {entry.Status}\r\n  {entry.Detail}"
            : $"{item.State} · no finish recorded");
        var value = string.Join("\r\n\r\n", lines);
        if (log.Text != value)
            log.Text = value;
    }

    private bool SlotHeld()
    {
        try
        {
            using var stream = new FileStream(slot, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
            try
            {
                stream.Lock(0, 1);
                stream.Unlock(0, 1);
                return false;
            }
            catch (IOException)
            {
                return true;
            }
        }
        catch (IOException) when (!File.Exists(slot))
        {
            return false;
        }
    }

    private static T? Read<T>(string path) where T : class
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return JsonSerializer.Deserialize<T>(file, JsonOptions);
        }
        catch (Exception error) when (error is IOException or JsonException)
        {
            return null;
        }
    }

    private static string? FindRunner()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", "sync", "run-sync.ps1");
            if (File.Exists(candidate))
                return candidate;
        }
        return null;
    }

    private static string LocalTime(DateTimeOffset? time) =>
        time?.ToLocalTime().ToString("dd MMM yyyy · HH:mm:ss") ?? "Not recorded locally yet";

    private static string Summary(Delivery[] batches)
    {
        var dates = batches.Select(batch => batch.Date).Distinct().Order().ToArray();
        var counts = batches.SelectMany(batch => batch.Counts).GroupBy(pair => pair.Key)
            .ToDictionary(group => group.Key, group => group.Sum(pair => pair.Value));
        var range = dates.Length == 1 ? dates[0] : $"{dates.Length} dates · {dates[0]}–{dates[^1]}";
        return $"{range}\r\n{Counts(counts)}";
    }

    private static string Counts(Dictionary<string, int> counts)
    {
        var present = counts.Where(pair => pair.Value > 0).Select(pair => $"{pair.Value} {pair.Key}");
        return string.Join(" · ", present.DefaultIfEmpty("Date coverage only"));
    }

    private sealed record Delivery(string Date, DateTimeOffset AcceptedAt, Dictionary<string, int> Counts);
    private sealed record Run(DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string Source,
        string Status, string Detail, Delivery[] Deliveries);
    private sealed record RunItem(string Path, Run Run, bool Busy)
    {
        public string State => Run.Status == "Running" && !Busy ? "Interrupted" : Run.Status;
        public string Caption => $"{Run.StartedAt.ToLocalTime():dd MMM HH:mm}   {State}   ·   {Run.Source}";
        public override string ToString() => Caption;
    }
}
