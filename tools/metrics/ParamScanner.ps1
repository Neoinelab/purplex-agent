# 함수·메서드·생성자 선언을 정규식으로 찾아 파라미터 수를 셉니다 (입력은 Remove-NonCode 결과).
# 호출문과 선언의 구분: 선언 앞 문맥(prefix)과 뒤따르는 토큰({ => ; :), 파라미터의 "타입 이름" 형태.
$script:MaxParams = 3

$script:NotCallables = 'if|for|foreach|while|switch|catch|lock|using|fixed|sizeof|typeof|nameof|default|checked|unchecked|when|return|base|this|new|throw|await|alignof|decltype|static_assert|defined|requires|noexcept|__declspec|__attribute__|offsetof'
$script:RejectLastToken = @('return', 'new', 'await', 'throw', 'yield', 'else', 'case', 'goto', 'is', 'not', 'and', 'or', 'delete', 'co_return', 'co_await', 'do')
$script:Modifiers = @('public', 'private', 'protected', 'internal', 'static', 'extern', 'unsafe', 'override', 'virtual', 'abstract', 'sealed', 'async', 'partial', 'readonly', 'volatile', 'inline', 'constexpr', 'explicit', 'friend', 'consteval', 'new')

# name( args ) 뒤 선언 종결 토큰. `where` 제약, const/noexcept/override, 후행 반환형, = 0/default/delete 허용
$script:CallPattern = [regex]'(?<name>~?[A-Za-z_]\w*)\s*(?:<[^<>()]*(?:<[^<>()]*>[^<>()]*)*>)?\s*\((?<args>(?:[^()]|(?<o>\()|(?<-o>\)))*(?(o)(?!)))\)'
$script:EndPattern = [regex]'\G\s*(?:(?:const|noexcept(?:\([^)]*\))?|override|final|volatile|mutable|&&?|throw\(\s*\)|->\s*[\w:<>,\*&\s]+?|where\s+[^{;=]+)\s*)*(?<end>\{|=>|;|:(?!:)|=\s*(?:0|default|delete)\s*;)'

function Get-DeclarationPrefix
{
	param([string]$Text, [int]$Index)
	$start = 0
	if ($Index -gt 0)
	{
		$b = $Text.LastIndexOfAny(([char[]]';{}'), $Index - 1)
		$start = $b + 1
	}
	$p = $Text.Substring($start, $Index - $start)
	$p = $p -replace '\[\[[^\]]*\]\]|\[[^\]]*\]|__declspec\s*\([^)]*\)|\b(public|private|protected)\s*:|""', ' '
	for ($i = 0; $i -lt 5; $i++) { $p = $p -replace '<[^<>]*>', ' ' }
	$p.Trim()
}

# prefix 끝의 `Class::` / `Iface.` 한정자를 떼어내고 선언 앞 문맥인지 판정
function Test-DeclarationContext
{
	param([string]$Prefix, [string]$End)
	if ($Prefix -match '->\s*$') { return $false }
	$p = ($Prefix -replace '(?:[\w~]+(?:::|\.))+$', '' -replace '::', '').Trim()
	if ($p -match '[=(),?:!|+/%^<>\-]') { return $false }
	$tokens = @($p -split '\s+' | Where-Object { $_ })
	if ($tokens -contains 'record') { return $false }
	if ($tokens.Count -gt 0 -and $script:RejectLastToken -contains $tokens[-1]) { return $false }
	$onlyModifiers = (@($tokens | Where-Object { $script:Modifiers -notcontains $_ })).Count -eq 0
	if ($onlyModifiers) { return ($End -in @('{', '=>', ':')) }
	$true
}

# 최상위 쉼표로 파라미터를 나눕니다 (괄호·꺾쇠 중첩 무시, => 와 -> 의 > 는 제외)
function Split-Parameters
{
	param([string]$ArgText)
	$parts = New-Object System.Collections.Generic.List[string]
	$depth = 0; $start = 0
	for ($i = 0; $i -lt $ArgText.Length; $i++)
	{
		$c = [string]$ArgText[$i]
		$prev = if ($i -gt 0) { [string]$ArgText[$i - 1] } else { '' }
		if ($c -in '(', '[', '{', '<') { $depth++ }
		elseif ($c -in ')', ']', '}') { $depth-- }
		elseif ($c -eq '>' -and $prev -notin '=', '-') { $depth-- }
		elseif ($c -eq ',' -and $depth -le 0) { $parts.Add($ArgText.Substring($start, $i - $start)); $start = $i + 1 }
	}
	$parts.Add($ArgText.Substring($start))
	$parts
}

function Test-TypedParameter
{
	param([string]$Param, [string]$Language)
	$p = ($Param -replace '\[[^\]]*\]\s*(?=\S)', '' -replace '\s=\s?.*$', '').Trim()
	if ($Language -eq 'cs')
	{
		return $p -match '^(?:(?:this|ref|out|in|params|scoped|readonly)\s+)*\S.*\s\w+$'
	}
	if ($p -eq '...') { return $true }
	if ($p -notmatch '^[A-Za-z_][\w\s:<>,\*&\[\]\(\)\.]*$') { return $false }
	$p -match '\s\S|[\*&]'
}

# 선언 목록: @{ Name; Line; Count; Allowed }. $File = @{ Path; Text(원본); Stripped; Language }
function Get-ParamViolations
{
	param([hashtable]$File, [hashtable]$AllowLines)
	$s = $File.Stripped
	foreach ($m in $script:CallPattern.Matches($s))
	{
		$argText = $m.Groups['args'].Value
		if ($argText.Split(',').Length -le $script:MaxParams) { continue }
		$name = $m.Groups['name'].Value
		if ($name -match "^($script:NotCallables)$") { continue }
		$endMatch = $script:EndPattern.Match($s, $m.Index + $m.Length)
		if (-not $endMatch.Success) { continue }
		$end = $endMatch.Groups['end'].Value -replace '^=.*', '=0'
		if ($File.Language -eq 'cs' -and $end -eq ':' -and $s.Substring($endMatch.Index + $endMatch.Length).TrimStart() -notmatch '^(base|this)\b') { continue }
		$prefix = Get-DeclarationPrefix $s $m.Index
		if (-not (Test-DeclarationContext $prefix $end)) { continue }
		$params = @(Split-Parameters $argText)
		if ($params.Count -le $script:MaxParams) { continue }
		if (@($params | Where-Object { -not (Test-TypedParameter $_ $File.Language) }).Count -gt 0) { continue }
		$line = $s.Substring(0, $m.Index).Split("`n").Length
		$allowed = $false
		for ($l = $line - 3; $l -le $line; $l++) { if ($AllowLines.ContainsKey($l)) { $allowed = $true } }
		@{ Name = $name.TrimStart('~'); Line = $line; Count = $params.Count; Allowed = $allowed }
	}
}

# `// metrics:allow-params 사유` 주석 수집. 반환: 줄번호 -> 사유 (사유 없는 항목은 '')
function Get-AllowComments
{
	param([string]$Text)
	$result = @{}
	if (-not $Text.Contains('metrics:allow-params')) { return $result }
	$lines = $Text.Split("`n")
	for ($i = 0; $i -lt $lines.Length; $i++)
	{
		$m = [regex]::Match($lines[$i], '(?://|/\*)\s*metrics:allow-params(?<reason>.*)$')
		if ($m.Success) { $result[$i + 1] = ($m.Groups['reason'].Value -replace '\*/', '').Trim() }
	}
	$result
}
