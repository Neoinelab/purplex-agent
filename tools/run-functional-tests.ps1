<#
.SYNOPSIS
  functional 테스트(Purplex.Agent.Service.Tests)를 실행합니다. 게이트는 이 프로젝트를 컴파일만 합니다.
.DESCRIPTION
  먼저 purplex-rules.dll 을 네이티브 빌드로 만들어 두어야 합니다(cmake --build --preset release).
  종료 코드는 dotnet test 의 값을 그대로 돌려줍니다.
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-functional-tests.ps1
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
& dotnet test (Join-Path $root 'purplex-agent\tests\Purplex.Agent.Service.Tests') --nologo
exit $LASTEXITCODE
