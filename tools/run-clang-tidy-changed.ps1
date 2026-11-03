<#
.SYNOPSIS
  변경한 C++ 소스(.cpp)에 clang-tidy를 돌리되, git diff 로 바뀐 줄에서 발생한 경고만 보고합니다 (기존 줄의 경고 무시).
.DESCRIPTION
  - 대상: HEAD 대비 수정된 파일 + 새 파일 (purplex-rules/, purplex-hostkit/, purplex-ldap/, purplex-rpc/ 의 .cpp, vendored 제외). 헤더만 바뀐 경우 건너뜁니다.
  - 검사 항목은 루트 .clang-tidy 를 따릅니다 (함수 크기·인지 복잡도·파라미터 3개 등).
  - 종료 코드: 0 경고 없음, 1 변경한 줄에서 경고 발견, 2 clang-tidy 를 찾지 못함
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-clang-tidy-changed.ps1
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-clang-tidy-changed.ps1 -Files purplex-rules\core\document_reader.cpp
#>
param([string[]]$Files = @())
$ErrorActionPreference = 'Continue'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Find-ClangTidy
{
	$cmd = Get-Command clang-tidy -ErrorAction SilentlyContinue
	if ($cmd) { return $cmd.Source }
	$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
	if (-not (Test-Path $vswhere)) { return $null }
	$vs = & $vswhere -latest -prerelease -products * -property installationPath
	$candidate = Join-Path "$vs" 'VC\Tools\Llvm\x64\bin\clang-tidy.exe'
	if (Test-Path $candidate) { $candidate } else { $null }
}

function Get-ChangedCpp
{
	$changed = @(git diff --name-only HEAD 2>$null) + @(git ls-files --others --exclude-standard 2>$null)
	$changed | Where-Object { $_ -match '^purplex-(rules|hostkit|ldap|rpc)/.+\.(cpp|cc|cxx)$' -and $_ -notmatch '/(third_party|packages|build|tests)/' } | Sort-Object -Unique
}

# 변경된 줄 범위 -> clang-tidy -line-filter JSON. 새 파일이면 $null (전체 줄 대상)
function Get-LineFilter
{
	param([string]$Rel)
	git ls-files --error-unmatch -- $Rel 2>$null | Out-Null
	if ($LASTEXITCODE -ne 0) { return $null }
	$ranges = @()
	foreach ($line in (git diff -U0 --no-color HEAD -- $Rel 2>$null))
	{
		if ($line -match '^@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@')
		{
			$count = if ($Matches[2]) { [int]$Matches[2] } else { 1 }
			if ($count -gt 0) { $ranges += ,@([int]$Matches[1], [int]$Matches[1] + $count - 1) }
		}
	}
	if ($ranges.Count -eq 0) { return '[]' }
	$entry = @{ name = ([IO.Path]::GetFileName($Rel)); lines = $ranges }
	'[' + ($entry | ConvertTo-Json -Compress -Depth 4) + ']'
}

function Get-IncludeArgs
{
	# 모듈 루트(<모듈>/core/… 형태로 include)와 vendored 헤더(third_party/<이름>/include).
	$modules = @(Get-ChildItem -Directory -Filter 'purplex-*' | Where-Object { $_.Name -ne 'purplex-agent' })
	$vendored = @(Get-ChildItem -Directory -Path 'third_party\*\include' -ErrorAction SilentlyContinue)
	($modules + $vendored) | ForEach-Object { "-I$($_.FullName)" }
}

$tidy = Find-ClangTidy
if (-not $tidy) { Write-Host 'clang-tidy 를 찾을 수 없습니다 (VS LLVM 구성요소 필요).'; exit 2 }
$targets = if ($Files.Count -gt 0) { $Files | ForEach-Object { $_ -replace '\\', '/' } } else { @(Get-ChangedCpp) }
if ($targets.Count -eq 0) { Write-Host '변경된 .cpp 파일이 없습니다.'; exit 0 }

$includes = @(Get-IncludeArgs)
$found = 0
foreach ($rel in $targets)
{
	$filter = Get-LineFilter $rel
	$args = @($rel, '--quiet')
	if ($filter) { $args += "-line-filter=$filter" }
	$args += @('--', '--driver-mode=cl', '/std:c++20', '/utf-8', '/EHsc', '-DWIN32', '-D_WINDOWS', '-DUNICODE', '-D_UNICODE') + $includes
	$out = & $tidy @args 2>&1 | ForEach-Object { "$_" } | Where-Object { $_ -match 'warning:|error:' -and $_ -notmatch 'warnings? generated' }
	if ($out) { $found += @($out).Count; $out | ForEach-Object { Write-Host $_ } }
}
Write-Host "clang-tidy: $($targets.Count)개 파일, 변경한 줄의 경고 ${found}건"
exit ([int]($found -gt 0))
