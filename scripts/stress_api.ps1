param([int]$Packets=160, [string]$BaseUrl="http://localhost:5088")
$ErrorActionPreference='Stop'
$node = @(Invoke-RestMethod "$BaseUrl/api/sensors") | Where-Object { $_.category -eq 1 } | Select-Object -First 1
if (-not $node) { throw 'No environmental sensor found' }
$accepted=0; $throttled=0
for ($i=0;$i -lt $Packets;$i++) {
  $packet=@{deviceId=$node.id;metric='soil_moisture';value=if ($i % 11 -eq 0) { 8.0 } else { 54.0 };unit='%';timestamp=[DateTimeOffset]::UtcNow.ToString('o') } | ConvertTo-Json
  try { Invoke-RestMethod "$BaseUrl/api/telemetry/float" -Method Post -Body $packet -ContentType application/json | Out-Null; $accepted++ }
  catch { if ($_.Exception.Response.StatusCode -eq 429) { $throttled++ } else { throw } }
}
Start-Sleep -Seconds 4
$after=Invoke-RestMethod "$BaseUrl/api/stream/dashboard"
Write-Host "Requested: $Packets | Accepted: $accepted | Rate-limited: $throttled"
Write-Host "Queue accepted: $($after.queues.accepted) | Processed: $($after.queues.processed) | Priority processed: $($after.queues.priorityProcessed)"
