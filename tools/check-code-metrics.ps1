<#
.SYNOPSIS
  소스 파일 길이(R1: 300줄 이하), 함수/생성자 파라미터 수(R2: 3개 이하), 주석 비율(R3: 주석만 있는 줄 70% 이하,
  비어 있지 않은 줄 30줄 이상 파일)을 baseline(ratchet) 기준으로 검사합니다.
.DESCRIPTION
  Check  : baseline에 없는 신규 위반, baseline보다 악화된 항목이 있으면 종료 코드 1 (기본)
  Init   : baseline 최초 생성 (이미 있으면 거부)
  Update : 위반이 줄어든 만큼만 baseline에 반영 (증가가 있으면 거부)
  -Files : 지정한 파일만 검사 (hook 용, 쉼표로 여러 개). Init/Update 와는 함께 쓸 수 없음.
  예외   : 선언 위(최대 3줄) 또는 같은 줄에 `// metrics:allow-params 사유` (사유 필수)
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-code-metrics.ps1
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-code-metrics.ps1 -Files agent\src\X.cs
#>
param(
	[ValidateSet('Check', 'Init', 'Update')][string]$Mode = 'Check',
	[string[]]$Files = @(),
	[string]$BaselinePath = ''
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
. (Join-Path $PSScriptRoot 'metrics\Invoke-MetricsCheck.ps1')

# -File 모드는 쉼표로 이어 준 값을 한 문자열로 넘기므로 직접 나눕니다.
$Files = @($Files | ForEach-Object { $_ -split '[,;]' } | Where-Object { $_ })
$root = Split-Path -Parent $PSScriptRoot
if (-not $BaselinePath) { $BaselinePath = Join-Path $PSScriptRoot 'metrics-baseline.json' }
$result = Invoke-MetricsCheck @{ Root = $root; Mode = $Mode; Files = $Files; BaselinePath = $BaselinePath }
$result.Lines | ForEach-Object { Write-Host $_ }
exit $result.ExitCode
