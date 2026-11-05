<#
.SYNOPSIS
  네이티브 설계 규칙 검사 (설계: docs/harness-guide.md 8.4절).
.DESCRIPTION
  N1 hook 가드: purplex-ldap/host, purplex-rpc/host 의 intercept_* 정의 본문은 fault_barrier( 로 감싸야 합니다
     (hook 경계 밖으로 예외를 내보내지 않는다 — docs/dev/native-rules.md 1번 규칙의 기계화).
  N2 쌍둥이 파일: purplex-ldap/ 와 purplex-rpc/ 에 같은 이름의 파일이 있고 줄 단위로 85% 이상 같으면 위반입니다
     (복사하지 말고 purplex-hostkit 공용 코드로 묶는다). 비어 있지 않은 줄이 20줄 미만인 파일은 제외합니다.
  기존 위반은 아래 $KnownDebt 에 고정되어 있고 줄어들기만 합니다. 목록에 있는데 해소되었으면 실패 — 목록에서 지우세요.
  종료 코드: 0 통과, 1 위반
#>
param([string]$Root = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
. (Join-Path $PSScriptRoot 'metrics\Strip.ps1')

$HookDirs = @('purplex-ldap/host', 'purplex-rpc/host')
$ExcludedDirs = '(^|/)(third_party|packages|build|tests|bin|obj)/'
$TwinSimilarity = 0.85
$TwinMinLines = 20

# 알려진 부채. 줄어들기만 해야 합니다.
$KnownDebt = @{
	Hooks = @()
	Twins = @()
}

function Get-NativeFiles
{
	param([string]$BaseDir, [string]$Top)
	$dir = Join-Path $BaseDir $Top
	if (-not (Test-Path -LiteralPath $dir)) { return }
	# -LiteralPath 와 -Include 는 함께 동작하지 않으므로 확장자는 직접 거릅니다.
	foreach ($file in (Get-ChildItem -LiteralPath $dir -Recurse -File -ErrorAction SilentlyContinue))
	{
		if ($file.Extension -notin '.cpp', '.h', '.hpp') { continue }
		$rel = $file.FullName.Substring($BaseDir.Length).TrimStart('\', '/') -replace '\\', '/'
		if ($rel -match $ExcludedDirs) { continue }
		@{ Path = $rel; Full = $file.FullName; Name = $file.Name.ToLowerInvariant() }
	}
}

# 여는 괄호 위치에서 짝이 맞는 닫는 괄호 위치를 찾습니다 (입력은 주석·문자열을 지운 텍스트).
function Find-Closing
{
	param([string]$Text, [int]$Open, [char]$OpenChar, [char]$CloseChar)
	$depth = 0
	for ($i = $Open; $i -lt $Text.Length; $i++)
	{
		if ($Text[$i] -eq $OpenChar) { $depth++ }
		elseif ($Text[$i] -eq $CloseChar) { $depth--; if ($depth -eq 0) { return $i } }
	}
	-1
}

# N1: intercept_* 정의 중 본문에 fault_barrier( 가 없는 것 ("경로::이름")
function Get-UnguardedHooks
{
	param([string]$BaseDir)
	foreach ($top in $HookDirs)
	{
		foreach ($file in @(Get-NativeFiles $BaseDir $top | Where-Object { $_.Path -like '*.cpp' }))
		{
			$code = Remove-NonCode ([IO.File]::ReadAllText($file.Full)) 'cpp'
			foreach ($m in [regex]::Matches($code, '\b(intercept_\w+)\s*\('))
			{
				$close = Find-Closing $code ($m.Index + $m.Length - 1) '(' ')'
				if ($close -lt 0) { continue }
				$after = [regex]::Match($code.Substring($close + 1), '^\s*(\{|[;,)])')
				if (-not $after.Success -or $after.Groups[1].Value -ne '{') { continue }
				$open = $close + 1 + $after.Groups[1].Index
				$end = Find-Closing $code $open '{' '}'
				if ($end -lt 0) { continue }
				if ($code.Substring($open, $end - $open) -notmatch '\bfault_barrier\s*\(') { "$($file.Path)::$($m.Groups[1].Value)" }
			}
		}
	}
}

function Get-LineSimilarity
{
	param([string]$A, [string]$B)
	$la = @($A.Split("`n") | ForEach-Object { $_.Trim() } | Where-Object { $_ })
	$lb = @($B.Split("`n") | ForEach-Object { $_.Trim() } | Where-Object { $_ })
	if ($la.Count -lt $TwinMinLines -or $lb.Count -lt $TwinMinLines) { return 0 }
	$counts = @{}
	foreach ($l in $la) { $counts[$l] = 1 + [int]$counts[$l] }
	$common = 0
	foreach ($l in $lb) { if ([int]$counts[$l] -gt 0) { $counts[$l]--; $common++ } }
	$common / [Math]::Max($la.Count, $lb.Count)
}

# N2: purplex-ldap/ 와 purplex-rpc/ 의 같은 이름 파일 중 거의 같은 것 ("ldap경로 <-> rpc경로")
function Get-TwinFiles
{
	param([string]$BaseDir)
	$rpcByName = @{}
	foreach ($f in @(Get-NativeFiles $BaseDir 'purplex-rpc'))
	{
		if (-not $rpcByName.ContainsKey($f.Name)) { $rpcByName[$f.Name] = New-Object System.Collections.Generic.List[object] }
		$rpcByName[$f.Name].Add($f)
	}
	foreach ($l in @(Get-NativeFiles $BaseDir 'purplex-ldap'))
	{
		if (-not $rpcByName.ContainsKey($l.Name)) { continue }
		foreach ($r in $rpcByName[$l.Name])
		{
			$sim = Get-LineSimilarity ([IO.File]::ReadAllText($l.Full)) ([IO.File]::ReadAllText($r.Full))
			if ($sim -ge $TwinSimilarity) { "$($l.Path) <-> $($r.Path)" }
		}
	}
}

function Compare-WithDebt
{
	param([string[]]$Actual, [string[]]$Debt, [string]$Rule)
	foreach ($v in $Actual) { if ($Debt -notcontains $v) { "[FAIL] $Rule 신규 위반: $v" } }
	foreach ($d in $Debt) { if ($Actual -notcontains $d) { "[FAIL] $Rule 부채가 해소됨 — tools/check-native-design.ps1 의 `$KnownDebt 에서 지우세요: $d" } }
}

function Test-NativeDesign
{
	param([string]$BaseDir, [hashtable]$Debt = $KnownDebt)
	$base = [IO.Path]::GetFullPath($BaseDir).TrimEnd('\', '/')
	Compare-WithDebt @(Get-UnguardedHooks $base) @($Debt.Hooks) 'N1(hook 가드)'
	Compare-WithDebt @(Get-TwinFiles $base) @($Debt.Twins) 'N2(purplex-ldap/purplex-rpc 쌍둥이 파일)'
}

if ($MyInvocation.InvocationName -ne '.')
{
	$problems = @(Test-NativeDesign $Root)
	$problems | ForEach-Object { Write-Host $_ }
	if ($problems.Count -eq 0) { Write-Host '네이티브 설계 검사 통과' }
	exit ([int]($problems.Count -gt 0))
}
