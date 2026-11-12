# check-native-deps 테스트. 실행: powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-CheckNativeDeps.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'check-native-deps.ps1')

$script:Failed = 0
$script:Passed = 0

function Assert-True
{
	param([bool]$Condition, [string]$Name)
	if ($Condition) { $script:Passed++; return }
	$script:Failed++
	Write-Host "  FAIL: $Name" -ForegroundColor Red
}

function New-Fixture
{
	param([hashtable]$Files)
	$root = Join-Path ([IO.Path]::GetTempPath()) ('native-' + [guid]::NewGuid().ToString('N'))
	foreach ($rel in $Files.Keys)
	{
		$full = Join-Path $root $rel
		New-Item -ItemType Directory -Force (Split-Path -Parent $full) | Out-Null
		[IO.File]::WriteAllText($full, $Files[$rel])
	}
	$root
}

function Get-Problems
{
	param([hashtable]$Extra, [string[]]$Debt = @())
	$root = New-Fixture $Extra
	try { @(Test-NativeDeps $root $Debt) } finally { Remove-Item -Recurse -Force $root -ErrorAction SilentlyContinue }
}

Assert-True ((Get-Problems @{ 'purplex-rules/core/clean.cpp' = "#include <string>`n" }).Count -eq 0) '순수 include만 있으면 통과'
Assert-True ((Get-Problems @{ 'purplex-rules/core/hooky.cpp' = "#include <detours.h>`n" }).Count -eq 1) 'hook 프레임워크 include는 실패'
Assert-True ((Get-Problems @{ 'purplex-rpc/core/filter_plan.cpp' = "#include <easyhook.h>`n" }).Count -eq 1) 'easyhook include는 실패'
Assert-True ((Get-Problems @{ 'purplex-rules/core/new.cpp' = "#include <windows.h>`n" }).Count -eq 1) '부채 목록 밖의 Win32 include는 실패'
Assert-True ((Get-Problems @{ 'purplex-ldap/host/entry.cpp' = "#include <detours.h>`n#include <Windows.h>`n" }).Count -eq 0) 'core/ 밖(host/)은 검사하지 않음'
Assert-True ((Get-Problems @{ 'purplex-rpc/core/policy_index.cpp' = "#include <windows.h>`n" }).Count -eq 1) 'purplex-rpc/core 파일도 순수 단위로 검사한다'
Assert-True ((Get-Problems @{ 'purplex-hostkit/core/shared_rule_header.cpp' = "#include <windows.h>`n" }).Count -eq 1) 'purplex-hostkit/core 도 순수 단위로 검사한다'
Assert-True ((Get-Problems @{ 'purplex-ldap/core/decision.cpp' = "#include <windows.h>`n" }).Count -eq 1) 'purplex-ldap/core 도 순수 단위로 검사한다'
Assert-True ((Get-Problems @{ 'purplex-hostkit/host/detour_transaction.cpp' = "#include <detours.h>`n#include <windows.h>`n" }).Count -eq 0) 'purplex-hostkit/host 는 Win32·Detours 를 써도 됨(RPC-003 BR-1)'
Assert-True ((Get-Problems @{ 'purplex-hostkit/core/event_queue.cpp' = "#include <detours.h>`n" }).Count -eq 1) 'purplex-hostkit/core 의 Detours include 는 지금처럼 실패'
Assert-True ((Get-Problems @{ 'purplex-rules/core/legacy.cpp' = "#include <WinSock2.h>`n" } @('purplex-rules/core/legacy.cpp')).Count -eq 0) '알려진 부채는 통과'
Assert-True ((Get-Problems @{ 'purplex-rules/core/clean.cpp' = "#include <string>`n" } @('purplex-rules/core/legacy.cpp')).Count -eq 1) '해소된 부채가 목록에 남아 있으면 실패'
Assert-True ((Get-Problems @{ 'purplex-ldap/tests/x/y.cpp' = "#include <detours.h>`n" }).Count -eq 0) 'tests 폴더는 제외'

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
