# Take a golden snapshot (database dump + media folder) from an existing baseline test clone.
# The golden copy lives in backups/e2e-golden (gitignored). Run this only when the golden data must change.
[CmdletBinding()]
param(
    [ValidatePattern('^botzone_baseline_test_[a-zA-Z0-9_]+$')][string]$SourceDatabase = 'botzone_baseline_test_claude_ux',
    [Parameter(Mandatory)][string]$SourceUploads
)
. (Join-Path $PSScriptRoot 'common.ps1')
if ($SourceDatabase -ceq $E2eDatabase) { throw 'The golden source must not be the e2e database itself.' }
if (-not (Test-Path -LiteralPath (Join-Path $SourceUploads 'catalogue-public'))) { throw "Not a BotZone upload folder: $SourceUploads" }

$staging = $GoldenDir + '.new'
if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
New-Item -ItemType Directory -Path $staging | Out-Null
$inContainer = '/tmp/e2e-golden.dump'
Invoke-Db @('pg_dump', '-U', 'postgres', '-d', $SourceDatabase, '-Fc', '-f', $inContainer)
Push-Location -LiteralPath $ProjectRoot
try {
    $container = (docker compose ps -q db).Trim()
    docker cp ($container + ':' + $inContainer) (Join-Path $staging 'database.dump')
    if ($LASTEXITCODE -ne 0) { throw 'Could not copy the dump out of the container.' }
} finally { Pop-Location }
& robocopy $SourceUploads (Join-Path $staging 'uploads') /E /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
$migration = (Invoke-Db @('psql', '-U', 'postgres', '-d', $SourceDatabase, '-Atc', 'select max(\"MigrationId\") from public.\"__EFMigrationsHistory\"')) | Select-Object -First 1
[pscustomobject]@{
    createdAt = (Get-Date).ToString('o')
    sourceDatabase = $SourceDatabase
    sourceUploads = $SourceUploads
    migration = "$migration".Trim()
    databaseSha256 = (Get-FileHash -LiteralPath (Join-Path $staging 'database.dump') -Algorithm SHA256).Hash
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $staging 'manifest.json') -Encoding utf8
if (Test-Path -LiteralPath $GoldenDir) { Remove-Item -LiteralPath $GoldenDir -Recurse -Force }
Move-Item -LiteralPath $staging -Destination $GoldenDir
Get-Content -LiteralPath (Join-Path $GoldenDir 'manifest.json')
$global:LASTEXITCODE = 0
