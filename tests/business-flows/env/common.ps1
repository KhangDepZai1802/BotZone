# Shared settings for the business-flow test environment. Dot-source from the other env scripts.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$script:ProjectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
# The only database these scripts may drop and recreate.
$script:E2eDatabase = 'botzone_baseline_test_e2e'
$script:GoldenDir = Join-Path $ProjectRoot 'backups\e2e-golden'
$script:RuntimeDir = Join-Path $ProjectRoot '.tmp\e2e'
$script:UploadsDir = Join-Path $RuntimeDir 'uploads'
$script:ApiDir = Join-Path $RuntimeDir 'api'
$script:LogDir = Join-Path $RuntimeDir 'logs'
$script:ApiPort = 18580
$script:WebPort = 3100
$script:ApiUrl = "http://127.0.0.1:$ApiPort"
$script:WebUrl = "http://127.0.0.1:$WebPort"
$script:AppConnection = "Host=127.0.0.1;Port=54329;Database=$E2eDatabase;Username=botzone_app;Password=botzone_app_local"
# Schema owner of the local compose database (compose.yaml), used only to bring the clone up to the newest migration.
$script:OwnerConnection = "Host=127.0.0.1;Port=54329;Database=$E2eDatabase;Username=botzone;Password=botzone_local"

function Invoke-Db {
    param([Parameter(Mandatory)][string[]]$Arguments)
    $env:MSYS_NO_PATHCONV = '1'
    Push-Location -LiteralPath $ProjectRoot
    try {
        & docker compose exec -T db @Arguments
        if ($LASTEXITCODE -ne 0) { throw ('docker compose exec failed: ' + ($Arguments -join ' ')) }
    } finally { Pop-Location }
}

function Assert-E2eName([string]$Name) {
    if ($Name -cne $E2eDatabase) { throw "Refusing to touch database '$Name': only $E2eDatabase is allowed." }
}

function Get-ListenerPid([int]$Port) {
    $line = netstat -ano | Select-String -Pattern ("^\s*TCP\s+127\.0\.0\.1:$Port\s+\S+\s+LISTENING\s+(\d+)") | Select-Object -First 1
    if ($line) { return [int]$line.Matches[0].Groups[1].Value }
    return $null
}

function Wait-Http([string]$Url, [int]$Seconds = 120) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) {
        try { $r = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 5; if ($r.StatusCode -lt 500) { return } } catch { }
        Start-Sleep -Milliseconds 800
    }
    throw "Timed out waiting for $Url"
}
