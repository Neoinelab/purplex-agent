@echo off
setlocal

set "PROFILE=develop"
set "REPOSITORY_URL=http://172.22.9.11:8081/nexus/content/repositories/snapshots"
set "GROUP_PATH=neoine/purplex"
set "ARTIFACT_ID=purplex-agent"
set "PRODUCT_VERSION="
for /f "tokens=3 delims=<>" %%v in ('findstr /c:"<PurplexVersion>" "%~dp0version.props"') do set "PRODUCT_VERSION=%%v"
if not defined PRODUCT_VERSION (
    echo [ERROR] Product version not found in version.props.
    exit /b 1
)
set "VERSION=%PRODUCT_VERSION%-SNAPSHOT"
set "MSI_FILE=%~dp0install\bin\Release\PurplexAgent-%PRODUCT_VERSION%.msi"
set "REMOTE_FILE=%ARTIFACT_ID%-%VERSION%.zip"
set "ZIP_FILE=%~dp0install\bin\Release\%REMOTE_FILE%"
set "UPLOAD_URL=%REPOSITORY_URL%/%GROUP_PATH%/%ARTIFACT_ID%/%VERSION%/%REMOTE_FILE%"
set "NEXUS_USERNAME=admin"
set "NEXUS_PASSWORD=!NEOine001"

if not exist "%MSI_FILE%" (
    echo [ERROR] MSI file not found:
    echo         %MSI_FILE%
    echo         Run build-msi.cmd first.
    exit /b 1
)

if not defined NEXUS_USERNAME (
    echo [ERROR] NEXUS_USERNAME is not set.
    exit /b 2
)

if not defined NEXUS_PASSWORD (
    echo [ERROR] NEXUS_PASSWORD is not set.
    exit /b 2
)

where curl.exe >nul 2>&1
if errorlevel 1 (
    echo [ERROR] curl.exe was not found.
    exit /b 3
)

echo === Creating Nexus ZIP artifact ===
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -Command "Compress-Archive -LiteralPath '%MSI_FILE%' -DestinationPath '%ZIP_FILE%' -CompressionLevel Optimal -Force"
set "ZIP_EXIT_CODE=%ERRORLEVEL%"

if not "%ZIP_EXIT_CODE%"=="0" (
    echo [ERROR] ZIP creation failed with exit code %ZIP_EXIT_CODE%.
    exit /b %ZIP_EXIT_CODE%
)

if not exist "%ZIP_FILE%" (
    echo [ERROR] ZIP file was not created:
    echo         %ZIP_FILE%
    exit /b 4
)

echo.
echo === Uploading ZIP to Nexus ===
echo Profile: %PROFILE%
echo MSI:     %MSI_FILE%
echo Source:  %ZIP_FILE%
echo Target:  %UPLOAD_URL%
echo.

curl.exe --fail-with-body --show-error --location --http1.1 ^
    --header "Expect:" ^
    --connect-timeout 10 --max-time 600 ^
    --retry 2 --retry-delay 2 --retry-all-errors ^
    --user "%NEXUS_USERNAME%:%NEXUS_PASSWORD%" ^
    --upload-file "%ZIP_FILE%" ^
    "%UPLOAD_URL%"
set "CURL_EXIT_CODE=%ERRORLEVEL%"

if not "%CURL_EXIT_CODE%"=="0" (
    echo.
    echo [ERROR] Nexus upload failed with exit code %CURL_EXIT_CODE%.
    exit /b %CURL_EXIT_CODE%
)

echo.
echo [SUCCESS] ZIP uploaded:
echo           %UPLOAD_URL%
exit /b 0
