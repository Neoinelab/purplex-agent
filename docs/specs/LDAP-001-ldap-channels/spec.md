# LDAP-001 LDAP 통로와 계약 (Phase 2a)

상태: implemented

**쉽게 말하면**: 이 스펙은 에이전트와 LSASS 안의 `purplex-ldap.dll`이 주고받을 통로를 먼저 만듭니다. 주입과 후킹은 위험해서 실제 서버가 있어야 시험할 수 있습니다. 그래서 그 전에 개발 PC의 자동 테스트만으로 끝나는 부분을 떼어 냈습니다. 규칙은 공유 메모리로 내려가고, 이벤트와 적용 보고는 named pipe로 올라옵니다. 이 스펙이 구현되면 두 통로의 바이트 형식, 양쪽 코드, 규칙 파일 처리, 적용 실패 때의 되돌리기, 이벤트를 메모리 큐에 넣고 꺼내 Collector 창구로 넘기는 일까지 준비됩니다. LSASS에는 아직 아무것도 들어가지 않습니다.

- 배경: PRD 16장 Phase 2를 사용자 결정 9번에 따라 2a(통로·계약), 2b(주소 확보·주입), 2c(후킹·DC 시험)로 나눕니다. 이 스펙은 2a입니다. 사용자 결정 12개와 테스트 등급은 `artifacts/00-input.md`에 있습니다.
- 관련 기준 문서: `docs/purplex-agent-prd.md`(0.5절, FR-LDAP-05~16, FR-RULE-17~20·30~34, FR-PIPE-01~05·12, 5.9절, 5.11절, 7장, 9.1절, 부록 A.10, D-27~D-35), `docs/dev/rules-abi.md`, `docs/dev/native-rules.md`, `docs/operations.md`, `contracts/README.md`, RULE-001 스펙(정규화 바이트 형식), RULE-002 스펙(정책 해시), HAR-002 스펙(테스트 등급).

## 1. 목표 / 범위 밖

### 목표

1. `purplex-hostkit/core`에 공유 메모리 머리말·이중 버퍼 형식, 상한 있는 이벤트 큐, 이벤트 번호·시각 찍기, 재시도 간격 계산, `fault_barrier`를 순수 코드로 만듭니다.
2. `purplex-ldap/core`에 LDAP 이벤트 줄과 관리 이벤트 줄을 만드는 코드를 둡니다.
3. `purplex-rules`에 `LdapHookConfig`(부록 A.10)를 만들고 해석하는 C ABI를 더합니다.
4. 에이전트에 규칙 공유 메모리 쓰기, 이벤트 파이프 서버, 규칙 파일 저장·감시, 그룹 이름을 SID로 바꾸는 OS 어댑터를 만듭니다.
5. 에이전트에 적용 보고 처리와 되돌리기, 시작 때 규칙 고르기, `rule-apply-history.json`, `recent-events.jsonl`을 만듭니다.
6. 에이전트에 producer(파이프 → 메모리 큐)와 consumer(메모리 큐 → Collector 전송 창구)를 만듭니다. 전송 창구는 인터페이스만 둡니다.
7. `contracts/`에 양쪽 테스트가 함께 읽는 예시 파일을 둡니다.

### 범위 밖

| 항목 | 맡는 곳 | 이유 |
| --- | --- | --- |
| 함수 주소 확보, 심볼 조회, `SymbolSearchPath` | 2b(`LDAP-002`) | 사용자 결정 7, 9 |
| `Purplex.Agent.Injection`과 LSASS 주입, 주입 재시도(총 3번, 5초 간격) | 2b | 사용자 결정 3, 5 |
| 크래시 반복 방지(디스크 표시, 10분 안정, 3번 연속이면 건너뜀) | 2b | 사용자 결정 1 |
| `protection_added` 30초 대기, FR-LDAP-06의 30초 인라인 대기 | 2b | 사용자 결정 3. 10초 재연결 루프는 이 스펙이 만듭니다(BR-47) |
| `AgentLifecycleService`에서 규칙·파이프 시작 경로 연결 | 2b | 함수 주소 없이는 문서를 만들 수 없습니다(BR-94, Q12) |
| `AgentRuntimeStatus`의 처리 수·차단 수 세기(BR-85) | 2b | 2a의 실제 구현은 두 값을 세지 않아 늘 0입니다. S-68은 대역으로 첨부만 확인합니다. 2b가 놓치면 `protection_removed`가 처리 0, 차단 0으로 나갑니다 |
| `IPipeServerObserver`의 실제 구현과 주기 타이머 연결 | 2b | 2a는 구성 요소만 만듭니다(BR-94). 파이프의 줄과 연결 상태를 이벤트 경로에 넘기는 코드, 규칙 변경 확인과 시간 초과 확인을 주기적으로 부르는 코드는 시작 경로와 함께 만듭니다 |
| 시작 때 `RuleFileBaseline`의 기준 바이트를 어떻게 얻을지 | 2b | 시작 때 고른 결과에는 파일 바이트가 없습니다. 파일을 다시 읽으면 그 사이에 파일이 바뀔 수 있어서, 시작 경로를 설계할 때 정합니다 |
| 시작 때 거부한 규칙 오류를 경고 로그에 남기기(FR-LOG-06) | 2b | `StartupRuleSelector`는 오류 목록을 돌려주지 않습니다. 시작 경로를 연결하기 전에 결과에 오류 목록을 더하거나 로그를 받게 해야 합니다 |
| 되돌림 쓰기 실패를 로그에 남기기(BR-71) | 2b | 사유가 이미 있으면 지금은 로그 없이 끝납니다. `EventProducer`도 처리 결과를 버립니다. 이벤트 경로를 연결할 때 함께 고칩니다 |
| 쓰기 실패 경고가 정확히 한 번 남는지 시험하기 | 2b | 경고 줄을 지워도 지금 시험은 통과합니다. S-94의 Then과 시험을 더합니다 |
| 빈 규칙 문서를 함수 위치가 아닌 이유로 만들지 못한 경우, 함수 위치 결과가 호출 사이에 바뀌는 경우 | 2b | BR-58에 규칙이 없습니다. 실제 함수 위치 구현과 함께 정합니다 |
| Detours 후킹, hook 본문, DLL의 수신 스레드·전송 스레드 | 2c(`LDAP-003`) | `host/` 코드는 실제 서버에서만 시험합니다 |
| DLL의 25초 대기와 `purplex-rules.dll` 지연 로드 | 2c | 사용자 결정 3, 4 |
| 제거 신호 `Global\PurplexLdapUnload`, 표시 파일 | 2c | 사용자 결정 8 |
| 테스트 DC 시험(2022, 2016), `symsrv.dll` 복사 | 2c | 사용자 결정 10, 11 |
| 후킹 경로의 힙 할당이 5절의 "잠금을 쓰지 않습니다"에 드는지 판단 | 2c | 이벤트 큐 자체는 잠금이 없습니다. 하지만 큐 넣기와 줄 만들기가 쓰는 힙의 내부 잠금까지 없다고 말할 수는 없습니다. 후킹 코드를 쓰기 전에 정합니다 |
| AD 정보 보강(FR-PIPE-05의 ⑤), WAL, 실제 gRPC 전송 | Phase 6 | 사용자 결정 6, D-34 |
| 포털 배포 입구, 포털 알림, `ruleUpdated`를 응답에 싣기 | Phase 5 | 판단 코드만 이 스펙이 만듭니다(BR-75, Q13) |
| RPC 공유 메모리, RPC 파이프, `rpc-rules.json` 감시 | Phase 3 | 어댑터는 이름과 권한을 인자로 받아 재사용할 수 있게 둡니다(BR-14) |
| Windows 이벤트 로그 출력(FR-PIPE-13) | Phase 6 | 처리 단계 ⑥의 일부지만 `WriteToEventLog`와 함께 다룹니다 |
| functional 등급 테스트 | Collector·포털이 생긴 뒤 | 사용자 지시. 이 스펙에는 `@functional` 시나리오가 없습니다 |

## 2. 용어

- **칸**: 공유 메모리 안의 문서 자리입니다. 두 칸을 번갈아 쓰기 때문에 이중 버퍼라고 부릅니다. DLL이 한 칸을 읽는 동안 에이전트는 다른 칸에 씁니다.
- **일련번호**: 에이전트가 문서를 쓸 때마다 1씩 늘리는 번호입니다. 0은 "아직 문서 없음"입니다.
- **머리말**: 공유 메모리 맨 앞의 고정 길이 영역입니다. 지금 어떤 문서가 유효한지 적습니다.
- **후킹 설정 문서**: `kind`가 `LdapHookConfig`인 JSON 문서입니다. 함수 위치, 로그 경로, 정규화된 규칙을 담습니다. 공유 메모리에 올라가는 것은 이 문서입니다.
- **규칙 묶음**: 후킹 설정 문서의 `ruleSet` 부분, 곧 정규화된 `LdapRuleSet` 문서입니다.
- **문서 해시**: 후킹 설정 문서 전체 바이트의 FNV-1a 64비트 해시입니다. 칸 정보에 적습니다.
- **규칙 묶음 해시**: 규칙 묶음 바이트의 해시입니다. 정규화 해시, RULE-002의 정책 해시와 같은 값입니다.
- **해시 글자**: 64비트 해시를 16자리 소문자 16진수로 쓴 글자입니다. 예: `00c1a2b3d4e5f607`.
- **NDJSON**: 한 줄에 JSON 객체 하나를 쓰는 형식입니다. 줄 끝은 `\n` 하나입니다.
- **관리 이벤트**: 요청이 아니라 DLL 상태를 알리는 이벤트입니다. `protection_added`, `protection_removed`, `config_updated`, `config_rejected`, `dll_counters`(LDAP-004에서 더함) 다섯입니다.
- **적용 보고**: 관리 이벤트 중 `config_updated`와 `config_rejected`입니다.
- **출처**: 문서를 쓰게 된 이유입니다. 시작, 운영자 편집, 포털 배포, 되돌림 넷 중 하나입니다.
- **마지막 적용 문서**: DLL이 적용했다고 보고해 확인된 가장 최근 후킹 설정 문서입니다. 에이전트가 메모리에 바이트로 들고 있습니다.
- **되돌림**: 적용되지 않은 문서 대신 이전 문서를 공유 메모리에 다시 쓰는 일입니다. 포털 배포면 규칙 파일도 되돌립니다.
- **통로 프로필**: 객체 이름, 쓰는 주체, 읽는 주체, 허용 소유자를 묶은 값입니다. 운영과 시험이 같은 코드를 다른 프로필로 씁니다.
- **먼저 있던 객체**: 에이전트가 만들기 전에 같은 이름으로 이미 있는 공유 메모리·이벤트·파이프입니다. 공격자가 미리 만들어 둘 수도 있습니다.
- **파이프 인스턴스**: 클라이언트 연결 하나를 받는 파이프의 서버 쪽 끝입니다. 같은 이름의 파이프에 인스턴스가 여럿 있을 수 있고, 이 스펙의 에이전트는 최대 1개로 만듭니다.
- **수신 버퍼**: 파이프 읽기와 처리 사이의 크기 정해진 버퍼입니다(`PipeEventBufferCapacity`).
- **메모리 큐**: 처리가 끝난 이벤트를 consumer가 가져갈 때까지 두는 큐입니다(`MaxQueueItems`).
- **전송 창구**: consumer가 이벤트를 넘기는 Core의 인터페이스입니다. 실제 Collector 전송은 Phase 6에서 이 자리에 끼웁니다.
- **등급**: 테스트를 언제 어떻게 돌리는지 나누는 단위입니다(HAR-002). 이 스펙은 unit과 integration을 씁니다.

## 3. 동작 규칙

### 3.1 공유 메모리 모양

에이전트가 쓰고 DLL이 읽습니다. 형식은 C#과 C++가 따로 구현하므로 바이트까지 정합니다.

- BR-1: 공유 메모리 하나는 머리말 128바이트와 문서 칸 2개로 이루어집니다. 바이트 배치는 4.1절의 표와 같습니다. 전체 크기는 2,097,280바이트입니다.
- BR-2: 머리말의 일련번호가 어떤 칸이 유효한지 정합니다. 현재 칸은 일련번호를 2로 나눈 나머지입니다. 별도의 "현재 칸 번호" 필드는 두지 않습니다. 두 값이 어긋나는 상태를 아예 만들지 않기 위해서입니다(Q1).
  - 예: 일련번호 1이면 칸 1, 일련번호 2이면 칸 0입니다.
- BR-3: 칸마다 칸 정보가 있습니다. 칸 정보에는 일련번호, 문서 길이, 문서 해시, 확인 주기, 이벤트 큐 줄 상한을 적습니다. 문서와 이 값들이 함께 바뀌어야 하므로 머리말이 아니라 칸 쪽에 둡니다(Q3).
- BR-4: 네이티브의 형식 정의는 `purplex-hostkit/core/shared_rule_header.*` 한 곳에만 둡니다. 에이전트는 같은 표를 C#으로 구현하고, 양쪽이 4.5절의 같은 예시 파일로 맞는지 확인합니다.

### 3.2 공유 메모리 쓰기

- BR-5: 에이전트는 문서 하나를 아래 순서로 씁니다(Q2).
  1. 다음 일련번호를 `현재 일련번호 + 1`로 정합니다.
  2. 그 번호의 칸에 문서 바이트를 씁니다.
  3. 그 칸의 칸 정보를 씁니다.
  4. 머리말의 보고 주기(+24)를 씁니다(LDAP-005 BR-6).
  5. 머리말의 일련번호를 한 번에 통째로 씁니다. 이 순간 문서가 공개됩니다.
  6. 변경 알림을 켭니다.
- BR-6: 2~3단계에서 쓰기가 실패하거나 에이전트가 죽어도 머리말은 그대로입니다. 그래서 DLL은 이전 문서를 계속 읽습니다. 다음 쓰기는 같은 칸을 처음부터 다시 씁니다.
  - 5단계의 알림만 실패하면 쓰기는 성공입니다. 4단계에서 문서가 이미 공개됐고, 알림을 놓쳐도 DLL의 확인 주기가 문서를 받아 주기 때문입니다(S-79).
  - 이때 에이전트는 성공 결과에 경고 `변경 알림을 켜지 못했습니다 (오류 <코드>)`를 담아 돌려줍니다. 쓰기가 성공했으므로 이 문서는 대기 문서가 됩니다(BR-65). 문서를 올린 쪽은 이 경고를 경고 로그에 남깁니다.
- BR-7: 문서가 1,048,576바이트를 넘으면 에이전트는 쓰지 않고 오류를 돌려줍니다. 문구는 `후킹 설정 문서: 크기가 상한 1048576바이트를 넘었습니다 (<n>바이트)`입니다. 일련번호는 바뀌지 않습니다.
- BR-8: 에이전트가 다시 시작해 기존 객체를 열면 머리말을 읽어 일련번호를 이어 갑니다. 일련번호가 5였다면 다음 쓰기는 6입니다. 처음 만든 객체는 머리말이 모두 0이므로 식별자, 형식 버전, 칸 크기를 적고 일련번호 0에서 시작합니다. 머리말이 모두 0이 아닌데 식별자, 형식 버전, 칸 크기 중 하나라도 다르면 쓰지 않고 BR-17의 오류를 돌려줍니다.
- BR-9: 에이전트 안에서 쓰기는 한 번에 하나만 일어납니다. 쓰기가 겹치면 뒤의 쓰기는 앞의 쓰기가 끝날 때까지 기다립니다. 두 쓰기가 같은 칸을 동시에 건드리면 문서가 찢어지기 때문입니다.

### 3.3 공유 메모리 읽기

읽기는 `purplex-hostkit/core`의 순수 코드입니다. 메모리 구간을 인자로 받으므로 Win32 없이 테스트합니다. 2c의 DLL 수신 스레드가 이 코드를 부릅니다.

- BR-10: 읽는 쪽은 아래 순서로 읽습니다.
  1. 일련번호를 한 번에 통째로 읽습니다. 0이면 결과는 "문서 없음"입니다.
  2. 호출자가 넘긴 마지막 일련번호와 같으면 결과는 "바뀜 없음"입니다.
  3. 식별자, 형식 버전, 칸 크기를 확인합니다.
  4. 칸 정보의 일련번호가 머리말과 같은지, 길이가 1~1,048,576인지, 확인 주기가 1 이상인지 확인합니다.
  5. 문서를 호출자의 버퍼로 복사합니다.
  6. 일련번호를 다시 읽습니다. 복사가 끝난 뒤에 읽어야 하므로 재확인이 복사보다 앞당겨지지 않게 메모리 순서를 지킵니다. 값이 달라졌으면 1단계부터 다시 합니다.
  7. 복사한 바이트의 해시가 칸 정보의 해시와 같은지 확인합니다.
- BR-11: 3, 4, 7단계에서 틀리면 결과는 "거부"이고 이유 문구는 아래와 같습니다. 2c의 DLL은 이 문구를 `config_rejected`의 `Reason`에 그대로 싣습니다.

  | 틀린 곳 | 문구 |
  | --- | --- |
  | 식별자, 형식 버전, 칸 크기 | `공유 메모리 형식이 다릅니다 (식별자 또는 버전)` |
  | 칸 정보의 일련번호, 확인 주기 | `공유 메모리 칸 정보가 머리말과 다릅니다` |
  | 문서 길이 | `문서 길이가 범위를 벗어났습니다 (<n>바이트)` |
  | 문서 해시 | `문서 해시가 머리말과 다릅니다` |

- BR-11a: 3, 4단계에서 틀렸을 때 읽는 쪽은 거부를 돌려주기 전에 일련번호를 한 번 더 읽습니다. 값이 달라졌으면 거부가 아니라 6단계의 재시도로 처리합니다. 쓰기가 두 번 앞서가면 읽던 칸의 칸 정보가 덮어써지는 중일 수 있어서, 멀쩡한 문서를 거부로 알리면 안 되기 때문입니다. 일련번호가 그대로면 진짜 오류이므로 거부합니다.
- BR-12: 6단계의 재시도는 한 호출에서 3번까지입니다. 첫 시도를 포함해 3번 모두 일련번호가 바뀌면 결과는 "다음 주기"입니다. 이것은 거부가 아닙니다. 읽는 쪽은 이전 규칙을 쓰면서 다음 주기에 다시 읽습니다.
- BR-13: 일련번호가 0이면 확인 주기를 읽을 곳이 없습니다. 그동안 2c의 DLL은 1초 주기로 확인합니다. 이 값은 2c가 시험합니다.

### 3.4 권한과 먼저 있던 객체

공유 메모리는 LSASS 안의 판정 규칙을 정합니다. 그래서 쓰는 주체를 SYSTEM으로 제한하고, 누가 미리 만들어 둔 객체에는 절대 쓰지 않습니다.

- BR-14: 공유 메모리, 변경 알림, 이벤트 파이프를 여는 어댑터는 이름과 권한을 통로 프로필로 받습니다. 운영 프로필은 BR-15의 값입니다. 시험 프로필은 이름 앞머리와 허용 주체를 바꾼 것입니다. RPC(Phase 3)는 프로필만 바꿔 같은 어댑터를 씁니다.
- BR-15: LDAP 운영 프로필은 아래와 같습니다. 표의 DACL(Discretionary Access Control List)은 Windows 객체에 "누가 무엇을 할 수 있는지"를 적어 둔 권한 목록입니다. ACE(Access Control Entry)는 그 목록의 한 줄입니다. "상속을 끊은"은 상위 객체의 권한을 물려받지 않는다는 뜻입니다.

  | 객체 | 이름 | 권한 |
  | --- | --- | --- |
  | 공유 메모리 | `Global\PurplexLdapRules` | 상속을 끊은 DACL, ACE 하나: SYSTEM 전체 권한 |
  | 변경 알림 | `Global\PurplexLdapRulesChanged` | 같음. 자동 리셋, 처음에는 꺼짐 |
  | 이벤트 파이프 | `\\.\pipe\PurplexLdapEvents` | 같음 |

  NULL DACL은 어떤 경우에도 쓰지 않습니다(NFR-04, D-18). NULL DACL은 권한 목록 자체가 없는 상태이고, Windows는 이때 누구에게나 전체 권한을 줍니다. DLL은 LSASS 안에서 SYSTEM으로 돌기 때문에 이 권한으로 충분합니다.
- BR-16: 공유 메모리나 변경 알림이 이미 있으면 에이전트는 아래를 모두 확인한 뒤에만 씁니다. 하나라도 다르면 객체를 닫고 쓰지 않습니다.
  - 소유자가 프로필의 허용 소유자입니다. 운영은 SYSTEM 또는 Administrators입니다. LOCAL SERVICE와 NETWORK SERVICE도 `Global\` 객체를 만들 수 있기 때문에 소유자를 봐야 합니다.
  - DACL(객체의 권한 목록)이 프로필과 같습니다. 곧 상속이 끊겨 있고, ACE(목록의 한 줄)가 프로필의 계정마다 전체 권한 허용 하나씩만 있어야 합니다.
  - 공유 메모리면 크기가 2,097,280바이트 이상입니다.
- BR-17: 객체를 쓸 수 없으면 에이전트는 오류를 돌려줍니다. 문구는 아래와 같습니다. 상태 사유는 이 문구 앞에 `LDAP rules not applied by hook: `를 붙입니다.

  | 경우 | 문구 |
  | --- | --- |
  | 소유자가 다름 | `객체 소유자가 허용되지 않습니다 (<이름>)` |
  | DACL이 다름 | `객체 권한이 기대와 다릅니다 (<이름>)` |
  | 크기가 작음 | `공유 메모리 크기가 작습니다 (<이름>)` |
  | 머리말이 다름 | `공유 메모리 형식이 다릅니다 (<이름>)` |
  | OS 호출 실패 | `객체를 열지 못했습니다 (<이름>, 오류 <코드>)` |

  에이전트는 공유 메모리에 쓰지 못하면 적용 실패 사유 자리(`RulesNotApplied`)에 이 상태 사유를 켭니다. 그래서 운영자는 로그를 뒤지지 않아도 새 규칙이 내려가지 않았다는 것을 알 수 있습니다.
  - 예: 공격자가 `Global\PurplexLdapRules`를 먼저 만들어 소유자가 다르면, 사유는 `LDAP rules not applied by hook: 객체 소유자가 허용되지 않습니다 (Global\PurplexLdapRules)`입니다.
  - 이 사유는 다음 새 문서(출처가 되돌림이 아닌 문서)가 확인되면 사라집니다(BR-74).
  - 출처가 되돌림인 문서의 쓰기 실패는 기존 사유를 덮어쓰지 않습니다. 운영자가 요청한 문서가 왜 적용되지 않았는지를 남겨야 하기 때문입니다.
- BR-18: 이 스펙의 어댑터는 Windows API를 P/Invoke로 부르거나 .NET 내장 기능을 씁니다. 새 NuGet 패키지는 더하지 않습니다.

### 3.5 후킹 설정 문서

- BR-19: 후킹 설정 문서의 바이트는 아래 모양입니다. 키 순서는 고정이고, 공백과 끝 줄바꿈이 없습니다. 문자열 표기는 RULE-001 4.3절과 같습니다.

  ```text
  {"apiVersion":"purplex/v1","kind":"LdapHookConfig","logPath":<문자열>,"offsets":{<16개 키>},"ruleSet":<규칙 묶음 바이트>}
  ```

  `offsets`의 키 순서는 부록 A.10과 같습니다: `addRequest`, `delRequest`, `modifyRequest`, `modifyDNRequest`, `compareRequest`, `searchRequest`, `searchRequestVersion`, `extendedRequest`, `extendedRequestVersion`, `init`, `cleanup`, `setSecurityContextAtts`, `getUserNameA`, `getUserSIDFromCurrentToken`, `impersonateAnyClient`, `unImpersonateAnyClient`.
- BR-20: `ruleSet` 자리에는 정규화된 규칙 문서 바이트를 **한 바이트도 바꾸지 않고** 끼워 넣습니다. JSON으로 읽었다가 다시 쓰지 않습니다. 그래서 DLL이 잘라 낸 구간의 해시는 에이전트의 정규화 해시와 같고, 그 구간을 정책으로 컴파일한 해시와도 같습니다. 세 값이 모두 규칙 묶음 해시입니다.
- BR-21: 문서를 만드는 함수는 아래를 확인합니다. 틀리면 문서를 만들지 않고 오류 목록을 돌려줍니다. 문구는 4.3절입니다.
  - 규칙 묶음이 RULE-001의 재읽기(kind `LdapRuleSet`)를 통과합니다.
  - 함수 위치 14개가 1~4294967295입니다.
  - `searchRequestVersion`이 1 또는 2이고, `extendedRequestVersion`이 4 또는 5입니다.
  - `logPath`가 비어 있지 않고 올바른 UTF-8입니다.
  - 완성된 문서가 1,048,576바이트 이하입니다.
- BR-22: 문서를 해석하는 함수는 먼저 엄격한 JSON 규칙(RULE-001 3.2절)으로 읽습니다. 그다음 머리 키와 16개 키를 확인합니다. 마지막으로 읽은 값으로 문서를 다시 만들어 바이트를 비교합니다. 다르면 `문서: 정규화 문서가 아닙니다 (offset <n>에서 다름)`로 거부합니다. 규칙 내용의 해석은 이 함수가 아니라 `purplex_rules_policy_compile`이 맡습니다.
- BR-23: 에이전트는 규칙 파일 바이트를 아래 순서로 후킹 설정 문서로 바꿉니다.
  1. RULE-001의 검증을 합니다.
  2. BR-63의 OS 조회로 SID 표를 만듭니다.
  3. RULE-001의 정규화로 규칙 묶음을 얻습니다.
  4. 함수 위치를 Core 포트에서 받습니다. 2a에서 이 포트의 구현은 테스트용 Fake뿐이고, 실제 구현은 2b가 합니다. 포트가 실패하면 오류 문구는 `함수 위치를 구하지 못했습니다`입니다.
  5. `logPath`는 `<ProgramData>\ldap-hook.log`입니다. 기본값은 `C:\ProgramData\PurpleXAgent\ldap-hook.log`입니다.
  6. BR-21의 함수로 문서를 만듭니다.
  1~3단계가 실패하면 에이전트는 4단계로 가지 않습니다. 그래서 함수 위치를 구하지 못하는 때에도 규칙 오류는 로그에 모두 남습니다(BR-55).
- BR-24: 3.5절의 어느 단계든 실패하면 에이전트는 공유 메모리에 쓰지 않습니다. DLL은 이전 문서를 계속 씁니다.

### 3.6 LDAP 이벤트 줄

이벤트 줄은 DLL이 만들고 에이전트가 읽습니다. 만드는 코드는 후킹 스레드에서 돌기 때문에 순수 코드로 둡니다.

- BR-25: 이벤트 하나는 UTF-8 JSON 객체 한 줄이고 끝에 `\n` 하나가 붙습니다. BOM은 쓰지 않습니다. 4.4절의 키를 **값이 없어도 모두, 정해진 순서로** 씁니다(Q6).
- BR-26: `RulesetHash`는 해시 글자입니다. 없으면 `""`입니다. 숫자로 쓰지 않는 이유는 53비트를 넘는 정수를 잃는 JSON 도구가 있기 때문입니다(Q5).
- BR-27: 문자열은 RULE-001 4.3절의 표기로 이스케이프합니다. 입력에 잘못된 UTF-8 바이트가 있으면 그 자리를 U+FFFD로 바꿉니다. 줄을 버리지 않습니다. 감사 기록을 남기는 편이 낫기 때문입니다.
- BR-28: `Attributes`가 1,024개까지면 줄을 만듭니다. 1,025개 이상이면 줄을 만들지 않고 "버림"으로 돌려줍니다(FR-LDAP-16).
- BR-29: 줄 하나의 상한은 줄바꿈을 포함해 4,194,304바이트(4 MiB)입니다. 넘으면 만드는 쪽은 줄을 버리고 유실 수를 셉니다(Q9).

### 3.7 관리 이벤트 줄

- BR-30: 관리 이벤트의 공통 키는 `Operation`, `User`(`"SYSTEM"`), `Action`(`"Allowed"`), `NativeEventId`, `Timestamp`입니다. 종류별 키와 순서는 4.4절의 표와 같습니다.
- BR-31: `config_updated`에는 해시를 **둘 다** 싣습니다(Q4).
  - `DocumentHash`: DLL이 칸 정보에서 읽은 문서 해시입니다. DLL이 어떤 문서를 읽었는지 알려 줍니다.
  - `RulesetHash`: DLL이 정책을 컴파일해 얻은 규칙 묶음 해시입니다. 두 파서가 어긋나면 이 값이 달라집니다.
- BR-32: `config_rejected`에는 `ConfigSequence`, `DocumentHash`, `Reason`만 싣습니다. 거부된 문서는 규칙 묶음 해시를 구하지 못할 수 있기 때문입니다.
- BR-33: 2c의 DLL은 첫 후킹 설정 문서에 대해서도 `protection_added` 바로 뒤에 `config_updated`를 보냅니다. 에이전트가 적용 확인을 한 가지 방법으로만 하게 하려는 약속입니다.

### 3.8 이벤트 큐, 번호, 재시도 (DLL 쪽 순수 코드)

- BR-34: 일반 줄의 상한은 줄 수와 바이트 두 가지입니다. 줄 수 상한은 칸 정보의 이벤트 큐 줄 상한(기본 65,536)이고, 바이트 상한은 67,108,864바이트(64MB)로 고정입니다. 먼저 닿는 쪽이 상한입니다. 넘으면 **새 줄을** 버리고 유실 수를 1 늘립니다.
- BR-35: 후킹 스레드의 넣기는 잠금을 쓰지 않습니다. 여러 스레드가 동시에 넣습니다. 줄 수와 바이트는 쪼개지지 않고 한 번에 끝나는 CPU 연산으로 예약합니다(FR-LDAP-14, Q7).
- BR-36: 전송 스레드는 줄을 보고(peek), 파이프 쓰기가 성공한 뒤에만 뺍니다(pop). 그래서 실패한 줄은 같은 내용으로 다시 보내집니다.
- BR-37: 관리 줄은 일반 줄과 따로 셉니다. 상한은 1,024줄입니다. 일반 줄이 가득 차도 관리 줄은 들어갑니다. 전송 스레드는 관리 줄을 먼저 보냅니다. 그렇지 않으면 이벤트가 많을 때 버려진 `config_updated` 때문에 정상 배포가 되돌려집니다(Q8).
- BR-38: 이벤트 번호(`NativeEventId`)는 DLL이 로드될 때마다 1부터 1씩 늘어납니다. 여러 스레드가 동시에 받아도 겹치지 않습니다. 시각(`Timestamp`)은 Unix 밀리초입니다. 둘 다 큐에 넣기 전에 찍으므로 재전송해도 값이 같습니다. 시각은 주입한 시계에서 읽습니다.
- BR-39: 재시도 간격은 100, 200, 400, 800, 1600, 3000, 3000… 밀리초입니다. 성공하면 100으로 돌아갑니다. 횟수 제한은 없습니다.
- BR-40: 3.8절의 코드는 Win32를 쓰지 않습니다. 실제 파이프 쓰기와 잠들기는 2c의 `host/` 코드가 합니다.

### 3.9 `fault_barrier`

`fault_barrier`는 후킹 함수 안의 오류가 LSASS를 죽이지 않게 막는 코드입니다. 파일은 `purplex-hostkit/core/fault_barrier.h`입니다.

- BR-41: `fault_barrier`는 FR-LDAP-15의 네 규칙을 따릅니다.

  | 오류가 난 때 | 오류 종류 | 동작 |
  | --- | --- | --- |
  | 판정 전 | C++ 예외, 하드웨어 오류 | 원래 함수를 한 번 호출합니다(fail-open) |
  | 판정 후(기록 단계) | C++ 예외, 하드웨어 오류 | 이미 내린 판정을 유지합니다 |
  | 원래 함수 실행 중 | 모든 예외 | 그대로 통과시킵니다. 원래 함수를 다시 부르지 않습니다 |
  | 언제든 | 하드웨어 오류가 아닌 특수 예외 | 그대로 통과시킵니다 |

- BR-42: 하드웨어 오류는 아래 코드 여덟 개입니다(Q10).

  | 코드 | 뜻 |
  | --- | --- |
  | `0xC0000005` | 잘못된 메모리 접근 |
  | `0x80000002` | 정렬되지 않은 메모리 접근 |
  | `0xC000008C` | 배열 범위 초과 |
  | `0xC0000006` | 페이지 읽기 실패 |
  | `0xC000001D` | 잘못된 명령어 |
  | `0xC0000096` | 특권 명령어 |
  | `0xC00000FD` | 스택 넘침 |
  | `0xC0000094` | 정수를 0으로 나눔 |

- BR-43: 이 코드는 `Windows.h`를 쓰지 않습니다. 코드 값은 상수로 둡니다. `__try`는 컴파일러 기능이라 `core/`에 둘 수 있습니다.
- BR-44: 울타리가 오류를 잡으면 잡은 횟수를 1 늘립니다. 그래서 숨은 오류가 조용히 사라지지 않습니다. 로그 기록은 2c가 합니다.

### 3.10 이벤트 파이프 서버

- BR-45: 에이전트는 파이프를 인스턴스 1개, 바이트 모드, 읽기 방향으로 만듭니다. DLL이 쓰고 에이전트가 읽습니다.
- BR-46: 파이프를 만든 뒤 에이전트는 그 핸들의 소유자와 DACL을 읽어 BR-16처럼 확인합니다. 다르면 닫고 BR-17의 오류를 돌려줍니다. 에이전트는 "첫 인스턴스만" 옵션을 코드에서 따로 지정하지 않습니다. 서버 쪽 핸들이 모두 닫히면 옛 클라이언트가 연결을 쥐고 있어도 새 인스턴스를 바로 만들 수 있습니다(S-97에서 실제로 확인했습니다). 다른 서버 인스턴스가 남아 있어 만들기가 실패하면 BR-47의 재시도로 다룹니다.
  - 먼저 있던 파이프의 소유자나 DACL이 프로필과 다르면 에이전트는 그 인스턴스로 받지 않습니다. 에이전트의 만들기는 BR-17의 오류 또는 접근 거부로 실패하고, 서버는 BR-47의 재시도 상태로 남습니다.
  - 옛 클라이언트가 연결을 쥐고 있는 동안 파이프를 다시 만들어도 접근 거부는 나지 않습니다. 새 서버는 바로 연결 대기로 들어가고, 옛 클라이언트가 닫힌 뒤 다음 클라이언트가 연결됩니다.
- BR-47: 연결이 끊기면 에이전트는 새 인스턴스를 만들어 다시 기다립니다. 만들기가 실패하면 10초 간격으로 횟수 제한 없이 다시 시도합니다(FR-LDAP-06). 실패 원인에는 접근 거부도 포함됩니다. 그래서 다른 프로그램이 같은 이름의 파이프를 먼저 만들어 접근이 거부돼도 서버는 멈추지 않습니다.
- BR-48: 파이프는 바이트 모드이므로 한 번의 읽기가 한 줄과 맞지 않습니다. 에이전트는 받은 바이트를 이어 붙여 `\n`으로 나눕니다. 빈 줄은 건너뜁니다. 연결이 끊기면 줄바꿈이 없는 남은 조각은 버립니다.
- BR-49: 줄이 4,194,304바이트를 넘으면 에이전트는 다음 `\n`까지 버리고 실패 수를 1 늘립니다. 다음 줄부터 이어 읽습니다.
- BR-50: 에이전트는 읽지 못한 줄을 버리고 실패 수를 1 늘립니다. 읽지 못한 줄은 JSON이 깨졌거나, 필수 키가 없거나, 값 형식이 다르거나, `Operation`을 모르는 줄입니다. 값에 잘못된 UTF-8 바이트(예: `0xFF`)가 든 줄도 읽지 못한 줄입니다. `config_updated`와 `config_rejected`의 `ConfigSequence`는 필수 키이므로, 이 키가 없는 줄은 0으로 읽지 않고 버립니다. 로그에는 줄의 바이트 길이만 남기고 **내용은 남기지 않습니다.** 검색 조건과 DN이 로그로 새지 않게 하려는 규칙입니다. 표에 없는 키는 무시합니다.

### 3.11 규칙 파일 저장과 감시

- BR-51: 에이전트는 받은 바이트를 **그대로** 저장합니다. 기존 파일이 있으면 `.bak`으로 남깁니다. 그다음 임시 파일에 다 쓰고 이름을 바꿉니다(FR-RULE-18·20).
- BR-52: 저장이 중간에 실패하면 원래 규칙 파일은 그대로입니다. 임시 파일은 지웁니다.
- BR-53: 에이전트는 변경, 생성, 이름 변경, 삭제 알림을 받으면 마지막 알림 뒤 500ms를 기다렸다가 파일을 읽습니다. 편집기가 한 번 저장할 때 알림이 여러 번 오기 때문입니다(Q18).
- BR-54: 읽은 바이트가 마지막으로 처리한 바이트와 같으면 건너뜁니다. 그래서 에이전트 자신의 저장과 되돌림을 운영자 편집으로 다시 처리하지 않습니다(FR-RULE-32a). 시간 창이 아니라 내용으로 판단합니다.
- BR-55: 검증이나 정규화가 실패하면 이전 규칙을 유지합니다. `validation_errors` 전체를 경고 로그에 남깁니다(FR-LOG-06).
- BR-56: 실행 중에 파일이 지워지거나 읽히지 않으면 이전 규칙을 유지하고 경고 로그를 남깁니다. 빈 규칙으로 바꾸지 않습니다.
- BR-57: 저장과 감시 코드는 파일 경로를 인자로 받습니다. 2a에서는 `ldap-rules.json`에만 씁니다. RPC 파일 두 개는 Phase 3입니다.

### 3.12 시작 때 규칙 고르기

사용자 결정 2입니다. 규칙 파일에 문제가 있어도 보호를 시작하되, 문제를 fail로 드러냅니다.

- BR-58: 에이전트는 시작할 때 아래 표대로 규칙을 고릅니다. "깨짐"은 읽기 실패, 검증·정규화 거부, 후킹 설정 문서가 1,048,576바이트를 넘음 중 하나입니다(Q17).

  | 규칙 파일 | `.bak` | 쓰는 규칙 | 상태 사유 |
  | --- | --- | --- | --- |
  | 있고 정상 | 상관없음 | 규칙 파일 | 없음 |
  | 없음 | 상관없음 | 빈 규칙 | 없음 |
  | 깨짐 | 검증 통과 | `.bak` | `LDAP rules file invalid: .bak 규칙으로 시작했습니다` |
  | 깨짐 | 깨짐 또는 없음 | 빈 규칙 | `LDAP rules file invalid: 빈 규칙으로 시작했습니다` |
  | 상관없음, 함수 위치를 구하지 못함 | 상관없음 | 없음(문서를 만들지 않음) | `LDAP rules not applied by hook: 함수 위치를 구하지 못했습니다` |

  규칙 파일은 멀쩡한데 함수 위치를 구하지 못한 경우는 "깨짐"이 아닙니다. 심볼 조회가 실패했을 때 운영자가 엉뚱한 파일을 살피지 않게 하려는 규칙입니다.
  - 함수 위치 실패는 표의 다른 행보다 먼저 봅니다. 규칙 파일이 없거나 깨졌어도 함수 위치를 구하지 못하면 문서가 없으므로, "빈 규칙으로 시작했습니다"처럼 실제와 다른 사유를 내지 않습니다.
  - 사유는 적용 실패 사유 자리에 켜고, `LDAP rules file invalid:`는 쓰지 않습니다. 이 사유는 다음 새 문서가 확인되면 사라집니다(BR-74).
  - 에이전트는 공유 메모리에 쓰지 않습니다(BR-24). 규칙 파일과 `.bak`도 바꾸지 않습니다(BR-61).
- BR-59: 빈 규칙은 `{"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[]}`이고, 기본 시각은 Unix 0입니다. 그래서 재시작해도 해시가 같습니다. 에이전트는 이 규칙을 파일로 만들지 않습니다.
- BR-60: `.bak`을 쓸 때 기본 시각은 `.bak`의 수정 시각입니다. 규칙 파일의 기본 시각은 규칙 파일의 수정 시각입니다(FR-RULE-18).
- BR-61: 시작 때의 적용은 새 배포가 아닙니다. 에이전트는 규칙 파일과 `.bak`을 고치거나 다시 쓰지 않습니다.
- BR-62: 깨진 파일이 고쳐져 BR-53~55의 처리를 통과하면 `LDAP rules file invalid:` 사유는 자동으로 사라집니다.

### 3.13 그룹 이름을 SID로 바꾸기

- BR-63: 에이전트의 OS 어댑터는 규칙 문서의 계정 이름과 SDDL 별칭을 SID로 바꿉니다. 결과는 RULE-001의 SID 표(`RuleNormalizationContext.SidTable`)에 넣습니다.
- BR-64: 조회에 실패한 이름은 표에서 뺍니다. RULE-001의 정규화가 이름을 그대로 두고 경고를 남깁니다(FR-RULE-34). 조회는 적용할 때마다 새로 합니다. 성공한 SID는 에이전트가 실행되는 동안 기억해 두고, 조회가 실패하면 그 값을 씁니다(AGT-002 BR-2).

### 3.14 적용 보고와 되돌리기

판단은 Core의 순수 코드가 하고, 파일과 공유 메모리 쓰기는 어댑터가 합니다. Core는 "무엇을 해야 하는지"만 돌려줍니다.

- BR-65: 에이전트는 문서를 쓰면 그 쓰기를 "갱신 한 번"으로 둡니다. 대기 갱신은 하나이고, 그 갱신이 쓴 일련번호 목록(처음 쓰기와 다시 쓰기)을 가집니다. 새 문서를 쓰면 이전 갱신은 끝나고, 그 갱신의 보고는 더 기다리지 않습니다. 같은 문서를 다시 쓰는 일(PORTAL-004 BR-1)은 갱신을 바꾸지 않습니다.
- BR-66: 에이전트는 파이프에 DLL이 연결돼 있는 동안만 시간을 잽니다(Q21).
  - 문서를 쓸 때 연결돼 있으면 `LdapRuleApplyTimeoutSec`을 잽니다.
  - 연결이 없으면 시간 초과로 보지 않습니다(FR-RULE-32a).
  - 대기 문서가 있는 채로 연결되면 그때부터 잽니다.
  - 재는 중에 끊기면 재기를 멈춥니다. 다시 연결되면 처음부터 잽니다. 다시 쓰기 수도 0으로 돌립니다(PORTAL-004 BR-4).
  - `LdapRuleApplyTimeoutSec`초 동안 보고가 없으면 같은 문서를 새 일련번호로 다시 쓰고 다시 잽니다. 다시 쓰기는 3번까지이고, 그 뒤에도 없으면 응답 없음입니다(PORTAL-004 BR-1~BR-3).
- BR-67: `config_updated`의 `ConfigSequence`, `DocumentHash`, `RulesetHash`, `RuleCount`가 대기 갱신과 맞으면 "확인"입니다. 일련번호는 그 갱신이 쓴 것 중 하나면 되고, 나머지 값은 문서와 같아야 합니다(PORTAL-004 BR-5). 에이전트는 아래를 합니다.
  - 그 문서를 마지막 적용 문서로 삼습니다.
  - 적용 이력에 기록합니다.
  - BR-74의 조건을 만족하면 적용 실패 사유를 없앱니다.
- BR-68: `ConfigSequence`가 그 갱신이 쓴 일련번호 중 하나인데 나머지 값이 다르면 "불일치"입니다. 에이전트는 상태를 fail로 두고 되돌리지 않습니다. DLL이 이미 그 문서를 적용했기 때문에 두 파서가 어긋났다는 사실을 드러내는 것이 목적입니다(FR-RULE-32, 5.11절).
- BR-69: DLL이 거부하거나 응답 없음(PORTAL-004 BR-3)이면 대기 갱신의 출처에 따라 처리합니다. 아래 표의 상태 `fail`은 거부의 경우이고, 응답 없음은 `warn`입니다(PORTAL-004 BR-12·BR-13).

  | 출처 | 규칙 파일 | 공유 메모리 | 상태 |
  | --- | --- | --- | --- |
  | 시작 | 그대로 | 그대로(되돌릴 문서 없음) | fail |
  | 운영자 편집 | 그대로 | 마지막 적용 문서로 되돌림 | fail |
  | 포털 배포 | `.bak`으로 복원 | 마지막 적용 문서로 되돌림 | fail |
  | 되돌림 | 그대로 | 그대로(더 되돌리지 않음) | fail 유지 |

- BR-70: 포털 배포를 되돌릴 때 에이전트는 `.bak`의 내용을 임시 파일에 쓰고 이름을 바꿉니다. `.bak`이 없으면 파일을 그대로 두고, 결과에 "파일을 되돌리지 못함"을 표시합니다. 복원한 바이트는 BR-54의 마지막 처리 바이트가 됩니다.
- BR-71: 공유 메모리를 되돌릴 때 에이전트는 메모리의 마지막 적용 문서를 새 일련번호로 쓰고 알림을 켭니다. 이 쓰기의 출처는 되돌림입니다. 마지막 적용 문서가 없으면(서비스 시작 뒤 확인된 문서가 없으면) 공유 메모리는 그대로 두고, 결과에 "공유 메모리를 되돌리지 못함"을 표시합니다(Q22).
- BR-72: 적용되지 않은 문서의 일련번호, 문서 해시, 이유를 로그에 남깁니다. 거부와 응답 없음을 구분해 적습니다.
- BR-73: 실패 처리한 갱신이 쓴 일련번호를 모두 기억합니다. 그중 하나의 `config_updated`가 늦게 오면 성공으로 치지 않습니다. 에이전트는 되돌린 문서를 새 일련번호로 한 번 다시 쓰고 알림을 켠 뒤 기억을 모두 비웁니다(PORTAL-004 BR-8). DLL이 늦게 적용한 문서에서 돌아오게 하려는 것입니다. 새 문서에 대체된 갱신의 일련번호나 그보다 옛날 일련번호의 보고는 무시합니다.
  - 에이전트는 출처가 되돌림이 아닌 문서를 쓰는 데 성공하면 기억한 실패 일련번호를 지웁니다. 그래서 늦은 보고가 운영자의 새 문서를 덮어쓰지 않습니다.
  - 예: 일련번호 8~11의 갱신이 응답 없음으로 실패해 12로 되돌린 뒤, 운영자의 새 문서가 13으로 대기 중입니다. 이때 `config_updated(8)`이 오면 에이전트는 무시합니다. 공유 메모리에 쓰지 않고, 대기 문서 13은 그대로입니다.
- BR-74: 적용 실패 사유는 아래와 같습니다. 되돌린 문서가 확인돼도 사유는 남습니다. 운영자가 요청한 문서가 적용되지 않았다는 사실은 그대로이기 때문입니다. 다음 새 문서(출처가 되돌림이 아닌 문서)가 확인되면 자동으로 사라집니다(Q14). 쓰기 실패 사유(BR-17)는 그 실패 뒤에 쓴 문서가 확인될 때만 사라집니다. 실패보다 앞서 쓴 문서가 늦게 확인돼도 실패한 문서는 DLL에 가지 않았으므로 사유는 남습니다. 같은 문서의 다시 쓰기가 실패하면 이 사유를 켜지 않습니다(PORTAL-004 BR-7).

  | 경우 | 사유 |
  | --- | --- |
  | 거부 | `LDAP rules not applied by hook: DLL이 거부함 (일련번호 <n>, 해시 <h>): <이유>` |
  | 응답 없음 | 이 사유를 켜지 않고 경고 사유 `LDAP rule config not updated: no_response`를 켬(PORTAL-004 BR-11·BR-12) |
  | 불일치 | `LDAP rules not applied by hook: 해시 불일치 (일련번호 <n>)` |
  | 공유 메모리 쓰기 실패(BR-17) | `LDAP rules not applied by hook: <BR-17의 문구>` |
  | 시작 때 함수 위치 실패(BR-58) | `LDAP rules not applied by hook: 함수 위치를 구하지 못했습니다` |

- BR-75: 2a에서 실제로 쓰는 입구는 시작과 파일 감시입니다. 포털 배포 입구는 Phase 5가 만듭니다. 이 스펙은 포털 배포의 판단과 파일 복원을 만들고 단위 테스트로 확인합니다(Q13).

### 3.15 적용 이력

- BR-76: 에이전트는 문서가 확인될 때마다 `<ProgramData>\rule-apply-history.json`에 기록합니다. 형식은 4.6절입니다. 항목은 최근 100개까지 두고, 새 항목이 맨 앞입니다. 저장은 임시 파일에 쓰고 이름을 바꿉니다.
- BR-77: 파일이 깨졌으면 빈 이력으로 시작하고 경고 로그를 남깁니다. 쓰기가 실패하면 경고 로그만 남기고 다음 처리를 계속합니다.
- BR-78: "DLL이 이 문서를 적용했는가"(`ruleUpdated`)는 현재 규칙 파일로 만든 규칙 묶음 해시가 이력 맨 앞 항목의 `rulesetHash`와 같은가로 판단합니다. 이 판단을 응답에 싣는 일은 Phase 5입니다.

### 3.16 이벤트 경로 (producer / consumer)

이벤트는 아래 순서로 흐릅니다. 파이프 읽기는 처리가 느려도 막히지 않고, 처리는 Collector가 느려도 막히지 않습니다.

```text
파이프 읽기 ─┬─ 일반 이벤트 → 수신 버퍼(8,192) ─┐
             └─ 관리 이벤트 → 관리 버퍼(1,024) ─┴→ 처리 → 메모리 큐(100,000) → consumer → 전송 창구
                                                     └→ recent-events.jsonl
```

- BR-79: producer는 파이프 줄을 읽어 버퍼에 넣는 일부터 메모리 큐에 넣는 일까지입니다. consumer는 메모리 큐에서 꺼내 전송 창구로 넘기는 일입니다.
- BR-80: 수신 버퍼가 가득 차면 새 이벤트를 버리고 실패 수를 1 늘리고 상태를 `Queue full`로 켭니다. 적재량이 용량의 90% 아래로 내려가면 끕니다. 예: 용량이 10이면 8개가 됐을 때 끕니다.
  - 에이전트는 `Queue full`이 켜질 때 경고 로그 `이벤트 수신 버퍼가 가득 차 새 이벤트를 버립니다 (상한 <용량>개)`를 한 번 남깁니다. 가득 찬 동안 더 버려도 다시 남기지 않습니다. 로그가 넘치지 않게 하려는 것입니다(2026-11-11 추가).
  - 꺼질 때는 정보 로그 `이벤트 수신 버퍼가 다시 이벤트를 받습니다 (가득 찬 동안 버린 이벤트 <수>개)`를 한 번 남깁니다. 예: 용량 2인 버퍼에 이벤트 4개를 넣으면 경고가 한 번 남고, 1개를 꺼내 1개가 남으면(용량의 90% 아래) "버린 이벤트 2개"로 정보 로그가 한 번 남습니다. 그 뒤 다시 가득 차면 경고 로그를 다시 한 번 남깁니다.
  - 이 로그는 LDAP 일반 이벤트 버퍼에만 남깁니다. 관리 버퍼는 BR-84의 오류 로그를 그대로 씁니다. 상태 응답에 보여 주는 일은 Phase 7입니다.
- BR-81: 처리는 FR-PIPE-05의 단계 번호를 그대로 씁니다. ⑤는 Phase 6이므로 비워 둡니다.

  | 단계 | 일반 이벤트 | 관리 이벤트 |
  | --- | --- | --- |
  | ① 정규화 | 함 | 함 |
  | ② 초당 처리량 제한 | 함 | **하지 않음**(Q16) |
  | ③ 관리 이벤트 처리 | 없음 | 함 |
  | ④ 규칙 묶음 해시 확인 | 함 | 없음 |
  | ⑤ AD 정보 보강 | Phase 6 | Phase 6 |
  | ⑥ 출력 | 메모리 큐 → 최근 이벤트 파일 | 메모리 큐 |

- BR-82: 정규화는 `AgentId`를 넣고, `Operation`을 이벤트 번호로 바꾸고, `Action`의 `"Blocked"`·`"Allowed"`를 `"block"`·`"allow"`로 바꿉니다. 번호는 아래 표입니다. 267은 이 스펙에서 새로 정합니다(Q15). 268은 LDAP-004에서 정합니다.

  | `Operation` | 번호 |
  | --- | --- |
  | `protection_added` | 257 |
  | `protection_removed` | 258 |
  | `add` | 259 |
  | `delete` | 260 |
  | `modify` | 261 |
  | `modifydn` | 262 |
  | `search` | 263 |
  | `compare` | 264 |
  | `extended` | 265 |
  | `config_updated` | 266 |
  | `config_rejected` | 267 |
  | `dll_counters` | 268 |

- BR-83: `MaxEventsPerSecond`가 0이면 제한이 없습니다. 1 이상이면 1초 창마다 그 수까지 통과시키고, 넘는 이벤트는 버리고 실패 수를 1 늘립니다. 시간은 `TimeProvider`에서 읽습니다.
- BR-84: 관리 이벤트는 수신 버퍼를 거치지 않고 관리 버퍼로 갑니다. 관리 버퍼의 상한은 1,024개이고, 넘으면 새 이벤트를 버리고 실패 수를 1 늘리고 오류 로그를 남깁니다.
- BR-85: 관리 이벤트 처리에서 적용 보고는 3.14절로 넘깁니다. `protection_added`와 `protection_removed`에는 규칙 수, 가동 시간(초), 처리 수, 차단 수를 첨부합니다.
- BR-86: 해시 확인은 이벤트의 `RulesetHash`가 최근 쓴 규칙 묶음 해시 3개 중 하나인지 봅니다. 되돌림으로 쓴 문서도 셉니다. `""`이면 확인하지 않습니다. 아니면 경고만 남기고 이벤트는 그대로 흘려보냅니다. 문구는 `이벤트의 규칙 묶음 해시가 최근 문서와 다릅니다 (<해시>)`입니다. 같은 해시의 경고는 60초에 한 번만 남깁니다. 경고에 `Filter`와 DN을 넣지 않습니다.
- BR-87: 메모리 큐가 가득 차면 **새로 들어온** 이벤트를 버리고 버린 수를 셉니다. 먼저 받은 이벤트는 밀어내지 않습니다. 넣는 쪽은 기다리지 않습니다. WAL을 쓰는 서비스에서는 버리지 않고 WAL로 넘깁니다(PIPE-001 BR-6).
- BR-88: consumer는 이벤트 하나를 전송 창구로 넘기고 결과 하나를 받습니다. 결과는 "보냄", "다시 보낼 수 있음", "보낼 수 없음" 셋 중 하나입니다(COLL-001 BR-65). "보냄"이 아니거나 예외가 나면 실패 수를 1 늘리고 다음 이벤트로 넘어갑니다. 실패할 때마다 경고를 남기지는 않습니다. Collector가 꺼진 동안 로그가 넘치지 않게 하려는 것으로, 원인 로그는 전송 쪽이 상태가 바뀔 때만 남깁니다. 전송 창구가 예상하지 못한 예외를 던지면 consumer가 경고를 60초에 한 줄까지 남깁니다(COLL-001 BR-67·BR-68). 실패한 이벤트를 저장해 다시 보내는 일(WAL)은 Phase 6의 PIPE-001입니다. 종료 요청을 받으면 consumer는 지금 넘기는 이벤트까지만 처리하고 끝납니다. 메모리 큐의 나머지는 기다리지 않습니다.
  - PIPE-001로 바뀜: "다시 보낼 수 있음"과 예외는 실패로 세지 않고 그 이벤트 채널의 WAL 쓰기 대기열에 넣습니다. "보낼 수 없음"만 실패 수에 더합니다. 종료 때 보내던 이벤트는 쓰기 대기열에 넣고, 메모리 큐의 나머지는 서비스 멈춤 단계가 WAL로 옮깁니다(PIPE-001 BR-7·BR-8·BR-44). 새 이벤트를 보내는 작업과 WAL을 보내는 작업은 따로 있고 동시에 보냅니다(PIPE-001 BR-25).

### 3.17 최근 이벤트 파일

- BR-89: 에이전트는 일반 이벤트를 `<ProgramData>\recent-events.jsonl`에 씁니다. 한 줄에 `timestamp`, `operation`, `sourceIp`, `user`, `action`, `dn`, `filter`, `matchedRuleName` 키를 씁니다.
  - 한때 AD 정보 보강 값(`objectType`, `childCount`)을 뒤에 붙였으나 2026-12-28에 없앴습니다(PIPE-001 BR-55). 줄은 위 키 8개입니다.
- BR-90: 50줄이 모이거나 마지막 쓰기 뒤 1초가 지나면 파일에 씁니다. 정상 종료 때 남은 줄을 씁니다.
- BR-91: 파일이 2,000줄을 넘으면 최근 1,000줄만 남깁니다. 쓰기가 실패하면 경고 로그만 남기고 이벤트 흐름을 막지 않습니다.

### 3.18 설정 키

- BR-92: `Agent` 절에 키 여섯 개를 더합니다. 기존 키의 읽기 방식과 오류 문구(`설정 오류: Agent:<키> 값 '<값>'이(가) 올바르지 않습니다 (허용: <허용>)`)를 그대로 씁니다.

  | 키 | 기본값 | 허용 |
  | --- | --- | --- |
  | `PipeEventBufferCapacity` | 8192 | 1 이상의 정수 |
  | `MaxQueueItems` | 100000 | 1 이상의 정수 |
  | `MaxEventsPerSecond` | 0 | 0 이상의 정수 |
  | `NativeEventQueueMaxLines` | 65536 | 1 이상의 정수 |
  | `RuleCheckIntervalSec` | 1 | 1 이상의 정수 |
  | `LdapRuleApplyTimeoutSec` | 10 | `RuleCheckIntervalSec`보다 큰 정수 |

- BR-93: `LdapRuleApplyTimeoutSec`이 `RuleCheckIntervalSec` 이하이면 값 하나가 아니라 두 키의 관계가 틀린 것입니다. 문구는 `설정 오류: Agent:LdapRuleApplyTimeoutSec 값 '<값>'이(가) 올바르지 않습니다 (허용: RuleCheckIntervalSec(<주기>)보다 큰 정수)`입니다. `RuleCheckIntervalSec`과 `NativeEventQueueMaxLines`는 칸 정보로 DLL에 전달됩니다(BR-3).
  - `LdapRuleApplyTimeoutSec`이 `abc`처럼 정수가 아니면 문구는 `설정 오류: Agent:LdapRuleApplyTimeoutSec 값 'abc'이(가) 올바르지 않습니다 (허용: RuleCheckIntervalSec보다 큰 정수)`입니다.
  - 이 경우 오류는 한 줄입니다. `RuleCheckIntervalSec`이 기본값 10 이상이어도 기본값을 다시 비교해 두 번째 줄을 만들지 않습니다.

### 3.19 프로젝트 배치와 호스트 연결

- BR-94: 2a는 구성 요소를 만들고, 이들을 DI에 등록하는 함수를 만드는 데까지입니다. `AgentLifecycleService`의 시작 경로와 호스트 기본 조립에는 넣지 않습니다(Q12). 이유는 세 가지입니다.
  - 함수 위치 포트와 전송 창구는 2a에 실제 구현이 없습니다. 그래서 등록 함수는 이 두 포트를 인자로 받습니다.
  - 함수 주소 없이는 문서를 만들 수 없습니다.
  - 개발 PC와 `Purplex.Agent.Service.Tests`의 호스트가 실제 `Global\` 객체를 만들면 안 됩니다. AGT-001 BR-37은 그대로입니다.
- BR-95: 코드는 아래 프로젝트에 둡니다. 의존 방향은 NFR-09 그대로 Core ← Infrastructure·Communication ← Service입니다.

  | 프로젝트 | 두는 것 |
  | --- | --- |
  | `Purplex.Agent.Core` | 모델, 포트, 머리말 바이트 계산, 이벤트 줄 읽기, 버퍼와 메모리 큐, producer·consumer 루프, 처리 단계, 시작 규칙 고르기, 적용 추적, 정규화 포트, 전송 창구 인터페이스 |
  | `Purplex.Agent.Infrastructure` | 규칙 파일 저장·감시·복원, 이력 파일, 최근 이벤트 파일, SID 조회 어댑터, `purplex-rules` 바인딩 |
  | `Purplex.Agent.Communication`(새로 둠) | 규칙 공유 메모리, 변경 알림, 이벤트 파이프 서버, 줄 나누기(Q11) |
  | `Purplex.Agent.Service` | DI 등록 함수 |

- BR-96: Core에 정규화 포트를 둡니다. RULE-001 7절이 "Core 소비자가 생기는 Phase가 포트를 도입한다"고 미뤄 둔 일입니다. 지금 그 소비자가 생겼습니다.
- BR-97: 런타임에 쓸 전송 창구 구현은 2a에서 만들지 않습니다. A10이 빈 본문 구현을 금지하기 때문입니다. 2b가 시작 경로를 연결할 때 수를 세는 구현을 더합니다.
- BR-98: integration 테스트는 HAR-002의 설정 파일에서 아래 키를 읽습니다(HAR-002 BR-35). 객체 이름은 실행마다 겹치지 않게 앞머리 뒤에 GUID를 붙입니다.

  | 키 | 예시 값 | 뜻 |
  | --- | --- | --- |
  | `ldapChannels.objectPrefix` | `Local\PurplexIt` | 시험용 공유 메모리·알림 이름 앞머리. `Global\`은 관리자 권한이 있어야 하므로 예시는 `Local\`입니다 |
  | `ldapChannels.pipePrefix` | `PurplexIt` | 시험용 파이프 이름 앞머리 |
  | `accounts.adminsName` | `BUILTIN\Administrators` | Windows 언어에 따라 이름이 다릅니다 |
  | `accounts.systemName` | `NT AUTHORITY\SYSTEM` | 같음 |
  | `accounts.missingName` | `PURPLEXIT\no-such-group` | 없는 계정 이름 |

- BR-99: 적용 이력의 `updatedAt`은 C#에서 규칙 문서를 다시 읽어 구하지 않습니다. 규칙 문서 해석을 `purplex-rules.dll` 한 곳에 두기 위해서입니다. `purplex_rules_result_updated_at`이 `purplex_rules_result_version`과 같은 방식으로 값을 돌려줍니다. 값은 `metadata.updatedAt`의 ISO 8601 글자입니다. 예: `2026-11-02T09:00:00Z`. 정규화 결과라면 파일에 값이 없어도 기본 시각으로 채운 글자를 돌려줍니다. 검증만 한 결과에 값이 없거나, 거부된 결과이거나, 인자가 NULL이면 NULL입니다.

## 4. 경계 계약

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| 공유 메모리 머리말·칸(4.1절) | `purplex-agent/src/Purplex.Agent.Core/`의 머리말 계산, `purplex-agent/src/Purplex.Agent.Communication/`의 `SharedRuleWriter` | `purplex-hostkit/core/shared_rule_header.*`(2c의 `purplex-ldap/host/`가 부름) | 신설 |
| 변경 알림 `Global\PurplexLdapRulesChanged` | `SharedRuleWriter` | 2c의 `purplex-ldap/host/` | 신설 |
| `LdapHookConfig`(4.2·4.3절) | `purplex-rules/core`의 만들기 함수 ← `purplex-agent/src/Purplex.Agent.Infrastructure/Rules/`의 바인딩 | `purplex-rules/core`의 해석 함수(2c의 `purplex-ldap/host/`가 부름) | 신설 |
| LDAP 이벤트 줄(4.4절) | `purplex-ldap/core/event_line.*` | `purplex-agent/src/Purplex.Agent.Core/`의 `LdapEventLineReader` → `LdapEventEntry` | 신설 |
| 적용 보고(4.4절) | `purplex-ldap/core/event_line.*` | Core의 적용 추적 | 신설 |
| 이벤트 큐·재시도 | `purplex-hostkit/core`(쓰는 쪽·읽는 쪽 모두 DLL 안) | 2c의 `purplex-ldap/host/` | 신설 |
| 전송 창구 | Core의 consumer | Core 인터페이스, Phase 6의 Collector 어댑터 | 신설 |
| `rule-apply-history.json`(4.6절) | Infrastructure | Infrastructure, Phase 5의 `ruleUpdated` | 신설 |
| `recent-events.jsonl` | Infrastructure | 운영자 | 신설 |
| 설정 키 6개 | `appsettings.json`, 운영자 | `AgentSettings`, `SettingValueReader` | 추가 |
| `purplex-rules.dll` C ABI | `purplex-rules/core` | `PurplexRulesNativeMethods`, 2c의 `purplex-ldap/host/` | 함수 8개, 상수 1개 추가. ABI 버전 1 유지 |

### 4.1 공유 메모리 바이트 배치 — 승인 지점

모든 정수는 little-endian입니다.

머리말(128바이트):

| 위치 | 크기 | 뜻 | 값 |
| --- | --- | --- | --- |
| +0 | 8 | 식별자 | ASCII `PXRULMEM` |
| +8 | 4 | 형식 버전 | 1 |
| +12 | 4 | 칸 크기 | 1048576 |
| +16 | 8 | 일련번호 | 0이면 문서 없음. 8바이트 정렬이라 한 번에 통째로 쓰고 읽음 |
| +24 | 4 | 보고 주기(초). 에이전트가 1~3600을 쓰고, DLL은 0과 3601 이상을 30으로 봄(LDAP-005) | 30(기본) |
| +28 | 4 | 예약 | 0 |
| +32 | 32 | 칸 0 정보 | 아래 표 |
| +64 | 32 | 칸 1 정보 | 아래 표 |
| +96 | 32 | 예약 | 0 |

칸 정보(32바이트):

| 위치 | 크기 | 뜻 |
| --- | --- | --- |
| +0 | 8 | 이 칸의 일련번호 |
| +8 | 8 | 문서 길이 |
| +16 | 8 | 문서 해시(FNV-1a 64, 시작값 `0xcbf29ce484222325`, 곱하는 값 `0x100000001b3`) |
| +24 | 4 | 확인 주기(초) |
| +28 | 4 | 이벤트 큐 줄 상한 |

문서 영역: 칸 0은 위치 128, 칸 1은 위치 1,048,704에서 시작합니다. 각각 1,048,576바이트입니다.

### 4.2 C ABI 추가분 — 승인 지점

ABI 버전은 1 그대로입니다. 기존 함수와 구조체는 바뀌지 않습니다. 내보내는 함수는 29개에서 37개가 되고, 에이전트 바인딩은 18개에서 20개가 됩니다. 새 함수 8개는 후킹 설정 문서 함수 7개와 결과 조회 함수 `purplex_rules_result_updated_at`입니다. 에이전트는 후킹 설정 문서 함수 중 `purplex_rules_hook_config_build`만 부르고(Q19), `purplex_rules_result_updated_at`도 부릅니다(BR-99).

```c
#define PURPLEX_RULES_KIND_LDAP_HOOK_CONFIG 4

/* 64바이트. uint32_t 16개, 순서는 BR-19의 키 순서 */
typedef struct PurplexRulesHookOffsets {
    uint32_t add_request;
    uint32_t del_request;
    uint32_t modify_request;
    uint32_t modify_dn_request;
    uint32_t compare_request;
    uint32_t search_request;
    uint32_t search_request_version;
    uint32_t extended_request;
    uint32_t extended_request_version;
    uint32_t init;
    uint32_t cleanup;
    uint32_t set_security_context_atts;
    uint32_t get_user_name_a;
    uint32_t get_user_sid_from_current_token;
    uint32_t impersonate_any_client;
    uint32_t un_impersonate_any_client;
} PurplexRulesHookOffsets;

typedef struct PurplexRulesHookConfigInput {
    const uint8_t* rule_set_bytes;
    size_t rule_set_length;
    const char* log_path;                    /* UTF-8, 끝에 NUL */
    const PurplexRulesHookOffsets* offsets;
} PurplexRulesHookConfigInput;

typedef struct PurplexRulesHookConfig PurplexRulesHookConfig; /* 안을 들여다볼 수 없는 개체 */

/* metadata.updatedAt의 ISO 8601 글자. NULL이 되는 경우는 BR-99 */
const char* purplex_rules_result_updated_at(const PurplexRulesResult* result);

/* 결과의 canonical_bytes = 문서, hash = 문서 해시, kind = 4 */
int32_t purplex_rules_hook_config_build(const PurplexRulesHookConfigInput* input,
                                        PurplexRulesResult** result);

/* input->expected_kind는 4. 실패하면 *config는 NULL */
int32_t purplex_rules_hook_config_parse(const PurplexRulesInput* input,
                                        PurplexRulesResult** result,
                                        PurplexRulesHookConfig** config);
void purplex_rules_hook_config_free(PurplexRulesHookConfig* config);

const PurplexRulesHookOffsets* purplex_rules_hook_config_offsets(const PurplexRulesHookConfig* config);
const char* purplex_rules_hook_config_log_path(const PurplexRulesHookConfig* config);
const uint8_t* purplex_rules_hook_config_rule_set_bytes(const PurplexRulesHookConfig* config);
size_t purplex_rules_hook_config_rule_set_length(const PurplexRulesHookConfig* config);
```

- 조회 함수가 돌려준 포인터는 `purplex_rules_hook_config_free`를 부르기 전까지 유효합니다. `rule_set_bytes`는 입력 문서의 복사본을 가리킵니다.
- `purplex_rules_result_updated_at`이 돌려준 포인터는 결과 개체를 해제할 때까지 유효합니다. `purplex_rules_result_version`과 같습니다.
- 상태 코드, 예외 울타리, 전역 상태 없음은 `docs/dev/rules-abi.md`의 기존 규칙과 같습니다.

### 4.3 후킹 설정 문서 오류 문구 (글자 그대로)

문법 오류와 문서 머리 오류는 RULE-001 4.4절의 문구를 다시 씁니다. 이 문서에만 있는 문구는 아래와 같습니다.

| 경우 | 문구 |
| --- | --- |
| `kind`가 다름 | `kind: 후킹 설정 문서가 아닙니다 (<값>)` |
| 함수 위치 범위 밖 | `offsets.<키>: 함수 위치는 1~4294967295여야 합니다 (<토큰>)` |
| 검색 버전 | `offsets.searchRequestVersion: 1 또는 2여야 합니다 (<토큰>)` |
| 확장 버전 | `offsets.extendedRequestVersion: 4 또는 5여야 합니다 (<토큰>)` |
| `logPath` 비었음 | `logPath: 빈 문자열은 사용할 수 없습니다` |
| `logPath` 인코딩 | `logPath: 올바른 UTF-8이 아닙니다` |
| 크기 초과 | `후킹 설정 문서: 크기가 상한 1048576바이트를 넘었습니다 (<n>바이트)` |
| 바이트가 다름 | `문서: 정규화 문서가 아닙니다 (offset <n>에서 다름)` |

### 4.4 이벤트 줄 키 — 승인 지점

일반 이벤트의 키와 순서입니다. "없을 때"는 값이 없을 때 쓰는 값입니다.

| 순서 | 키 | JSON 형식 | 없을 때 | 뜻 |
| --- | --- | --- | --- | --- |
| 1 | `Operation` | 문자열 | 없음(필수) | `add`, `delete`, `modify`, `modifydn`, `search`, `compare`, `extended` |
| 2 | `SourceIp` | 문자열 | `""` | 요청자 주소 |
| 3 | `SourcePort` | 문자열 | `""` | 요청자 포트 |
| 4 | `User` | 문자열 | `""` | 요청자 |
| 5 | `Dn` | 문자열 | `""` | 대상 DN |
| 6 | `Filter` | 문자열 | `""` | 검색 조건 |
| 7 | `Scope` | 문자열 | `""` | `base`, `onelevel`, `subtree`(Q23) |
| 8 | `Oid` | 문자열 | `""` | 확장 요청 OID |
| 9 | `Attributes` | 문자열 배열 | `[]` | 속성 이름 |
| 10 | `Action` | 문자열 | 없음(필수) | `Allowed`, `Blocked` |
| 11 | `NewDn` | 문자열 | `""` | 이름 변경 뒤 DN |
| 12 | `RequestValueSize` | 숫자 | `0` | 요청 값 크기(바이트) |
| 13 | `MatchedRuleName` | 문자열 | `""` | 대표 규칙 이름 |
| 14 | `Overrode` | 불리언 | `false` | 면제로 판정이 뒤집힘 |
| 15 | `RulesetHash` | 문자열 | `""` | 해시 글자 |
| 16 | `ExemptedRuleIndex` | 숫자 | `-1` | 면제 대표 번호 |
| 17 | `ExemptedRuleName` | 문자열 | `""` | 면제 대표 이름 |
| 18 | `InputLimit` | 문자열 | `""` | 상한 초과로 막은 요청의 상한 이름(LDAP-004 BR-1 표). 에이전트는 값을 검사하지 않고 옮김 |
| 19 | `NativeEventId` | 숫자 | 없음(필수) | BR-38 |
| 20 | `Timestamp` | 숫자 | 없음(필수) | Unix 밀리초 |

- 키는 20개입니다. 맞은 규칙의 JSON 한 줄을 담던 `MatchedRuleJson`(예전 16번)은 COLL-001에서 없앴습니다(COLL-001 BR-1, PRD D-47). 재부팅 전 LSASS에 남은 예전 DLL이 이 키를 보내도 에이전트는 그 줄을 버리지 않고 이 값만 무시합니다(COLL-001 BR-4).

관리 이벤트의 키와 순서입니다.

| `Operation` | 키 순서 |
| --- | --- |
| `protection_added` | `Operation`, `User`, `Action`, `ConfigSequence`, `DocumentHash`, `RulesetHash`, `RuleCount`, `NativeEventId`, `Timestamp` |
| `config_updated` | 위와 같음 |
| `config_rejected` | `Operation`, `User`, `Action`, `ConfigSequence`, `DocumentHash`, `Reason`, `NativeEventId`, `Timestamp` |
| `protection_removed` | `Operation`, `User`, `Action`, `Reason`, `NativeEventId`, `Timestamp` |
| `dll_counters` | `Operation`, `User`, `Action`, `ConnectionsDropped`, `EventsLost`, `OtherLost`, `DiagnosticsLost`, `FaultsCaught`, `NativeEventId`, `Timestamp` (다섯 값은 0 이상의 정수, LDAP-004 4.2절) |

`ConfigSequence`와 `RuleCount`는 숫자, `DocumentHash`와 `RulesetHash`는 해시 글자, `Reason`은 문자열입니다.

### 4.5 `contracts/` 예시 파일

규칙은 `contracts/README.md`와 같습니다. LF, BOM 없음, 파일 하나에 예시 하나입니다. 파일은 test-engineer가 만들고, `.hash`는 제품 코드가 아닌 독립 계산으로 만듭니다.

| 폴더 | 파일 | 쓰는 쪽 테스트 | 읽는 쪽 테스트 |
| --- | --- | --- | --- |
| `contracts/shared-rule-memory/` | `layout.tsv`, `sample-seq1.hex`, `sample-seq2.hex`, `sample-seq1-report10.hex`(머리말 128바이트), `sample-seq1.doc`, `sample-seq2.doc` | `Purplex.Agent.Core.Tests`(같은 입력을 바이트 배열에 써서 비교) | `purplex-hostkit-tests` |
| `contracts/hook-config/` | `offsets.tsv`, `log-path.txt`, `ldap-empty.hook-config.json`, `b1-1.hook-config.json`, 각 `.hash`, 거부 예시와 `.errors.txt` | `Purplex.Agent.Core.Tests`(P/Invoke로 만들기), `purplex-rules-tests`(ABI로 만들기) | `purplex-rules-tests`(해석) |
| `contracts/ldap-event/` | `<id>.jsonl`, `<id>.fields.tsv`. id는 `search-blocked`, `add-allowed`, `modifydn`, `extended`, `protection-added`, `protection-removed`, `config-updated`, `config-rejected`, `escape`, `search-limit-exceeded`, `dll-counters`(뒤 둘은 LDAP-004) | `purplex-ldap-tests` | `Purplex.Agent.Core.Tests` |

### 4.6 `rule-apply-history.json`

```json
{
  "schemaVersion": 1,
  "history": [
    {
      "sequence": 7,
      "documentHash": "00c1a2b3d4e5f607",
      "rulesetHash": "11d2b3c4e5f60718",
      "ruleCount": 3,
      "version": null,
      "updatedAt": "2026-11-05T01:02:03Z",
      "appliedAt": "2026-11-05T01:02:04.123Z"
    }
  ]
}
```

최상위 키 `notApplied`가 있을 수 있습니다. 되돌린 뒤의 미적용 기록이며 형식은 PORTAL-004 4.3절입니다. `schemaVersion`은 1 그대로입니다.

`history[0]`이 마지막 적용입니다. `version`과 `updatedAt`은 규칙 묶음의 `metadata` 값입니다(BR-99). 해시 값은 형식을 보이는 예입니다.

## 5. 비기능·안전

- 안전 방향: 이 스펙은 fail-open 쪽 동작을 네 군데에서 정합니다. `fault_barrier`의 판정 전 오류, 시작 때 빈 규칙, 해석 실패 때 이전 규칙 유지, 되돌리기입니다. 모두 사람의 승인 대상입니다(8절).
- 보안: 공유 메모리, 알림, 파이프는 SYSTEM만 쓰고 NULL DACL을 쓰지 않습니다. 먼저 있던 객체에는 쓰지 않습니다. 파이프로 받은 줄은 신뢰하지 않고 크기와 형식을 확인합니다.
- 비밀: 포털 토큰은 이 스펙의 어느 경로에도 들어가지 않습니다. 이벤트 줄의 내용은 로그에 남기지 않습니다(BR-50, BR-86).
- 후킹 경로 성능: 줄 만들기와 큐 넣기는 잠금, 파일 입출력, 외부 조회를 하지 않습니다(BR-35, BR-40).
- 메모리: DLL 큐는 BR-34의 상한을, 에이전트의 세 버퍼는 설정 상한을 넘지 않습니다.
- 동시성: 시나리오에 적힌 경우만 시험합니다. PRD 9.1절의 세 항목(찢어진 문서 미적용, 알림 1초 안 반영, 재시작 때 객체 유지), 에이전트 쓰기의 순서 지키기(BR-9), 여러 생산자의 큐 넣기(BR-35, BR-38)입니다.
- 구조 제한: 새 코드는 R1~R3, A1~A12, N1~N3을 지킵니다. `fault_barrier`는 N1의 기준 파일입니다.

## 6. 수락 기준

- AC-1: C#이 만든 머리말 바이트와 네이티브가 읽은 값이 공용 예시 파일과 같습니다 → S-01
- AC-2: 읽는 쪽이 문서 없음, 바뀜 없음, 거부, 다음 주기를 BR-10~12대로 구분합니다 → S-02, S-03, S-04, S-05
- AC-3: 쓰기와 읽기가 겹쳐도 찢어진 문서가 적용되지 않습니다 → S-06, S-80
- AC-4: 쓰기는 문서, 칸 정보, 일련번호, 알림 순서이고, 도중 실패해도 머리말이 그대로이며, 겹친 쓰기는 차례로 일어납니다 → S-07, S-08, S-89
- AC-5: 1,048,576바이트를 넘는 문서는 쓰지 않습니다 → S-09
- AC-6: 에이전트가 다시 시작하면 일련번호를 이어 가고, 객체가 유지됩니다 → S-10, S-81
- AC-7: 변경 알림을 켜면 1초 안에 반영되고, 알림을 놓쳐도 확인 주기 안에 반영됩니다 → S-78, S-79
- AC-8: 운영 프로필의 객체는 SYSTEM 외의 계정이 열 수 없고 NULL DACL이 아닙니다 → S-82, S-86
- AC-9: 소유자나 DACL이 다른 먼저 있던 객체에는 쓰지 않고, 먼저 있던 파이프의 인스턴스로는 받지 않습니다 → S-83, S-86, S-96
- AC-10: 후킹 설정 문서를 만들 때 규칙 묶음 바이트와 해시가 유지되고, 잘못된 입력은 정해진 문구로 거부됩니다 → S-11, S-12, S-13, S-16, S-17
- AC-11: 후킹 설정 문서를 해석해 값을 조회할 수 있고, 정규화되지 않은 문서는 거부됩니다 → S-14, S-15
- AC-12: 새 함수 8개(후킹 설정 문서 함수 7개와 `purplex_rules_result_updated_at`)를 부를 수 있고 ABI 버전은 1입니다. 내보내기 수 37개는 AGT-001 S-36이 확인합니다 → S-18, S-91
- AC-13: 이벤트 줄이 공용 예시와 바이트까지 같고, 이스케이프, 속성 상한, 줄 상한을 지킵니다 → S-19, S-20, S-21, S-22
- AC-14: 에이전트가 읽지 못한 줄을 버리고 세며, 로그에 내용을 남기지 않습니다 → S-23, S-24
- AC-15: 이벤트 큐가 상한에서 새 줄을 버리고, 전송 성공 전에는 줄을 빼지 않으며, 관리 줄을 먼저 보냅니다 → S-25, S-26, S-27, S-28, S-29
- AC-16: 이벤트 번호와 시각이 큐에 넣기 전에 찍히고 겹치지 않습니다 → S-29, S-30
- AC-17: 재시도 간격이 100ms부터 두 배로 늘어 3초에서 멈추고 성공하면 처음으로 돌아갑니다 → S-31
- AC-18: `fault_barrier`가 네 규칙을 지킵니다 → S-32, S-33, S-34, S-35
- AC-19: 규칙 파일은 받은 그대로 `.bak`을 남기고 한 번에 통째로 저장되며, 실패해도 원본이 남습니다 → S-36, S-37
- AC-20: 시작 때 규칙 파일이 없거나 깨진 경우 BR-58의 표대로 고르고 fail을 표시하며, 고쳐지면 사유가 사라집니다. 규칙 파일이 멀쩡한데 함수 위치를 구하지 못하면 깨짐으로 다루지 않습니다 → S-38, S-39, S-40, S-41
- AC-21: 파일 변경을 감지해 다시 읽고, 실패하면 이전 규칙을 유지합니다 → S-42, S-43, S-44, S-88
- AC-22: OS로 계정 이름과 SDDL 별칭을 SID로 바꾸고 없는 이름은 표에서 뺍니다 → S-87
- AC-23: 보고가 일치하면 확인되고, 일련번호가 같은데 값이 다르면 fail이 됩니다 → S-45, S-46
- AC-24: 거부와 시간 초과를 출처별 표대로 되돌리고, 되돌림을 운영자 편집으로 다시 처리하지 않습니다 → S-47, S-48, S-50, S-51, S-56
- AC-25: DLL 연결이 없으면 시간 초과로 보지 않고, 새 문서가 대기 문서를 대체합니다 → S-49, S-52
- AC-26: 늦은 보고에 되돌린 문서를 다시 쓰고, 되돌린 문서가 실패해도 더 되돌리지 않으며, fail 사유가 BR-74대로 유지됩니다 → S-53, S-54, S-55
- AC-27: 적용 이력은 100개까지 남고, 깨지거나 쓰기가 실패해도 처리가 멈추지 않으며, `ruleUpdated` 판단이 맞습니다 → S-57, S-58, S-59
- AC-28: 파이프 이벤트가 메모리 큐를 거쳐 전송 창구까지 순서대로 가고, 전송 실패가 흐름을 막지 않으며, 종료 요청에 consumer가 끝납니다 → S-60, S-62, S-63, S-90
- AC-29: 수신 버퍼가 가득 차면 버리고 `Queue full`이 켜졌다가 90% 아래에서 꺼집니다 → S-61
- AC-30: 정규화, 처리량 제한, 해시 확인이 BR-82·83·86대로 동작합니다 → S-64, S-65, S-69
- AC-31: 관리 이벤트는 수신 버퍼와 처리량 제한의 영향을 받지 않고 상태가 첨부됩니다 → S-66, S-67, S-68
- AC-32: 최근 이벤트 파일이 정해진 키로 쓰이고 회전하며, 실패해도 흐름을 막지 않습니다 → S-70, S-71
- AC-33: 설정 키 여섯 개의 기본값과 오류 문구가 BR-92·93과 같습니다 → S-72, S-73, S-74
- AC-34: 파이프 서버가 줄을 받고, 끊기면 다시 받으며, 만들기가 실패하면 원인이 접근 거부여도 10초마다 다시 시도합니다 → S-75, S-84, S-85, S-95
- AC-35: 프로젝트 배치가 의존 방향을 지키고, 호스트 시작이 공유 메모리와 파이프를 만들지 않습니다 → S-76, S-77
- AC-36: 적용 이력의 `updatedAt`은 규칙 묶음의 값이고, 값이 없던 규칙 파일이면 파일 수정 시각입니다 → S-91, S-92
- AC-37: LDAP 운영 프로필의 이름 세 개가 BR-15의 값과 글자까지 같습니다 → S-93
- AC-38: 공유 메모리에 쓰지 못하면 상태 사유가 켜지고 다음 새 문서가 확인되면 사라지며, 출처가 되돌림인 문서의 쓰기 실패는 기존 사유를 덮어쓰지 않습니다 → S-94
- AC-39: 옛 클라이언트가 연결을 쥐고 있어도 파이프를 바로 다시 만들어 연결을 기다리고, 옛 클라이언트가 닫은 뒤 다음 클라이언트의 줄을 받습니다 → S-97
- AC-40: 운영자의 새 문서가 대기 중이면 실패 처리한 일련번호의 늦은 보고를 무시합니다 → S-98
- AC-41: 일련번호를 공개한 뒤 알림만 실패하면 쓰기는 성공이고 경고가 돌아옵니다 → S-99
- AC-42: 수신 버퍼가 가득 찰 때와 다시 받을 때 로그가 한 번씩 남고, 다시 가득 차면 경고가 다시 남습니다. 서비스가 조립한 수신 버퍼도 같은 로그를 남깁니다 → S-100, S-101, S-102.

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| `purplex-hostkit/core`(머리말, 큐, 번호, 재시도, `fault_barrier`). INTERFACE 라이브러리를 정적 라이브러리로 바꿈 | native-engineer | `purplex-hostkit-tests` |
| `purplex-ldap/core`(이벤트 줄) | native-engineer | `purplex-ldap-tests`(신설) |
| `purplex-rules/core`(후킹 설정 문서, C ABI) | native-engineer | `purplex-rules-tests` |
| `purplex-agent/src/Purplex.Agent.Core` | core-engineer | `Purplex.Agent.Core.Tests` |
| `purplex-agent/src/Purplex.Agent.Infrastructure` | adapter-engineer | `Purplex.Agent.Core.Tests`, `Purplex.Agent.Integration.Tests`(S-87, S-88) |
| `purplex-agent/src/Purplex.Agent.Communication`(신설) | adapter-engineer | `Purplex.Agent.Communication.Tests`(신설), `Purplex.Agent.Integration.Tests`(S-78~S-86, S-96, S-97) |
| `purplex-agent/src/Purplex.Agent.Service` | adapter-engineer | `Purplex.Agent.Service.Tests` |
| 의존 방향 | adapter-engineer | `Purplex.Agent.Architecture.Tests` |
| `contracts/shared-rule-memory/`, `contracts/hook-config/`, `contracts/ldap-event/` | test-engineer | 4.5절의 양쪽 |

같은 변경에서 고칠 문서와 하네스 파일입니다. 이 스펙이 승인된 뒤 메인 세션이 맡깁니다.

| 파일 | 고칠 내용 |
| --- | --- |
| `docs/dev/rules-abi.md` | 상수 `KIND` 4, 구조체, 함수 37개, 바인딩 20개 |
| `docs/operations.md` | 설정 키 6개, 상태 사유 `LDAP rules file invalid:`, 두 파일의 위치 |
| `docs/dev/native-rules.md`, `.claude/skills/native-hook-safety/` | `fault_barrier`가 하드웨어 오류도 잡는다는 설명(PRD FR-LDAP-15). RULE-001 Q8의 "SEH를 잡지 않음"은 `purplex-rules`에만 해당합니다 |
| `.claude/skills/cross-boundary-contracts/` | 이벤트 줄 위치를 `purplex-ldap/host/event_line.cpp`에서 `purplex-ldap/core/`로 |
| `contracts/README.md` | `shared-rule-memory/`의 쓰는 쪽 칸에 C# 추가, `hook-config/`의 쓰는 쪽에 `purplex-rules-tests` 추가 |
| `tools/gates/AffectedTargets.ps1` | `hook-config`에 `purplex-rules-tests` 추가, `Purplex.Agent.Communication.Tests` 연결 확인 |
| AGT-001 `scenarios.md` S-36, `docs/e2e-test-scenario.md` | 내보내기 수 29개 → 37개 |
| `docs/specs/README.md` | 이 스펙의 표 줄 |
| HAR-002 BR-10 | `Integration.Tests`의 참조에 `Purplex.Agent.Communication` 추가 |
| HAR-002 BR-2, Q2 | Q20 참고 |
| `tools/integration/integration-tests.example.json` | BR-98의 키 다섯 개 |

## 8. 승인 지점

`docs/harness-guide.md` 13.4절 기준입니다.

1. **스펙 승인**: 상태를 `approved`로 바꾸기 전에는 테스트도 구현도 시작하지 않습니다. 사용자 위임에 따라 메인 세션이 질문을 권장안으로 정하고 변경 이력에 남깁니다.
2. **경계 계약 신설**: 4.1절 머리말, 4.2절 ABI, 4.4절 이벤트 줄, 적용 보고, 설정 키, 4.6절 이력 파일.
3. **안전 방향(fail-open/closed)**: 사람의 승인 대상입니다. `fault_barrier`의 코드 목록(BR-42), 시작 때 빈 규칙·`.bak`(BR-58, 사용자 결정 2로 승인됨), 시작 때 함수 위치 실패로 문서를 쓰지 않는 경우(BR-58, 위임 결정), 되돌리기(BR-69, BR-73), 관리 줄 우선(BR-37).
4. **hook 경로 동작**: 큐 넣기의 잠금 없는 구현(BR-35), 후킹 스레드의 줄 만들기(3.6절).
5. **테스트 기대값 변경**: AGT-001 S-36의 내보내기 수. 스펙을 먼저 고치고 변경 이력에 남깁니다.
6. **하네스 변경**: HAR-002의 `@integration`이 먼저 들어와야 합니다. `AffectedTargets.ps1`과 `contracts/README.md`도 바뀝니다.
7. **새 프로젝트**: `Purplex.Agent.Communication`, `Purplex.Agent.Communication.Tests`, `purplex-ldap-tests`. 새 NuGet은 없습니다.
8. **멈추는 관문**: `git commit`·`push`·PR은 사용자가 요청할 때만 합니다. 이 스펙의 시험은 설치, 서비스 등록, 주입, 실제 DC 시험을 하지 않습니다.

## 9. 확인 필요 질문

각 질문에 권장안을 적었습니다. 위의 BR은 권장안으로 썼습니다.

- **Q1. "현재 칸 번호" 필드를 둘까요?** 권장: 두지 않고 일련번호의 홀짝으로 정합니다(BR-2). 두 값이 어긋나는 상태가 없고, 공개가 쓰기 한 번으로 끝납니다. 대안: PRD대로 필드를 둡니다. 8바이트 안에 함께 넣어야 하고 읽는 쪽 확인이 늘어납니다.
- **Q2. 찢어진 읽기를 어떻게 막을까요?** 권장: 빈 칸에 다 쓴 뒤 일련번호를 공개하고, 읽는 쪽이 복사 뒤 다시 확인합니다(BR-5, BR-10). 쓰는 도중 에이전트가 죽어도 이전 문서가 유효합니다. 대안: 일련번호를 쓰기 시작 때 홀수로 바꾸는 방식입니다. 쓰는 도중 죽으면 읽는 쪽이 영원히 기다립니다.
- **Q3. `NativeEventQueueMaxLines`를 DLL에 어떻게 전할까요?** 권장: 칸 정보에 넣습니다(BR-3). DLL은 설정 파일을 읽지 않습니다. 대안: `LdapHookConfig`에 키를 더합니다. 부록 A.10이 바뀌고 해석기가 커집니다.
- **Q4. `config_updated`에 어떤 해시를 실을까요?** 권장: 문서 해시와 규칙 묶음 해시를 둘 다 싣습니다(BR-31). 문서 해시는 어떤 칸을 읽었는지를, 규칙 묶음 해시는 두 파서가 같은 규칙을 읽었는지를 알려 줍니다. 대안: 규칙 묶음 해시만 싣습니다. 필드는 하나 줄지만 함수 위치나 로그 경로가 다른 문서를 구별하지 못합니다.
- **Q5. `RulesetHash`를 어떤 형식으로 쓸까요?** 권장: 16자리 소문자 16진수 글자입니다(BR-26). 대안: JSON 숫자입니다. 원본 동작과 같지만 53비트를 넘는 값을 잃는 도구가 있습니다.
- **Q6. 값이 없는 키도 쓸까요?** 권장: 항상 씁니다(BR-25). 예시 파일 비교가 쉽고 읽는 쪽 분기가 줄어듭니다. 대안: `NewDn`과 `RequestValueSize`만 조건부로 씁니다. 줄이 조금 짧아지지만 형식이 둘이 됩니다.
- **Q7. 큐 넣기에 잠금을 쓸까요?** 권장: 쓰지 않습니다(BR-35). FR-LDAP-14가 요청 경로의 잠금을 금지합니다. 대안: 아주 짧은 잠금입니다. 구현은 쉽지만 PRD를 고쳐야 하고 LSASS 스레드가 기다릴 수 있습니다.
- **Q8. 관리 줄을 따로 셀까요?** 권장: 따로 세고 먼저 보냅니다(BR-37). 일반 이벤트가 많을 때 `config_updated`가 버려지면 정상 배포가 되돌려집니다. 대안: 일반 줄과 같은 큐입니다. 단순하지만 위 위험이 남습니다.
- **Q9. 줄 상한을 얼마로 할까요?** 권장: 4 MiB입니다(BR-29). 문자열 1 MiB 상한(FR-LDAP-16)이 있는 필드가 여러 개이고, 에이전트 메모리를 보호해야 합니다. 대안: 상한을 두지 않습니다. 잘못된 줄 하나가 에이전트 메모리를 키울 수 있습니다.
- **Q10. 하드웨어 오류 코드는 무엇일까요?** 권장: BR-42의 여덟 개입니다. 원본 동작의 일곱 개에 정수 0 나눔을 더했습니다. 판정 코드의 버그로 날 수 있고 LSASS를 죽이지 않는 쪽이 낫습니다. 대안: 일곱 개만 둡니다. `docs/dev/native-rules.md`와 `native-hook-safety` Skill의 "C++ 예외만 잡음"은 PRD FR-LDAP-15와 맞지 않으므로 어느 쪽이든 고쳐야 합니다.
- **Q11. 공유 메모리·파이프 코드를 어디 둘까요?** 권장: 새 `Purplex.Agent.Communication`입니다(BR-95). 아키텍처 테스트가 이미 이 역할을 알고 있고 Phase 5·6의 통신도 여기로 옵니다. 대안: `Infrastructure`에 둡니다. 프로젝트는 안 늘지만 나중에 옮겨야 합니다.
- **Q12. 호스트 시작 경로를 언제 연결할까요?** 권장: 2b입니다(BR-94). 함수 주소가 없으면 문서를 만들 수 없습니다. 대안: 2a에서 설정 스위치로 연결합니다. 쓰지 않는 스위치가 생기고 개발 PC에서 `Global\` 객체가 만들어질 위험이 있습니다.
- **Q13. 포털 입구가 없는데 포털 배포 되돌리기를 지금 만들까요?** 권장: 판단과 파일 복원을 지금 만들고 단위 테스트로 확인합니다(BR-75). 위임 범위의 FR-RULE-32a 파일 경로 부분이고, Phase 5는 입구만 잇습니다. 대안: Phase 5로 미룹니다.
- **Q14. fail을 언제까지 유지할까요?** 권장: 되돌린 문서가 확인돼도 유지하고, 다음 새 문서가 확인되면 없앱니다(BR-74). 요청한 문서가 적용되지 않았다는 사실을 운영자가 놓치지 않습니다. 대안: 되돌린 문서가 확인되면 없앱니다. 금방 정상으로 보여 원인을 놓치기 쉽습니다.
- **Q15. `config_rejected`의 내부 번호는 무엇일까요?** 권장: 267, event_type `CONFIG_REJECTED`입니다(BR-82). Collector와 합의가 필요합니다. 대안: 266을 함께 쓰고 사유로 구별합니다.
- **Q16. 관리 이벤트를 처리량 제한에서 뺄까요?** 권장: 뺍니다(BR-81). 제한에 걸린 `config_updated`는 정상 배포를 되돌립니다. PRD의 ②→③ 순서와 다르므로 10절에 적었습니다. 대안: PRD 순서대로 합니다.
- **Q17. 시작 때 규칙이 깨진 경우의 사유 문구는 무엇일까요?** 권장: `LDAP rules file invalid: …`입니다(BR-58). FR-HEALTH-02에 없는 경우라 새로 둡니다. 대안: `LDAP rules not applied by hook: …`를 함께 씁니다. 원인이 파일인지 DLL인지 구별하지 못합니다.
- **Q18. 파일 감시의 대기 시간은 얼마일까요?** 권장: 500ms입니다(BR-53). 원본 동작과 같고 `RuleCheckIntervalSec`의 기본값보다 짧습니다. 대안: 설정 키로 둡니다. 지금은 바꿀 이유가 없습니다.
- **Q19. 후킹 설정 문서는 어디서 만들까요?** 권장: `purplex-rules`에서 만듭니다(4.2절). 만드는 코드와 해석하는 코드가 한 곳에 있어 어긋나지 않습니다. 대안: C#에서 글자를 이어 붙입니다. ABI는 줄지만 같은 형식을 두 언어로 관리합니다.
- **Q20. 실제 공유 메모리·파이프 시험은 어느 등급일까요? (HAR-002와 맞춰야 합니다)** 결정: 이 스펙대로 S-78~S-88을 `@integration`으로 두고 HAR-002 BR-2를 고쳤습니다. 실제 OS 자원을 쓰는 시험은 시간에 민감하고 권한에 따라 결과가 달라서 빌드에 두면 흔들립니다.
- **Q21. 연결이 끊겼다가 붙으면 시간을 어떻게 잴까요?** 권장: 끊기면 멈추고 다시 연결되면 처음부터 잽니다(BR-66). 보고가 DLL 큐에 남아 있을 수 있어 재연결 직후에 시간 초과가 나면 안 됩니다. 대안: 처음 쓴 시각부터 계속 잽니다.
- **Q22. 되돌릴 마지막 적용 문서가 없으면 어떻게 할까요?** 권장: 공유 메모리는 그대로 두고 fail을 유지합니다(BR-71). 확인되지 않은 문서를 "이전 문서"라고 부를 수 없습니다. 대안: `.bak`을 다시 정규화해 씁니다. 그 문서도 적용된 적이 없을 수 있습니다.
- **Q23. 이벤트의 `Scope` 글자는 무엇일까요?** 권장: `base`, `onelevel`, `subtree`입니다(4.4절). Collector가 받는 값과 같아 변환이 없습니다. 대안: 규칙 문서의 표준형을 그대로 씁니다. 규칙과 표기는 같아지지만 Phase 6에서 변환이 필요합니다. Collector가 받는 값은 Phase 6 전에 다시 확인해야 합니다.

## 10. PRD 후속 수정

이 스펙은 PRD를 고치지 않습니다. 승인되면 아래 항목을 같은 변경에서 PRD에 반영합니다.

| PRD 위치 | 지금 | 바꿀 내용 | 근거 |
| --- | --- | --- | --- |
| 0.5절, FR-LDAP-07 | 머리말에 현재 칸 번호, 문서 길이, 문서 해시, 확인 주기 | 현재 칸은 일련번호의 홀짝. 길이, 해시, 주기는 칸 정보 | BR-2, BR-3, Q1 |
| 0.5절, FR-PIPE-01 | 줄 수 상한을 설정으로 조절 | 값이 칸 정보로 DLL에 전달됨 | BR-3, Q3 |
| FR-LDAP-09a, FR-RULE-32, 7장 규칙 적용 보고 | `config_updated`(일련번호, 문서 해시, 규칙 수) | 규칙 묶음 해시 추가, 키 이름 `ConfigSequence`, `DocumentHash`, `RulesetHash`, `RuleCount` | BR-31, Q4 |
| 7장 이벤트 필드 | `NewDn`, `RequestValueSize` 없음. `RulesetHash` 형식이 없음 | 두 키 추가(FR-COLLECT-07의 12개에 필요), `RulesetHash`는 해시 글자 | BR-26, 4.4절 |
| FR-PIPE-01, FR-PIPE-04 | 상한이 하나 | 관리 줄·관리 버퍼는 1,024로 따로 셈 | BR-37, BR-84, Q8 |
| FR-PIPE-05 | ②가 ③보다 앞서 모든 이벤트에 적용 | 관리 이벤트는 ②를 건너뜀 | BR-81, Q16 |
| FR-COLLECT-09 | 내부 번호 257~266 | 267 `CONFIG_REJECTED` 추가 | BR-82, Q15 |
| FR-HEALTH-02 | 규칙 파일 깨짐 사유 없음 | `LDAP rules file invalid: …` 추가 | BR-58, Q17 |
| 7장 ABI 함수 수 | 29개 | 37개 | 4.2절 |
| FR-PIPE-01 또는 7장 | 줄 길이 상한 없음 | 4 MiB | BR-29, Q9 |

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-05 | 초안 작성(draft) | PRD 16장 Phase 2의 2a, 사용자 결정 12개와 테스트 등급(`artifacts/00-input.md`) |
| 2026-11-05 | approved(사용자 위임으로 메인 세션 결정). Q1~Q19·Q21~Q23은 권장안대로, Q20은 `@integration`으로 결정. BR-53 알림 목록에 삭제 추가(BR-56·S-44·S-88과 맞춤). 10절 PRD 후속 수정을 같은 변경에서 반영, Collector 확인이 필요한 Q15·Q23은 PRD Q-16으로 등록. Q10에 따라 `native-rules.md`·`native-hook-safety`의 "C++ 예외만 잡음" 설명 수정. AGT-001 S-36 내보내기 수를 36개로 변경 | 승인 지점 1~7. 안전 방향 항목(BR-42·BR-69·BR-37)은 최종 보고의 "사람 확인 권장"에 적음 |
| 2026-11-05 | BR-11a 추가: 3, 4단계 오류는 일련번호를 다시 읽어 바뀌었으면 재시도로 처리. `build`·`parse`의 "상태는 실패"는 호출 상태 0, 판정 `REJECTED`, 오류 목록으로 확정. 4.3절에 없는 거부 문구는 `contracts/hook-config/*.errors.txt`를 기준으로 하고, 입력 하나당 오류는 한 줄 | 네이티브 test-engineer 보고: S-06(거부 0번)과 BR-10이 겹칠 때의 공백. 시나리오 기대값은 바뀌지 않음 |
| 2026-11-05 | BR-99·AC-36·S-91·S-92 추가, 새 함수 `purplex_rules_result_updated_at`으로 내보내기 37개·바인딩 20개. 경고 억제 2건 기록: `EventMemoryQueue`의 CA1711, `IAgentLog.Error`의 CA1716(둘 다 줄 단위 `SuppressMessage`, 전역 설정은 그대로). 머리말은 첫 쓰기만이 아니라 쓸 때마다 확인(128바이트라 비용이 작고, 첫 쓰기 실패를 따로 다루지 않아도 됨) | Core 구현 중 `RuleSummary`에 `updatedAt`이 없어 4.6절의 이력 값이 비는 공백을 발견. C#에서 문서를 다시 읽으면 해석이 두 곳이 되므로 ABI로 넘김. 두 이름은 테스트 계약이 정했고 이 프로젝트는 C#만 씀 |
| 2026-11-05 | 시나리오 S-93~S-99 추가(92개에서 99개), AC-37~AC-41 추가, AC-9·AC-12·AC-20·AC-34 수정. BR 변경: BR-6(공개 뒤 알림만 실패하면 성공과 경고 `변경 알림을 켜지 못했습니다 (오류 <코드>)`), BR-15·BR-16(DACL·ACE 풀이, `docs/glossary.md`에도 추가), BR-17(쓰기 실패 때 상태 사유), BR-45·BR-46(`CreateNamedPipe`를 직접 불러 "첫 인스턴스만" 플래그 없이 만듦, 먼저 있던 파이프와 옛 클라이언트 처리), BR-47(실패 원인에 접근 거부 포함), BR-50(잘못된 UTF-8, `ConfigSequence` 필수), BR-58(함수 위치 실패는 깨짐이 아니고 사유는 `LDAP rules not applied by hook: 함수 위치를 구하지 못했습니다`), BR-73(새 문서를 쓰면 실패 일련번호를 지움), BR-74(표에 두 경우 추가), BR-93(`abc`이면 허용 문구 `RuleCheckIntervalSec보다 큰 정수`, 오류 한 줄). 시나리오 예시 추가: S-23, S-38, S-74. S-18의 함수 7개를 후킹 설정 문서 함수로 밝힘. 문서 정리: BR-99를 BR-98의 표 뒤로 옮김, AC-12를 함수 8개로 맞춤, 4.2절에 `purplex_rules_result_updated_at`과 에이전트가 부르는 함수 설명 추가, 범위 밖 표에 2b 일 3건과 2c 일 1건 추가, 8절 3번에 BR-58·BR-73 추가, `docs/operations.md`에 7절 내용 추가, AGT-001 이력에 36개에서 37개로 바꾼 줄 추가. clean-room 이름 교체: `EventRateLimiter`→`EventThrottle`, `RuleApplyResult`→`RulePublishOutcome`, `RecentEventsFileWriter`→`EventTailFile`. 금지어 등록: `EventRateLimiter`, `RuleApplyResult`, `RecentEventsWriter`(`tools/cleanroom/legacy-identifiers.txt`). `purplex-ldap` 이벤트 줄 위치를 `purplex-ldap/host/event_line.cpp`에서 `purplex-ldap/core/event_line.*`로 수정(`.claude/skills/cross-boundary-contracts/`). 승인은 사용자 위임으로 메인 세션 결정 | 근거는 Phase 2a 코드 리뷰(`artifacts/final/review-report.md`). 이름 교체와 금지어 등록의 사유: 앞의 두 이름은 기존 제품의 타입 이름과 같고 `RecentEventsFileWriter`는 기존 `RecentEventsWriter`와 닮았습니다. 구조는 복사가 아니지만 clean-room 원칙은 이름이 닮는 것도 금지합니다. 금지어 목록에 없어서 게이트 `cleanroom`이 잡지 못했으므로 등록해 다시 들어오지 못하게 합니다 |
| 2026-11-05 | BR-58: 함수 위치 실패를 표의 다른 행보다 먼저 봄(규칙 파일이 없거나 깨진 경우 포함), S-38 예시 2행. BR-50: `config_rejected`의 `ConfigSequence`도 필수 키, S-23 예시 1행 | spec-writer 미결 사항 2건을 메인 세션이 권장안으로 결정(사용자 위임). 문서가 없는데 "빈 규칙으로 시작했습니다"라고 알리는 거짓 사유를 없앰. 기존 예시의 기대값은 그대로 |
| 2026-11-05 | BR-45·BR-46·AC-39·S-97 변경: `CreateNamedPipe` 직접 호출 결정을 철회. S-97의 기대를 "재시도 대기"에서 "만들기 성공, 연결 대기"로 바꿈. S-74 예시에 `-1` 행 추가 | 테스트 실행 결과: 서버 쪽 핸들이 닫히면 옛 클라이언트가 남아 있어도 접근 거부 없이 새 인스턴스가 만들어짐. 리뷰의 "첫 인스턴스만" 걱정은 이 경로에서 재현되지 않음. 기대값은 측정 결과에 맞춰 더 엄격해짐(실패 없음을 요구). 사용자 위임으로 메인 세션 결정 |
| 2026-11-05 | BR-74: 쓰기 실패 사유는 실패 뒤에 쓴 문서의 확인으로만 사라짐, S-94 예시 1행. BR-6: 알림 실패 경고를 로그에 남김, S-99 Then 1줄. BR-23: 1~3단계 실패 때 함수 위치로 가지 않음, S-43 Then 1줄. BR-46 둘째 항목을 측정 결과에 맞춤. `EventStages.RateLimiter`를 `Throttle`로 바꿈(clean-room) | Phase 2a 재확인 리뷰 R1~R5. 사용자 위임으로 메인 세션 결정. 기존 예시의 기대값은 그대로 |
| 2026-11-05 | implemented. 범위 밖 표에 2b 일 4줄 추가 | 게이트 32/32, integration 27/27, 결함 주입 25/25, 최종 재확인 리뷰 Blocker 0·Major 0. Minor 3건과 미확정 2건은 2b의 시작 경로 연결과 함께 처리 |
| 2026-11-11 | BR-80에 `Queue full`이 켜지고 꺼질 때의 로그 두 줄 추가, AC-42와 시나리오 S-100·S-101 추가 | Phase 2 PRD 점검: 가득 참 표시를 읽는 코드가 없어 운영자가 볼 수 없었음(PRD FR-PIPE-04). 상태 응답 표시는 Phase 7(PRD D-41). 사용자 지시 2026-11-11 |
| 2026-11-11 | BR-80 예시 숫자를 고침(1개를 꺼내면 꺼짐), 다시 가득 차면 경고를 다시 남김을 적음, AC-42에 서비스 조립 확인을 더하고 시나리오 S-102 추가, S-100에 서비스 조립 확인 한 줄 | 리뷰(`artifacts/final/review-phase2-tidy.md`) Minor 5·6·7. 사용자 지시 2026-11-11 범위 안의 정리 |
| 2026-11-11 | 일반 이벤트 키 `InputLimit`(19번, 뒤 두 키 번호가 하나씩 밀림), 관리 이벤트 `dll_counters`(번호 268), 예시 id 두 개 추가. 기존 예시 다섯 개(`search-blocked`·`add-allowed`·`modifydn`·`extended`·`escape`)에 `"InputLimit":""`가 들어가 S-19 기대 바이트가 바뀜 | LDAP-004 승인(결정 1·6, 사용자 지시 "권장안대로", 위임 승인) |
| 2026-11-16 | 머리말 +24를 예약 8바이트에서 보고 주기 4바이트와 예약 4바이트로 나눔, 예시 hex의 +24가 30이 됨(S-01 기대값), `sample-seq1-report10.hex` 추가. 형식 버전은 1 그대로. 상태는 implemented 그대로 | LDAP-005 승인(2026-11-16, 사용자 위임). 경계 계약과 테스트 기대값 변경은 스펙 변경이므로 여기에 남김 |
| 2026-11-16 | BR-5의 쓰기 순서에 머리말 +24 쓰기를 더함(칸 정보 뒤, 일련번호 공개 앞). S-07·S-89의 쓰기 단계 기대값에 `interval`이 `info`와 `seq` 사이로 들어감. 상태는 implemented 그대로 | LDAP-005 BR-6. test-engineer가 짚은 승인 목록 밖의 기대값 변경을 메인 세션이 확인해 승인 |
| 2026-11-30 | 4.4절 일반 이벤트 키에서 16번 `MatchedRuleJson`을 지우고 뒤 키 번호를 하나씩 당김(키 21개 → 20개), 표 아래에 예전 DLL 줄 처리 문장을 더함. BR-88을 전송 결과 세 가지와 "실패마다 경고하지 않음"으로 고침. S-19의 시나리오 글자는 그대로이고, 예시 `search-blocked`·`add-allowed`·`modifydn`·`extended`·`escape`의 기대 바이트에서 `,"MatchedRuleJson":""`가 빠짐(`contracts/ldap-event/`, test-engineer). 상태는 implemented 그대로 | COLL-001 승인(2026-11-30, 사용자 지시 "match_rule_json은 더 이상 만들지 않는다", PRD D-47). 경계 계약과 테스트 기대값 변경은 스펙 변경이므로 여기에 남김 |
| 2026-11-30 | PIPE-001 승인 반영: BR-88("다시 보낼 수 있음"과 예외는 WAL 쓰기 대기열로, "보낼 수 없음"만 실패, PIPE-001 BR-7·BR-8), BR-89(보강 값이 있을 때만 `objectType`·`childCount` 키, PIPE-001 4.5절)에 "PIPE-001로 바뀜"을 적음. 테스트 기대값 변경: S-63의 Examples를 결과 셋(보낼 수 없음 → 실패 1, 다시 보낼 수 있음·예외 → 실패 0과 쓰기 대기열 1개)으로 나눔. 상태는 implemented 그대로 | PIPE-001 10절, 8절 승인 지점 4 |
| 2026-12-08 | PORTAL-004 승인 반영: BR-65(갱신의 일련번호 목록), BR-66(3번 다시 쓰기, 끊기면 수를 0으로), BR-67·BR-68(갱신이 쓴 어느 일련번호든), BR-69·BR-72·BR-74(시간 초과를 응답 없음과 경고 `warn`으로), BR-73(갱신의 일련번호 전체), BR-74(다시 쓰기의 쓰기 실패는 사유 없음), 4.6절 `notApplied`를 고침. 시나리오 S-48·S-49·S-53·S-54·S-98을 고침 | PORTAL-004 10절(바뀌는 기존 규칙·시나리오) |
| 2026-12-10 | 사용자 지시(PORTAL-002 BR-12): 포털 배포가 DLL에서 거부되거나 보고가 없어도 규칙 파일은 되돌리지 않고 공유 메모리만 되돌림. S-47, S-48, S-50, S-56의 기대값을 바꿈 |
| 2026-12-28 | BR-87·S-62: 메모리 큐가 차면 새로 들어온 이벤트를 버림(전에는 가장 오래된 것) | 사용자 지시(2026-12-28): 디스크가 가득 차면 안 되고, 90%부터는 현재의 이벤트를 잃게 함 |
| 2026-12-28 | BR-89: 최근 이벤트 줄 끝의 AD 정보 보강 키를 없앰. 키 8개는 그대로 | 사용자 지시(2026-12-28, PIPE-001 3.8절) |
