@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>&1 || (echo ERROR: Install .NET SDK 10 and restart your terminal. & pause & exit /b 1)
where npm >nul 2>&1 || (echo ERROR: Install Node.js 22 LTS and restart your terminal. & pause & exit /b 1)
echo Starting Smart-X complete Part 1 + 2 + 3 integrated ecosystem...
start "Smart-X API" cmd /k "dotnet run --project src\SmartX.Api\SmartX.Api.csproj --urls http://localhost:5088"
start "Smart-X React" /D "%~dp0src\SmartX.Client" cmd /k "npm ci && npm run dev"
echo.
echo API: http://localhost:5088/api/health
echo Client: http://localhost:5173
pause
