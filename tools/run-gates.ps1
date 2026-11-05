<#
.SYNOPSIS
  기계가 판정하는 품질 게이트 — 게이트 목록의 유일한 정의 (설계: docs/harness-guide.md 13.1·13.2절).
.DESCRIPTION
  변경 파일에서 영향 영역을 찾아(루트 AGENTS.md Tests 표) 아래 게이트를 실행하고 담당별로 보고합니다.
    metrics(R1~R3) · cleanroom · native-deps · native-design(N1, N2) · native-encoding(N3) · spec-trace · doc-wording · test-integrity · tools(하네스 자체 테스트)
    architecture(A1~A12) · tests(xUnit, CMake/ctest) · build(테스트 없는 네이티브 모듈)
  Stop hook(.claude\hooks\run-affected-tests.ps1)과 quality-gate Agent 가 같은 모듈(tools\gates\)을 씁니다.
  종료 코드: 0 전부 통과, 1 실패 또는 차단(미검증)
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-gates.ps1
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-gates.ps1 -Base develop -Report artifacts\30-review\gate.md
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-gates.ps1 -Only metrics,spec-trace
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-gates.ps1 -All
#>
param(
	[string[]]$Files = @(),
	[string]$Base = '',
	[switch]$All,
	[string[]]$Only = @(),
	[string]$Report = '',
	[string]$Root = (Split-Path -Parent $PSScriptRoot)
)
# 5.1 에서 'Stop' 이면 네이티브 명령의 stderr 가 예외가 되므로 Continue 를 씁니다.
$ErrorActionPreference = 'Continue'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$env:VSLANG = '1033'
$env:DOTNET_NOLOGO = '1'
foreach ($module in 'AffectedTargets', 'GateOwners', 'ChangedFiles', 'GateReport', 'GateRunner') { . (Join-Path $PSScriptRoot "gates\$module.ps1") }

# -File 모드는 쉼표로 이어 준 값을 한 문자열로 넘기므로 직접 나눕니다.
$Files = @($Files | ForEach-Object { $_ -split '[,;]' } | Where-Object { $_ })
$Only = @($Only | ForEach-Object { $_ -split '[,;]' } | Where-Object { $_ })
$root = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
if (-not $All -and $Files.Count -eq 0) { $Files = Get-ChangedFiles @{ Root = $root; Base = $Base } }

$targets = Get-AffectedTargets @{ Root = $root; Files = $Files; All = [bool]$All }
$results = @(Invoke-Gates @{ Root = $root; Targets = $targets; Only = $Only; Base = $Base })
$command = 'tools\run-gates.ps1' + $(if ($All) { ' -All' }) + $(if ($Base) { " -Base $Base" }) + $(if ($Only) { " -Only $($Only -join ',')" }) + " (변경 파일 $($Files.Count)개)"
$lines = @(Format-GateReport @{ Results = $results; Command = $command })
$lines | ForEach-Object { Write-Host $_ }

if ($Report)
{
	$reportPath = if ([IO.Path]::IsPathRooted($Report)) { $Report } else { Join-Path $root $Report }
	New-Item -ItemType Directory -Force (Split-Path -Parent $reportPath) | Out-Null
	[IO.File]::WriteAllText($reportPath, ($lines -join "`n") + "`n", (New-Object Text.UTF8Encoding $false))
}
exit (Get-GateExitCode $results)
