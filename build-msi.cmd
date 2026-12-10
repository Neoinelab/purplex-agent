@echo off
setlocal

rem An ERRORLEVEL environment variable would hide the real exit code.
set "ERRORLEVEL="

set "ROOT_DIR=%~dp0"
set "BUILD_SCRIPT=%ROOT_DIR%install\build.ps1"

if not exist "%BUILD_SCRIPT%" goto :no_script

echo === Building Purplex Agent MSI ===
powershell -NoProfile -ExecutionPolicy Bypass -File "%BUILD_SCRIPT%" %*
set "BUILD_EXIT_CODE=%ERRORLEVEL%"

if not "%BUILD_EXIT_CODE%"=="0" goto :build_failed

rem A dry run creates no MSI.
for %%a in (%*) do if /i "%%~a"=="-DryRun" exit /b 0

set "PRODUCT_VERSION="
for /f "tokens=3 delims=<>" %%v in ('findstr /c:"<PurplexVersion>" "%ROOT_DIR%version.props"') do set "PRODUCT_VERSION=%%v"
set "MSI_FILE=%ROOT_DIR%install\bin\Release\PurplexAgent-%PRODUCT_VERSION%.msi"

if not exist "%MSI_FILE%" goto :no_msi

echo.
echo [SUCCESS] MSI created:
echo           %MSI_FILE%
exit /b 0

:no_script
echo [ERROR] Installer build script not found:
echo         %BUILD_SCRIPT%
exit /b 1

:build_failed
echo.
echo [ERROR] MSI build failed with exit code %BUILD_EXIT_CODE%.
exit /b %BUILD_EXIT_CODE%

:no_msi
echo.
echo [ERROR] Build completed, but the expected MSI was not found:
echo         %MSI_FILE%
exit /b 1
