param([string]$BaseUrl="http://localhost:5088")
$ErrorActionPreference = 'Stop'
$BaseUrl = $BaseUrl.TrimEnd('/')
function Expect([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "FAIL: $Message" }
    Write-Host "PASS: $Message" -ForegroundColor Green
}
Write-Host "Smart-X Part 2 v3 verification — use with a LOCAL running API only" -ForegroundColor Cyan
$health = Invoke-RestMethod "$BaseUrl/api/health"
Expect ($health.status -eq 'ok') 'API is healthy'
$start = Invoke-RestMethod "$BaseUrl/api/stream/dashboard"
$moisture = @($start.devices | Where-Object { $_.category -eq 'Environmental' -and $_.metric -match 'moisture' }) | Select-Object -First 1
$pump = @($start.devices | Where-Object { $_.category -eq 'Actuator' }) | Select-Object -First 1
Expect ($null -ne $moisture -and $null -ne $pump) 'Part 1 device registry is shared with Part 2'
$deviceId = [uri]::EscapeDataString($pump.id)
$beforeJournal = @($start.incidentJournal).Count
Invoke-RestMethod "$BaseUrl/api/stream/simulation/disconnect/$deviceId" -Method Post -Body '{}' -ContentType 'application/json' | Out-Null
Invoke-RestMethod "$BaseUrl/api/stream/simulation/disconnect/$deviceId" -Method Post -Body '{}' -ContentType 'application/json' | Out-Null
$disconnected = Invoke-RestMethod "$BaseUrl/api/stream/dashboard"
Expect ($disconnected.duplicateAlertsSuppressed -gt $start.duplicateAlertsSuppressed) 'HashSet suppresses a repeated disconnect'
Expect (@($disconnected.incidentJournal).Count -gt $beforeJournal) 'An OPENED transition is logged'
Invoke-RestMethod "$BaseUrl/api/stream/simulation/heartbeat/$deviceId" -Method Post -Body '{}' -ContentType 'application/json' | Out-Null
$restored = Invoke-RestMethod "$BaseUrl/api/stream/dashboard"
Expect ($restored.incidentJournal[0].transition -eq 'RESOLVED') 'Simulated reconnect logs a RESOLVED transition'
$beforePriority = [long]$restored.queues.priorityProcessed
$moistureId = [uri]::EscapeDataString($moisture.id)
Invoke-RestMethod "$BaseUrl/api/stream/simulation/critical/$moistureId" -Method Post -Body '{}' -ContentType 'application/json' | Out-Null
$priorityReady = $false
for ($i=0; $i -lt 25; $i++) {
    Start-Sleep -Milliseconds 250
    $latest = Invoke-RestMethod "$BaseUrl/api/stream/dashboard"
    if ([long]$latest.queues.priorityProcessed -gt $beforePriority) { $priorityReady = $true; break }
}
Expect $priorityReady 'Critical packets use the priority lane'
$initialMode = (@($latest.devices | Where-Object { $_.id -eq $pump.id }) | Select-Object -First 1).overrideMode
$nextMode = if ($initialMode -eq 'ON') { 'OFF' } else { 'ON' }
$body = @{ deviceId=$pump.id; mode=$nextMode } | ConvertTo-Json
Invoke-RestMethod "$BaseUrl/api/stream/commands" -Method Post -ContentType 'application/json' -Body $body | Out-Null
$pending = Invoke-RestMethod "$BaseUrl/api/stream/dashboard"
Expect ($pending.undoDepth -gt $latest.undoDepth) 'Manual command is pushed onto Stack<T>'
Invoke-RestMethod "$BaseUrl/api/stream/commands/undo" -Method Post -ContentType 'application/json' -Body '{}' | Out-Null
$reverted = Invoke-RestMethod "$BaseUrl/api/stream/dashboard"
$finalMode = (@($reverted.devices | Where-Object { $_.id -eq $pump.id }) | Select-Object -First 1).overrideMode
Expect ($finalMode -eq $initialMode) 'Stack-based undo restores previous override'
$rows = @(Invoke-RestMethod "$BaseUrl/api/stream/history/$moistureId`?limit=50")
Expect ($rows.Count -gt 0) 'Timestamp-sorted telemetry history returns readings'
Write-Host 'All v3 API smoke checks passed. Full .NET and React compilation still required.' -ForegroundColor Cyan
