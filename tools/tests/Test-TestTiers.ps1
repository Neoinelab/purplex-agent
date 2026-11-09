# 테스트 등급(HAR-002) 파일 점검: preset, csproj, 솔루션, 예시 설정, functional 뼈대. 실행:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-TestTiers.ps1
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)

$script:Failed = 0
$script:Passed = 0

function Assert-True
{
	param([bool]$Condition, [string]$Name, [string]$Detail = '')
	if ($Condition) { $script:Passed++; return }
	$script:Failed++
	Write-Host "  FAIL: $Name $Detail" -ForegroundColor Red
}

# 시나리오 본문에서 예외(없는 파일·없는 함수)가 나면 그 시나리오만 실패로 셉니다.
function Test-Case
{
	param([string]$Name, [scriptblock]$Body)
	try { & $Body }
	catch
	{
		$script:Failed++
		Write-Host "  FAIL: $Name 예외: $($_.Exception.Message)" -ForegroundColor Red
	}
}

function Get-TestPreset
{
	param([string]$Name)
	$presets = Get-Content -LiteralPath (Join-Path $repo 'CMakePresets.json') -Raw -Encoding UTF8 | ConvertFrom-Json
	@($presets.testPresets | Where-Object { $_.name -eq $Name })[0]
}

# Scenario: HAR-002/S-01 기본 test preset은 라벨 perf와 integration을 뺀다
foreach ($presetName in 'debug', 'release')
{
	Test-Case "S-01 $presetName" {
		$preset = Get-TestPreset $presetName
		Assert-True ($preset.filter.exclude.label -ceq '^(perf|integration)$') "S-01 $presetName 의 제외 라벨" "실제 $($preset.filter.exclude.label)"
	}
}

# Scenario: HAR-002/S-02 integration preset은 Release에서 라벨 integration만 고른다
Test-Case 'S-02' {
	$preset = Get-TestPreset 'integration'
	Assert-True ($null -ne $preset) 'S-02 integration preset이 있음'
	Assert-True ($preset.configuration -ceq 'Release') 'S-02 구성은 Release'
	Assert-True ($preset.filter.include.label -ceq '^integration$') 'S-02 포함 라벨은 ^integration$'
	Assert-True ((Get-TestPreset 'perf').filter.include.label -ceq 'perf') 'S-02 perf preset은 그대로'
}

# Scenario: HAR-002/S-03 등급 프로젝트는 스위치가 없으면 테스트 프로젝트가 아니다
foreach ($project in 'Purplex.Agent.Integration.Tests', 'Purplex.Agent.Functional.Tests')
{
	Test-Case "S-03 $project" {
		$path = Join-Path $repo "purplex-agent/tests/$project/$project.csproj"
		Assert-True (Test-Path -LiteralPath $path) "S-03 $project csproj 파일이 있음"
		[xml]$xml = Get-Content -LiteralPath $path -Raw -Encoding UTF8
		$nodes = @($xml.SelectNodes('//IsTestProject'))
		$matching = @($nodes | Where-Object {
				$condition = "$($_.GetAttribute('Condition')) $($_.ParentNode.GetAttribute('Condition'))"
				$_.InnerText.Trim() -eq 'false' -and $condition -match "\`$\(PurplexRunTierTests\)['""]?\s*!=\s*['""]true['""]"
			})
		Assert-True ($matching.Count -ge 1) "S-03 $project 는 PurplexRunTierTests가 true가 아니면 IsTestProject=false"
	}
}

# Scenario: HAR-002/S-04 솔루션은 세 프로젝트를 컴파일 대상으로 갖는다
Test-Case 'S-04' {
	$sln = Get-Content -LiteralPath (Join-Path $repo 'purplex-agent/Purplex.Agent.sln') -Raw -Encoding UTF8
	foreach ($name in 'Purplex.Agent.Integration.Tests', 'Purplex.Agent.Functional.Tests', 'Purplex.Agent.TestEnvironment')
	{
		Assert-True ($sln -match ('= "' + [regex]::Escape($name) + '"')) "S-04 솔루션에 $name 이 있음"
	}
}

# Scenario: HAR-002/S-21 예시 파일은 검사를 통과하고 로컬 파일은 Git에서 빠진다
Test-Case 'S-21' {
	. (Join-Path $repo 'tools/integration/IntegrationCore.ps1')
	$config = Read-IntegrationConfig (Join-Path $repo 'tools/integration/integration-tests.example.json')
	Assert-True ($config.Ok -and -not $config.Error) 'S-21 예시 설정이 검사를 통과' "$($config.Error)"
	$lines = @(Get-Content -LiteralPath (Join-Path $repo '.gitignore') -Encoding UTF8 | ForEach-Object { $_.Trim() })
	Assert-True ($lines -contains '*.local.json') 'S-21 .gitignore에 *.local.json 규칙이 있음'
	Assert-True (@($lines | Where-Object { $_.StartsWith('!') -and $_ -match 'tools/integration' }).Count -eq 0) 'S-21 tools/integration을 다시 포함하는 ! 규칙이 없음'
}

# Scenario: HAR-002/S-38 뼈대에 폴더가 있고 테스트는 없다
Test-Case 'S-38' {
	$functional = Join-Path $repo 'purplex-agent/tests/Purplex.Agent.Functional.Tests'
	$integration = Join-Path $repo 'purplex-agent/tests/Purplex.Agent.Integration.Tests'
	foreach ($rel in 'README.md', 'UseCases/.gitkeep', 'Systems/Collector/.gitkeep', 'Systems/Portal/.gitkeep')
	{
		Assert-True (Test-Path -LiteralPath (Join-Path $functional $rel)) "S-38 Functional.Tests/$rel 가 있음"
	}
	$sources = @(if (Test-Path -LiteralPath $functional) { Get-ChildItem -LiteralPath $functional -Recurse -File -Filter '*.cs' | Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } })
	$withTests = @($sources | Where-Object { (Get-Content -LiteralPath $_.FullName -Raw -Encoding UTF8) -match '\[\s*(Fact|Theory)\b' })
	Assert-True ($withTests.Count -eq 0) 'S-38 Functional.Tests의 .cs에 [Fact]·[Theory]가 없음' (($withTests | ForEach-Object Name) -join ',')
	foreach ($dir in $functional, $integration)
	{
		$readme = Join-Path $dir 'README.md'
		$text = if (Test-Path -LiteralPath $readme) { Get-Content -LiteralPath $readme -Raw -Encoding UTF8 } else { '' }
		Assert-True ($text.Contains('tools/run-integration-tests.ps1')) "S-38 $(Split-Path -Leaf $dir) README에 실행 스크립트 안내가 있음"
	}
}

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
