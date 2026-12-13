# Drop and recreate botzone_baseline_test_e2e from the golden snapshot, and reset its media folder.
# Stops the e2e API first (it holds connections). Never touches any other database.
[CmdletBinding()]
param()
. (Join-Path $PSScriptRoot 'common.ps1')
$manifestPath = Join-Path $GoldenDir 'manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) { throw 'No golden snapshot. Run env/new-golden.ps1 first.' }
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$dump = Join-Path $GoldenDir 'database.dump'
if ((Get-FileHash -LiteralPath $dump -Algorithm SHA256).Hash -ne $manifest.databaseSha256) { throw 'Golden dump checksum mismatch.' }

& (Join-Path $PSScriptRoot 'stop-env.ps1') -ApiOnly

Assert-E2eName $E2eDatabase
$inContainer = '/tmp/e2e-golden.dump'
Push-Location -LiteralPath $ProjectRoot
try {
    $container = (docker compose ps -q db).Trim()
    docker cp $dump ($container + ':' + $inContainer)
    if ($LASTEXITCODE -ne 0) { throw 'Could not copy the dump into the container.' }
} finally { Pop-Location }
$exists = (Invoke-Db @('psql', '-U', 'postgres', '-Atc', "select 1 from pg_database where datname='$E2eDatabase'")) | Select-Object -First 1
if ("$exists".Trim() -eq '1') { Invoke-Db @('dropdb', '-U', 'postgres', '--force', $E2eDatabase) }
Invoke-Db @('createdb', '-U', 'postgres', '-O', 'botzone', $E2eDatabase)
Invoke-Db @('pg_restore', '-U', 'postgres', '-d', $E2eDatabase, '--exit-on-error', $inContainer)

New-Item -ItemType Directory -Force -Path $RuntimeDir | Out-Null
& robocopy (Join-Path $GoldenDir 'uploads') $UploadsDir /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
[pscustomobject]@{ database = $E2eDatabase; restoredAt = (Get-Date).ToString('o'); golden = $manifest.createdAt; migration = $manifest.migration } |
    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $RuntimeDir 'clone.json') -Encoding utf8
Write-Output "Reset $E2eDatabase from golden $($manifest.createdAt) ($($manifest.migration))."
$global:LASTEXITCODE = 0
