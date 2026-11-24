param([string]$Base = 'http://localhost:5088')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Assert([bool]$condition, [string]$description) {
    if (-not $condition) { throw "FAIL: $description" }
    Write-Host "PASS: $description" -ForegroundColor Green
}
function Get([string]$path) { return Invoke-RestMethod -Uri ($Base + $path) -Method Get -TimeoutSec 20 }
function Post([string]$path) { return Invoke-RestMethod -Uri ($Base + $path) -Method Post -TimeoutSec 20 }

Write-Host 'Smart-X Part 3 HTTP smoke test (requires running API)' -ForegroundColor Cyan
$health = Get '/api/health'
Assert ($health.status -eq 'ok') 'API health endpoint'
$graph = Get '/api/mesh/overview'
Assert ($graph.nodes.Count -ge 2) 'Gateway and registered sensor present'
Assert ($graph.links.Count -ge 1) 'Weighted network links present'
Assert ($graph.nodes[0].isGateway) 'Central gateway is a graph node'
$device = @($graph.nodes | Where-Object { -not $_.isGateway } | Select-Object -First 1)[0]
$id = $device.id
Write-Host "Checking sensor: $($device.name) / $id"
$shortest = Get "/api/mesh/route/$id`?algorithm=shortest"
Assert ($shortest.found -eq $true) 'Dijkstra connected sensor route'
Assert ($shortest.nodeIds[0] -eq 'gateway') 'Route begins at gateway'
$mst = Get "/api/mesh/route/$id`?algorithm=mst"
Assert ($mst.found -eq $true) 'Prim MST route exists'
$check = Get '/api/mesh/algorithm-evidence'
Assert ($check.primMatchesKruskal -eq $true) 'Prim and Kruskal agree on MST weight'
$history = Get "/api/mesh/history/$id`?limit=50"
Assert ($history.dataStructure -match 'AVL') 'AVL history endpoint responds'
$postResult = Post "/api/mesh/simulation/offline/$id"
Assert ($postResult.simulation -eq $true) 'Simulated device failure accepted'
$after = Get '/api/mesh/overview'
$simulated = @($after.nodes | Where-Object { $_.id -eq $id })[0]
Assert ($simulated.simulatedOffline -eq $true) 'Graph reflects forced offline state'
$failedRoute = Get "/api/mesh/route/$id`?algorithm=shortest"
Assert ($failedRoute.found -eq $false) 'Offline target has no route'
$restored = Post "/api/mesh/simulation/restore/$id"
Assert ($restored.simulation -eq $true) 'Restore accepted'
$restoredGraph = Get '/api/mesh/overview'
$restoredNode = @($restoredGraph.nodes | Where-Object { $_.id -eq $id })[0]
Assert ($restoredNode.simulatedOffline -eq $false) 'Mesh failure override removed'
Write-Host 'HTTP SMOKE TEST COMPLETE' -ForegroundColor Cyan
