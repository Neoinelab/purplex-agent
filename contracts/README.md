# 경계 계약 예시 (contracts/)

C#(purplex-agent)↔C++(purplex-rules/ldap/rpc/hostkit) 사이를 오가는 형식의 예시입니다. **쓰는 쪽 테스트와 읽는 쪽 테스트가 같은 파일을 읽어** 한쪽만 바뀌면 양쪽이 함께 실패합니다.
절차와 계약 표: `.claude/skills/cross-boundary-contracts`, PRD 7장. 파일을 바꾸는 것은 계약 변경이므로 스펙과 사람 승인이 필요합니다.

| 폴더 | 계약 | 쓰는 쪽(ctest) | 읽는 쪽(C#) |
| --- | --- | --- | --- |
| `rules/` | 규칙 JSON 문서(검증·정규화). PRD 부록 B 예시 | `purplex-rules-tests` | `Purplex.Agent.Core.Tests`. `appendix-b/b3.canonical.json`은 Windows 내장 RPC 필터 계획 만들기(`Purplex.Agent.Core/PlatformFilters/`)도 읽음(RPC-005 S-01). `extra/rpc-target-mixed.*`는 규칙별 `target`을 섞은 예시(RPC-006 S-09) |
| `ldap-event/` | LDAP 이벤트 NDJSON 한 줄(일반 이벤트 키 20개와 `InputLimit` 칸, 관리 이벤트 `dll_counters` 포함. `MatchedRuleJson`은 COLL-001에서 없앰) | `purplex-ldap-tests` | `Purplex.Agent.Core.Tests`(LdapEventLineReader) |
| `rpc-event/` | RPC 이벤트 NDJSON 한 줄. 예시마다 `<id>.jsonl`(줄)과 `<id>.fields.tsv`(키와 값 표) 두 파일입니다 | `purplex-rpc-tests`(일반 이벤트는 `purplex-rpc/core`, 관리 이벤트는 `purplex-hostkit/core`의 코드) | `Purplex.Agent.Core.Tests`(RpcEventLineReader) |
| `rpc-event/dll-counters.*` | RPC 관리 이벤트 `dll_counters`(누적 유실·오류 수, 프로세스 정보 포함, RPC-003 4.2·4.3절). 위 `rpc-event/` 설명과 같은 규칙입니다 | `purplex-rpc-tests`(줄 만들기는 `purplex-hostkit/core`) | `Purplex.Agent.Core.Tests`(RpcEventLineReader) |
| `shared-rule-memory/` | 규칙 공유 메모리 머리말·이중 버퍼. LDAP은 `sample-seq*.hex`, RPC는 `rpc-seq1.hex`(문서는 `rules/appendix-b/b2-1.canonical.json`) | `Purplex.Agent.Core.Tests`(C# 쓰기) | `purplex-hostkit-tests`(읽기, LDAP·RPC가 같은 헤더를 컴파일), RPC 예시는 `purplex-rpc-tests`도 읽고 정책 해시를 확인 |
| `hook-config/` | `kind: LdapHookConfig` 문서 | `purplex-rules-tests`(ABI로 만들기), `Purplex.Agent.Core.Tests`(P/Invoke로 만들기) | `purplex-rules-tests`(해석), `purplex-ldap-tests`(정책 문서로 읽기) |
| `rpc-injection/` | `purplex-agent injection` 출력(RPC-002 4.2·4.3절) | `Purplex.Agent.Core.Tests`(출력 형식) | 운영자·모니터링 스크립트(코드 없음) |
| `portal-ws/` | 포털 WebSocket 메시지(에이전트가 보내는 `*.agent.json`, 포털이 보내는 `*.portal.json`, 메시지 이름 `message-types.tsv`, 옛 이름 `legacy-types.txt`). 연결·register·heartbeat·health(PORTAL-001), 규칙 배포·조회(PORTAL-002), 로그 메시지(PORTAL-003) | `Purplex.Agent.Core.Tests`·`Service.Tests`(에이전트가 보내는 글자) | 포털(저장소 밖). 포털 메시지 파일은 에이전트 시험이 읽음 |
| `portal-rest/` | 포털 REST 응답 예시(Collector 목록, PORTAL-003 4.3절) | 포털(저장소 밖) | `Purplex.Agent.Core.Tests`(CollectorListReader) |
| `collector-grpc/` | Collector gRPC 규격 파일 `purplex_collector_v1.proto`, 필드 번호 표 `field-numbers.tsv`, 이벤트를 Collector 메시지로 바꾼 값 예시 `*.fields.tsv`(COLL-001 4.2·4.5절) | 에이전트(Communication이 빌드 때 proto에서 클라이언트 코드를 만들고, 보낼 값은 Core가 정함). Collector(저장소 밖)는 이 proto를 복사해 서버를 만듦 | `Purplex.Agent.Core.Tests`(보낼 값), `Purplex.Agent.Communication.Tests`(필드 번호·메시지 옮기기). 네이티브 테스트 없음 |
| `event-wal/` | WAL 디스크 형식(PIPE-001 4.2~4.4·4.9절): 이벤트 하나를 적은 WAL 문서 `*.wal.json`, 세그먼트 파일 바이트 `*.segment.hex`, 진행 위치 파일 바이트 `read-position.hex`, 위치·크기 표 `layout.tsv`. 예시는 `contracts/ldap-event/`·`contracts/rpc-event/`의 줄에서 만듦 | 에이전트(`Purplex.Agent.Core.Tests`, 문서·레코드·진행 위치 바이트 만들기) | 같은 에이전트의 다음 실행·다음 버전(`Purplex.Agent.Core.Tests`, 읽기). 네이티브 테스트 없음 |
| `agent-health/` | 상태 파일·명령 출력·지표 텍스트(HEALTH-001 4.2~4.5·4.8절): 상태 파일 한 줄 `agent-status-running.json`·`agent-status-fail.json`, `status` 출력 `status-output-fail.txt`, `offsets` 출력 `offsets-output.txt`, 지표 본문 `metrics.txt` | 에이전트 서비스의 판정(`Purplex.Agent.Core.Tests`, 상태 파일 바이트·출력 글자·지표 텍스트 만들기) | 같은 `purplex-agent.exe`의 `status` 명령(`Purplex.Agent.Core.Tests`, 상태 파일 읽기), 운영자·Prometheus(코드 없음). 네이티브 테스트 없음 |
| (없음, `contracts/rules/appendix-b/`를 재사용) | 설치 때 쓰는 예시 규칙 19개(INS-002 BR-46). `install/build.ps1` 5단계가 이 폴더의 같은 이름 파일을 `install/publish/samples/`로 복사합니다. 설치 때 하는 일의 다른 계약(`setup` 명령줄, `appsettings.override.json`, 포털 토큰 파일 쓰는 쪽)은 예시 폴더 없이 INS-002 스펙 4장 표와 `Purplex.Agent.Core.Tests`가 지킵니다. 제거·업그레이드의 계약(`uninstall` 명령줄과 `KEEP_DATA`, 제거 표시 파일, 설치 입력값 레지스트리, 서비스 환경 값, DLL 빼기 신호의 켜는 쪽)도 예시 폴더 없이 INS-003 스펙 4장 표, C# 테스트, `tools/tests/Test-InstallBuild.ps1`이 지킵니다. 설치 입력값 레지스트리는 MSI 설치 화면의 미리 채우기도 읽습니다(`install/PurplexAgent.wxs`, 값 6개). 값 이름이나 저장 표기를 바꾸면 화면도 같은 변경에서 고칩니다(INS-005 스펙 4장 표) | `tools/tests/Test-InstallBuild.ps1`(목록 대조) | MSI(`rules\samples\`) |
| `test-report/` | 네이티브 테스트의 케이스별 결과 NDJSON 한 줄(HAR-002) | `purplex-hostkit-tests` | (C#이 아니라 PowerShell `tools/tests/Test-RunIntegrationTests.ps1`이 읽음) |

규칙

- 파일 하나 = 예시 하나. UTF-8(BOM 없음), 줄 끝 LF. 읽는 쪽은 CRLF를 LF로 바꾸고 끝의 줄바꿈을 지운 뒤 비교합니다.
- 테스트는 실행 위치에서 위로 올라가며 이 폴더를 찾습니다(C# `ContractSamples`, C++ `purplex-hostkit/core/contract_samples.h`).
- 이 폴더를 바꾸면 `tools/run-gates.ps1`이 양쪽 테스트(ctest 대상 + `Purplex.Agent.Core.Tests`)를 함께 돌립니다(`tools/gates/AffectedTargets.ps1`).
- 폴더와 fixture는 각 Phase에서 그 계약을 구현할 때 추가합니다.

## LDAP-001 예시 파일 (Phase 2a)

값은 제품 코드를 쓰지 않고 스펙 `docs/specs/LDAP-001-ldap-channels/spec.md`의 바이트 배치 표만으로 계산했습니다. 파이썬으로 FNV-1a 64와 바이트 배치를 직접 계산했고, 같은 값을 따로 쓴 C++ 기준 구현으로도 확인했습니다. 값을 바꾸면 계약 변경이므로 스펙과 사람 승인이 필요합니다.

`shared-rule-memory/`

- `sample-seq1.hex`: 문서 1(`sample-seq1.doc`)을 일련번호 1로 처음 쓴 직후의 머리말 128바이트입니다. 소문자 16진수이고 줄마다 16바이트이며, 읽을 때 줄바꿈은 무시합니다.
- `sample-seq2.hex`: 위 상태에서 문서 2(`sample-seq2.doc`)를 일련번호 2로 이어 쓴 직후의 머리말입니다. 칸 0 정보는 문서 2, 칸 1 정보는 문서 1이 남아 있습니다.
- `sample-seq1-report10.hex`: `sample-seq1.hex`와 같은 상태에서 보고 주기(머리말 +24)만 10인 머리말입니다(LDAP-005). 나머지 예시는 보고 주기 기본값 30이 들어 있습니다.
- 쓰는 쪽 테스트는 문서 1을 쓴 뒤 머리말이 seq1.hex와, 이어서 문서 2를 쓴 뒤 seq2.hex와 같은지 봅니다. 확인 주기는 1, 줄 상한은 65536, 보고 주기는 30입니다.
- 읽는 쪽은 머리말 뒤 칸 위치에 `.doc`을 놓고 읽습니다. seq1은 위치 1048704, seq2는 위치 128입니다.
- `layout.tsv`: 줄마다 `<이름>` 탭 `<값>`입니다. 머리말과 칸의 크기·위치 표입니다.

`hook-config/`

- `offsets.tsv`: 함수 위치 16개입니다. 줄 순서가 BR-19의 키 순서이고 마지막 값은 4294967295(상한)입니다.
- `log-path.txt`: 로그 경로 한 줄(`C:\ProgramData\PurpleXAgent\ldap-hook.log`)입니다.
- `<문서>.hook-config.json`: 위 입력과 `rules/`의 정규화 문서로 만든 후킹 설정 문서입니다. `.hook-config.hash`는 그 문서 전체의 FNV-1a 64(16자리 소문자 16진수)입니다.
- `ldap-input-limits.hook-config.*`: 입력 상한이 든 규칙(`rules/extra/ldap-input-limits.canonical.json`)으로 만든 문서입니다(LDAP-008). `purplex-ldap-tests`가 읽어 유효 상한을 확인합니다.
- `reject-*.json`과 `.errors.txt`: 해석을 거부해야 하는 문서와 기대 오류 목록(줄마다 오류 하나)입니다. `reject-order`와 `reject-space`의 offset은 입력과 정상 문서가 처음 달라지는 바이트 위치입니다.

`ldap-event/`

- `<id>.jsonl`: 이벤트 줄 한 줄(끝 줄바꿈 하나)입니다. 읽는 쪽은 끝 줄바꿈을 지운 뒤 비교합니다.
- `<id>.fields.tsv`: 줄을 만든 필드 값입니다. 줄마다 `<키>` 탭 `<값>`이고, 줄 순서가 `.jsonl`의 키 순서입니다.
- 문자열 값은 역슬래시 두 개(역슬래시 하나), `\n`(줄바꿈), `\t`(탭), `\u00xx`(제어 문자)만 풀어 읽습니다.
- `Attributes`는 이름을 `|`로 잇고, 빈 값은 빈 목록입니다. `RulesetHash`와 `DocumentHash`는 16자리 소문자 16진수이고 `RulesetHash`의 빈 값은 해시 없음입니다. 불리언은 `true`/`false`입니다.

LDAP-004 추가분 (`ldap-event/`)

- 일반 이벤트 줄에 키 `InputLimit`(문자열)이 늘 있습니다. `ExemptedRuleName` 바로 뒤, `NativeEventId` 앞이며 평소 값은 `""`입니다. 기존 예시 `search-blocked`, `add-allowed`, `modifydn`, `extended`, `escape`에 `"InputLimit":""`를 더했습니다.
- `search-limit-exceeded.jsonl`·`.fields.tsv`: 검색 조건 깊이가 상한을 넘어 판정 없이 막은 검색입니다. `InputLimit`이 `filter_depth`이고 `Filter`는 `""`, `Attributes`는 빈 목록입니다. 쓰는 쪽은 `purplex-ldap-tests`, 읽는 쪽은 `Purplex.Agent.Core.Tests`입니다.
- `dll-counters.jsonl`·`.fields.tsv`: 관리 이벤트 `dll_counters`입니다. 키 순서는 `Operation`, `User`, `Action`, `ConnectionsDropped`, `EventsLost`, `OtherLost`, `DiagnosticsLost`, `FaultsCaught`, `UnrecordedConnections`, `NativeEventId`, `Timestamp`이고 여섯 값은 0 이상의 정수입니다(`UnrecordedConnections`는 LDAP-007에서 더한 "기록 없는 연결 요청 수"이며 LDAP 줄에만 있습니다). 쓰는 쪽은 `purplex-ldap-tests`(줄 만들기는 `purplex-hostkit/core`의 코드), 읽는 쪽은 `Purplex.Agent.Core.Tests`입니다.

COLL-001 변경분 (`ldap-event/`, `collector-grpc/`)

- `ldap-event/`의 일반 이벤트 예시 6쌍(`search-blocked`, `add-allowed`, `modifydn`, `extended`, `escape`, `search-limit-exceeded`)에서 `"MatchedRuleJson":…` 키와 `.fields.tsv`의 `MatchedRuleJson` 행을 지웠습니다. 키는 20개이고 `RulesetHash` 바로 뒤가 `ExemptedRuleIndex`입니다. 관리 이벤트 예시는 원래 이 키가 없어 그대로입니다.
- `collector-grpc/`는 Collector가 저장소 밖에 있어 C#만 읽습니다. 이 폴더를 바꾸는 것은 Collector와의 계약 변경입니다. 기존 필드의 번호와 형식을 바꾸거나 예약한 번호(LDAP 30·`matched_rule_json`, RPC 10·16·24)를 다시 쓰지 않고, 바꾼 뒤에는 Collector와 호환 시험을 합니다(COLL-001 BR-13). 자세한 내용은 그 폴더의 `README.md`에 있습니다.

PIPE-001 추가분 (`event-wal/`)

- `event-wal/`은 쓰는 쪽과 읽는 쪽이 모두 에이전트입니다. 그래도 계약으로 다루는 까닭은, 이 형식이 디스크에 남아 다음 버전의 에이전트가 읽어야 하기 때문입니다. 업그레이드 중에 보관한 이벤트를 잃지 않으려면 형식이 버전 사이에서 바뀌면 안 됩니다.
- 형식을 바꿀 때는 세그먼트 버전이나 문서 버전(`v`)을 올리고, 새 에이전트는 예전 버전도 읽습니다. 예전 에이전트는 더 새 버전 세그먼트를 지우지 않고 건너뜁니다(PIPE-001 BR-23, Q13).
- 값은 제품 코드를 쓰지 않고 PIPE-001 4.2~4.4절의 표만으로 계산합니다(LDAP-001 예시와 같은 방식). 모든 예시는 message_id `3f2b8c1e-6a4d-4f0b-9c2e-7d1a5b6e8f90`, 에이전트 ID `DC01`입니다.
- `*.segment.hex`·`read-position.hex`는 소문자 16진수로 줄마다 16바이트이고, 읽을 때 줄바꿈을 무시합니다.

HEALTH-001 추가분 (`agent-health/`)

- `agent-health/`도 쓰는 쪽과 읽는 쪽이 모두 에이전트입니다. 서비스가 쓴 상태 파일을 같은 실행 파일의 `status` 명령이 읽고, 명령 출력과 지표 텍스트는 운영자의 스크립트와 Prometheus가 그대로 읽습니다. 그래서 필드 이름·순서·글자를 한 번 정하면 바꾸지 않습니다(HEALTH-001 8절 2항).
- 상태 파일에 필드를 더할 때는 같은 형식 버전 안에서 끝에 덧붙입니다. `status` 명령은 모르는 키를 무시합니다. 필드를 바꾸거나 지우면 `formatVersion`을 올립니다(HEALTH-001 BR-36).
- JSON과 `metrics.txt`는 바이트로, `status-output-fail.txt`와 `offsets-output.txt`는 줄 단위로 비교합니다(HEALTH-001 4.8절).

PORTAL-004 추가분 (`portal-ws/`, `agent-health/`, `ldap-event/`, `rpc-event/`)

- `portal-ws/ldap-config-pull.agent.json`·`rpc-config-pull-noversion.agent.json`에 `"notInjectedReason":[]`를 더했습니다. 필드를 더하는 것이라 포털의 옛 코드에도 안전합니다(PORTAL-004 4.2절).
- `portal-ws/ldap-config-pull-rejected.agent.json`·`rpc-config-pull-items.agent.json`: 미적용 항목이 있는 조회 응답입니다. `portal-ws/ldap-config-push-noresponse.agent.json`: 응답 없음의 배포 응답(M15)입니다. `portal-ws/heartbeat-warn.agent.json`: 경고 사유만 켜진 heartbeat입니다.
- 2026-12-10: `*-config-pull*.agent.json`에 `ruleUpdated` 뒤의 `message`를 더했고, 규칙 갱신 실패 사유가 든 heartbeat·상태 파일 예시의 `message`에 `규칙 갱신 실패: `를 붙였습니다(PORTAL-002 BR-48, PORTAL-004 BR-53).
- `agent-health/agent-status-warn.json`: 상태 `warn`의 상태 파일입니다. `formatVersion`은 1 그대로입니다.
- `ldap-event/protection-removed-timeout.*`·`rpc-event/protection-removed-timeout.*`: 첫 문서 대기 시간 초과(LDAP 10초, RPC 25초)의 해제 보고입니다. `Reason` 글자를 에이전트가 `time_over`로 나누므로 이 글자가 계약입니다. 네이티브 시험(`purplex-ldap-tests`의 이벤트 줄, `purplex-rpc-tests`의 이벤트 줄과 DLL 시작 판단)과 `Purplex.Agent.Core.Tests`가 함께 읽습니다. LDAP 사유 글자는 `purplex-ldap/core` 상수이고 `purplex-ldap-tests`가 예시 파일과 견줍니다. 에이전트는 옛 LDAP 글자 `(25초)`도 `time_over`로 읽지만 예시 파일은 없습니다.

LDAP DLL 해제 사유 (`ldap-event/release-reasons.fields.tsv`, 2026-12-28)

- LDAP DLL이 스스로 빠질 때 보내는 `protection_removed`의 `Reason` 글자 모음입니다. 에이전트가 이 글자로 다시 주입할지 정하므로 글자가 계약입니다. `purplex-ldap-tests`는 `purplex-ldap/core` 상수와, `Purplex.Agent.Core.Tests`는 `LdapReleaseReasons`와 견줍니다. 이 파일에 없는 사유(Debug DLL, 첫 문서 거부 등)도 있으며, 그때 에이전트는 다시 주입하지 않습니다.

PORTAL-005 추가분 (`portal-ws/`)

- heartbeat·health는 `eventsSecond`·`eventsMinute`·`eventsHour`·`failedCountHour`를 씁니다. 옛 필드는 함께 보내지 않습니다. `acceptedPerDay`는 유지합니다.
- `failedCountHour`는 DLL의 `EventsLost + OtherLost` 증가분과 에이전트의 이벤트 유실을 더한 최근 1시간 값입니다. 에이전트는 완료된 10초 칸 360개를 더합니다. 진단 로그 유실은 제외합니다.
- `agent-health/`의 상태 파일은 기존 필드 이름과 형식 버전을 유지합니다. 상태 파일의 `failedCount`는 포털의 `failedCountHour`와 같은 값입니다. 포털 읽기 코드는 저장소 밖에서 새 필드 이름에 맞춰야 합니다.
