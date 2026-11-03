# 검사 대상 소스 파일 수집. 제외 규칙은 docs/harness-guide.md 8.2절(예외와 제외 대상)과 같습니다.
$script:ExcludedPathPattern = '(^|/)(third_party|packages|build|bin|obj|publish|TestResults|\.vs|\.claude)/|(^|/)tests?/|\.Tests/|\.(g|g\.i|designer)\.cs$|\.pb\.(cc|h)$'
$script:ScanRoots = @('purplex-agent', 'purplex-rules', 'purplex-hostkit', 'purplex-ldap', 'purplex-rpc', 'install')

function Get-SourceLanguage
{
	param([string]$Path)
	switch -Regex ($Path)
	{
		'\.cs$' { return 'cs' }
		'\.(cpp|cc|cxx|c|h|hpp|hh)$' { return 'cpp' }
	}
	return $null
}

function ConvertTo-RelativePath
{
	param([string]$Root, [string]$FullPath)
	$full = [IO.Path]::GetFullPath($FullPath)
	$rel = $full.Substring($Root.Length).TrimStart('\', '/')
	$rel -replace '\\', '/'
}

function Get-CandidatePaths
{
	param([string]$Root, [string[]]$Only)
	if ($Only -and $Only.Count -gt 0)
	{
		return $Only | ForEach-Object { if ([IO.Path]::IsPathRooted($_)) { $_ } else { Join-Path $Root $_ } }
	}
	if (Test-Path (Join-Path $Root '.git'))
	{
		return git -C $Root ls-files --cached --others --exclude-standard -- $script:ScanRoots | ForEach-Object { Join-Path $Root $_ }
	}
	$dirs = $script:ScanRoots | ForEach-Object { Join-Path $Root $_ } | Where-Object { Test-Path $_ }
	$dirs | ForEach-Object { Get-ChildItem $_ -Recurse -File | ForEach-Object { $_.FullName } }
}

# 반환: @{ Path = 'agent/src/A.cs'; FullPath = ...; Language = 'cs'|'cpp' } 목록
function Get-SourceFiles
{
	param([string]$Root, [string[]]$Only = @())
	$rootFull = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
	foreach ($candidate in (Get-CandidatePaths $rootFull $Only))
	{
		if (-not (Test-Path -LiteralPath $candidate -PathType Leaf)) { continue }
		$rel = ConvertTo-RelativePath $rootFull $candidate
		$lang = Get-SourceLanguage $rel
		if (-not $lang -or $rel -match $script:ExcludedPathPattern) { continue }
		@{ Path = $rel; FullPath = (Join-Path $rootFull $rel); Language = $lang }
	}
}

function Test-GeneratedText
{
	param([string]$Text)
	$head = $Text.Substring(0, [Math]::Min(1000, $Text.Length))
	$head -match '(?i)auto-?generated'
}

function Get-LineCount
{
	param([string]$Text)
	if ($Text.Length -eq 0) { return 0 }
	$count = $Text.Split("`n").Length
	if ($Text.EndsWith("`n")) { $count-- }
	$count
}
