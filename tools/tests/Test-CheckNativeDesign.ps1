# check-native-design 테스트. 실행: powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-CheckNativeDesign.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'check-native-design.ps1')

$script:Failed = 0
$script:Passed = 0

function Assert-True
{
	param([bool]$Condition, [string]$Name, [string]$Detail = '')
	if ($Condition) { $script:Passed++; return }
	$script:Failed++
	Write-Host "  FAIL: $Name $Detail" -ForegroundColor Red
}

function New-Fixture
{
	param([hashtable]$Files)
	$root = Join-Path ([IO.Path]::GetTempPath()) ('native-design-' + [guid]::NewGuid().ToString('N'))
	foreach ($rel in $Files.Keys)
	{
		$full = Join-Path $root $rel
		New-Item -ItemType Directory -Force (Split-Path -Parent $full) | Out-Null
		[IO.File]::WriteAllText($full, $Files[$rel])
	}
	New-Item -ItemType Directory -Force $root | Out-Null
	$root
}

function Invoke-Design
{
	param([hashtable]$Files, [hashtable]$Debt = @{ Hooks = @(); Twins = @() })
	$root = New-Fixture $Files
	try { @(Test-NativeDesign $root $Debt) } finally { Remove-Item -Recurse -Force $root -ErrorAction SilentlyContinue }
}

function New-Body { param([int]$Count, [string]$Tag) ((1..$Count | ForEach-Object { "int $Tag$_ = $_;" }) -join "`n") }

$guarded = "int intercept_add(void* a) // metrics:allow-params x`n{`n    return fault_barrier(FailOpen, [&] { return realAdd(a); });`n}`n"
$bare = "int intercept_add(void* a)`n{`n    return realAdd(a);`n}`n"
$commentOnly = "int intercept_add(void* a)`n{`n    // fault_barrier( 는 주석이라 인정하지 않음`n    return realAdd(a);`n}`n"

# ---- N1: hook 가드 ----
Assert-True ((Invoke-Design @{ 'purplex-ldap/host/a.cpp' = $guarded }).Count -eq 0) 'N1 fault_barrier로 감싼 detour는 통과'
$p = @(Invoke-Design @{ 'purplex-ldap/host/a.cpp' = $bare })
Assert-True ($p.Count -eq 1 -and $p[0] -match 'a\.cpp::intercept_add') 'N1 가드 없는 detour는 실패' ($p -join '|')
Assert-True ((Invoke-Design @{ 'purplex-rpc/host/a.cpp' = $commentOnly }).Count -eq 1) 'N1 주석 속 fault_barrier는 인정하지 않음'
Assert-True ((Invoke-Design @{ 'purplex-ldap/host/a.h' = 'int intercept_add(void* a);' }).Count -eq 0) 'N1 선언만 있는 것은 검사하지 않음'
Assert-True ((Invoke-Design @{ 'purplex-ldap/host/a.cpp' = "void f() { intercept_add(x); }" }).Count -eq 0) 'N1 호출은 정의가 아님'
Assert-True ((Invoke-Design @{ 'purplex-ldap/core/a.cpp' = $bare }).Count -eq 0) 'N1 hook DLL 밖은 검사하지 않음'
Assert-True ((Invoke-Design @{ 'purplex-ldap/host/a.cpp' = $bare } @{ Hooks = @('purplex-ldap/host/a.cpp::intercept_add'); Twins = @() }).Count -eq 0) 'N1 알려진 부채는 통과'
Assert-True ((Invoke-Design @{ 'purplex-ldap/host/a.cpp' = $guarded } @{ Hooks = @('purplex-ldap/host/a.cpp::intercept_add'); Twins = @() }).Count -eq 1) 'N1 해소된 부채가 남아 있으면 실패'

# ---- N2: purplex-ldap/purplex-rpc 쌍둥이 파일 ----
$same = New-Body 40 'x'
$p = @(Invoke-Design @{ 'purplex-ldap/host/q.h' = $same; 'purplex-rpc/host/q.h' = $same })
Assert-True ((Invoke-Design @{ 'purplex-ldap/a/LICENSE' = $same; 'purplex-rpc/b/LICENSE' = $same }).Count -eq 0) 'N2 소스가 아닌 파일은 제외'
Assert-True ($p.Count -eq 1 -and $p[0] -match 'purplex-ldap/host/q\.h <-> purplex-rpc/host/q\.h') 'N2 같은 이름 같은 내용은 실패' ($p -join '|')
$mostly = (New-Body 36 'x') + "`n" + (New-Body 4 'y')
Assert-True ((Invoke-Design @{ 'purplex-ldap/a/q.cpp' = $same; 'purplex-rpc/b/q.cpp' = $mostly }).Count -eq 1) 'N2 90% 같으면 실패'
$half = (New-Body 20 'x') + "`n" + (New-Body 20 'z')
Assert-True ((Invoke-Design @{ 'purplex-ldap/a/q.cpp' = $same; 'purplex-rpc/b/q.cpp' = $half }).Count -eq 0) 'N2 절반만 같으면 통과'
Assert-True ((Invoke-Design @{ 'purplex-ldap/a/pch.h' = (New-Body 5 'x'); 'purplex-rpc/b/pch.h' = (New-Body 5 'x') }).Count -eq 0) 'N2 20줄 미만 파일은 제외'
Assert-True ((Invoke-Design @{ 'purplex-ldap/a/q.cpp' = $same; 'purplex-rpc/b/r.cpp' = $same }).Count -eq 0) 'N2 이름이 다르면 비교하지 않음'
Assert-True ((Invoke-Design @{ 'purplex-ldap/third_party/q.h' = $same; 'purplex-rpc/third_party/q.h' = $same }).Count -eq 0) 'N2 vendored 제외'
Assert-True ((Invoke-Design @{ 'purplex-ldap/a/q.cpp' = $same; 'purplex-rpc/b/q.cpp' = $same } @{ Hooks = @(); Twins = @('purplex-ldap/a/q.cpp <-> purplex-rpc/b/q.cpp') }).Count -eq 0) 'N2 알려진 부채는 통과'
Assert-True ((Invoke-Design @{ 'purplex-ldap/a/q.cpp' = $same } @{ Hooks = @(); Twins = @('purplex-ldap/a/q.cpp <-> purplex-rpc/b/q.cpp') }).Count -eq 1) 'N2 해소된 부채가 남아 있으면 실패'

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
