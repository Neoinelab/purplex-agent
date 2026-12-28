# 스펙 (SDD)

스펙은 코드를 쓰기 전에 "무엇을 어떻게 동작하게 할지" 정해 두는 문서입니다. SDD(Spec-Driven Development)는 이렇게 스펙에서 출발해 개발하는 방식입니다. 동작을 바꾸는 중·대 변경은 스펙이 그 변경의 계약(모두가 지켜야 하는 약속)이 되므로, 스펙을 승인한 뒤에 테스트와 코드를 씁니다.

이 폴더는 모든 스펙을 모아 두는 곳입니다. 전체 흐름과 규칙은 `docs/harness-guide.md` 4~7장에, 작성 절차는 `spec-writing` Skill에 있습니다.

스펙을 쓰고 관리하는 규칙은 다음과 같습니다.

- 폴더: `docs/specs/<ID>-<slug>/` 안에 `spec.md`(무엇을 왜 만드는지)와 `scenarios.md`(Given/When/Then, 곧 준비·행동·결과로 적은 예)를 둡니다.
- ID 접두어: 아래 열한 가지를 씁니다. 번호는 세 자리이고 재사용하지 않습니다.
  - `RULE`: 규칙 코어 purplex-rules
  - `LDAP`: purplex-ldap
  - `RPC`: purplex-rpc
  - `AGT`: C# 에이전트 공통
  - `INS`: 설치·MSI
  - `HAR`: 하네스(규칙을 기계가 먼저 확인하게 만든 장치)
  - `PORTAL`: 포털 통신(WebSocket·REST)
  - `COLL`: Collector 전송(gRPC)
  - `PIPE`: 이벤트 파이프라인(WAL 보관·다시 보내기·Windows 이벤트 로그)
  - `HEALTH`: 상태 판정·지표·운영 명령
  - `LOG`: 로그 보관·압축·정리
- 상태: 스펙은 아래 순서로 상태가 바뀝니다.

  | 상태 | 뜻 |
  | --- | --- |
  | `draft` | 작성 중 |
  | `approved` | 사람이 승인함 |
  | `implemented` | 게이트와 리뷰를 통과함 |
  | `superseded` | 다른 스펙으로 대체됨(대체 스펙 링크를 적음) |

- 테스트 연결: 테스트는 `approved`·`implemented` 스펙의 시나리오만 가리킵니다. C#은 `[Trait("Scenario", "LDAP-014/S-01")]`, C++는 `// Scenario: LDAP-014/S-01`, PowerShell은 `# Scenario: HAR-001/S-01`로 표시합니다. `@manual` 시나리오(사람이 직접 시험하는 시나리오)는 `docs/e2e-test-scenario.md`에 같은 ID로 둡니다.
- 연결 검사: 이 연결이 끊기면 `tools/check-spec-trace.ps1`(게이트 `spec-trace`)이 실패합니다. 게이트는 통과해야 다음 단계로 갈 수 있는 자동 검사입니다.
- 새 스펙: `_template/`을 복사해 시작합니다(`_`로 시작하는 폴더는 검사 대상이 아닙니다).

아래 표는 지금까지의 스펙 목록입니다. "관련 기준 문서" 칸은 그 스펙이 다루는 동작을 설명하는 문서입니다. 표의 C ABI는 `purplex-rules.dll`이 내보내는 C 함수를 컴파일된 프로그램끼리 부를 때 지키는 약속이고, P/Invoke는 C# 코드에서 네이티브 DLL 함수를 부르는 .NET 기능입니다. WAL(Write-Ahead Log)은 보내지 못한 이벤트를 디스크에 차례로 덧붙여 두는 파일입니다. 다른 모르는 말은 [용어집](../glossary.md)에 있습니다.

| ID | 제목 | 상태 | 관련 기준 문서 |
| --- | --- | --- | --- |
| [AGT-001](AGT-001-phase0-skeleton/spec.md) | Phase 0 기반과 뼈대 (모듈 골격, purplex-rules C ABI·P/Invoke, 설정·로그·실행 형태, 빌드 스크립트) | implemented | PRD 4.1·4.2, 5.3.8, 5.8~5.10, 16.2·16.4; `docs/dev/build.md`, `docs/operations.md`, (신설) `docs/dev/rules-abi.md` |
| [AGT-002](AGT-002-group-sid-refresh/spec.md) | 그룹 SID 다시 조회와 조회 실패 재시도 (Phase 8b: 주기적 다시 조회, 기억한 SID 유지, 실패 원인별 재시도, 경고 사유, 설정 키 `SidRefreshIntervalSec`) | implemented | PRD FR-RULE-34·34a·34b, D-54; PORTAL-004, LDAP-001, `docs/operations.md` |
| [HAR-001](HAR-001-architecture-tests/spec.md) | C# 아키텍처 테스트 A1~A12 정의 (검사 대상 찾기, 규칙별 판정·키·예외, KnownDebt 형식과 부채 0 고정) | implemented | `docs/harness-guide.md` 8.3·13.4·14.1, `purplex-agent/AGENTS.md`, `tools/fault-injection.ps1` |
| [INS-001](INS-001-msi-build/spec.md) | MSI 빌드 (`build-msi.cmd` 실행기, `install/build.ps1` 7단계, 파일 복사 전용 WiX 패키지, clean-room·영향 영역 게이트 연결) | implemented | PRD 5.10(FR-INSTALL-01·02·06·09·10), 14장; `docs/dev/build.md`, AGT-001 3.6·4.6, `docs/harness-guide.md` 8.5 |
| [INS-002](INS-002-install-setup/spec.md) | 설치 때 하는 일 (Phase 8a: 속성 9개, `setup` 명령, override 설정·DPAPI 토큰·빈 규칙·예시 규칙 19개, `C:\Symbols` 권한, 서비스 등록, 재부팅 억제) | implemented | PRD FR-INSTALL-01~05·07·12, FR-RULE-22; `docs/operations.md` |
| [INS-003](INS-003-uninstall-upgrade/spec.md) | 제거·업그레이드·이전 입력값 (Phase 8b: `uninstall` prepare·cancel·cleanup, 제거 표시 파일과 unregister, LDAP DLL 빼기 30초, 필터 모두 지우기, `KEEP_DATA`, 설치 입력값 레지스트리 7개, 서비스 환경 값을 setup이 씀, 서비스 멈춤 기다림, 설치 화면 없음) | implemented | PRD FR-INSTALL-03·07·08·09, FR-LDAP-17·18, 5.11·8장; INS-002, `docs/operations.md` |
| [INS-004](INS-004-signing-release/spec.md) | 코드 서명·버전 리소스·출시 점검 (Phase 8c: `build.ps1` 6·8단계 signtool 서명·확인, 서명 인수 4개와 비밀번호 환경 변수·가리기, 네이티브 DLL 버전 리소스, 5단계 버전 검사, 출시 태그 확인, 재부팅 5회·WDAC 수동 시험) | implemented | PRD FR-INSTALL-09~12, NFR-04·05, 10장 9항; INS-001, `docs/dev/build.md` |
| [INS-005](INS-005-install-screens/spec.md) | 설치 화면 (WixUI 흐름에서 폴더 선택 화면은 뺌, 서버 연결·TLS·고급·기존 설치 화면, 지난번 값 미리 채우기, 체크 값 1/0 전달, 설치 폴더 고정) | implemented | PRD FR-INSTALL-02·03·07, D-50; INS-001~003, `docs/operations.md` |
| [RULE-001](RULE-001-rule-document/spec.md) | 규칙 문서 해석·검증·정규화 (엄격 JSON 읽기, 5단계 검증·오류 문구, `"*"`·빈 문자열 규칙, 정규화 바이트·FNV-1a 해시, SID 표 반영, DLL 재읽기, C ABI 확장, `contracts/rules/` fixture) | implemented | PRD 5.3.2~5.3.5·5.3.8, A.2~A.9, 부록 B, D-11·D-13·D-14·D-22~D-25; `docs/dev/rule-format.md`, `docs/dev/rules-abi.md`, `contracts/rules/README.md` |
| [RULE-002](RULE-002-rule-evaluation/spec.md) | 규칙 판정 엔진 (정책 컴파일, LDAP·RPC 판정 ABI, 허용 우선·면제·Overrode·audit, IP 숫자 비교, 검색 조건식 포함 비교, 힙 할당 없는 판정, 성능) | implemented | PRD 5.3.3·5.3.4·5.3.6·5.3.7, A.4·A.5, FR-RULE-23~26·33~35, FR-COLLECT-08, D-1·D-24·D-26; `docs/dev/rule-semantics.md`, `docs/dev/rules-abi.md` |
| [LDAP-001](LDAP-001-ldap-channels/spec.md) | LDAP 통로와 계약 (Phase 2a: 공유 메모리 머리말, 이벤트 줄, 후킹 설정 문서 ABI, 에이전트 쓰기·수신, producer/consumer와 메모리 큐) | implemented | PRD 0.5·5.1·5.6·7장, 부록 A.10, `docs/dev/rules-abi.md` |
| [HAR-002](HAR-002-test-tiers/spec.md) | 테스트 등급 unit·integration·functional (프로젝트·라벨 나누기, `tools/run-integration-tests.ps1`, 전용 설정, md 결과) | implemented | `docs/harness-guide.md`, PRD 9.1 |
| [LDAP-002](LDAP-002-ldap-injection/spec.md) | 함수 주소 확보와 LSASS 주입 (Phase 2b: 함수 위치, 주입과 재시도, 크래시 반복 방지, 시작 경로 연결) | approved | `docs/purplex-agent-prd.md` FR-LDAP-01~06, D-30~D-33 |
| [LDAP-003](LDAP-003-ldap-hooks/spec.md) | LDAP 후킹과 실제 서버 확인 (Phase 2c: DLL 실행 경로, 요청 판정·차단, 규칙 교체, 이벤트 전송, 제거. 2026-12-10: 첫 문서 대기 10초, 빈 규칙 문서로 후킹 시작) | approved | PRD FR-LDAP-08~18, LDAP-001·LDAP-002 |
| [LDAP-004](LDAP-004-ldap-safety-decisions/spec.md) | LDAP 안전 방향 결정 반영 (Phase 2 리뷰 후속: 입력 상한 초과 차단, RunAsPPL 주입 건너뛰기, 후킹 묶음 문장, 이름 캐시 만료·내보내기, 후킹 풀기와 DLL 내리기, 누적 수 보고 `dll_counters`) | implemented | PRD 0.8·5.11·7장, FR-LDAP-10·13·15·16·17, LDAP-001·LDAP-002·LDAP-003 |
| [LDAP-007](LDAP-007-requester-identity/spec.md) | 요청자 식별 보강 (`users` 이름을 SID로도 정규화, 판정이 요청자 SID로 `users` 비교, LDAP DLL 콜백이 요청자 SID 제공, 주소 기록 없는 연결 요청 수 세기와 경고) | implemented(테스트 DC 수동 시험 대기) | PRD FR-LDAP-13, FR-RULE-34; RULE-001·002, LDAP-003·004, AGT-002 |
| [LDAP-008](LDAP-008-ldap-input-limit-settings/spec.md) | LDAP 입력 상한을 규칙 문서 설정으로 (`LdapRuleSet`의 `settings.inputLimits` 키 6개, 키별 허용 범위와 거부 문구, 기본값과 다른 항목만 정규화해 기존 해시 유지, 정책에서 상한을 읽는 C 함수, DLL이 규칙과 함께 적용, 설치 `ldap-rules.json`·예시 `b1-1.json`에 기본값) | approved | PRD FR-LDAP-16, D-42, FR-RULE-11, 5.3, A.2·A.4·A.10, B.1.1; LDAP-004, LDAP-003, RULE-001, INS-002, `docs/dev/rule-format.md`, `docs/dev/rules-abi.md`, `docs/operations.md` |
| [LDAP-009](LDAP-009-user-sid-only/spec.md) | 사용자 SID 전용 판정과 변환 실패 시 문서 전체 갱신 거부, 조회 실패 사유 | implemented | PRD FR-LDAP-13·FR-RULE-34c, LDAP-007, PORTAL-002·004 |
| [RPC-001](RPC-001-rpc-channels/spec.md) | RPC 통로와 계약 (Phase 3a: RPC 통로 프로필·읽기 주체 권한, 정규화 RpcRuleSet 공유 메모리, 바인딩 문자열 해석, RPC 이벤트 줄·번호, 파이프 여러 개와 연결 PID 확인, 되돌리지 않는 적용 보고, RPC 입력 로그 빈도 제한·글자 다듬기) | implemented | PRD FR-RPC-02·03·03a·07, FR-RULE-32·32a·32b, D-36·D-37, LDAP-001 |
| [RPC-002](RPC-002-rpc-injection/spec.md) | RPC 주입과 주입 가시성 (Phase 3b: 서비스 토큰 대상, 한 번 주입, 공용 LSASS 표시, 통로 준비·WMI·조사 연결, 다섯 분류, 확정 공백과 적용 보고 비교) | implemented(2026-11-17 개발 PC 검증·독립 리뷰 완료, 실제 DC 수동 시험 남음) | PRD FR-RPC-01·09·10·11, D-38, `docs/dev/rpc-injection.md`, LDAP-002 |
| [RPC-003](RPC-003-rpc-hooks/spec.md) | RPC 후킹과 실제 서버 확인 (Phase 3c: 공용 host 부품, LDAP과 같은 시작 순서(통로 열기·첫 규칙 적용 뒤 후킹, 첫 규칙이 25초 안에 없거나 거부되면 해제 보고 뒤 빠짐, 2026-12-10), rpcrt4 진입점 후킹, 호출 정보·토큰, 로컬 호출 처리, ACCESS_DENIED 차단, 파이프 서버 확인, DC 시험), LDAP-004 적용(입력 상한·걸기 울타리·dll_counters·규칙 DLL 미리 연결) | implemented | PRD FR-RPC-03·03a·07·08, 5.11, 9.2, LDAP-003 |
| [RPC-004](RPC-004-rpc-start-path/spec.md) | RPC 통로를 서비스 시작 경로에 잇기 (모드별 동작, RPC 안전 잠금, RPC 시작 경로와 `rpc-rules.json` 감시, LDAP·RPC 실패 격리, 멈춤 순서, 빈도 제한 없는 RPC 수신 생성 방법 제거. 주입과 조사 작업 연결은 RPC-002 3.7절) | implemented | PRD 0.5·5.9·5.11, FR-RULE-19, FR-RPC-02·07, FR-HEALTH-02, 16장; RPC-001·RPC-002·RPC-003·LDAP-002, `docs/operations.md` |
| [RPC-005](RPC-005-rpc-platform-filters/spec.md) | Windows 내장 RPC 필터 (Phase 4: 정규화 문서 → 필터 계획, 허용 우선 가중치 배치, 판정 필터와 기록 필터, opnum 판별과 규칙 빼기, 한 트랜잭션 적용·이전 필터 유지, 파일 상태별 결과, 보호 모드, `filters`·`filters remove` 명령) | implemented(통합·사람 시험 대기) | PRD FR-RPC-04·05·06·06a·06b, 5.3.5, FR-INSTALL-08·13, Q-13·Q-14, D-12; RULE-001, RPC-004 |
| [RPC-006](RPC-006-rpc-rule-target/spec.md) | RPC 규칙 파일 하나(`rpc-rules.json`)와 규칙별 `target`(`dll`·`platform`·`both`), `RpcPlatformFilterSet`·`RpcPlatformFiltersPath` 삭제 | implemented | RPC-005, RULE-001, PORTAL-002, INS-002, PRD 5.3·부록 A.5·B.3 |
| [RPC-007](RPC-007-rpc-sid-list/spec.md) | RPC 규칙의 `match.sid`를 문자열과 목록 둘 다로 받기(목록은 하나만 맞으면 됨, 빈 목록 거부, Windows 필터 규칙은 800개까지) | implemented | RULE-001, RULE-002, RPC-005, RPC-006, PRD 5.3·부록 A.5 |
| [RPC-008](RPC-008-rpc-opnum-list/spec.md) | RPC 규칙의 `match.opnum`을 정수와 목록 둘 다로 받기(목록은 하나만 맞으면 됨, 빈 목록 거부, Windows 필터는 opnum마다 하나, 256개까지) | implemented | RULE-001, RULE-002, RPC-005, RPC-007, PRD 5.3·부록 A.5 |
| [DIAG-001](DIAG-001-debug-mode/spec.md) | 규칙 파일의 `settings.debug`·`verbose`를 없애고 에이전트 로그 수준 `Debug`로 DLL 진단 기록을 켬 | implemented | RULE-001, LDAP-001, RPC-003, PRD FR-LOG-03 |
| [LDAP-005](LDAP-005-counter-report-interval/spec.md) | 누적 수 보고 주기 (`dll_counters` 기본 30초, 설정 키 `DllCounterReportIntervalSec` 1~3600, 공유 메모리 머리말 +24로 LDAP·RPC DLL에 전달, 예시 hex 갱신) | implemented | LDAP-004 BR-26~28, RPC-003 BR-72, LDAP-001 4.1절·BR-92, RPC-001, `docs/operations.md` 설정 표, PRD 5.9 |
| [PORTAL-001](PORTAL-001-portal-connection/spec.md) | 포털 연결·인증·봉투 (Phase 5a: 설정 키 8개, DPAPI 토큰, wss 인증서 검증, 지터 재연결, 봉투·메시지 14종, register·heartbeat·health·종료 상태, 숫자 세기) | implemented | PRD FR-PORTAL-01~06·14, FR-PIPE-11, FR-HEALTH-02, D-46; `docs/operations.md` "포털 연결" |
| [PORTAL-002](PORTAL-002-portal-rules/spec.md) | 포털 규칙 배포와 조회 (Phase 5b: push·pull, 응답 문구, DLL 보고 기다림과 되돌림, `ruleUpdated`, 시작 때 REST 미리 받기) | implemented | PRD FR-PORTAL-07~10·12, FR-LDAP-09a; `docs/operations.md` "포털에서 규칙 배포와 조회" |
| [PORTAL-003](PORTAL-003-portal-logs/spec.md) | 포털 로그 제어와 Collector 목록 (Phase 5c: 수준 바꾸기, 실시간 로그, 파일 목록·내려받기, Collector 목록 REST) | implemented | PRD FR-PORTAL-11·13, FR-LOG-01; `docs/operations.md` "포털에서 하는 로그 일" |
| [COLL-001](COLL-001-collector-transport/spec.md) | Collector 전송 (Phase 6a: gRPC 규격 파일, 맞은 규칙 JSON 없애기, 라운드 로빈·다음 노드로 넘기기, mTLS, 목록 다시 묻기) | implemented | PRD FR-COLLECT-01~12; `contracts/collector-grpc/` |
| [PIPE-001](PIPE-001-event-durability/spec.md) | 이벤트 보관과 다시 보내기 (Phase 6b: 실패분만 WAL, 직접 만든 세그먼트 형식, 새 이벤트와 동시에 다시 보내기, 디스크 상한, 종료 때 큐 보관, Windows 이벤트 로그) | implemented | PRD FR-PIPE-05~13, FR-COLLECT-10, NFR-02; `contracts/event-wal/`, `docs/operations.md` |
| [HEALTH-001](HEALTH-001-health-status/spec.md) | 상태 판정과 운영 명령 (Phase 7a: 30초 판정과 빠진 사유 6개, 상태 파일 `agent-status.json`, 루프백 Prometheus 지표, `status`·`offsets` 명령) | implemented | PRD FR-HEALTH-01~06, FR-PIPE-04, FR-INSTALL-13, D-41; `contracts/agent-health/`, `docs/operations.md` |
| [LOG-001](LOG-001-log-retention/spec.md) | 로그 보관·압축·정리 (Phase 7b: 보관·압축 기간 키, 날짜 이름 기준 나이, gzip 임시 파일과 이름 바꾸기, 드라이브 사용률 기준 적극 정리, `sent-logs` 정리, 한 시간 주기) | implemented | PRD FR-LOG-01~06, FR-COLLECT-12, 5.9; `docs/operations.md` |
| [PORTAL-004](PORTAL-004-apply-status-report/spec.md) | 주입·적용 상태 보고 보강 (Phase 8b: LDAP 응답 없음의 다시 쓰기 3번과 되돌림, 상태 값 `warn`, 조회의 `notInjectedReason`과 `ruleUpdated` 조건, 되돌린 실패의 저장, RPC 주입할 수 없는 프로세스의 경고 로그, RPC 다시 주입 3번) | implemented | PRD FR-RULE-32c, FR-PORTAL-08·09·09a, FR-RPC-01a, FR-HEALTH-01, 16.5, D-52·D-53; PORTAL-002, LDAP-001, RPC-002, HEALTH-001, `contracts/portal-ws/`, `contracts/agent-health/` |
| [PORTAL-005](PORTAL-005-event-loss-hour/spec.md) | DLL·에이전트 이벤트 유실의 10초 집계와 failedCountHour, 포털 events 필드 이름 변경 | implemented | PRD FR-PORTAL-05·06, FR-HEALTH-03; PORTAL-001 |
