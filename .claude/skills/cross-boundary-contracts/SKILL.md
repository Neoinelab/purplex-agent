---
name: cross-boundary-contracts
description: C#(purplex-agent)↔C++(purplex-rules/ldap/rpc/hostkit) 또는 프로세스 사이의 형식(규칙 JSON 문서, 규칙 공유 메모리 Global\PurplexLdapRules·Global\PurplexRpcRules, 이벤트 파이프 NDJSON, purplex-rules.dll C 내보내기, purplex-agent injection 출력)을 바꾸거나 스펙에 적을 때 양쪽 파일·테스트·문서를 한 변경에서 함께 고치도록 안내합니다.
---

# 경계 계약 (purplex-agent)

경계 형식은 한쪽만 바뀌면 빌드와 단위 테스트는 통과하고 **설치 후 런타임에만** 깨집니다. 그래서 계약마다 쓰는 쪽·읽는 쪽·테스트·fixture·문서를 한 묶음으로 다룹니다.
기준: 루트 `AGENTS.md`의 Cross-boundary 항목과 PRD 7장(외부와의 약속). 새 제품은 규칙을 **처음부터 끝까지 JSON**으로, 전달은 **공유 메모리 + 변경 알림**으로 합니다(RPC도 파일·한 줄 텍스트가 아님).

## 계약 표 (PRD 7장)

| 계약 | 쓰는 쪽 | 읽는 쪽 | ctest·C# 테스트 | fixture |
| --- | --- | --- | --- | --- |
| 규칙 JSON 문서(정규화·검증) | `purplex-rules/core`(canonical JSON·오류 목록) | 에이전트 P/Invoke 래퍼, 두 후킹 DLL 링크 | `purplex-rules-tests` + `Purplex.Agent.Core.Tests` | `contracts/rules/` |
| LDAP 규칙 공유 메모리 `Global\PurplexLdapRules` + 알림 `Global\PurplexLdapRulesChanged` (머리말 `seq`/`slot`/`len`/`hash` + 이중 버퍼, 내용은 `kind: LdapHookConfig`) | 에이전트 `SharedRuleWriter`(C#) | `purplex-ldap/host/shared_rules.cpp` → `purplex-hostkit/core/shared_rule_header.*` | `purplex-hostkit-tests`, `purplex-ldap-tests` | `contracts/shared-rule-memory/`, `contracts/hook-config/` |
| RPC 규칙 공유 메모리 `Global\PurplexRpcRules` + 알림 `Global\PurplexRpcRulesChanged` (같은 머리말, 내용은 정규화된 `rpc-rules.json`) | 에이전트 `SharedRuleWriter`(C#) | `purplex-rpc/host/shared_rules.cpp` → 같은 `shared_rule_header.*` | `purplex-hostkit-tests`, `purplex-rpc-tests` | `contracts/shared-rule-memory/` |
| LDAP 이벤트 파이프 `\\.\pipe\PurplexLdapEvents` (NDJSON 한 줄) | `purplex-ldap/core/event_line.*` | `LdapEventLineReader` → `LdapEventEntry`(Core) | `purplex-ldap-tests` + `Purplex.Agent.Core.Tests` | `contracts/ldap-event/` |
| RPC 이벤트 파이프 `\\.\pipe\PurplexRpcEvents` (NDJSON 한 줄) | `purplex-rpc/core/call_event_line.*`(일반 이벤트), `purplex-hostkit/core/management_line.*`(관리 이벤트, LDAP과 함께 씀) | `RpcEventLineReader` → `RpcEventEntry`(Core) | `purplex-rpc-tests` + `Purplex.Agent.Core.Tests` | `contracts/rpc-event/` |
| 규칙 적용 보고 `config_updated`/`config_rejected` (이벤트 파이프의 관리 이벤트) | `purplex-hostkit/core/management_line.*`(LDAP·RPC가 함께 씀) | 에이전트 이벤트 수신기 | 해당 모듈 `*-tests` + `Purplex.Agent.Core.Tests` | `contracts/ldap-event/`, `contracts/rpc-event/` |
| 주입 가시성 `purplex-agent injection` 출력 | 에이전트 Core(출력 형식) + `Purplex.Agent.Service` 명령 | 운영자·모니터링 스크립트(코드 없음) | `Purplex.Agent.Core.Tests` | `contracts/rpc-injection/` |
| 포털 WebSocket 메시지(봉투 `{messageType, agentId, agentIp, payload}`, 메시지 14종, 규칙 배포·조회, 로그 메시지) | 에이전트 Core `Portal/`(글자와 순서) | 포털(저장소 밖) | `Purplex.Agent.Core.Tests` + `Service.Tests` | `contracts/portal-ws/` |
| 포털 REST 응답(Collector 목록) | 포털(저장소 밖) | 에이전트 Core `Portal/Collectors/` | `Purplex.Agent.Core.Tests` | `contracts/portal-rest/` |
| Collector gRPC 규격(`purplex_collector_v1.proto`, 패키지 `purplex.collector.v1`, 서비스 3개, LDAP 30·`matched_rule_json`과 RPC 10·16·24 예약, COLL-001 4.2절)과 보낼 값(4.4절) | 에이전트 Core(필드 번호별 보낼 값) + Communication(빌드 때 proto에서 클라이언트 코드를 만들고 메시지로 옮김) | Collector(저장소 밖, 이 proto를 복사해 서버를 만듦). 목록 조회 응답 `ClusterMembersReply`는 Collector가 쓰고 에이전트가 읽음 | `Purplex.Agent.Core.Tests` + `Communication.Tests`(번호 표·메시지 옮기기), 루프백 모의 Collector는 `Purplex.Agent.Integration.Tests`. 네이티브 테스트 없음 | `contracts/collector-grpc/` |
| 상태 파일 `<ProgramData>\agent-status.json`(필드 34개, `formatVersion` 1, HEALTH-001 4.2절)와 `status`·`offsets` 출력·지표 텍스트(4.3~4.5절) | 에이전트 Core(상태 정보·바이트·출력 글자·지표 텍스트 만들기) + Infrastructure(상태 파일 쓰기) + Communication(지표 HTTP 수신) | 같은 `purplex-agent.exe`의 `status` 명령(Core가 읽고 해석), 운영자·모니터링 스크립트·Prometheus. 필드를 바꾸거나 지우면 `formatVersion`을 올림 | `Purplex.Agent.Core.Tests` + `Service.Tests`. 네이티브 테스트 없음 | `contracts/agent-health/` |
| WAL 디스크 형식(채널별 폴더의 세그먼트 `segment-<번호>.wal`·레코드·WAL 문서·진행 위치 `read-position.bin`, PIPE-001 4.2~4.4절) | 에이전트 Core(문서·레코드·진행 위치 바이트 만들기) + Infrastructure(파일 쓰기·내려 쓰기·지우기) | 같은 에이전트의 다음 실행과 다음 버전(Core가 바이트를 읽음). 형식을 바꾸면 버전을 올리고 예전 버전 읽기를 남김(PIPE-001 Q13) | `Purplex.Agent.Core.Tests` + `Service.Tests`. 네이티브 테스트 없음 | `contracts/event-wal/` |
| 포털 토큰 파일 `<ProgramData>\.portal-token`(DPAPI 컴퓨터 범위, 엔트로피 `Purplex.Agent.PortalToken.v1`) | `purplex-agent setup`(MSI 속성 `PORTAL_TOKEN`, INS-002 BR-22) | 에이전트 Infrastructure `Portal/DpapiPortalTokenFile` | `Purplex.Agent.Integration.Tests`(실제 DPAPI) | — |
| `setup` 명령줄(`<이름>=<값>` 9개, 종료 코드 0~3, INS-002 4.1절. 3은 필수 1~6단계 실패, INS-003 BR-48) | MSI Custom Action `RunAgentSetup`(`install/PurplexAgent.wxs`) | 에이전트 Core `InstallSetup/`(해석·검증), Service `Commands/` | `Purplex.Agent.Core.Tests` + `Service.Tests` + `tools/tests/Test-InstallBuild.ps1`(패키지 쪽) | — |
| 설정 덮어쓰기 파일 `appsettings.override.json`(설치 폴더, 최상위 키 `Agent`, INS-002 4.2절) | `purplex-agent setup`(Core `InstallSetup/`가 내용을 만들고 Infrastructure가 씀) | 에이전트의 설정 겹쳐 읽기(AGT-001) | `Purplex.Agent.Core.Tests`(쓴 파일을 겹쳐 읽어 검증) | — |
| 정규화된 `RpcRuleSet`의 `target` `platform`·`both` 규칙 → Windows 내장 RPC 필터 계획 | `purplex-rules/core/canonical_writer.cpp`(`purplex-rules.dll`) | 에이전트 Core `PlatformFilters/`(`CanonicalRuleReader` → `PlatformFilterPlanner`) | `purplex-rules-tests` + `Purplex.Agent.Core.Tests`(RPC-005 S-01, RPC-006 S-08·S-09) | `contracts/rules/appendix-b/b3.*`, `contracts/rules/extra/rpc-target-mixed.*` |
| Windows 필터 엔진 객체(우리 공급자·하위 계층·판정 필터·기록 필터, RPC-005 4.2·4.3절) | 에이전트 Infrastructure `PlatformFilters/`(`fwpuclnt.dll` P/Invoke, `*NativeMethods.cs`) | Windows, `purplex-agent filters` 명령, 제품 제거(`uninstall cleanup`의 "모두 지우기", INS-003 BR-27) | `Purplex.Agent.Core.Tests`(조건 옮기기·구조체 배치), `Purplex.Agent.Integration.Tests`(동적 세션만), 실제 DC는 @manual | — |
| `purplex-agent filters`·`filters remove` 출력과 종료 코드 4(RPC-005 4.5절) | `Purplex.Agent.Service` 명령(글자는 Core) | 운영자·모니터링 스크립트. 제품 제거는 이 명령을 부르지 않고 `uninstall cleanup`이 같은 Core 문구를 제거 기록에 씀(INS-003 BR-27) | `Purplex.Agent.Core.Tests`(명령줄 해석) + `Purplex.Agent.Service.Tests` | — |
| DLL 빼기 신호 이벤트 `Global\PurplexLdapUnload` | 에이전트(C#): 서비스가 Communication으로 만들어 꺼 둠. 켜는 쪽은 `purplex-agent uninstall cleanup`(열기만 함, INS-003 BR-22) | `purplex-ldap/host` | `Purplex.Agent.Core.Tests`(대기 판단) + `Purplex.Agent.Integration.Tests`(시험용 이벤트), 실제 제거는 @manual | — |
| `uninstall` 명령줄(`prepare`·`cancel`·`cleanup KEEP_DATA=<값>`, 종료 코드 0~2, INS-003 4.1절) | MSI Custom Action `MarkAgentRemoval`·`UnmarkAgentRemoval`·`RunAgentCleanup`(`install/PurplexAgent.wxs`) | 에이전트 Core `Uninstall/`(해석·단계 판단), Service(명령 실행·조립) | `Purplex.Agent.Core.Tests` + `Service.Tests` + `tools/tests/Test-InstallBuild.ps1`(패키지 쪽) | — |
| 제거 표시 파일 `<ProgramData>\uninstall-pending.flag`(0바이트, INS-003 BR-5~BR-9) | `uninstall prepare` | 에이전트 서비스의 "제거 중" 입력과 시작 때 지우기, `uninstall cancel`·`cleanup` | `Purplex.Agent.Core.Tests` + `Service.Tests` | — |
| 설치 입력값 레지스트리 `HKLM\Software\PurpleXAgent\Settings`(문자열 값 7개, INS-003 BR-38)와 서비스 환경 값 `PURPLEX_PROFILE`(BR-45) | `purplex-agent setup`(Core `InstallSetup/`가 정하고 Infrastructure가 씀) | `setup`(합치기), `uninstall cleanup`(`TLS_CERT_DIR` 읽기·키 지우기), 서비스의 프로필 읽기, MSI 설치 화면의 미리 채우기(`install/PurplexAgent.wxs`의 `RegistrySearch`, 값 6개, INS-005 BR-12) | `Purplex.Agent.Core.Tests` + `Purplex.Agent.Integration.Tests`(시험용 키) + `tools/tests/Test-InstallBuild.ps1`(화면 쪽) | — |

- `purplex-rules.dll`의 C 내보내기(검증=오류 목록, 정규화=canonical JSON, 요약=kind·version·규칙 수)는 **에이전트(P/Invoke)와 두 후킹 DLL(링크)이 같은 함수**를 부릅니다. 시그니처를 바꾸면 세 쪽을 한 변경에서 고칩니다(PRD D-11).
- 공유 메모리 머리말·이중 버퍼 형식은 `purplex-hostkit/core/shared_rule_header.*` **한 곳**에서만 정의하고, LDAP·RPC 양쪽 host가 같은 파일을 컴파일합니다(N2 쌍둥이 파일 금지).

## 바꿀 때 순서

1. 스펙의 "4. 경계 계약" 표에 쓰는 쪽·읽는 쪽·변경을 적고, `@contract` 시나리오를 둡니다(결정 지점, `docs/harness-guide.md` 13.4절).
2. fixture가 있는 계약은 **fixture 파일을 먼저** 바꿉니다(test-engineer). 양쪽 테스트가 같은 파일을 읽으므로 양쪽이 함께 red가 됩니다.
3. 네이티브(native-engineer)와 C#(core/adapter-engineer)을 같은 변경에서 고칩니다. 한쪽만 고친 상태로 끝내지 않습니다.
4. 기준 문서를 갱신합니다: 판정 규칙 `docs/dev/rule-semantics.md`, 규칙 형식 `docs/dev/rule-format.md`, 설정 표 `docs/operations.md`, 주입 가시성 `docs/dev/rpc-injection.md`, 그리고 PRD 7·14장.
5. `tools\run-gates.ps1`: `contracts/` 변경은 쓰는 쪽·읽는 쪽 테스트(ctest 대상 + `Purplex.Agent.Core.Tests`)를 함께 돌립니다.

## fixture 규칙 (`contracts/`)

- 파일 하나 = 예시 하나. 형식 그대로의 바이트(줄 끝 LF, UTF-8 BOM 없음)를 둡니다. 설명은 같은 폴더 `README.md`에.
- 네이티브 테스트는 **쓰는 쪽이 fixture와 같은 문자열·바이트를 만드는지**, C# 테스트는 **fixture를 읽어 기대 필드를 얻는지** 확인합니다(또는 반대 방향).
- 테스트는 실행 위치에서 위로 올라가며 `contracts/` 폴더를 찾습니다(C# `ContractSamples`, C++ `contract_samples.h`).
- 부록 B의 규칙 JSON 예시는 `contracts/rules/`에 그대로 두고, 에이전트(P/Invoke)와 두 DLL이 **같은 정규화·판정 결과**를 내는지 확인합니다(PRD FR-RULE-31, NFR-08).

## 하지 않는 것

- 버전 필드·호환 분기 추가(배포 전 재작성이라 이전 형식 호환이 필요 없음), 한쪽만 바꾸고 "다음 변경에서" 미루기, fixture를 구현 출력에 맞춰 고치기(= 계약 변경, 스펙부터 고침), 규칙 공유 메모리에 SYSTEM 밖 쓰기 권한 주기(PRD NFR-04·D-18).
