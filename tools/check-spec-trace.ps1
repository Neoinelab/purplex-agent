<#
.SYNOPSIS
  스펙 → 시나리오 → 테스트 추적 검사 (설계: docs/harness-guide.md 5·6·7장, G7).
.DESCRIPTION
  docs/specs/<ID>-<slug>/spec.md 의 상태와 scenarios.md 의 시나리오 태그(@<ID>/S-NN, 검증 수준 하나, 언어)를 읽고
  테스트 쪽 표기(C# [Trait("Scenario", "...")], C++ // Scenario: ..., PowerShell # Scenario: ...)와 맞춰 봅니다.
  approved·implemented 스펙의 시나리오는 테스트(@manual 은 docs/e2e-test-scenario.md 항목)가 있어야 하고,
  테스트는 approved·implemented 스펙의 시나리오만 가리킬 수 있습니다. 종료 코드: 0 통과, 1 위반
#>
param([string]$Root = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$SpecIdPattern = '[A-Z]{2,6}-\d{3}'
# 번호는 두 자리부터 쓰고, S-99를 넘으면 세 자리로 이어 갑니다.
$ScenarioIdPattern = "$SpecIdPattern/S-\d{2,3}"
$Statuses = @('draft', 'approved', 'implemented', 'superseded')
$TracedStatuses = @('approved', 'implemented')
$Levels = @('unit', 'feature', 'contract', 'integration', 'functional', 'manual')
# 등급 폴더(HAR-002 BR-58): 이 폴더의 테스트는 빌드 단계에서 돌지 않으므로 수준과 위치가 어긋나면 안 됩니다.
$TierFolders = @{
	integration = '^purplex-agent/tests/Purplex\.Agent\.Integration\.Tests/|^purplex-(rules|hostkit|ldap|rpc)/tests/integration/'
	functional  = '^purplex-agent/tests/Purplex\.Agent\.Functional\.Tests/'
}
$UnitTierLevels = @('unit', 'feature', 'contract')
$E2eDoc = 'docs/e2e-test-scenario.md'
$IgnoredDirs = '(^|/)(bin|obj|build|TestResults|third_party)/'

function Read-Text { param([string]$Path) [IO.File]::ReadAllText($Path, [Text.Encoding]::UTF8) }

# scenarios.md 의 태그 줄 하나하나를 시나리오로 읽습니다.
function Get-ScenarioTags
{
	param([string]$Text)
	foreach ($line in ($Text -split "`r?`n"))
	{
		$trimmed = $line.Trim()
		if (-not $trimmed.StartsWith('@')) { continue }
		$tags = @([regex]::Matches($trimmed, '@(\S+)') | ForEach-Object { $_.Groups[1].Value })
		@{
			Ids    = @($tags | Where-Object { $_ -match "^$ScenarioIdPattern$" })
			Levels = @($tags | Where-Object { $Levels -contains $_ })
			Langs  = @($tags | Where-Object { $_ -in 'csharp', 'native' })
		}
	}
}

function Get-Specs
{
	param([string]$BaseDir)
	$specsDir = Join-Path $BaseDir 'docs\specs'
	if (-not (Test-Path -LiteralPath $specsDir)) { return }
	foreach ($dir in (Get-ChildItem -LiteralPath $specsDir -Directory | Sort-Object Name))
	{
		if ($dir.Name.StartsWith('_')) { continue }
		$rel = "docs/specs/$($dir.Name)"
		$specPath = Join-Path $dir.FullName 'spec.md'
		$scenarioPath = Join-Path $dir.FullName 'scenarios.md'
		$text = if (Test-Path -LiteralPath $specPath) { Read-Text $specPath } else { $null }
		$titleId = if ($text -and $text -match "(?m)^#\s+($SpecIdPattern)\b") { $Matches[1] } else { $null }
		$status = if ($text -and $text -match '(?:상태|Status)\s*:\s*([A-Za-z]+)') { $Matches[1].ToLowerInvariant() } else { $null }
		@{
			Rel       = $rel
			FolderId  = if ($dir.Name -match "^($SpecIdPattern)(-|$)") { $Matches[1] } else { $null }
			Id        = $titleId
			Status    = $status
			HasSpec   = [bool]$text
			Scenarios = if (Test-Path -LiteralPath $scenarioPath) { @(Get-ScenarioTags (Read-Text $scenarioPath)) } else { $null }
		}
	}
}

# 테스트 파일에서 시나리오 참조를 모읍니다: 시나리오 ID → 언어 집합(csharp, native, other)
function Get-TestReferences
{
	param([string]$BaseDir)
	$refs = @{}
	$sources = @(
		@{ Dir = 'purplex-agent\tests'; Ext = '.cs'; Lang = 'csharp'; Pattern = 'Trait\s*\(\s*"Scenario"\s*,\s*"([^"]+)"\s*\)' },
		@{ Dir = 'purplex-rules\tests'; Ext = '.cpp', '.h'; Lang = 'native'; Pattern = '(?m)^\s*//\s*Scenario:\s*(\S+)' },
		@{ Dir = 'purplex-hostkit\tests'; Ext = '.cpp', '.h'; Lang = 'native'; Pattern = '(?m)^\s*//\s*Scenario:\s*(\S+)' },
		@{ Dir = 'purplex-ldap\tests'; Ext = '.cpp', '.h'; Lang = 'native'; Pattern = '(?m)^\s*//\s*Scenario:\s*(\S+)' },
		@{ Dir = 'purplex-rpc\tests'; Ext = '.cpp', '.h'; Lang = 'native'; Pattern = '(?m)^\s*//\s*Scenario:\s*(\S+)' },
		@{ Dir = 'tools\tests'; Ext = '.ps1'; Lang = 'other'; Pattern = '(?m)^\s*#\s*Scenario:\s*(\S+)' }
	)
	foreach ($src in $sources)
	{
		$dir = Join-Path $BaseDir $src.Dir
		if (-not (Test-Path -LiteralPath $dir)) { continue }
		foreach ($file in (Get-ChildItem -LiteralPath $dir -Recurse -File -ErrorAction SilentlyContinue))
		{
			if ($src.Ext -notcontains $file.Extension) { continue }
			$rel = $file.FullName.Substring($BaseDir.Length).TrimStart('\', '/') -replace '\\', '/'
			if ($rel -match $IgnoredDirs) { continue }
			foreach ($m in [regex]::Matches((Read-Text $file.FullName), $src.Pattern))
			{
				$id = $m.Groups[1].Value
				if (-not $refs.ContainsKey($id)) { $refs[$id] = @{ Langs = @{}; Files = @() } }
				$refs[$id].Langs[$src.Lang] = $true
				if ($refs[$id].Files -notcontains $rel) { $refs[$id].Files += $rel }
			}
		}
	}
	$refs
}

function Test-SpecFormat
{
	param([hashtable]$Spec)
	if (-not $Spec.HasSpec) { "[FAIL] $($Spec.Rel): spec.md 없음"; return }
	if (-not $Spec.Id) { "[FAIL] $($Spec.Rel)/spec.md: 첫 제목이 '# <ID> 제목' 형식이 아님" }
	elseif ($Spec.FolderId -ne $Spec.Id) { "[FAIL] $($Spec.Rel): 폴더 ID $($Spec.FolderId)와 제목 ID $($Spec.Id)가 다름" }
	if ($Statuses -notcontains $Spec.Status) { "[FAIL] $($Spec.Rel)/spec.md: 상태 '$($Spec.Status)'는 $($Statuses -join '/') 중 하나여야 함" }
	if ($null -eq $Spec.Scenarios) { "[FAIL] $($Spec.Rel): scenarios.md 없음" }
}

function Test-ScenarioTags
{
	param([hashtable]$Spec)
	$seen = @{}
	foreach ($s in @($Spec.Scenarios))
	{
		if ($s.Ids.Count -ne 1) { "[FAIL] $($Spec.Rel)/scenarios.md: 태그 줄마다 시나리오 ID(@<ID>/S-NN)가 하나여야 함 (찾은 수 $($s.Ids.Count))"; continue }
		$id = $s.Ids[0]
		if ($seen.ContainsKey($id)) { "[FAIL] $id 시나리오 ID 중복" }
		$seen[$id] = $true
		if ($Spec.Id -and -not $id.StartsWith("$($Spec.Id)/")) { "[FAIL] $id 스펙 ID $($Spec.Id)와 접두가 다름" }
		if ($s.Levels.Count -ne 1) { "[FAIL] $id 검증 수준 태그가 하나여야 함 (@$($Levels -join ' @'))" }
	}
}

# approved·implemented 시나리오가 테스트 또는 E2E 문서 항목으로 이어지는지 봅니다.
function Test-ScenarioCoverage
{
	param([hashtable]$Spec, [hashtable]$Refs, [string]$E2eText)
	if ($TracedStatuses -notcontains $Spec.Status) { return }
	foreach ($s in @($Spec.Scenarios))
	{
		if ($s.Ids.Count -ne 1 -or $s.Levels.Count -ne 1) { continue }
		$id = $s.Ids[0]
		if ($s.Levels[0] -eq 'manual')
		{
			if (-not $E2eText.Contains($id)) { "[FAIL] $id @manual 시나리오가 $E2eDoc 에 없음" }
			continue
		}
		$langs = if ($Refs.ContainsKey($id)) { $Refs[$id].Langs } else { @{} }
		if ($langs.Count -eq 0) { "[FAIL] $id 테스트 없음 (@$($s.Levels[0]))"; continue }
		$needCs = $s.Langs -contains 'csharp' -or $s.Levels[0] -eq 'contract'
		$needNative = $s.Langs -contains 'native' -or $s.Levels[0] -eq 'contract'
		if ($needCs -and -not $langs.ContainsKey('csharp')) { "[FAIL] $id C# 테스트 없음 (@$($s.Levels[0]))" }
		if ($needNative -and -not $langs.ContainsKey('native')) { "[FAIL] $id 네이티브 테스트 없음 (@$($s.Levels[0]))" }
		Test-TierPlacement $id $s.Levels[0] $Refs[$id].Files
	}
}

# 외부 시스템 테스트가 빌드 단계로 새거나, 단위 테스트가 빌드에서 빠지는 일을 막습니다(HAR-002 BR-58).
function Test-TierPlacement
{
	param([string]$Id, [string]$Level, [string[]]$Files)
	$anyTier = ($TierFolders.Values -join '|')
	foreach ($file in $Files)
	{
		if ($TierFolders.ContainsKey($Level) -and $file -notmatch $TierFolders[$Level]) { "[FAIL] $Id @$Level 시나리오의 테스트가 등급 폴더 밖에 있음: $file" }
		if ($UnitTierLevels -contains $Level -and $file -match $anyTier) { "[FAIL] $Id @$Level 시나리오의 테스트가 등급 폴더 안에 있음: $file" }
	}
}

# 테스트가 가리키는 시나리오가 있고, 그 스펙이 approved·implemented 인지 봅니다.
function Test-References
{
	param([hashtable]$Refs, [hashtable]$Known)
	foreach ($id in ($Refs.Keys | Sort-Object))
	{
		$files = $Refs[$id].Files -join ', '
		if (-not $Known.ContainsKey($id)) { "[FAIL] $id 없는 시나리오를 참조: $files"; continue }
		$status = $Known[$id]
		if ($TracedStatuses -notcontains $status) { "[FAIL] $id $status 스펙의 시나리오를 참조 (approved 이후에만 참조): $files" }
	}
}

function Test-SpecTrace
{
	param([string]$BaseDir)
	$base = [IO.Path]::GetFullPath($BaseDir).TrimEnd('\', '/')
	$specs = @(Get-Specs $base)
	$refs = Get-TestReferences $base
	$e2ePath = Join-Path $base $E2eDoc
	$e2eText = if (Test-Path -LiteralPath $e2ePath) { Read-Text $e2ePath } else { '' }
	$known = @{}
	foreach ($spec in $specs)
	{
		Test-SpecFormat $spec
		if ($null -eq $spec.Scenarios) { continue }
		Test-ScenarioTags $spec
		Test-ScenarioCoverage $spec $refs $e2eText
		foreach ($s in $spec.Scenarios) { foreach ($id in $s.Ids) { $known[$id] = $spec.Status } }
	}
	Test-References $refs $known
}

if ($MyInvocation.InvocationName -ne '.')
{
	$problems = @(Test-SpecTrace $Root)
	$problems | ForEach-Object { Write-Host $_ }
	if ($problems.Count -eq 0) { Write-Host '스펙 추적 검사 통과' }
	exit ([int]($problems.Count -gt 0))
}
