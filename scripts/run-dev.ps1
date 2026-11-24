$ErrorActionPreference = "Stop"
Write-Host "Starting Smart-X API on http://localhost:5088"
Start-Process powershell -ArgumentList '-NoExit', '-Command', 'cd src/SmartX.Api; dotnet run --urls http://localhost:5088'
Write-Host "Starting Smart-X React client on http://localhost:5173"
Set-Location src/SmartX.Client
if (-not (Test-Path node_modules)) { npm install }
npm run dev
