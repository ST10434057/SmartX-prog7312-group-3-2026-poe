param([string]$BaseUrl="http://localhost:5088")
$ErrorActionPreference = 'Stop'
$BaseUrl = $BaseUrl.TrimEnd('/')
Write-Host "Smart-X API smoke test: $BaseUrl"
$health = Invoke-RestMethod "$BaseUrl/api/health"
if ($health.status -ne 'ok') { throw "Health endpoint not ready" }
$sensors = @(Invoke-RestMethod "$BaseUrl/api/sensors")
if ($sensors.Count -eq 0) { throw "Expected shared demo sensor registry" }
$stream = Invoke-RestMethod "$BaseUrl/api/stream/dashboard"
if (@($stream.devices).Count -ne $sensors.Count) { throw "Part 1 and Part 2 sensor registries are inconsistent" }
$moisture = $sensors | Where-Object { $_.category -eq 1 -and $_.displayName -like '*Moisture*' } | Select-Object -First 1
$pump = $sensors | Where-Object { $_.category -eq 3 -and $_.displayName -like '*Pump*' } | Select-Object -First 1
if (-not $moisture -or -not $pump) { throw "Demo sensors missing" }
$packet = @{ deviceId=$moisture.id; metric='soil_moisture'; value=8.5; unit='%'; timestamp=[DateTimeOffset]::UtcNow.ToString('o') } | ConvertTo-Json
Invoke-RestMethod "$BaseUrl/api/telemetry/float" -Method Post -Body $packet -ContentType application/json | Out-Null
Start-Sleep -Seconds 2
$after = Invoke-RestMethod "$BaseUrl/api/stream/dashboard"
if ($after.queues.priorityProcessed -lt 1) { throw "Priority queue worker did not process the critical packet" }
$command = @{ deviceId=$pump.id; mode='ON' } | ConvertTo-Json
Invoke-RestMethod "$BaseUrl/api/stream/commands" -Method Post -Body $command -ContentType application/json | Out-Null
Invoke-RestMethod "$BaseUrl/api/stream/commands/undo" -Method Post -Body '{}' -ContentType application/json | Out-Null
$history = @(Invoke-RestMethod "$BaseUrl/api/stream/history/$($moisture.id)?limit=50")
if ($history.Count -lt 1) { throw "Ordered telemetry history missing" }
Write-Host "PASS: shared registry, priority queue, commands/undo, history" -ForegroundColor Green
Write-Host "Device count: $($sensors.Count); Priority processed: $($after.queues.priorityProcessed)"
