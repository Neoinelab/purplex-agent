<#
.SYNOPSIS
  네이티브 "순수 로직 단위"가 hook 프레임워크나 Win32 헤더에 의존하지 않는지 검사합니다 (functional core / imperative shell).
.DESCRIPTION
  순수 단위: 네이티브 모듈마다 core/ 폴더 (purplex-rules/core, purplex-hostkit/core, purplex-ldap/core, purplex-rpc/core)
  host/ 폴더(purplex-hostkit/host 포함)는 Win32·Detours를 써도 되는 껍데기라 검사하지 않습니다(RPC-003 BR-1).
  - 금지(예외 없음): detours / easyhook / minhook 등 hook 프레임워크 헤더 include
  - Win32 헤더(windows.h, winsock2.h ...): 아래 $KnownDebt 에 있는 파일만 허용 (새 저장소라 비어 있고, 줄어들기만 함).
    목록에 있는데 더 이상 include 하지 않으면 실패 — 목록에서 지우세요.
  종료 코드: 0 통과, 1 위반
#>
param([string]$Root = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$PureUnitPatterns = @('purplex-rules/core/*', 'purplex-hostkit/core/*', 'purplex-ldap/core/*', 'purplex-rpc/core/*')
$ForbiddenInclude = '(?im)^\s*#\s*include\s*[<"][^>"]*(detours|easyhook|minhook)[^>"]*[>"]'
$Win32Include = '(?im)^\s*#\s*include\s*[<"](windows|winsock2|ws2tcpip|sddl|winnt|winbase|ntstatus|winternl)\.h[>"]'

# 알려진 부채 (경로 → Win32 헤더 직접 include). 줄어들기만 해야 합니다.
$KnownDebt = @()

function Get-PureUnitFiles
{
	param([string]$BaseDir)
	$all = Get-ChildItem -LiteralPath $BaseDir -Recurse -File -Include '*.cpp', '*.h', '*.hpp', '*.c' -ErrorAction SilentlyContinue
	foreach ($file in $all)
	{
		$rel = $file.FullName.Substring($BaseDir.Length).TrimStart('\', '/') -replace '\\', '/'
		if ($rel -match '(^|/)(third_party|packages|build|tests)/') { continue }
		foreach ($pattern in $PureUnitPatterns) { if ($rel -like $pattern) { @{ Path = $rel; Full = $file.FullName }; break } }
	}
}

function Test-NativeDeps
{
	param([string]$BaseDir, [string[]]$Debt = $KnownDebt)
	$errors = New-Object System.Collections.Generic.List[string]
	$win32Users = New-Object System.Collections.Generic.List[string]
	foreach ($unit in (Get-PureUnitFiles $BaseDir))
	{
		$text = [IO.File]::ReadAllText($unit.Full)
		if ($text -match $ForbiddenInclude) { $errors.Add("[FAIL] $($unit.Path)  hook 프레임워크 헤더 include 금지 (순수 로직 단위)") }
		if ($text -match $Win32Include) { $win32Users.Add($unit.Path) }
	}
	foreach ($path in $win32Users) { if ($Debt -notcontains $path) { $errors.Add("[FAIL] $path  Win32 헤더 신규 include (core/ 는 Win32 비의존, OS 호출은 host/ 로)") } }
	foreach ($path in $Debt) { if ($win32Users -notcontains $path) { $errors.Add("[FAIL] $path  Win32 include 부채가 해소됨 — tools/check-native-deps.ps1 의 `$KnownDebt 에서 지우세요") } }
	$errors
}

if ($MyInvocation.InvocationName -ne '.')
{
	$problems = @(Test-NativeDeps ([IO.Path]::GetFullPath($Root)))
	$problems | ForEach-Object { Write-Host $_ }
	if ($problems.Count -eq 0) { Write-Host '네이티브 순수 단위 의존성 검사 통과' }
	exit ([int]($problems.Count -gt 0))
}
