# run-gates 테스트(영향 영역 매핑, 담당 분류, git 상태 해석, 보고서). 실행:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-RunGates.ps1
$ErrorActionPreference = 'Stop'
$gatesDir = Join-Path (Split-Path -Parent $PSScriptRoot) 'gates'
. (Join-Path $gatesDir 'AffectedTargets.ps1')
. (Join-Path $gatesDir 'GateOwners.ps1')
. (Join-Path $gatesDir 'ChangedFiles.ps1')
. (Join-Path $gatesDir 'GateReport.ps1')

$script:Failed = 0
$script:Passed = 0

function Assert-True
{
	param([bool]$Condition, [string]$Name, [string]$Detail = '')
	if ($Condition) { $script:Passed++; return }
	$script:Failed++
	Write-Host "  FAIL: $Name $Detail" -ForegroundColor Red
}

function Assert-Set
{
	param([object[]]$Actual, [object[]]$Expected, [string]$Name)
	$a = @($Actual | Sort-Object) -join ','
	$e = @($Expected | Sort-Object) -join ','
	Assert-True ($a -eq $e) $Name "기대 [$e] 실제 [$a]"
}

function Targets { param([string[]]$Files, [switch]$All) Get-AffectedTargets @{ Root = (Get-Location).Path; Files = $Files; All = [bool]$All } }

$cs = { param($n) "purplex-agent/tests/Purplex.Agent.$n.Tests" }
$nonArch = 'Communication', 'Core', 'Injection', 'Service' | ForEach-Object { & $cs $_ }

# ---- C# ----
$t = Targets 'purplex-agent/src/Purplex.Agent.Core/Models/X.cs'
Assert-Set $t.CsTests $nonArch 'Core 변경은 아키텍처 외 C# 테스트 전부'
Assert-True $t.Architecture 'Core 변경은 아키텍처 테스트'
Assert-Set $t.MetricFiles @('purplex-agent/src/Purplex.Agent.Core/Models/X.cs') 'C# 소스는 메트릭 대상'
Assert-Set $t.CleanroomFiles @('purplex-agent/src/Purplex.Agent.Core/Models/X.cs') 'C# 소스는 clean-room 대상'
$t = Targets 'purplex-agent/src/Purplex.Agent.Infrastructure/X.cs'
Assert-Set $t.CsTests @(& $cs 'Core') 'Infrastructure 변경은 Core.Tests'
Assert-True $t.Architecture 'Infrastructure 변경은 아키텍처 테스트'
$t = Targets 'purplex-agent/src/Purplex.Agent.Service/X.cs'
Assert-Set $t.CsTests @(& $cs 'Service') 'Service 변경은 Service.Tests'
$t = Targets 'purplex-agent/tests/Purplex.Agent.Core.Tests/XTests.cs'
Assert-Set $t.CsTests @(& $cs 'Core') '테스트 변경은 그 프로젝트'
Assert-True $t.SpecTrace '테스트 변경은 스펙 추적 검사'
Assert-True $t.TestIntegrity '테스트 변경은 테스트 무결성 검사'
Assert-Set $t.MetricFiles @() '테스트는 메트릭 대상 아님'
Assert-Set $t.CleanroomFiles @('purplex-agent/tests/Purplex.Agent.Core.Tests/XTests.cs') '테스트도 clean-room 대상(check-cleanroom 이 tests/ 도 검사)'
Assert-Set (Targets 'purplex-rules/tests/CMakeLists.txt').CleanroomFiles @('purplex-rules/tests/CMakeLists.txt') 'CMakeLists.txt 도 clean-room 대상'
Assert-Set (Targets 'contracts/rules/sample.json').CleanroomFiles @('contracts/rules/sample.json') '내용을 보지 않는 파일도 경로 검사를 위해 clean-room 대상'
Assert-Set (Targets 'docs/notes.md').CleanroomFiles @() '검사 폴더 밖은 clean-room 대상 아님'
Assert-Set (Targets 'CMakePresets.json').CleanroomFiles @('CMakePresets.json') '최상위 CMakePresets.json 은 clean-room 대상'
Assert-Set (Targets 'CMakeLists.txt').CleanroomFiles @('CMakeLists.txt') '최상위 CMakeLists.txt 는 clean-room 대상'
Assert-Set (Targets 'install/publish/x.dll').CleanroomFiles @() 'install/publish 산출물은 clean-room 대상 아님'
$t = Targets 'purplex-agent/tests/Purplex.Agent.Architecture.Tests/KnownDebt.cs'
Assert-True ($t.Architecture -and $t.CsTests.Count -eq 0) '아키텍처 테스트 변경은 아키텍처 게이트로만'
$t = Targets 'purplex-agent/Directory.Build.props'
Assert-True ($t.CsTests.Count -eq 4 -and $t.Architecture) '공통 빌드 속성 변경은 C# 전부'
Assert-Set (Targets 'purplex-agent/proto/collector.proto').CsTests @(& $cs 'Communication') 'proto 변경은 Communication.Tests'
Assert-Set (Targets 'install/Purplex.Agent.CustomActions/X.cs').MetricFiles @('install/Purplex.Agent.CustomActions/X.cs') 'install C#도 메트릭 대상'

# ---- 네이티브 ----
$t = Targets 'purplex-rules/core/document_reader.cpp'
Assert-Set $t.NativeTests @('purplex-rules-tests', 'purplex-ldap-tests', 'purplex-rpc-tests') 'purplex-rules/core 변경은 자신과 링크하는 두 DLL 테스트'
Assert-Set $t.ScriptChecks @('tools/check-native-deps.ps1', 'tools/check-native-design.ps1', 'tools/check-native-encoding.ps1') '네이티브 소스는 설계·의존·인코딩 검사'
Assert-Set $t.CleanroomFiles @('purplex-rules/core/document_reader.cpp') '네이티브 소스는 clean-room 대상'
$t = Targets 'purplex-hostkit/core/shared_rule_header.cpp'
Assert-Set $t.NativeTests @('purplex-hostkit-tests', 'purplex-rules-tests', 'purplex-ldap-tests', 'purplex-rpc-tests') 'purplex-hostkit/core 변경은 자신·규칙(테스트 헤더 공유)·두 DLL 테스트'
$t = Targets 'purplex-rules/core/purplex_rules.h'
Assert-Set $t.CsTests @((& $cs 'Core'), (& $cs 'Service')) 'purplex-rules/core 변경은 P/Invoke 래퍼를 쓰는 C# 테스트도'
Assert-Set $t.NativePrerequisites @('purplex-rules') 'C# 래퍼 테스트 전에 purplex-rules.dll 빌드'
Assert-Set (Targets 'purplex-agent/src/Purplex.Agent.Service/X.cs').NativePrerequisites @('purplex-rules') 'Service.Tests 전에도 purplex-rules.dll 빌드'
Assert-Set (Targets 'purplex-agent/proto/collector.proto').NativePrerequisites @() 'DLL을 쓰지 않는 C# 테스트만이면 선행 빌드 없음'
$t = Targets 'purplex-ldap/core/decision.cpp'
Assert-Set $t.NativeTests @('purplex-ldap-tests') 'purplex-ldap/core 변경은 ldap 테스트'
$t = Targets 'purplex-rpc/core/policy_index.cpp'
Assert-Set $t.NativeTests @('purplex-rpc-tests') 'purplex-rpc/core 변경은 rpc 테스트'
$t = Targets 'purplex-ldap/host/entry.cpp'
Assert-Set $t.NativeBuilds @('purplex-ldap') 'host/ 만 바뀌면 라이브러리 빌드만(자동 테스트 없음)'
Assert-Set $t.NativeTests @() 'host/ 만 바뀌면 테스트 대상 없음'
Assert-Set (Targets 'purplex-rpc/host/rpc_module.cpp').NativeBuilds @('purplex-rpc') 'rpc host/ 변경은 purplex-rpc DLL 빌드'
# purplex-hostkit/host: 두 hook DLL 이 함께 링크하는 Win32 부품. 자동 테스트 없이 두 DLL 빌드와 clean-room(RPC-003 하네스 후속).
$t = Targets 'purplex-hostkit/host/event_sender.cpp'
Assert-Set $t.NativeBuilds @('purplex-ldap', 'purplex-rpc') 'hostkit host/ 변경은 두 hook DLL 빌드'
Assert-Set $t.NativeTests @() 'hostkit host/ 만 바뀌면 테스트 대상 없음'
Assert-Set $t.CleanroomFiles @('purplex-hostkit/host/event_sender.cpp') 'hostkit host/ 파일은 clean-room 대상'
Assert-Set $t.ScriptChecks @('tools/check-native-deps.ps1', 'tools/check-native-design.ps1', 'tools/check-native-encoding.ps1') 'hostkit host/ 소스도 설계·의존·인코딩 검사'

# hook DLL 빌드: ctest 는 host/ 를 컴파일하지 않으므로, DLL 이 링크하는 core 가 바뀌면 DLL 도 빌드합니다(RPC-001 하네스 후속).
$hookRows = @(
	@('purplex-ldap/core/event_line.h', @('purplex-ldap')),
	@('purplex-rpc/core/policy_index.cpp', @('purplex-rpc')),
	@('purplex-hostkit/core/event_queue.h', @('purplex-ldap', 'purplex-rpc')),
	@('purplex-hostkit/host/detour_transaction.h', @('purplex-ldap', 'purplex-rpc')),
	@('purplex-rules/core/rule_reader.cpp', @('purplex-ldap', 'purplex-rpc')),
	@('purplex-ldap/CMakeLists.txt', @('purplex-ldap')),
	@('purplex-ldap/detours.cmake', @('purplex-ldap')),
	@('purplex-rules/CMakeLists.txt', @('purplex-ldap', 'purplex-rpc')),
	@('CMakeLists.txt', @('purplex-ldap', 'purplex-rpc')),
	@('CMakePresets.json', @('purplex-ldap', 'purplex-rpc')),
	@('purplex-ldap/tests/event_line_tests.cpp', @()),
	@('purplex-hostkit/tests/event_queue_tests.cpp', @()),
	@('contracts/ldap-event/allow.jsonl', @())
)
foreach ($row in $hookRows) { Assert-Set (Targets $row[0]).NativeBuilds $row[1] "hook DLL 빌드 대상: $($row[0])" }
$t = Targets 'purplex-ldap/core/event_line.h'
Assert-Set $t.NativeTests @('purplex-ldap-tests') 'core 변경은 테스트도 그대로 실행(빌드만으로 바꾸지 않음)'

$t = Targets 'purplex-ldap/tests/decision_tests.cpp'
Assert-Set $t.NativeTests @('purplex-ldap-tests') '네이티브 테스트 변경은 그 모듈 테스트'
Assert-True $t.SpecTrace '네이티브 테스트 변경은 스펙 추적 검사'
$t = Targets 'purplex-ldap/third_party/x/y.h', 'purplex-agent/src/Purplex.Agent.Core/bin/Release/X.cs'
Assert-True (Test-NoTargets $t) 'vendored·빌드 산출물은 무시'

# ---- 하네스·문서 ----
Assert-Set (Targets 'tools/check-spec-trace.ps1').ScriptChecks @('tools/tests/Test-CheckSpecTrace.ps1') '추적 검사 도구 변경은 자체 테스트'
Assert-Set (Targets 'tools/gates/GateReport.ps1').ScriptChecks @('tools/tests/Test-RunGates.ps1') '게이트 모듈 변경은 자체 테스트'
Assert-Set (Targets 'tools/run-gates.ps1').ScriptChecks @('tools/tests/Test-RunGates.ps1') '게이트 진입 스크립트 변경은 자체 테스트'
Assert-Set (Targets 'tools/check-cleanroom.ps1').ScriptChecks @('tools/tests/Test-CheckCleanroom.ps1') 'clean-room 검사 도구 변경은 자체 테스트'
Assert-Set (Targets 'tools/cleanroom/legacy-identifiers.txt').ScriptChecks @('tools/tests/Test-CheckCleanroom.ps1') 'clean-room 목록 변경은 자체 테스트'
Assert-Set (Targets 'tools/metrics/Strip.ps1').ScriptChecks @('tools/tests/Test-CheckCodeMetrics.ps1', 'tools/tests/Test-CheckNativeDesign.ps1', 'tools/tests/Test-CheckTestIntegrity.ps1') 'Strip 변경은 이를 쓰는 세 도구 테스트'
Assert-Set (Targets '.claude/hooks/guard-rules.ps1').ScriptChecks @('tools/tests/Test-GuardRules.ps1') '가드 규칙 변경은 가드 테스트'
$t = Targets 'docs/specs/LDAP-014-x/spec.md'
Assert-True ($t.SpecTrace -and $t.CsTests.Count -eq 0) '스펙 변경은 추적 검사만'
Assert-True ((Targets 'docs/e2e-test-scenario.md').SpecTrace) 'E2E 문서 변경은 추적 검사'
Assert-Set (Targets 'docs/harness-guide.md').ScriptChecks @('tools/check-doc-wording.ps1') '일반 문서는 쉬운 말 검사만'
Assert-Set (Targets 'docs/specs/LDAP-014-x/spec.md').ScriptChecks @('tools/check-doc-wording.ps1') '스펙도 쉬운 말 검사'
Assert-True (Test-NoTargets (Targets 'docs/image.png')) '문서 폴더의 Markdown이 아닌 파일은 검사 없음'
Assert-True (Test-NoTargets (Targets 'README.md')) '문서 폴더 밖 Markdown은 검사 없음'
Assert-Set (Targets 'tools/docs/hard-words.txt').ScriptChecks @('tools/check-doc-wording.ps1', 'tools/tests/Test-CheckDocWording.ps1') '어려운 말 목록이 바뀌면 문서 검사와 자체 테스트'
Assert-Set (Targets 'tools/check-doc-wording.ps1').ScriptChecks @('tools/check-doc-wording.ps1', 'tools/tests/Test-CheckDocWording.ps1') '쉬운 말 검사 도구가 바뀌면 문서 검사와 자체 테스트'
Assert-True (-not (Targets 'purplex-agent/src/Purplex.Agent.Core/X.cs').TestIntegrity) '소스 변경만으로는 무결성 검사 없음'
Assert-Set (Targets 'tools/check-native-encoding.ps1').ScriptChecks @('tools/tests/Test-CheckNativeEncoding.ps1') '인코딩 검사 도구 변경은 자체 테스트'
Assert-Set (Targets 'install/build.ps1').ScriptChecks @('tools/tests/Test-InstallBuild.ps1') '빌드 스크립트 변경은 그 테스트'
Assert-Set (Targets 'tools/tests/Test-InstallBuild.ps1').ScriptChecks @('tools/tests/Test-InstallBuild.ps1') '빌드 스크립트 테스트 변경은 그 테스트'
Assert-Set (Targets 'tools/check-test-integrity.ps1').ScriptChecks @('tools/tests/Test-CheckTestIntegrity.ps1') '무결성 검사 도구 변경은 자체 테스트'

# ---- 경계 계약 fixture ----
$t = Targets 'contracts/rpc-event/block.jsonl'
Assert-Set $t.NativeTests @('purplex-rpc-tests') 'RPC 이벤트 fixture는 rpc 테스트'
Assert-Set $t.CsTests @(& $cs 'Core') 'RPC 이벤트 fixture는 읽는 쪽 C# 테스트'
$t = Targets 'contracts/rpc-injection/scan-success.txt'
Assert-Set $t.NativeTests @() '주입 가시성 출력 fixture는 네이티브 테스트 없음'
Assert-Set $t.CsTests @(& $cs 'Core') '주입 가시성 출력 fixture는 쓰는 쪽 C# 테스트'
$t = Targets 'contracts/portal-ws/register.agent.json'
Assert-Set $t.NativeTests @() '포털 WebSocket fixture는 네이티브 테스트 없음'
Assert-Set $t.CsTests @((& $cs 'Communication'), (& $cs 'Core'), (& $cs 'Service')) '포털 WebSocket fixture는 Core·Service·Communication 테스트'
$t = Targets 'contracts/portal-rest/collectors-running.portal.json'
Assert-Set $t.NativeTests @() '포털 REST fixture는 네이티브 테스트 없음'
Assert-Set $t.CsTests @((& $cs 'Communication'), (& $cs 'Core'), (& $cs 'Service')) '포털 REST fixture는 Core·Service·Communication 테스트'
$t = Targets 'contracts/collector-grpc/purplex_collector_v1.proto'
Assert-Set $t.NativeTests @() 'Collector gRPC 규격(proto)은 네이티브 테스트 없음'
Assert-Set $t.CsTests @((& $cs 'Communication'), (& $cs 'Core'), (& $cs 'Service')) 'Collector gRPC 규격(proto)은 Core·Communication·Service 테스트'
Assert-Set $t.CsBuilds @('purplex-agent/tests/Purplex.Agent.Integration.Tests') 'Collector gRPC 규격(proto)은 Integration 테스트 프로젝트 컴파일'
$t = Targets 'contracts/collector-grpc/ldap-search-blocked.fields.tsv'
Assert-Set $t.NativeTests @() 'Collector gRPC 예시는 네이티브 테스트 없음'
Assert-Set $t.CsTests @((& $cs 'Communication'), (& $cs 'Core'), (& $cs 'Service')) 'Collector gRPC 예시는 Core·Communication·Service 테스트'
Assert-Set $t.CsBuilds @('purplex-agent/tests/Purplex.Agent.Integration.Tests') 'Collector gRPC 예시는 Integration 테스트 프로젝트 컴파일'
$t = Targets 'contracts/collector-grpc/field-numbers.tsv'
Assert-Set $t.NativeTests @() 'Collector gRPC 번호 표는 네이티브 테스트 없음'
Assert-True ($t.CleanroomFiles -contains 'contracts/collector-grpc/field-numbers.tsv') 'Collector gRPC 폴더도 clean-room 대상'
$t = Targets 'contracts/ldap-event/search-blocked.jsonl'
Assert-Set $t.NativeTests @('purplex-ldap-tests') 'LDAP 이벤트 fixture 매핑은 그대로 ldap 테스트'
Assert-Set $t.CsTests @(& $cs 'Core') 'LDAP 이벤트 fixture 매핑은 그대로 C# Core 테스트'
Assert-Set $t.CsBuilds @() 'LDAP 이벤트 fixture는 등급 프로젝트 컴파일 없음'
Assert-Set (Targets 'contracts/portal-ws/register.agent.json').CsBuilds @() '포털 fixture는 등급 프로젝트 컴파일 없음'
$t = Targets 'contracts/event-wal/ldap-search-blocked.wal.json'
Assert-Set $t.NativeTests @() 'WAL 문서 예시는 네이티브 테스트 없음'
Assert-Set $t.CsTests @((& $cs 'Core'), (& $cs 'Service')) 'WAL 문서 예시는 Core·Service 테스트'
Assert-Set $t.CsBuilds @() 'WAL 문서 예시는 등급 프로젝트 컴파일 없음'
$t = Targets 'contracts/event-wal/ldap-search-blocked.segment.hex'
Assert-Set $t.NativeTests @() 'WAL 세그먼트 예시는 네이티브 테스트 없음'
Assert-Set $t.CsTests @((& $cs 'Core'), (& $cs 'Service')) 'WAL 세그먼트 예시는 Core·Service 테스트'
$t = Targets 'contracts/event-wal/layout.tsv'
Assert-True ($t.CleanroomFiles -contains 'contracts/event-wal/layout.tsv') 'WAL 예시 폴더도 clean-room 대상'
# HEALTH-001 4.8절: 상태 파일·명령 출력·지표 예시는 C# 에이전트만 쓰고 읽음
$t = Targets 'contracts/agent-health/agent-status-fail.json'
Assert-Set $t.NativeTests @() '상태 파일 예시는 네이티브 테스트 없음'
Assert-Set $t.CsTests @((& $cs 'Core'), (& $cs 'Service')) '상태 파일 예시는 Core·Service 테스트'
Assert-Set $t.CsBuilds @() '상태 파일 예시는 등급 프로젝트 컴파일 없음'
$t = Targets 'contracts/agent-health/metrics.txt'
Assert-Set $t.NativeTests @() '지표 텍스트 예시는 네이티브 테스트 없음'
Assert-Set $t.CsTests @((& $cs 'Core'), (& $cs 'Service')) '지표 텍스트 예시는 Core·Service 테스트'
$t = Targets 'contracts/agent-health/status-output-fail.txt'
Assert-True ($t.CleanroomFiles -contains 'contracts/agent-health/status-output-fail.txt') '상태 예시 폴더도 clean-room 대상'
$t = Targets 'contracts/rules/basic.json'
Assert-Set $t.NativeTests @('purplex-rules-tests', 'purplex-ldap-tests', 'purplex-rpc-tests') '규칙 fixture는 규칙·두 DLL 테스트'
$t = Targets 'contracts/shared-rule-memory/layout.bin'
Assert-Set $t.NativeTests @('purplex-hostkit-tests', 'purplex-ldap-tests', 'purplex-rpc-tests') '공유 메모리 fixture는 hostkit·두 DLL 테스트'
$t = Targets 'contracts/hook-config/offsets.tsv'
Assert-Set $t.NativeTests @('purplex-rules-tests', 'purplex-ldap-tests') '후킹 설정 fixture는 만드는 쪽 규칙 테스트와 LDAP 테스트'
Assert-Set $t.CsTests @(& $cs 'Core') '후킹 설정 fixture는 C# Core 테스트'
Assert-True ((Targets 'contracts/new-kind/x.txt').NativeTests.Count -eq 4) '모르는 fixture 폴더는 네이티브 테스트 전부'

# ---- 전체 ----
$t = Targets -All
Assert-True ($t.CsTests.Count -eq 4 -and $t.Architecture -and $t.NativeTests.Count -eq 4 -and $t.SpecTrace -and $t.MetricsFull -and $t.TestIntegrity -and $t.CleanroomFull) '-All은 전 테스트·전 메트릭·추적·무결성·clean-room'
Assert-True ($t.ScriptChecks -contains 'tools/check-native-design.ps1' -and $t.ScriptChecks -contains 'tools/tests/Test-RunGates.ps1' -and $t.ScriptChecks -contains 'tools/tests/Test-CheckCleanroom.ps1') '-All은 네이티브 설계와 도구 테스트 포함'
Assert-True ($t.ScriptChecks -contains 'tools/check-doc-wording.ps1' -and $t.ScriptChecks -contains 'tools/tests/Test-CheckDocWording.ps1') '-All은 쉬운 말 검사와 그 테스트 포함'

# ---- HAR-002 등급 프로젝트 ----
$tier = { param($n) "purplex-agent/tests/Purplex.Agent.$n" }
$integrationAndFunctional = @((& $tier 'Integration.Tests'), (& $tier 'Functional.Tests'))

# Scenario: HAR-002/S-06 등급 프로젝트 파일이 바뀌면 테스트가 아니라 빌드 대상이 된다
$tierRows = @(
	@('purplex-agent/tests/Purplex.Agent.Integration.Tests/XTests.cs', @(), @((& $tier 'Integration.Tests'))),
	@('purplex-agent/tests/Purplex.Agent.Functional.Tests/UseCases/X.cs', @(), @((& $tier 'Functional.Tests'))),
	@('purplex-agent/tests/Purplex.Agent.TestEnvironment/X.cs', @((& $cs 'Core')), $integrationAndFunctional),
	@('purplex-agent/src/Purplex.Agent.Service/X.cs', @((& $cs 'Service')), $integrationAndFunctional)
)
foreach ($row in $tierRows)
{
	$t = Targets $row[0]
	Assert-Set $t.CsTests $row[1] "S-06 $($row[0]) 의 C# 테스트 대상"
	Assert-Set $t.CsBuilds $row[2] "S-06 $($row[0]) 의 C# 빌드 대상"
}

# Scenario: HAR-002/S-07 네이티브 integration 폴더가 바뀌면 그 실행 파일만 빌드한다
$t = Targets 'purplex-ldap/tests/integration/symbol_tests.cpp'
Assert-Set $t.NativeTests @() 'S-07 네이티브 테스트 대상은 비어 있음'
Assert-Set $t.NativeBuilds @('purplex-ldap-integration-tests') 'S-07 네이티브 빌드 대상'
Assert-True ($t.SpecTrace -and $t.TestIntegrity) 'S-07 스펙 추적과 테스트 무결성 검사 대상'

# Scenario: HAR-002/S-08 -All은 테스트 대상을 늘리지 않고 빌드 대상만 더한다
$t = Targets -All
Assert-True ($t.CsTests.Count -eq 4) 'S-08 C# 테스트 대상은 4개' "실제 $($t.CsTests.Count)"
Assert-True ($t.NativeTests.Count -eq 4) 'S-08 네이티브 테스트 대상은 4개' "실제 $($t.NativeTests.Count)"
Assert-True (($t.CsBuilds -contains (& $tier 'Integration.Tests')) -and ($t.CsBuilds -contains (& $tier 'Functional.Tests'))) 'S-08 C# 빌드 대상에 두 등급 프로젝트'
Assert-True ($t.NativeBuilds -contains 'purplex-rpc-integration-tests') 'S-08 네이티브 빌드 대상에 purplex-rpc-integration-tests'
Assert-True (($t.NativeBuilds -contains 'purplex-ldap') -and ($t.NativeBuilds -contains 'purplex-rpc')) '-All은 두 hook DLL도 빌드'

# ---- 담당 ----
$owners = @{
	'docs/specs/LDAP-014-x/spec.md'                               = 'spec-writer'
	'purplex-agent/tests/Purplex.Agent.Core.Tests/X.cs'           = 'test-engineer'
	'purplex-rpc/tests/policy_tests.cpp'                          = 'test-engineer'
	'purplex-agent/tests/Purplex.Agent.Architecture.Tests/X.cs'   = '메인 세션(사람 승인)'
	'purplex-agent/src/Purplex.Agent.Core/X.cs'                   = 'core-engineer'
	'purplex-agent/src/Purplex.Agent.Service/X.cs'                = 'adapter-engineer'
	'install/Purplex.Agent.CustomActions/X.cs'                    = 'adapter-engineer'
	'purplex-rpc/host/entry.cpp'                                  = 'native-engineer'
	'purplex-hostkit/core/shared_rule_header.cpp'                 = 'native-engineer'
	'tools/check-spec-trace.ps1'                                  = '메인 세션(사람 승인)'
	'README.md'                                                   = '-'
}
foreach ($path in $owners.Keys) { Assert-True ((Get-GateOwner $path) -eq $owners[$path]) "담당 $path" "실제 $(Get-GateOwner $path)" }
Assert-True ((Get-TestProjectOwner 'purplex-agent/tests/Purplex.Agent.Core.Tests') -match '^core-engineer.+test-engineer') 'Core.Tests 실패는 core-engineer, 테스트 결함이면 test-engineer'
Assert-True ((Get-TestProjectOwner 'purplex-agent/tests/Purplex.Agent.Service.Tests') -match '^adapter-engineer') '어댑터 테스트 실패는 adapter-engineer'
Assert-True ((Get-TestProjectOwner 'purplex-rpc-tests') -match '^native-engineer') '네이티브 테스트 실패는 native-engineer'
Assert-Set (Get-OwnersFromText -Text "[FAIL] R1 purplex-agent/src/Purplex.Agent.Core/A.cs 301`n[FAIL] R2 purplex-rpc/core/b.cpp::f 4") @('core-engineer', 'native-engineer') '메트릭 출력 줄에서 담당 추출'

# ---- git 상태 해석 ----
$porcelain = @(' M purplex-agent/a.cs', '?? docs/specs/x.md', 'R  old/b.cs -> new/b.cs', 'D  gone.cs', '?? newdir/', 'A  "with space/c.cs"')
Assert-Set (ConvertFrom-GitPorcelain $porcelain) @('purplex-agent/a.cs', 'docs/specs/x.md', 'new/b.cs', 'gone.cs', 'with space/c.cs') 'porcelain 경로 해석(이름 변경은 새 경로, 디렉터리 줄 제외)'

# ---- 보고서 ----
$results = @(
	@{ Gate = 'metrics'; Target = '2 files'; Status = 'pass'; Summary = 'ok'; Owner = '-'; Detail = '' },
	@{ Gate = 'tests'; Target = 'purplex-agent/tests/Purplex.Agent.Core.Tests'; Status = 'fail'; Summary = '1 failed'; Owner = 'core-engineer'; Detail = 'Assert.Equal() Failure' }
)
$report = (Format-GateReport @{ Results = $results; Command = 'run-gates.ps1' }) -join "`n"
Assert-True ($report -match '게이트 결과: FAIL \(1/2 통과\)') '실패가 있으면 FAIL과 통과 수' $report
Assert-True ($report -match 'tests.+Purplex\.Agent\.Core\.Tests.+core-engineer') '실패 항목에 대상과 담당'
Assert-True ($report -match 'Assert\.Equal\(\) Failure') '실패 상세 포함'
Assert-True ((Get-GateExitCode $results) -eq 1) '실패가 있으면 종료 코드 1'
$blocked = @(@{ Gate = 'tests'; Target = 'native'; Status = 'blocked'; Summary = 'cmake 없음'; Owner = '사람'; Detail = '' })
Assert-True ((Format-GateReport @{ Results = $blocked; Command = 'x' }) -join "`n" -match '차단') '실행하지 못한 게이트는 차단으로 보고'
Assert-True ((Get-GateExitCode $blocked) -eq 1) '차단도 통과가 아님'
Assert-True ((Format-GateReport @{ Results = @($results[0]); Command = 'x' }) -join "`n" -match 'PASS \(1/1 통과\)') '전부 통과면 PASS'
Assert-True ((Format-GateReport @{ Results = @(); Command = 'x' }) -join "`n" -match '검사할 변경 없음') '대상이 없으면 그렇게 보고'
Assert-True ((Get-GateExitCode @()) -eq 0) '대상이 없으면 종료 코드 0'

# ---- INS-001 패키지 파일·실행기 매핑 ----
# Scenario: INS-001/S-26 패키지 파일과 실행기는 빌드 테스트와 clean-room에 연결된다
foreach ($file in 'install/PurplexAgent.wxs', 'install/PurplexAgent.wixproj', 'install/strings.wxl', 'install/common.wxi', 'install/fragments/extra.wxs', 'build-msi.cmd', 'version.props')
{
	$t = Targets $file
	Assert-Set $t.ScriptChecks @('tools/tests/Test-InstallBuild.ps1') "S-26 $file 은 빌드 테스트 하나에 연결"
	Assert-Set $t.CleanroomFiles @($file) "S-26 $file 은 clean-room 대상"
}

# Scenario: INS-001/S-27 산출물과 다른 cmd는 대상이 아니다
foreach ($file in 'install/publish/x.wxs', 'install/bin/Release/x.wixproj', 'install/obj/Release/x.wxs', 'other.cmd')
{
	Assert-True (Test-NoTargets (Targets $file)) "S-27 $file 은 실행할 대상 없음"
}

# ---- INS-002 예시 규칙 원본 매핑 ----
# Scenario: INS-002/S-35 예시 규칙 원본 폴더가 바뀌면 설치 빌드 테스트가 돈다
$sample = Targets 'contracts/rules/appendix-b/b1-1.json'
Assert-True (@($sample.ScriptChecks) -contains 'tools/tests/Test-InstallBuild.ps1') 'S-35 예시 규칙 파일은 설치 빌드 테스트에 연결'

# ---- INS-004 version.props 매핑 ----
# Scenario: INS-004/S-31 version.props 변경은 설치 빌드 시험, clean-room, 두 hook DLL 빌드를 고른다
$t = Targets 'version.props'
Assert-True (@($t.ScriptChecks) -contains 'tools/tests/Test-InstallBuild.ps1') 'INS-004 S-31 version.props는 설치 빌드 시험에 연결'
Assert-True (@($t.CleanroomFiles) -contains 'version.props') 'INS-004 S-31 version.props는 clean-room 대상'
Assert-Set $t.NativeBuilds @('purplex-ldap', 'purplex-rpc') 'INS-004 S-31 version.props는 두 hook DLL을 빌드'
Assert-Set $t.NativeTests @() 'INS-004 S-31 version.props는 네이티브 테스트 대상 없음'
Assert-Set $t.CsTests @() 'INS-004 S-31 version.props는 C# 테스트 대상 없음'

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
