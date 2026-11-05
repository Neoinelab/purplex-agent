# check-cleanroom 테스트(기존 제품 이름 감지). 실행:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-CheckCleanroom.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'check-cleanroom.ps1')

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
	$root = Join-Path ([IO.Path]::GetTempPath()) ('cleanroom-' + [guid]::NewGuid().ToString('N'))
	foreach ($rel in $Files.Keys)
	{
		$full = Join-Path $root $rel
		New-Item -ItemType Directory -Force (Split-Path -Parent $full) | Out-Null
		[IO.File]::WriteAllText($full, $Files[$rel])
	}
	$root
}

# 테스트용 금지어·허용 목록을 직접 넘겨 실제 목록과 분리합니다.
$patterns = @('firewall', '\bfw\b', 'ldapfw', 'rpcfw', 'LdapFwAgent', 'rpcFireWall', 'RpcFwRules', 'zeronetworks')
function Violations
{
	param([hashtable]$Files, [string[]]$Allowed = @())
	$root = New-Fixture $Files
	try { @(Test-Cleanroom -BaseDir $root -Patterns $patterns -Allowed $Allowed) } finally { Remove-Item -Recurse -Force $root -ErrorAction SilentlyContinue }
}

# ---- 금지어 감지 ----
Assert-True ((Violations @{ 'purplex-rules/core/decision.cpp' = "class RuleDecision {};`n" }).Count -eq 0) '새 이름만 있으면 통과'
Assert-True ((Violations @{ 'purplex-ldap/host/entry.cpp' = "void installFirewallHook() {}`n" }).Count -eq 1) 'firewall 은 위반'
Assert-True ((Violations @{ 'purplex-rpc/core/x.cpp' = "int fw = 1;`n" }).Count -eq 1) '약어 fw 는 위반'
$p = @(Violations @{ 'purplex-agent/src/Purplex.Agent.Core/X.cs' = "// LdapFwAgent 에서 가져옴`nclass X {}`n" })
Assert-True ($p.Count -eq 1 -and $p[0] -match 'X\.cs:1' -and $p[0] -match 'LdapFwAgent') '주석 속 기존 이름도 경로:줄로 잡음' ($p -join '|')
Assert-True ((Violations @{ 'purplex-rpc/core/p.cpp' = "// zeronetworks rpcFireWall 참고`n" }).Count -eq 2) '한 줄의 여러 금지어를 각각 보고'
Assert-True ((Violations @{ 'contracts/shared-rule-memory/layout.h' = "struct RpcFwRules {};`n" }).Count -eq 1) 'contracts 의 코드 파일도 검사'
Assert-True ((Violations @{ 'contracts/rules/sample.json' = "{ `"kind`": `"RpcFwRules`" }`n" }).Count -eq 0) 'contracts 의 데이터(.json)는 검사 대상 아님'

# ---- 예외 목록 ----
Assert-True ((Violations @{ 'purplex-rules/core/x.cpp' = "int software = 1;`n" }).Count -eq 0) 'firewall 을 포함하지 않는 단어는 통과'
Assert-True ((Violations @{ 'purplex-ldap/host/x.cpp' = "int firewall = 1;`n" } @('firewall')).Count -eq 0) '허용 목록의 토큰은 무시'
Assert-True ((Violations @{ 'purplex-agent/src/X.cs' = "var p = RpcFwRulesPath + RpcFwRules;`n" } @('RpcFwRulesPath')).Count -eq 1) '금지어를 감싼 허용 이름만 무시하고 같은 줄의 다른 매칭은 보고'
Assert-True ((Violations @{ 'purplex-agent/src/X.cs' = "string LdapFwAgentPath;`n" } @('LdapFwAgentPath')).Count -eq 0) '금지어가 더 긴 허용 이름 안에 있으면 무시'

# ---- 대상 선택 ----
Assert-True ((Violations @{ 'purplex-agent/tests/Purplex.Agent.Core.Tests/X.cs' = "class LdapFwAgentTests {}`n" }).Count -eq 1) 'C# 테스트 코드도 검사'
Assert-True ((Violations @{ 'purplex-rules/tests/x_tests.cpp' = "int rpcfw = 1;`n" }).Count -eq 1) '네이티브 테스트 코드도 검사'
Assert-True ((Violations @{ 'purplex-ldap/build/gen.cpp' = "int fw;`n" }).Count -eq 0) '빌드 산출물은 제외'
Assert-True ((Violations @{ 'purplex-rpc/third_party/lib.h' = "int fw;`n" }).Count -eq 0) 'vendored 는 제외'
Assert-True ((Violations @{ 'docs/notes.md' = "ldapfw 설명`n" }).Count -eq 0) '검사 대상 폴더·확장자가 아니면 제외'
Assert-True ((Violations @{ 'purplex-agent/src/x.txt' = "ldapfw`n" }).Count -eq 0) '대상 확장자가 아니면 제외'

# ---- 파일 경로·CMake ----
$p = @(Violations @{ 'purplex-rules/tests/rpcfw_samples_tests.cpp' = "int ok = 1;`n" })
Assert-True ($p.Count -eq 1 -and $p[0] -match 'rpcfw_samples_tests\.cpp' -and $p[0] -match '경로') '파일 이름의 금지어는 경로로 보고' ($p -join '|')
Assert-True ((Violations @{ 'purplex-ldap/fw/x.cpp' = "int ok = 1;`n" }).Count -eq 1) '폴더 이름의 금지어도 위반'
Assert-True ((Violations @{ 'contracts/rules/ldapfw-sample.json' = "{}`n" }).Count -eq 1) '내용을 보지 않는 확장자도 경로는 검사'
Assert-True ((Violations @{ 'purplex-rules/tests/CMakeLists.txt' = "add_executable(t ldapfw_tests.cpp)`n" }).Count -eq 1) 'CMakeLists.txt 내용도 검사'
Assert-True ((Violations @{ 'purplex-rpc/cmake/deps.cmake' = "set(RPCFW_ROOT x)`n" }).Count -eq 1) '.cmake 파일 내용도 검사'
Assert-True ((Violations @{ 'purplex-ldap/build/ldapfw.cpp' = "int ok;`n" }).Count -eq 0) '빌드 산출물 경로는 제외'
Assert-True ((Violations @{ 'purplex-agent/src/LdapFwAgentPath.cs' = "class X {}`n" } @('LdapFwAgentPath')).Count -eq 0) '경로에도 허용 목록 적용'
Assert-True ((Violations @{ 'CMakeLists.txt' = "add_subdirectory(ldapfw)`n" }).Count -eq 1) '최상위 CMakeLists.txt 내용도 검사'
Assert-True ((Violations @{ 'CMakePresets.json' = "{ `"name`": `"rpcfw`" }`n" }).Count -eq 1) '최상위 CMakePresets.json 내용도 검사'
Assert-True ((Violations @{ 'README.md' = "ldapfw`n" }).Count -eq 0) '최상위의 다른 파일은 검사 대상 아님'
Assert-True ((Violations @{ 'install/publish/ldapfw.dll' = "x" }).Count -eq 0) 'install/publish 산출물은 제외'

# ---- INS-001 패키지 정의·실행기 ----
function ViolationsOnly
{
	param([hashtable]$Files, [string[]]$Only)
	$root = New-Fixture $Files
	try { @(Test-Cleanroom -BaseDir $root -Only $Only -Patterns $patterns -Allowed @()) } finally { Remove-Item -Recurse -Force $root -ErrorAction SilentlyContinue }
}

# Scenario: INS-001/S-23 금지어가 든 패키지 정의와 실행기는 위반이다
foreach ($file in 'install/PurplexAgent.wxs', 'install/PurplexAgent.wixproj', 'install/strings.wxl', 'install/common.wxi', 'install/fragments/extra.wxs', 'build-msi.cmd', 'version.props')
{
	$found = @(Violations @{ $file = "ldapfw`n" })
	Assert-True ($found.Count -eq 1 -and $found[0] -match ([regex]::Escape("${file}:1") + '\s')) "S-23 $file 의 금지어는 :1 위반" ($found -join '|')
}

# Scenario: INS-001/S-24 깨끗한 파일과 대상 밖 파일은 위반이 아니다
$cleanCases = @(
	@{ File = 'install/PurplexAgent.wxs'; Content = '<Package />' },
	@{ File = 'build-msi.cmd'; Content = '@echo off' },
	@{ File = 'other.cmd'; Content = 'rem ldapfw' },
	@{ File = 'install/helper.cmd'; Content = 'rem ldapfw' }
)
foreach ($case in $cleanCases)
{
	$found = @(Violations @{ $case.File = "$($case.Content)`n" })
	Assert-True ($found.Count -eq 0) "S-24 $($case.File) [$($case.Content)] 은 위반 아님" ($found -join '|')
}

# Scenario: INS-001/S-25 바뀐 파일만 검사할 때도 build-msi.cmd의 내용을 본다
$found = @(ViolationsOnly @{ 'build-msi.cmd' = "rem ldapfw`n" } @('build-msi.cmd'))
Assert-True ($found.Count -eq 1 -and $found[0] -match 'build-msi\.cmd:1\s') 'S-25 -Only build-msi.cmd 도 내용 검사' ($found -join '|')

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
