<#
.SYNOPSIS
  integration test를 전용 설정으로 돌리고 케이스별 결과를 Markdown 파일로 남깁니다 (설계: docs/specs/HAR-002-test-tiers/spec.md 3.5절).
.DESCRIPTION
  기본 빌드와 게이트는 integration test를 돌리지 않습니다. 사람이 이 스크립트로 돌립니다.
  설정 파일(tools/integration/integration-tests.local.json)의 값을 환경 변수 PURPLEX_IT_* 로 넘겨 C#과 네이티브 대상을 실행합니다.
  결과는 artifacts/integration/ 에 쓰고, 마지막 줄에 "결과 파일: <경로>"를 출력합니다.
  종료 코드: 0 PASS, 1 FAIL, 2 ERROR(시험을 끝까지 하지 못함), 3 NO-RUN(성공이 0건)
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-integration-tests.ps1
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-integration-tests.ps1 -Target csharp -Scenario <ID>/S-NN
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-integration-tests.ps1 -Target native -FailOnSkip
#>
param(
	[string]$Target = 'all',
	[string]$Scenario = '',
	[string]$Config = '',
	[string]$Report = '',
	[switch]$FailOnSkip,
	[string]$Root = (Split-Path -Parent $PSScriptRoot)
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$env:VSLANG = '1033'
$env:DOTNET_NOLOGO = '1'
. (Join-Path $PSScriptRoot 'integration\IntegrationCore.ps1')
. (Join-Path $PSScriptRoot 'integration\IntegrationProcess.ps1')
. (Join-Path $PSScriptRoot 'gates\GateRunner.ps1')

$root = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
$parent = @{}
Get-ChildItem Env: | ForEach-Object { $parent[$_.Name] = $_.Value }
$result = Invoke-IntegrationRun @{
	Root = $root; Target = $Target; Scenario = $Scenario; Config = $Config; Report = $Report; FailOnSkip = [bool]$FailOnSkip; Now = (Get-Date)
	Executor = { param($request) Invoke-IntegrationProcess $request }; ParentEnvironment = $parent
	Commit = (Get-RepositoryCommit $root); CmakePath = $(if ($Target -ne 'csharp') { Find-CMake })
}
$result.Output | ForEach-Object { Write-Host $_ }
exit $result.ExitCode
