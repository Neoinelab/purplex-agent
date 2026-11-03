<#
.SYNOPSIS
  네이티브 소스 인코딩 검사 N3 (설계: docs/harness-guide.md 8.4절).
.DESCRIPTION
  루트 CMakeLists.txt 는 /utf-8 로 컴파일하지만, 옵션이 빠진 대상이나 외부 도구(clang-tidy 등)를 위한 방어선입니다. /utf-8 없이 컴파일하는 프로젝트는 BOM 없는 UTF-8 소스를 CP949로 읽습니다. 줄의 바이트를 CP949로 짝지어 읽었을 때
  마지막 바이트가 짝 없는 선행 바이트(0x81~0xFE)로 남으면 줄바꿈이 먹혀 다음 줄이 그 줄(주석)에 붙고, 다음 줄이 코드면
  조용히 사라집니다. 그런 줄을 찾습니다. BOM 있는 파일, CRLF 줄(먹히는 것은 CR), 다음 줄이 비었거나 주석인 경우는 제외합니다.
  기존 위반은 $KnownDebt 에 동결하고 줄어들기만 합니다. 종료 코드: 0 통과, 1 위반
#>
param([string]$Root = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$NativeTops = @('purplex-rules', 'purplex-hostkit', 'purplex-ldap', 'purplex-rpc')
$Extensions = @('.cpp', '.cc', '.c', '.h', '.hpp', '.inl')
$ExcludedDirs = '(^|/)(third_party|packages|build|bin|obj)/'
$Latin1 = [Text.Encoding]::GetEncoding(28591)

# 알려진 부채("경로:줄"). 줄어들기만 해야 합니다.
$KnownDebt = @{
	Lines = @()
}

# CP949로 짝지어 읽을 때 줄 끝에 짝 없는 선행 바이트가 남는지
function Test-DanglingLeadByte
{
	param([string]$Line)
	$i = 0
	while ($i -lt $Line.Length)
	{
		$b = [int]$Line[$i]
		if ($b -ge 0x81 -and $b -le 0xFE)
		{
			if ($i + 1 -ge $Line.Length) { return $true }
			$i += 2
		}
		else { $i++ }
	}
	$false
}

function Test-CodeLine
{
	param([string]$Line)
	$t = $Line.Trim()
	$t.Length -gt 0 -and -not $t.StartsWith('//')
}

# 줄바꿈이 먹혀 다음 코드 줄을 삼키는 줄 번호(1부터)
function Get-SwallowedLines
{
	param([byte[]]$Bytes)
	$lines = $Latin1.GetString($Bytes) -split "`n"
	for ($i = 0; $i -lt $lines.Count - 1; $i++)
	{
		$line = $lines[$i]
		if ($line -notmatch '[\x81-\xFE]' -or $line.EndsWith("`r")) { continue }
		if ((Test-DanglingLeadByte $line) -and (Test-CodeLine $lines[$i + 1])) { $i + 1 }
	}
}

function Get-EncodingViolations
{
	param([string]$BaseDir)
	foreach ($top in $NativeTops)
	{
		$dir = Join-Path $BaseDir $top
		if (-not (Test-Path -LiteralPath $dir)) { continue }
		foreach ($file in (Get-ChildItem -LiteralPath $dir -Recurse -File -ErrorAction SilentlyContinue))
		{
			if ($Extensions -notcontains $file.Extension.ToLowerInvariant()) { continue }
			$rel = $file.FullName.Substring($BaseDir.Length).TrimStart('\', '/') -replace '\\', '/'
			if ($rel -match $ExcludedDirs) { continue }
			$bytes = [IO.File]::ReadAllBytes($file.FullName)
			if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) { continue }
			foreach ($n in (Get-SwallowedLines $bytes)) { "${rel}:$n" }
		}
	}
}

function Test-NativeEncoding
{
	param([string]$BaseDir, [hashtable]$Debt = $KnownDebt)
	$base = [IO.Path]::GetFullPath($BaseDir).TrimEnd('\', '/')
	$actual = @(Get-EncodingViolations $base)
	foreach ($v in $actual)
	{
		if ($Debt.Lines -notcontains $v) { "[FAIL] N3 $v 한국어로 끝나는 줄이 CP949로 다음 코드 줄을 삼킴 — 줄 끝을 ASCII 문장부호로 끝내세요" }
	}
	foreach ($d in $Debt.Lines)
	{
		if ($actual -notcontains $d) { "[FAIL] N3 부채가 해소됨 — tools/check-native-encoding.ps1 의 `$KnownDebt 에서 지우세요: $d" }
	}
}

if ($MyInvocation.InvocationName -ne '.')
{
	$problems = @(Test-NativeEncoding $Root)
	$problems | ForEach-Object { Write-Host $_ }
	if ($problems.Count -eq 0) { Write-Host '네이티브 인코딩 검사 통과' }
	exit ([int]($problems.Count -gt 0))
}
