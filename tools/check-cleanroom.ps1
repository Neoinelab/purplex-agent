<#
.SYNOPSIS
  clean-room 검사 — 새 소스가 기존 제품(ldapfw-agent)·원본 오픈소스의 이름이나 "firewall/fw" 용어를 쓰지 않는지 봅니다.
.DESCRIPTION
  변수·함수·클래스 이름과 문자열에 기존 식별자가 닮아 있으면 안 된다는 clean-room 원칙의 기계 검사입니다
  (설계: docs/harness-guide.md 8.4절, 근거: PRD 0.3절·14장, 사용자 지시). 소스 구조·이름의 유사성 전반은
  code-reviewer 와 N2(쌍둥이 파일) 검사가 함께 봅니다. 이 검사는 알려진 기존 이름만 잡는 방어선입니다.
  - 금지어: tools/cleanroom/legacy-identifiers.txt (대소문자 무시 정규식). 예외: tools/cleanroom/allowed-identifiers.txt.
  - 대상: purplex-*, install, contracts 아래 .cs/.cpp/.h/.proto 등. -Files 로 일부만. 주석 줄도 검사합니다(이름이 주석에 남으면 안 됨).
  종료 코드: 0 통과, 1 위반
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-cleanroom.ps1
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-cleanroom.ps1 -Files purplex-rules\core\x.cpp
#>
param([string]$Root = (Split-Path -Parent $PSScriptRoot), [string[]]$Files = @())
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$Files = @($Files | ForEach-Object { $_ -split '[,;]' } | Where-Object { $_ })
$ScanRoots = @('purplex-agent', 'purplex-rules', 'purplex-hostkit', 'purplex-ldap', 'purplex-rpc', 'install', 'contracts')
$Extensions = @('.cs', '.cpp', '.cc', '.cxx', '.c', '.h', '.hpp', '.inl', '.proto')
# 이전(migration) 테스트는 옛 형식·이름을 데이터로 다룰 수 있으므로 tests/ 는 검사하지 않습니다.
$ExcludedDirs = '(^|/)(bin|obj|build|TestResults|third_party|packages)/|(^|/)tests?/|\.Tests/'

function Read-Patterns
{
	param([string]$Path)
	if (-not (Test-Path -LiteralPath $Path)) { return @() }
	@(Get-Content -LiteralPath $Path -Encoding UTF8 | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') })
}

function Get-TargetFiles
{
	param([string]$BaseDir, [string[]]$Only)
	if ($Only.Count -gt 0)
	{
		foreach ($rel in $Only)
		{
			$r = $rel -replace '\\', '/'
			if ($Extensions -contains [IO.Path]::GetExtension($r).ToLowerInvariant() -and $r -notmatch $ExcludedDirs)
			{
				$full = Join-Path $BaseDir $r
				if (Test-Path -LiteralPath $full) { @{ Path = $r; Full = $full } }
			}
		}
		return
	}
	foreach ($top in $ScanRoots)
	{
		$dir = Join-Path $BaseDir $top
		if (-not (Test-Path -LiteralPath $dir)) { continue }
		foreach ($file in (Get-ChildItem -LiteralPath $dir -Recurse -File -ErrorAction SilentlyContinue))
		{
			if ($Extensions -notcontains $file.Extension.ToLowerInvariant()) { continue }
			$rel = $file.FullName.Substring($BaseDir.Length).TrimStart('\', '/') -replace '\\', '/'
			if ($rel -match $ExcludedDirs) { continue }
			@{ Path = $rel; Full = $file.FullName }
		}
	}
}

# 한 매칭이 허용 토큰을 포함하면 무시합니다(대소문자 무시).
function Test-Allowed
{
	param([string]$Match, [string[]]$Allowed)
	foreach ($a in $Allowed) { if ($Match.ToLowerInvariant().Contains($a.ToLowerInvariant())) { return $true } }
	$false
}

function Get-CleanroomViolations
{
	param([string]$BaseDir, [string[]]$Only, [string[]]$Patterns, [string[]]$Allowed)
	$regexes = @($Patterns | ForEach-Object { [regex]::new($_, 'IgnoreCase') })
	foreach ($file in (Get-TargetFiles $BaseDir $Only))
	{
		$lineNo = 0
		foreach ($line in [IO.File]::ReadAllLines($file.Full))
		{
			$lineNo++
			# 한 줄의 모든 매칭을 모으고, 다른(더 긴) 매칭에 완전히 포함된 것은 버립니다(겹치는 패턴 중복 제거).
			$hits = foreach ($re in $regexes) { foreach ($m in $re.Matches($line)) { @{ Start = $m.Index; End = $m.Index + $m.Length; Value = $m.Value } } }
			$hits = @($hits)
			foreach ($h in $hits)
			{
				if (Test-Allowed $h.Value $Allowed) { continue }
				$contained = $false
				foreach ($o in $hits)
				{
					if ($o -ne $h -and $o.Start -le $h.Start -and $o.End -ge $h.End -and ($o.End - $o.Start) -gt ($h.End - $h.Start)) { $contained = $true; break }
				}
				if (-not $contained) { "[FAIL] cleanroom $($file.Path):$lineNo  기존 제품 이름/용어 '$($h.Value)' — 새 이름으로 바꾸세요" }
			}
		}
	}
}

function Test-Cleanroom
{
	param([string]$BaseDir, [string[]]$Only = @(), [string[]]$Patterns, [string[]]$Allowed)
	$base = [IO.Path]::GetFullPath($BaseDir).TrimEnd('\', '/')
	if (-not $PSBoundParameters.ContainsKey('Patterns')) { $Patterns = Read-Patterns (Join-Path $PSScriptRoot 'cleanroom\legacy-identifiers.txt') }
	if (-not $PSBoundParameters.ContainsKey('Allowed')) { $Allowed = Read-Patterns (Join-Path $PSScriptRoot 'cleanroom\allowed-identifiers.txt') }
	@(Get-CleanroomViolations $base $Only $Patterns $Allowed)
}

if ($MyInvocation.InvocationName -ne '.')
{
	$problems = @(Test-Cleanroom $Root $Files)
	$problems | ForEach-Object { Write-Host $_ }
	if ($problems.Count -eq 0) { Write-Host 'clean-room 검사 통과 (기존 제품 이름 없음)' }
	exit ([int]($problems.Count -gt 0))
}
