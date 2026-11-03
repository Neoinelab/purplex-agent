<#
.SYNOPSIS
  테스트 무결성 검사 — 테스트를 약하게 만들어 통과시키는 변경을 잡습니다 (설계: docs/harness-guide.md 7.4·13.1절, G10).
.DESCRIPTION
  기준(-Base, 기본 HEAD) 대비 바뀐 테스트 파일을 파일 단위로 비교합니다.
    테스트 수([Fact]/[Theory]), 케이스 수([InlineData]), 단언 수(Assert.* / check_that( / Assert-*), 네이티브 테스트 수(PURPLEX_TEST()가 줄거나 Skip 이 늘면 실패.
  파일 사이 이동도 원래 파일의 감소로 봅니다(승인 필요). 주석 처리한 테스트는 지운 것으로 셉니다.
  사용자가 승인한 동작 변경이면 artifacts/test-integrity-approved.txt 에 프로젝트(또는 파일) 경로를 한 줄씩 적습니다.
  그 파일의 편집은 가드 hook 이 사용자 확인을 받습니다. 종료 코드: 0 통과, 1 위반
#>
param([string]$Root = (Split-Path -Parent $PSScriptRoot), [string]$Base = 'HEAD')
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
. (Join-Path $PSScriptRoot 'metrics\Strip.ps1')

$ApprovalFile = 'artifacts/test-integrity-approved.txt'
$Counters = [ordered]@{ Tests = '테스트 수'; Cases = '케이스 수'; Asserts = '단언 수' }

function Get-TestProject
{
	param([string]$Path)
	$p = $Path -replace '\\', '/'
	if ($p -match '(^|/)(bin|obj|build|TestResults)/' -or $p -notmatch '\.(cs|cpp|h|hpp|ps1)$') { return $null }
	if ($p -match '^(purplex-agent/tests/Purplex\.Agent\.[^/]+\.Tests)/') { return $Matches[1] }
	if ($p -match '^(purplex-(rules|hostkit|ldap|rpc)/tests)/') { return $Matches[1] }
	if ($p -match '^tools/tests/') { return 'tools/tests' }
	$null
}

function Get-CodeText
{
	param([string]$Path, [string]$Text)
	if (-not $Text) { return '' }
	switch -Regex ($Path)
	{
		'\.cs$' { return Remove-NonCode $Text 'cs' }
		'\.(cpp|h|hpp)$' { return Remove-NonCode $Text 'cpp' }
		default { return (($Text -replace '(?s)<#.*?#>', '') -split "`n" | Where-Object { $_ -notmatch '^\s*#' }) -join "`n" }
	}
}

function Measure-TestText
{
	param([string]$Path, [string]$Text)
	$code = Get-CodeText $Path $Text
	$count = { param($pattern) [regex]::Matches($code, $pattern).Count }
	switch -Regex ($Path)
	{
		'\.cs$' { return @{ Tests = (& $count '\[\s*(Fact|Theory)\b|,\s*(Fact|Theory)\b'); Cases = (& $count '\bInlineData\s*\('); Asserts = (& $count '\bAssert\.\w+\s*[(<]'); Skips = (& $count '\bSkip\s*=') } }
		'\.(cpp|h|hpp)$' { return @{ Tests = (& $count '\bPURPLEX_TEST\s*\('); Cases = 0; Asserts = (& $count '\bcheck_that\s*\('); Skips = (& $count '\bPURPLEX_SKIP\s*\(') } }
		default { return @{ Tests = 0; Cases = 0; Asserts = (& $count '\bAssert-\w+'); Skips = 0 } }
	}
}

# 승인 목록의 항목이 그 파일 자체이거나 그 파일이 든 테스트 프로젝트인지
function Test-Approved
{
	param([string]$Path, [string[]]$Approved)
	$project = Get-TestProject $Path
	@($Approved | Where-Object { $_ -and (($_ -replace '\\', '/').TrimEnd('/') -in $Path, $project) }).Count -gt 0
}

# 파일 단위로 비교합니다. 다른 파일에 테스트를 더해도 한 파일의 약화가 가려지지 않도록 합산하지 않습니다.
# Request: Old(경로 → 이전 내용), New(경로 → 현재 내용, 삭제는 ''), Approved(경로 목록)
function Compare-TestChanges
{
	param([hashtable]$Request)
	$paths = @($Request.Old.Keys) + @($Request.New.Keys) | Sort-Object -Unique
	foreach ($path in $paths)
	{
		if (-not (Get-TestProject $path) -or (Test-Approved $path @($Request.Approved))) { continue }
		$old = Measure-TestText $path ([string]$Request.Old[$path])
		$new = Measure-TestText $path ([string]$Request.New[$path])
		$hint = "— 테스트를 약하게 만들지 마세요. 사용자가 승인한 동작 변경·파일 이동이면 $ApprovalFile 에 파일 또는 프로젝트 경로를 적습니다(사용자 확인 필요)"
		foreach ($k in $Counters.Keys)
		{
			if ($new[$k] -lt $old[$k]) { "[FAIL] TI $path $($Counters[$k]) $($old[$k]) → $($new[$k]) $hint" }
		}
		if ($new.Skips -gt $old.Skips) { "[FAIL] TI $path Skip 수 $($old.Skips) → $($new.Skips) $hint" }
	}
}

# git 에서 바뀐 테스트 파일의 이전·현재 내용을 모읍니다.
function Get-TestChanges
{
	param([string]$BaseDir, [string]$BaseRef)
	$ref = if ($BaseRef -and $BaseRef -ne 'HEAD') { (& git -C $BaseDir merge-base $BaseRef HEAD) } else { 'HEAD' }
	$changed = @(& git -C $BaseDir -c core.quotepath=false diff --name-only $ref) + @(& git -C $BaseDir -c core.quotepath=false ls-files --others --exclude-standard)
	$old = @{}
	$new = @{}
	foreach ($path in ($changed | Where-Object { $_ -and (Get-TestProject $_) } | Sort-Object -Unique))
	{
		$exists = [bool](& git -C $BaseDir -c core.quotepath=false ls-tree --name-only $ref -- $path)
		$old[$path] = if ($exists) { (& git -C $BaseDir show "${ref}:$path") -join "`n" } else { '' }
		$full = Join-Path $BaseDir $path
		$new[$path] = if (Test-Path -LiteralPath $full) { [IO.File]::ReadAllText($full) } else { '' }
	}
	@{ Old = $old; New = $new }
}

function Test-TestIntegrity
{
	param([string]$BaseDir, [string]$BaseRef = 'HEAD')
	$base = [IO.Path]::GetFullPath($BaseDir).TrimEnd('\', '/')
	$changes = Get-TestChanges $base $BaseRef
	$approvalPath = Join-Path $base $ApprovalFile
	$approved = if (Test-Path -LiteralPath $approvalPath) { @(Get-Content -LiteralPath $approvalPath -Encoding UTF8 | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') }) } else { @() }
	Compare-TestChanges @{ Old = $changes.Old; New = $changes.New; Approved = $approved }
}

if ($MyInvocation.InvocationName -ne '.')
{
	$problems = @(Test-TestIntegrity $Root $Base)
	$problems | ForEach-Object { Write-Host $_ }
	if ($problems.Count -eq 0) { Write-Host '테스트 무결성 검사 통과' }
	exit ([int]($problems.Count -gt 0))
}
