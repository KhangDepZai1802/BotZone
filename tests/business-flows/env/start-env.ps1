# Start the e2e API (port 18580, database botzone_baseline_test_e2e) and storefront (port 3100).
# -RebuildApi republishes src/BotZone.Api; -RebuildWeb rebuilds the storefront into .tmp/e2e/next.
# Writes .tmp/e2e/env.json, which the Playwright global setup checks before any test runs.
[CmdletBinding()]
param([switch]$RebuildApi, [switch]$RebuildWeb, [switch]$ApiOnly)
. (Join-Path $PSScriptRoot 'common.ps1')
if (-not (Test-Path -LiteralPath (Join-Path $RuntimeDir 'clone.json'))) { throw 'No e2e clone yet. Run env/reset-clone.ps1 first.' }
New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
foreach ($port in @($ApiPort) + $(if ($ApiOnly) { @() } else { @($WebPort) })) {
    $holder = Get-ListenerPid $port
    if ($holder) { throw "Port $port is already in use by PID $holder. Run env/stop-env.ps1 (it only stops processes it started)." }
}

# ---- API ----
$apiExe = Join-Path $ApiDir 'BotZone.Api.exe'
if ($RebuildApi -or -not (Test-Path -LiteralPath $apiExe)) {
    Push-Location -LiteralPath $ProjectRoot
    try {
        & dotnet publish src/BotZone.Api -c Release -o $ApiDir *> (Join-Path $LogDir 'publish-api.log')
        if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed; see .tmp/e2e/logs/publish-api.log' }
    } finally { Pop-Location }
}
$env:BOTZONE_ROOT = $ProjectRoot
$env:ConnectionStrings__BotZone = $AppConnection
$env:ASPNETCORE_URLS = $ApiUrl
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:UPLOAD_DIR = $UploadsDir
$env:StorefrontUrl = $WebUrl
$env:DemoMode = 'true'
$env:Smtp__Host = '127.0.0.1'
$env:Smtp__Port = '1025'
$api = Start-Process -FilePath $apiExe -WorkingDirectory $ApiDir -WindowStyle Hidden -PassThru `
    -RedirectStandardOutput (Join-Path $LogDir 'api.out.log') -RedirectStandardError (Join-Path $LogDir 'api.err.log')
Set-Content -LiteralPath (Join-Path $RuntimeDir 'api.pid') -Value $api.Id
Wait-Http "$ApiUrl/health" 120
$apiHash = (Get-FileHash -LiteralPath (Join-Path $ApiDir 'BotZone.Infrastructure.dll') -Algorithm SHA256).Hash.Substring(0, 8)

# ---- Storefront ----
$webPid = $null
if (-not $ApiOnly) {
    $dist = '.tmp/e2e/next'
    $standalone = Join-Path $ProjectRoot '.tmp\e2e\next\standalone'
    if ($RebuildWeb -or -not (Test-Path -LiteralPath (Join-Path $standalone 'server.js'))) {
        # next build rewrites tsconfig.json and next-env.d.ts to mention the custom distDir: put them back.
        $keep = @{}
        foreach ($f in 'tsconfig.json', 'next-env.d.ts') { $keep[$f] = [IO.File]::ReadAllBytes((Join-Path $ProjectRoot $f)) }
        Push-Location -LiteralPath $ProjectRoot
        try {
            $env:BOTZONE_NEXT_DIST_DIR = $dist
            $env:NEXT_TELEMETRY_DISABLED = '1'
            & node node_modules/next/dist/bin/next build *> (Join-Path $LogDir 'build-web.log')
            $code = $LASTEXITCODE
        } finally {
            Remove-Item Env:BOTZONE_NEXT_DIST_DIR -ErrorAction SilentlyContinue
            foreach ($f in $keep.Keys) { [IO.File]::WriteAllBytes((Join-Path $ProjectRoot $f), $keep[$f]) }
            Pop-Location
        }
        if ($code -ne 0) { throw 'next build failed; see .tmp/e2e/logs/build-web.log' }
    }
    # Standalone output does not include public/ and static/: sync them on every start.
    & robocopy (Join-Path $ProjectRoot 'public') (Join-Path $standalone 'public') /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw 'copy public failed' }
    & robocopy (Join-Path $ProjectRoot '.tmp\e2e\next\static') (Join-Path $standalone '.tmp\e2e\next\static') /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw 'copy static failed' }
    $env:BOTZONE_API_URL = $ApiUrl
    $env:PORT = "$WebPort"
    $env:HOSTNAME = '127.0.0.1'
    $web = Start-Process -FilePath 'node' -ArgumentList 'server.js' -WorkingDirectory $standalone -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $LogDir 'web.out.log') -RedirectStandardError (Join-Path $LogDir 'web.err.log')
    Set-Content -LiteralPath (Join-Path $RuntimeDir 'web.pid') -Value $web.Id
    Wait-Http "$WebUrl/vi" 120
    $webPid = $web.Id
}

[pscustomobject]@{
    database = $E2eDatabase
    apiUrl = $ApiUrl; apiPid = $api.Id; apiInfrastructureSha = $apiHash
    webUrl = $WebUrl; webPid = $webPid
    mailpitUrl = 'http://127.0.0.1:8025'
    startedAt = (Get-Date).ToString('o')
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $RuntimeDir 'env.json') -Encoding utf8
Get-Content -LiteralPath (Join-Path $RuntimeDir 'env.json')
$global:LASTEXITCODE = 0
