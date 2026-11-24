@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>&1 || (echo ERROR: Install .NET SDK 10. & pause & exit /b 1)
where npm >nul 2>&1 || (echo ERROR: Install Node.js 22. & pause & exit /b 1)
echo ===== RESTORE ALL .NET PROJECTS =====
dotnet restore SmartX.sln || goto error
echo ===== BUILD API AND FULL PROJECT TESTS =====
dotnet build SmartX.sln -c Release --no-restore || goto error
echo ===== ALL PART 1 + PART 2 + PART 3 TESTS =====
dotnet test tests\SmartX.Api.Tests\SmartX.Api.Tests.csproj -c Release --no-build || goto error
echo ===== PRODUCTION REACT BUILD =====
cd src\SmartX.Client || goto error
call npm ci || goto error
call npm run build || goto error
echo.
echo Build and test commands passed. Next launch START_SMARTX_WINDOWS.bat and run scripts\smoke_mesh.ps1.
pause
exit /b 0
:error
echo.
echo BUILD OR TEST FAILED. Please send the exact console errors for corrections.
pause
exit /b 1
