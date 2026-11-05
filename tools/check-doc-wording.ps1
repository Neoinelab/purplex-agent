<#
.SYNOPSIS
  쉬운 말 검사 (기준: docs/dev/writing-guide.md 3·7장).
.DESCRIPTION
  docs/ 아래 Markdown 문서의 문장에 tools/docs/hard-words.txt 의 어려운 말이 있으면 경로:줄과 바꿀 말을 보고합니다.
  코드 블록, 인라인 코드, 큰따옴표 안(출력 문자열), 변경 이력 절(지난 기록)은 보지 않습니다.
  문장이 정말 쉬운지는 기계가 판정하지 못하므로 code-reviewer 가 봅니다. 종료 코드: 0 통과, 1 위반
#>
param([string]$Root = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$DefaultWordList = Join-Path $PSScriptRoot 'docs\hard-words.txt'

function Read-HardWords
{
	param([string]$Path)
	foreach ($line in [IO.File]::ReadAllLines($Path, [Text.Encoding]::UTF8))
	{
		$trimmed = $line.Trim()
		if (-not $trimmed -or $trimmed.StartsWith('#')) { continue }
		$parts = $trimmed -split '\s*=>\s*', 2
		@{ Word = $parts[0]; Plain = $parts[1] }
	}
}

# 코드 블록에 든 줄 번호와, 닫히지 않은 블록의 시작 줄(없으면 0)을 돌려줍니다. 닫는 줄은 여는 백틱 수 이상이어야 합니다.
function Get-CodeBlocks
{
	param([string]$Text)
	$inside = New-Object 'System.Collections.Generic.HashSet[int]'
	$ticks = 0
	$open = 0
	$number = 0
	foreach ($line in ($Text -split "`r?`n"))
	{
		$number++
		$trimmed = $line.Trim()
		if ($ticks -eq 0)
		{
			if ($trimmed -match '^(`{3,})') { $ticks = $Matches[1].Length; $open = $number; [void]$inside.Add($number) }
			continue
		}
		[void]$inside.Add($number)
		if ($trimmed -match '^(`{3,})$' -and $Matches[1].Length -ge $ticks) { $ticks = 0; $open = 0 }
	}
	@{ Inside = $inside; UnclosedLine = $open }
}

# 코드와 출력 문자열을 지운 문장 줄을 돌려줍니다. 줄 번호는 1부터입니다.
function Get-ProseLines
{
	param([string]$Text)
	$blocks = Get-CodeBlocks $Text
	$historyLevel = 0
	$number = 0
	foreach ($line in ($Text -split "`r?`n"))
	{
		$number++
		if ($blocks.Inside.Contains($number)) { continue }
		if ($line -match '^(#+)\s')
		{
			$level = $Matches[1].Length
			if ($historyLevel -and $level -le $historyLevel) { $historyLevel = 0 }
			if (-not $historyLevel -and $line -match '^#+\s+(\d+(\.\d+)*\.?\s+)?변경 이력\s*$') { $historyLevel = $level }
		}
		if ($historyLevel) { continue }
		# 이중 백틱 코드는 안에 백틱이 있을 수 있어 먼저 지웁니다. 그래야 뒤의 백틱 짝이 어긋나지 않습니다.
		@{ Number = $number; Text = ($line -replace '``.+?``', '' -replace '`[^`]*`', '' -replace '"[^"]*"', '') }
	}
}

# Request: Text, Words(Read-HardWords 결과)
function Find-HardWords
{
	param([hashtable]$Request)
	foreach ($prose in (Get-ProseLines $Request.Text))
	{
		foreach ($entry in $Request.Words)
		{
			# 한국어는 낱말 경계가 없으므로, 앞에 한글이 붙으면 다른 낱말의 일부로 봅니다(대표지만의 표지, 수정본의 정본).
			if ($prose.Text -match ('(?<![가-힣])' + [regex]::Escape($entry.Word))) { @{ Line = $prose.Number; Word = $entry.Word; Plain = $entry.Plain } }
		}
	}
}

# Request: BaseDir, Words
function Test-DocWording
{
	param([hashtable]$Request)
	$base = [IO.Path]::GetFullPath($Request.BaseDir).TrimEnd('\', '/')
	$docs = Join-Path $base 'docs'
	if (-not (Test-Path -LiteralPath $docs)) { return }
	foreach ($file in (Get-ChildItem -LiteralPath $docs -Recurse -File -Filter '*.md' | Sort-Object FullName))
	{
		$rel = $file.FullName.Substring($base.Length).TrimStart('\', '/') -replace '\\', '/'
		$text = [IO.File]::ReadAllText($file.FullName, [Text.Encoding]::UTF8)
		$unclosed = (Get-CodeBlocks $text).UnclosedLine
		if ($unclosed) { "[FAIL] ${rel}:$unclosed 코드 블록이 닫히지 않아 뒤 문장을 검사하지 못합니다" }
		foreach ($hit in (Find-HardWords @{ Text = $text; Words = $Request.Words }))
		{
			"[FAIL] ${rel}:$($hit.Line) '$($hit.Word)' — '$($hit.Plain)'처럼 쓰세요 (docs/dev/writing-guide.md 3장)"
		}
	}
}

if ($MyInvocation.InvocationName -ne '.')
{
	$problems = @(Test-DocWording @{ BaseDir = $Root; Words = @(Read-HardWords $DefaultWordList) })
	$problems | ForEach-Object { Write-Host $_ }
	if ($problems.Count -eq 0) { Write-Host '쉬운 말 검사 통과' }
	exit ([int]($problems.Count -gt 0))
}
