<#
.SYNOPSIS
  clean-room 검사 — 새 소스가 기존 제품(ldapfw-agent)·원본 오픈소스의 이름이나 "firewall/fw" 용어를 쓰지 않는지 봅니다.
.DESCRIPTION
  변수·함수·클래스 이름과 문자열에 기존 식별자가 닮아 있으면 안 된다는 clean-room 원칙의 기계 검사입니다
  (설계: docs/harness-guide.md 8.4절, 근거: PRD 0.3절·14장, 사용자 지시). 소스 구조·이름의 유사성 전반은
  code-reviewer 와 N2(쌍둥이 파일) 검사가 함께 봅니다. 이 검사는 알려진 기존 이름만 잡는 방어선입니다.
  - 금지어: tools/cleanroom/legacy-identifiers.txt (대소문자 무시 정규식). 예외: tools/cleanroom/allowed-identifiers.txt.
  - 대상: purplex-*, install, contracts 아래 모든 파일의 경로, 그리고 .cs/.cpp/.h/.proto 등, .wxs·.wxl·.wxi·.wixproj, CMakeLists.txt·.cmake, 최상위 build-msi.cmd 의 내용.
    -Files 로 일부만. 주석 줄도 검사합니다(이름이 주석에 남으면 안 됨).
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
$Extensions = @('.cs', '.cpp', '.cc', '.cxx', '.c', '.h', '.hpp', '.inl', '.proto', '.wxs', '.wxl', '.wxi', '.wixproj')
# 테스트도 검사합니다. 배포 전 재작성이라 옛 형식 이전 테스트가 없고, 검사기·지원 코드 이름이 옮겨 오기 쉬운 곳이기 때문입니다.
$ExcludedDirs = '(^|/)(bin|obj|build|TestResults|third_party|packages)/|^install/publish/'
# 저장소 최상위에서 검사하는 파일(빌드 구성에 대상·preset 이름이 적히고, 실행기는 설치 빌드의 입구임).
$RootFiles = @('CMakeLists.txt', 'CMakePresets.json', 'build-msi.cmd', 'version.props')

function Read-Patterns
{
	param([string]$Path)
	if (-not (Test-Path -LiteralPath $Path)) { return @() }
	@(Get-Content -LiteralPath $Path -Encoding UTF8 | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') })
}

# 내용까지 읽는 파일: 코드 확장자, WiX 패키지 정의, CMake(대상·소스 이름이 적히는 곳), 실행기.
function Test-ContentTarget
{
	param([string]$Rel)
	$name = [IO.Path]::GetFileName($Rel).ToLowerInvariant()
	$ext = [IO.Path]::GetExtension($Rel).ToLowerInvariant()
	($Extensions -contains $ext) -or $ext -eq '.cmake' -or $name -eq 'cmakelists.txt' -or ($RootFiles -contains $Rel)
}

# 경로는 모든 파일을 봅니다. 파일 이름에 기존 이름이 남는 경우(예: 테스트 파일 이름)를 내용 검사가 놓치기 때문입니다.
function Get-TargetFiles
{
	param([string]$BaseDir, [string[]]$Only)
	if ($Only.Count -gt 0)
	{
		foreach ($rel in $Only)
		{
			$r = $rel -replace '\\', '/'
			if ($r -match $ExcludedDirs) { continue }
			$full = Join-Path $BaseDir $r
			if (Test-Path -LiteralPath $full -PathType Leaf) { @{ Path = $r; Full = $full; Content = (Test-ContentTarget $r) } }
		}
		return
	}
	foreach ($name in $RootFiles)
	{
		$full = Join-Path $BaseDir $name
		if (Test-Path -LiteralPath $full -PathType Leaf) { @{ Path = $name; Full = $full; Content = $true } }
	}
	foreach ($top in $ScanRoots)
	{
		$dir = Join-Path $BaseDir $top
		if (-not (Test-Path -LiteralPath $dir)) { continue }
		foreach ($file in (Get-ChildItem -LiteralPath $dir -Recurse -File -ErrorAction SilentlyContinue))
		{
			$rel = $file.FullName.Substring($BaseDir.Length).TrimStart('\', '/') -replace '\\', '/'
			if ($rel -match $ExcludedDirs) { continue }
			@{ Path = $rel; Full = $file.FullName; Content = (Test-ContentTarget $rel) }
		}
	}
}

# 한 매칭이 허용 토큰을 포함하거나, 줄 안의 허용 토큰 위치가 매칭을 감싸면 무시합니다(대소문자 무시).
# 뒤 경우는 금지어가 더 긴 새 이름의 일부일 때입니다(예: 금지어 HookDllPath, 새 키 LdapHookDllPath).
function Test-Allowed
{
	param([hashtable]$Hit, [string]$Line, [string[]]$Allowed)
	$lower = $Line.ToLowerInvariant()
	foreach ($a in $Allowed)
	{
		$token = $a.ToLowerInvariant()
		if ($Hit.Value.ToLowerInvariant().Contains($token)) { return $true }
		for ($i = $lower.IndexOf($token); $i -ge 0; $i = $lower.IndexOf($token, $i + 1))
		{
			if ($i -le $Hit.Start -and $i + $token.Length -ge $Hit.End) { return $true }
		}
	}
	$false
}

# 한 줄(또는 경로)의 모든 매칭을 모으고, 허용된 것과 다른(더 긴) 매칭에 완전히 포함된 것은 버립니다.
function Get-LineHits
{
	param([string]$Line, [regex[]]$Regexes, [string[]]$Allowed)
	$hits = @(foreach ($re in $Regexes) { foreach ($m in $re.Matches($Line)) { @{ Start = $m.Index; End = $m.Index + $m.Length; Value = $m.Value } } })
	foreach ($h in $hits)
	{
		if (Test-Allowed $h $Line $Allowed) { continue }
		$contained = $false
		foreach ($o in $hits)
		{
			if ($o -ne $h -and $o.Start -le $h.Start -and $o.End -ge $h.End -and ($o.End - $o.Start) -gt ($h.End - $h.Start)) { $contained = $true; break }
		}
		if (-not $contained) { $h.Value }
	}
}

function Get-CleanroomViolations
{
	param([string]$BaseDir, [string[]]$Only, [string[]]$Patterns, [string[]]$Allowed)
	$regexes = @($Patterns | ForEach-Object { [regex]::new($_, 'IgnoreCase') })
	foreach ($file in (Get-TargetFiles $BaseDir $Only))
	{
		foreach ($v in (Get-LineHits $file.Path $regexes $Allowed)) { "[FAIL] cleanroom $($file.Path)  파일 경로에 기존 제품 이름/용어 '$v' — 새 이름으로 바꾸세요" }
		if (-not $file.Content) { continue }
		$lineNo = 0
		foreach ($line in [IO.File]::ReadAllLines($file.Full))
		{
			$lineNo++
			foreach ($v in (Get-LineHits $line $regexes $Allowed)) { "[FAIL] cleanroom $($file.Path):$lineNo  기존 제품 이름/용어 '$v' — 새 이름으로 바꾸세요" }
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
