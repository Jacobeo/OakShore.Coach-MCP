param([switch]$ApiContainer)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Split-Path $PSScriptRoot -Parent
$localDirectory = Join-Path $root '.local'
$environmentFile = Join-Path $localDirectory 'compose.env'
New-Item -ItemType Directory -Force -Path $localDirectory | Out-Null
if (-not (Test-Path -LiteralPath $environmentFile)) {
    $bytes = New-Object byte[] 24
    $random = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $random.GetBytes($bytes) } finally { $random.Dispose() }
    $password = 'Coach1!' + [Convert]::ToBase64String($bytes)
    [IO.File]::WriteAllText($environmentFile, "COACH_LOCAL_SQL_PASSWORD=$password`n")
}
$line = [IO.File]::ReadAllText($environmentFile).Trim()
if ($line -notmatch '^COACH_LOCAL_SQL_PASSWORD=([A-Za-z0-9+/=!]+)$') {
    throw 'The local compose.env must contain only the generated COACH_LOCAL_SQL_PASSWORD setting.'
}
$password = $Matches[1]
$compose = @('compose', '--file', (Join-Path $root 'compose.yaml'), '--env-file', $environmentFile)

& docker @compose up -d --wait sql
if ($LASTEXITCODE -ne 0) { throw 'Local SQL Server did not start.' }
& docker @compose run --rm sql-init
if ($LASTEXITCODE -ne 0) { throw 'The local Coach database could not be created.' }

$settings = @{
    'Authentication:Authority' = 'https://proficient-steam-61-staging.authkit.app'
    'Authentication:Audience' = 'https://oakshore-coach-api.yellowpond-6d7fb869.northeurope.azurecontainerapps.io/mcp'
    'Server:PublicUrl' = 'http://127.0.0.1:5180'
    'Ingest:BaseUrl' = 'http://127.0.0.1:5180'
    'Persistence:ConnectionString' = "Server=127.0.0.1,14330;Database=coach;User Id=sa;Password=$password;Encrypt=True;TrustServerCertificate=True;"
}
$settings | ConvertTo-Json | & dotnet user-secrets set --project (Join-Path $root 'src/OakShore.Coach.Api')
if ($LASTEXITCODE -ne 0) { throw 'The Development API settings could not be saved.' }

if ($ApiContainer) {
    & docker @compose --profile api up -d --build api
    if ($LASTEXITCODE -ne 0) { throw 'The local API container did not start.' }
    Write-Host 'API container started; check http://127.0.0.1:5180/health after startup.'
} else {
    Write-Host 'SQL Server is ready. Start the Development API in Visual Studio or with dotnet run.'
}
