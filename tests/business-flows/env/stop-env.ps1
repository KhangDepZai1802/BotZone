# Stop the e2e API and storefront started by start-env.ps1. Only stops a process whose PID was recorded
# by start-env.ps1 AND which still listens on the e2e port, so nothing else (e.g. Khang's API on 5080) is touched.
[CmdletBinding()]
param([switch]$ApiOnly)
. (Join-Path $PSScriptRoot 'common.ps1')
$targets = @(@{ Name = 'api'; Port = $ApiPort })
if (-not $ApiOnly) { $targets += @{ Name = 'web'; Port = $WebPort } }
foreach ($t in $targets) {
    $pidFile = Join-Path $RuntimeDir ($t.Name + '.pid')
    if (-not (Test-Path -LiteralPath $pidFile)) { continue }
    $recorded = [int](Get-Content -LiteralPath $pidFile -Raw)
    $listener = Get-ListenerPid $t.Port
    if ($listener -and $listener -eq $recorded) {
        Stop-Process -Id $recorded -Force -Confirm:$false
        Write-Output "Stopped e2e $($t.Name) (PID $recorded, port $($t.Port))."
    } elseif ($listener) {
        Write-Warning "Port $($t.Port) is held by PID $listener, not the recorded $recorded; leaving it alone."
    }
    Remove-Item -LiteralPath $pidFile -Force
}
# Native helpers (netstat, findstr) may leave a non-zero code after a clean stop.
$global:LASTEXITCODE = 0
