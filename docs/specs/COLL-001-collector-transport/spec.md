# COLL-001 Collector 전송 (Phase 6a)

상태: implemented

**쉽게 말하면**: 지금 에이전트는 DLL이 보낸 이벤트를 메모리 큐까지 받아 두고, 실제로는 아무 곳에도 보내지 않습니다(Phase 2의 D-34, 수만 세는 가짜 전송 창구). 이 스펙은 그 자리에 진짜 Collector 전송을 끼웁니다. 에이전트는 포털이 알려 준 Collector 서버 여러 대에 gRPC로 이벤트를 돌아가며 보내고, 한 대가 죽으면 다음 서버로 넘기고, 3번 연달아 실패하면 상태를 fail로 바꿉니다. 함께 사용자 지시에 따라 "맞은 규칙의 JSON 한 줄"(`matched_rule_json`)을 LDAP DLL이 더 이상 만들지 않고 Collector로도 보내지 않게 바꾸고, 통신 규격 파일(proto)을 저장소에 새로 둡니다. 보내지 못한 이벤트를 디스크에 보관했다가 다시 보내는 일(WAL)은 다음 스펙 PIPE-001이 합니다.

- 배경: 사용자 요청(2026-11-30) "prd의 phase6을 진행하고, match_rule_json은 더 이상 만들지 않는다. collector로도 전달하지 않는다. 관련해서 proto 파일도 변경하기 바람." 기획 입력은 `artifacts/00-input.md`입니다. 메인 세션은 PRD 12장의 "Phase 6은 큐·WAL과 gRPC 전송으로 나눌 수 있다"에 따라 Phase 6을 COLL-001(6a, 이 스펙)과 PIPE-001(6b, 큐·WAL·AD 정보 보강·Windows 이벤트 로그)로 나눴습니다.
- 선행 스펙: LDAP-001(이벤트 줄 4.4절, 메모리 큐 BR-87, consumer BR-88), LDAP-004(이벤트 줄의 `InputLimit`), RULE-002(정책 조회 함수 BR-6, 시나리오 S-05·S-06), RPC-001(RPC 이벤트 줄 4.3·4.4절, 이벤트 번호 4.5절), PORTAL-001(TLS 검증 BR-13·BR-14, 상태 사유, 시험 가짜 BR-64·BR-65), PORTAL-003(Collector 목록 REST BR-44~BR-53·BR-62), AGT-001(설정 오류 문구, 로그 파일 이름), HAR-002(테스트 등급).
- 관련 기준 문서: PRD 5.5절 FR-COLLECT-01~12, 5.6절 FR-PIPE-05·06, 5.7절 FR-HEALTH-02·06, 5.9절 설정 표, 7장 계약 표의 "규칙 해석 DLL"·"LDAP 이벤트 파이프"·"Collector gRPC" 행, 12장 Phase 6 행, 14장 이름 표, D-15, D-34, D-44, Q-2, Q-16; `docs/dev/rules-abi.md`, `docs/operations.md` 설정 표, `contracts/README.md`.

## 1. 목표 / 범위 밖

### 목표

1. LDAP DLL, `purplex-rules.dll`, 에이전트, 예시 파일에서 `matched_rule_json`(맞은 규칙의 JSON 한 줄)을 없앱니다. `matched_rule_name`(맞은 규칙의 이름)은 그대로 둡니다.
2. Collector와 주고받는 통신 규격 파일(proto)을 `contracts/collector-grpc/`에 새로 둡니다. 기존 Collector의 필드 번호와 형식을 지키고, 없앤 필드 30은 예약합니다.
3. 정규화된 LDAP·RPC 이벤트를 Collector 메시지로 바꾸는 규칙을 정합니다. event_type, action, level, IPv4 통일, 시각, 인증 수준 이름이 여기에 들어갑니다.
4. Collector 목록을 주기적으로 다시 묻고, 포털이 안 될 때 Collector에게 직접 묻고, 비상 주소를 쓰는 규칙을 정합니다.
5. 여러 Collector에 돌아가며 보내기(라운드 로빈), 실패하면 다음 노드로 넘기기, 실패한 노드를 잠시 쉬게 하기, 3번 연속 실패하면 상태 fail을 정합니다.
6. 스트림을 일정 수·시간마다 바꾸는 규칙, 오류가 난 스트림을 버리는 규칙을 정합니다.
7. mTLS(서로 인증서로 신원을 확인하는 암호화)의 설정, 인증서 읽기, 서버 인증서 검증, 오류 문구를 정합니다.
8. 전송 결과를 "보냄 / 다시 보낼 수 있음 / 보낼 수 없음" 세 가지로 돌려주는 경계를 정합니다. PIPE-001이 이 결과를 받아 WAL에 씁니다. PIPE-001 전까지는 실패한 이벤트를 세고 버립니다.
9. `SentEventLogEnabled`가 켜졌을 때 실제로 보낸 이벤트를 남기는 파일의 형식을 정합니다.
10. 개발 PC에서 시험하는 방법과 등급(unit·integration·manual)을 정합니다.

### 범위 밖

| 항목 | 맡는 곳 | 이 스펙이 넘기는 것 |
| --- | --- | --- |
| 실패한 이벤트를 WAL에 쓰고 다시 보내기(FR-PIPE-06~10), WAL 상태 사유 | PIPE-001 | 전송 결과 세 가지(BR-65·BR-66), 이벤트마다 한 번 정한 message_id(BR-20) |
| 종료할 때 메모리 큐를 WAL로 옮기기(FR-PIPE-11) | PIPE-001 | 멈춤 순서(BR-78) |
| AD 정보 보강(FR-PIPE-05 ⑤) | 없앰(2026-12-28 사용자 지시, PIPE-001 3.8절) | 없음 |
| Windows 이벤트 로그 출력(FR-PIPE-05 ⑥, FR-PIPE-13), LDAP 이벤트의 심각도 표기 | PIPE-001 | LDAP 심각도 규칙(BR-23) |
| 보안 로그 5712(Windows 내장 RPC 필터 판정)를 Collector로 보내기(D-44가 Phase 6으로 미룸) | 이 스펙에서 하지 않음(Q24) | 없음 |
| 상태 정보의 "gRPC 연결 여부" 필드(FR-HEALTH-03), Prometheus 지표(FR-HEALTH-05) | Phase 7 | 채널별 연속 실패 수(BR-54) |
| `sent-logs` 파일 정리·압축(FR-LOG-02) | Phase 7 | 파일 이름 규칙(BR-70) |
| 설치 프로그램이 인증서 경로를 채우기(FR-COLLECT-06의 기본값) | Phase 8 | 설정 키(4.6절) |
| Collector 서버 쪽 구현(새 서비스 이름, 필드 30 예약 반영) | Collector 담당(저장소 밖) | proto 파일(4.2절), 호환 시험 항목(S-71) |
| 포털 REST 요청·응답 읽기 규칙 | PORTAL-003 | 그대로 씀. 반복 로그 줄이기만 바꿈(BR-39) |
| functional 등급 테스트 | 뒤로 미룸 | HAR-002 |

## 2. 용어

이 스펙에서 처음 나오는 말입니다. Collector, Collector 노드, 이벤트, 외부 시스템은 `docs/glossary.md`에 있습니다.

- **gRPC**: 구글이 만든 원격 호출 방식입니다. HTTP/2 연결 위에서 메시지를 주고받습니다. 에이전트는 gRPC로 Collector에 이벤트를 보냅니다.
- **protobuf(프로토콜 버퍼)**: gRPC 메시지의 형식을 정하는 언어이자 바이트 형식입니다. 형식 정의 파일을 **proto 파일**이라고 부릅니다(확장자 `.proto`).
- **필드 번호**: proto 메시지의 필드마다 붙인 번호입니다. 바이트에는 필드 이름이 아니라 이 번호가 실립니다. 그래서 번호를 바꾸면 받는 쪽이 값을 다른 필드로 읽습니다.
- **예약(reserved)**: 없앤 필드의 번호와 이름을 다시 쓰지 못하게 proto 파일에 적어 두는 것입니다. 예전 프로그램이 보낸 값을 새 필드로 잘못 읽는 일을 막습니다.
- **클라이언트 스트리밍**: 연결을 한 번 열고 에이전트가 메시지를 계속 밀어 넣는 gRPC 호출 방식입니다. 에이전트가 스트림을 닫으면 Collector가 응답 하나(받은 수, 실패한 수)를 돌려줍니다.
- **스트림**: 위 호출 하나가 열려 있는 동안의 통로입니다. 노드 하나에 LDAP 스트림 하나와 RPC 스트림 하나가 열릴 수 있고, 둘은 같은 HTTP/2 연결을 나눠 씁니다.
- **채널**: 이 스펙에서는 이벤트 종류별 전송 길을 뜻합니다. `LDAP gRPC`와 `RPC gRPC` 두 채널이 있습니다. 상태 사유에 이 글자가 그대로 들어갑니다.
- **라운드 로빈**: 여러 노드에 차례로 돌아가며 하나씩 보내는 방식입니다. 노드가 A, B, C면 A, B, C, A, B, C 순서로 보냅니다.
- **다음 노드로 넘기기(failover)**: 고른 노드가 실패하면 같은 이벤트를 다음 노드로 보내는 일입니다.
- **쉬는 시간**: 실패한 노드를 잠시 고르지 않는 시간입니다. 죽은 노드에 이벤트마다 연결을 시도해 시간을 버리지 않으려는 것입니다.
- **찾은 목록**: 포털이나 Collector에게서 마지막으로 받은, 실행 중인 Collector 노드 목록입니다. LDAP과 RPC가 같은 목록을 씁니다.
- **비상 주소**: 설정 파일의 `LdapCollectorUrls`·`RpcCollectorUrls`에 운영자가 적어 둔 Collector 주소입니다. 찾은 목록이 비어 있을 때만 씁니다.
- **전송 대상**: 채널 하나가 지금 보내는 노드 주소의 목록입니다.
- **mTLS**: 서버와 클라이언트가 서로 인증서로 신원을 확인하는 TLS입니다. 에이전트는 클라이언트 인증서와 개인키를 내밀고, Collector 인증서를 CA로 확인합니다.
- **전송 결과**: 전송 창구가 이벤트 하나마다 돌려주는 값입니다. 보냄, 다시 보낼 수 있음, 보낼 수 없음 중 하나입니다.

## 3. 동작 규칙

### 3.1 맞은 규칙 JSON 만들지 않기

사용자가 `matched_rule_json`을 더 이상 만들지 않고 Collector에도 보내지 말라고 지시했습니다. 이 값을 만드는 곳은 LDAP DLL 하나이고, 값을 꺼내는 함수는 `purplex-rules.dll`에 있습니다. 아래 규칙은 만드는 곳부터 받는 곳까지 차례로 없앱니다.

- BR-1: LDAP DLL은 일반 이벤트 줄(LDAP 요청 하나의 판정 결과)에 `MatchedRuleJson` 키를 쓰지 않습니다. 남는 키는 20개이고, `RulesetHash` 바로 뒤가 `ExemptedRuleIndex`입니다. 순서는 4.3절 표입니다.
  - 예: 지금 줄의 `…,"RulesetHash":"a9ee143f9e6e3aaa","MatchedRuleJson":"","ExemptedRuleIndex":-1,…`는 `…,"RulesetHash":"a9ee143f9e6e3aaa","ExemptedRuleIndex":-1,…`가 됩니다.
- BR-2: LDAP DLL은 판정 뒤에 맞은 규칙의 JSON을 꺼내지 않습니다. 맞은 규칙의 이름(`MatchedRuleName`)과 면제 규칙의 번호·이름(`ExemptedRuleIndex`·`ExemptedRuleName`)은 지금처럼 채웁니다. 허용이든 차단이든 맞은 규칙이 있으면 이름을 채우고, 없으면 `""`입니다(FR-COLLECT-08의 이름 부분).
- BR-3: 줄 하나의 상한 4 MiB(4,194,304바이트, 줄바꿈 포함)와 넘는 줄을 버리고 유실로 세는 규칙은 그대로입니다. 키가 하나 빠지므로 값이 빈 경우 같은 이벤트의 줄은 21바이트(`,"MatchedRuleJson":""`) 짧아집니다.
- BR-4: 에이전트는 이벤트 줄의 `MatchedRuleJson` 키를 읽지 않습니다. 줄에 이 키가 있어도 그 줄을 버리지 않고, 다른 값은 지금처럼 읽습니다. 지금 읽기 규칙(이름으로 찾고 모르는 키는 보지 않음)을 그대로 씁니다.
  - 이유: 에이전트를 바꿔 설치해도 LSASS에 들어 있는 예전 LDAP DLL은 재부팅 전까지 남아 이 키를 보냅니다. 그 줄을 버리면 재부팅 전까지 LDAP 이벤트를 모두 잃습니다.
- BR-5: 에이전트가 읽은 LDAP 이벤트 값에서 맞은 규칙 JSON 자리를 없앱니다. 최근 이벤트 파일(`recent-events.jsonl`, LDAP-001 BR-89)은 원래 이 값을 쓰지 않으므로 바뀌지 않습니다.
- BR-6: `purplex-rules.dll`은 `purplex_rules_policy_rule_json`을 더 이상 내보내지 않습니다(Q1). 내보내는 함수는 37개에서 36개가 됩니다. ABI 버전(`purplex_rules_abi_version()`)은 1 그대로입니다(Q2).
  - 조사 결과: 이 함수를 부르는 제품 코드는 `purplex-ldap/host/request_dispatch.cpp` 한 곳입니다. 에이전트(C#)는 이 함수를 P/Invoke로 부르지 않습니다(`PurplexRulesNativeMethods.cs`). RPC DLL도 부르지 않습니다. 나머지는 시험 코드(`purplex-rules/tests/policy_lookup_tests.cpp`, `policy_contract_tests.cpp`)입니다.
  - 함수를 없애면 LDAP DLL이 이 함수를 계속 부를 때 빌드가 실패합니다. 그래서 BR-2를 기계가 확인합니다.
- BR-7: 에이전트는 Collector로 맞은 규칙 JSON을 보내지 않습니다. LDAP 메시지의 필드 번호 30과 이름 `matched_rule_json`은 예약합니다(BR-11).
- BR-8: `contracts/ldap-event/`의 일반 이벤트 예시 6쌍(`search-blocked`, `add-allowed`, `modifydn`, `extended`, `escape`, `search-limit-exceeded`)에서 `.jsonl`의 `"MatchedRuleJson":…` 키와 `.fields.tsv`의 `MatchedRuleJson` 행을 지웁니다. 관리 이벤트 예시 5쌍은 원래 이 키가 없어서 그대로입니다.

### 3.2 통신 규격 파일(proto)

Collector는 이 저장소 밖에 있습니다. 그래서 양쪽이 같은 규격을 보도록 규격 파일을 `contracts/`에 두고, 에이전트는 빌드할 때 이 파일에서 코드를 만듭니다(PRD 4.2절 "contracts에 proto").

- BR-9: 규격 파일은 `contracts/collector-grpc/purplex_collector_v1.proto` 한 파일입니다. 세 서비스와 모든 메시지를 이 파일에 둡니다. 내용은 4.2절이 글자 그대로 정합니다.
- BR-10: 패키지는 `purplex.collector.v1`, C# 네임스페이스 옵션은 `Purplex.Agent.Grpc`입니다(PRD 14장). 그래서 gRPC 호출 경로는 아래와 같습니다. Collector는 이 경로로 요청을 받아야 합니다(Q4, 사람 확인).

  | 서비스.메서드 | 호출 경로 | 방식 |
  | --- | --- | --- |
  | `LdapEventCollector.IngestEvents` | `/purplex.collector.v1.LdapEventCollector/IngestEvents` | 클라이언트 스트리밍, `LdapEvent` 여러 개 → `IngestSummary` 하나 |
  | `RpcEventCollector.IngestRpcEvents` | `/purplex.collector.v1.RpcEventCollector/IngestRpcEvents` | 클라이언트 스트리밍, `RpcEvent` 여러 개 → `IngestSummary` 하나 |
  | `AgentClusterService.GetClusterMembers` | `/purplex.collector.v1.AgentClusterService/GetClusterMembers` | 요청 하나 → 응답 하나 |

  - 기존 Collector의 경로는 `/com.neoine.collector.grpc.proto.LdapfwCollectorService/IngestEvents` 등이었고, 목록 조회는 다른 패키지(`collector.agent`)에 있었습니다. 경로가 바뀌므로 Collector가 함께 바뀌기 전에는 연결되지 않습니다.
- BR-11: 필드 번호와 형식은 기존 Collector와 같게 둡니다(FR-COLLECT-11). 번호 표는 4.2절과 `contracts/collector-grpc/field-numbers.tsv`입니다.
  - `LdapEvent`는 `reserved 30;`과 `reserved "matched_rule_json";`을 둡니다.
  - `RpcEvent`는 기존 규격이 비워 둔 10, 16, 24를 `reserved 10, 16, 24;`로 둡니다(Q22).
- BR-12: 메시지 이름은 바이트에 실리지 않으므로 바꿔도 Collector가 받은 바이트를 읽는 데 지장이 없습니다. 이 스펙은 PRD 14장의 `LdapEvent`를 쓰고, 두 서비스가 같은 응답 메시지 `IngestSummary`를 쓰고, 목록 조회 메시지는 `ClusterMembersRequest`·`ClusterMembersReply`·`CollectorMember`로 새로 이름 짓습니다(Q4). 필드 이름(`message_id`, `source_ip` 등)은 PRD가 그 이름으로 부르므로 그대로 둡니다.
- BR-13: 이 파일을 바꾸는 사람은 기존 필드의 번호와 형식을 바꾸거나 예약한 번호를 다시 쓰지 않습니다. 필드를 없앨 때는 번호와 이름을 예약하고, 필드를 더할 때는 쓰지 않은 새 번호를 씁니다. 바꾼 뒤에는 Collector·포털과 호환 시험을 해야 변경이 끝납니다(FR-COLLECT-11).
- BR-14: 에이전트의 C# 코드는 빌드할 때 이 파일에서 만듭니다(Q21의 `Grpc.Tools`). 만든 코드는 저장소에 넣지 않습니다. 제품 코드에서는 Communication 프로젝트 하나만 이 파일을 읽고 클라이언트 쪽 코드만 만듭니다. 시험용 서버 쪽 코드는 시험 프로젝트가 같은 파일에서 따로 만듭니다.
- BR-15: 이 스펙은 새 NuGet 패키지를 더합니다. 새 패키지는 결정 지점입니다(`docs/harness-guide.md` 13.4절, Q21).

  | 패키지 | 쓰는 프로젝트 | 왜 필요한가 |
  | --- | --- | --- |
  | `Google.Protobuf` | Communication | protobuf 메시지 읽기·쓰기 |
  | `Grpc.Net.Client` | Communication | gRPC 클라이언트(HTTP/2). .NET 8의 HTTP 처리 위에서 돎 |
  | `Grpc.Tools` | Communication, 시험 프로젝트(빌드 때만, 배포 파일에 들어가지 않음) | 빌드 때 proto 파일에서 C# 코드 만들기 |
  | `Grpc.AspNetCore` | `Purplex.Agent.Integration.Tests`만 | 루프백 모의 Collector 서버(BR-91). 제품에는 들어가지 않음 |

- BR-16: `contracts/collector-grpc/field-numbers.tsv`는 메시지마다 필드 이름, 번호, 형식, 반복 여부와 예약 번호를 적은 표입니다. 시험은 빌드한 코드의 메시지 정의를 이 표와 비교합니다. 누가 번호를 바꾸면 시험이 실패합니다.

### 3.3 이벤트를 Collector 메시지로 바꾸기

메모리 큐의 이벤트(정규화된 이벤트, LDAP-001 BR-82)를 Collector 메시지로 바꾸는 계산은 모두 에이전트 Core에 둡니다. 계산은 입력만 보고 같은 결과를 내므로 네트워크 없이 시험할 수 있습니다. 예외는 무작위로 만드는 message_id(BR-20)입니다.

- BR-17: 에이전트 Core는 이벤트 하나를 "보낼 값"으로 바꿉니다. 보낼 값은 4.4절 표의 필드 번호마다 정한 값입니다. Communication의 gRPC 어댑터는 그 값을 만든 메시지의 같은 필드에 그대로 옮기고, 다른 계산을 하지 않습니다.
- BR-18: LDAP 이벤트는 늘 4.4절 표의 필드 1~5(메타 정보 5개), 10~21(DLL이 보낸 값 12개), 31(`matched_rule_name`)을 채웁니다(FR-COLLECT-07). 채우는 필드를 고르는 설정은 없습니다. 예전 설정 키 `GrpcOutputMode`와 그 값 `raw`는 없앴습니다(2026-12-14). 설정 파일에 이 키가 남아 있으면 모르는 키로 경고만 하고 시작합니다(BR-76).
- BR-19: RPC 이벤트도 늘 4.4절 표의 필드를 모두 채웁니다.
- BR-20: `message_id`는 UUID 버전 4를 소문자 16진수와 하이픈으로 적은 36글자입니다(예 `3f2b8c1e-6a4d-4f0b-9c2e-7d1a5b6e8f90`). 에이전트는 이벤트 하나에 이 값을 한 번만 정합니다. 같은 이벤트를 다음 노드로 넘기거나 나중에 다시 보낼 때(PIPE-001) 같은 값을 씁니다. Collector가 중복을 가려낼 수 있게 하려는 것입니다.
  - PIPE-001로 바뀜: 값을 정하는 곳이 전송 창구에서 처리 단계로 옮겨졌습니다. 에이전트는 이벤트를 메모리 큐에 넣을 때 값을 한 번 정해 이벤트에 붙이고, 전송 창구는 붙은 값을 그대로 씁니다. 그래서 agent_ip가 바뀌어 메시지를 다시 만들어도, WAL에서 다시 보내도 값이 같습니다(PIPE-001 BR-1~BR-3).
- BR-21: `event_type`은 이벤트의 `Operation`으로 정합니다(FR-COLLECT-09). 대소문자까지 그대로 비교합니다.

  | 채널 | `Operation` | `event_type` |
  | --- | --- | --- |
  | LDAP | `search` / `add` / `delete` / `modify` / `modifydn` / `compare` / `extended` | `LDAP_SEARCH_CALL` / `LDAP_ADD_CALL` / `LDAP_DELETE_CALL` / `LDAP_MODIFY_CALL` / `LDAP_MODIFYDN_CALL` / `LDAP_COMPARE_CALL` / `LDAP_EXTENDED_CALL` |
  | RPC | `call` | `RPC_CALL` |

  - 에이전트와 보호 DLL 자체에 대한 이벤트는 보내지 않으므로 이 표에 없습니다(BR-85).

  - 읽기 단계가 모르는 `Operation`을 이미 버리므로(LDAP-001, RPC-001 BR-28) 표에 없는 값은 이 단계에 오지 않습니다.
  - 기존 제품은 RPC 차단에 `RPC_BLOCKED`를 썼습니다. 이 스펙은 PRD대로 허용·차단 모두 `RPC_CALL`이고, 차단 여부는 `action`이 알려 줍니다.
- BR-22: `action`(LDAP 필드 19, RPC 필드 30)은 정규화된 판정 글자 `allow` 또는 `block`입니다(LDAP-001 BR-82: DLL의 `Allowed`→`allow`, `Blocked`→`block`). 관리 이벤트는 DLL이 `Allowed`를 쓰므로 `allow`입니다.
- BR-23: RPC 메시지의 `level`(필드 31)은 `action`이 `block`이면 `Warning`, `allow`이면 `Information`입니다(FR-COLLECT-10). LDAP 메시지에는 `level` 필드가 없으므로 보내지 않습니다. FR-COLLECT-10의 LDAP 부분은 Windows 이벤트 로그 수준으로 PIPE-001이 씁니다(Q7).
- BR-24: `matched_rule_name`(LDAP 31, RPC 32)은 DLL이 보낸 `MatchedRuleName`을 그대로 씁니다. 허용이든 차단이든 값이 있으면 채우고, 맞은 규칙이 없으면 `""`입니다. 에이전트는 다시 계산하지 않습니다(FR-COLLECT-08). 기존 제품은 차단일 때만 채웠습니다.
- BR-25: `timestamp`(필드 4)는 DLL이 보낸 `Timestamp`(Unix 밀리초)를 초와 나노초로 나눈 값입니다. 초는 밀리초를 1000으로 나눈 몫(내림), 나노초는 나머지에 1,000,000을 곱한 값입니다.
  - 예: `1700000000123` → 초 `1700000000`, 나노초 `123000000`(UTC 2023-11-14T22:13:20.123Z).
- BR-26: 에이전트는 주소 글자를 아래 순서로 IPv4 형식에 맞춥니다(FR-COLLECT-07의 "IPv4 형식으로 통일"). LDAP `source_ip`, RPC `source_address`와 `dest_address`에 씁니다(Q8).
  1. 빈 글자면 `""`입니다.
  2. `%` 뒤의 범위 번호를 지웁니다. 예: `fe80::1%4` → `fe80::1`.
  3. IP 주소로 읽히지 않으면 처음 받은 글자를 그대로 씁니다.
  4. IPv4이면 점으로 잇는 표준 표기로 씁니다.
  5. IPv6 루프백 `::1`이면 `127.0.0.1`입니다.
  6. IPv4를 담은 IPv6 주소(`::ffff:a.b.c.d`)면 `a.b.c.d`입니다.
  7. 그 밖의 IPv6 주소는 소문자로 줄인 표준 표기로 씁니다. IPv4로 바꾸지 않습니다(Q9).

  | 받은 글자 | 보내는 글자 |
  | --- | --- |
  | `10.0.0.5` | `10.0.0.5` |
  | `::ffff:10.0.0.5` | `10.0.0.5` |
  | `::1` | `127.0.0.1` |
  | `fe80::1%4` | `fe80::1` |
  | `2001:DB8::1` | `2001:db8::1` |
  | `""` | `""` |
  | `not-an-ip` | `not-an-ip` |

- BR-27: LDAP `request_value_size`(필드 21, 32비트 정수)는 DLL 값이 2,147,483,647보다 크면 2,147,483,647입니다. DLL은 0 이상의 값을 보냅니다.
- BR-28: RPC `authn_level`(필드 20)과 `authn_svc`(필드 21)는 DLL이 보낸 번호를 아래 이름으로 바꿉니다(Q10). DLL이 값을 얻지 못하면 -1을 보내고(RPC-001 4.3절), 이때는 `UNKNOWN`입니다.

  | `AuthnLevel` | 이름 |
  | --- | --- |
  | 1 | `NONE` |
  | 2 | `CONNECT` |
  | 3 | `CALL` |
  | 4 | `PKT` |
  | 5 | `PKT_INTEGRITY` |
  | 6 | `PKT_PRIVACY` |
  | -1, 0, 그 밖의 번호 | `UNKNOWN` |

  | `AuthnSvc` | 이름 |
  | --- | --- |
  | 0 | `NONE` |
  | 9 | `NEGOTIATE` |
  | 10 | `WINNT` |
  | 14 | `GSS_SCHANNEL` |
  | 16 | `KERBEROS` |
  | -1 | `UNKNOWN` |
  | 그 밖의 0 이상 번호 | 번호를 10진수 글자로(예 `30`) |

- BR-29: `agent_id`는 설정 `AgentId`에서 정한 에이전트 ID(`auto`면 컴퓨터 이름)이고 정규화된 이벤트에 이미 붙어 있습니다. `agent_ip`는 포털 봉투의 `agentIp`와 같은 값입니다(PORTAL-001 BR-29, Q11). 같은 계산을 한 곳에서만 합니다. 값은 전송 창구를 만들 때 한 번 정해 두지 않고, 메시지를 만들 때마다 포털 봉투와 같은 원천에서 읽습니다. 그래서 시작 때 DNS가 준비되지 않아 포털 봉투가 나중에 값을 바꾸면 Collector로 가는 값도 함께 바뀝니다(S-74). 처음 값을 구하는 중에 포털 세션이 새 값을 구했으면 늦게 끝난 처음 값이 새 값을 덮지 않습니다(S-76).
- BR-30: Collector로는 LDAP·RPC 요청에 대한 이벤트만 보냅니다(BR-85).
- BR-85: LDAP 요청 7종과 RPC `call`이 아닌 이벤트(`config_updated`, `config_rejected`, `protection_added`, `protection_removed`, `dll_counters`)는 Collector로 보내지 않습니다. Collector의 이벤트는 요청 기록이고, 에이전트 자체의 상태는 담지 않기 때문입니다. 전송 창구는 이 이벤트를 받으면 어느 노드에도 쓰지 않고 "보냄"을 돌려줍니다. 그래서 이전 버전이 WAL에 남긴 항목도 보내지 않고 끝냅니다. 보낸 이벤트 기록(sent log)에는 남기지 않습니다. DLL이 에이전트로 보내는 것, 에이전트 로그, 상태 판정, 포털 보고는 그대로입니다.
- BR-31: 아래 값은 Collector로 보내지 않습니다. proto에 자리가 없기 때문입니다. 자리를 더하려면 BR-13의 절차를 따릅니다.
  - LDAP: `Overrode`, `RulesetHash`, `ExemptedRuleIndex`, `ExemptedRuleName`, `InputLimit`, `NativeEventId`
  - RPC: `ProcessID`, `ProcessName`, `DstPort`, `User`, `RulesetHash`, `NativeEventId`
- BR-32: 메시지 하나를 protobuf 바이트로 적은 크기가 4,194,304바이트를 넘으면 에이전트는 그 이벤트를 보내지 않습니다. 결과는 "보낼 수 없음"이고 경고 L407을 남깁니다(Q26). 보내면 Collector가 받기 상한(gRPC 기본 4 MiB)으로 스트림을 끊고, 같은 이벤트가 모든 노드에서 실패해 상태까지 fail로 만들기 때문입니다. L407에는 이벤트 내용을 넣지 않습니다.

### 3.4 Collector 찾기와 목록 다시 묻기

에이전트는 Collector 주소를 설치 때 받지 않습니다(FR-COLLECT-01). 포털이 목록을 알려 주고, 포털이 안 되면 직전 목록을 쓰거나 Collector에게 직접 묻습니다. 운영자가 적어 둔 비상 주소는 마지막 수단입니다.

- BR-33: 채널마다 전송 대상은 아래 순서로 정합니다. 찾은 목록은 LDAP과 RPC가 함께 씁니다.
  1. 찾은 목록에 노드가 하나 이상 있으면 찾은 목록의 주소들입니다(목록 순서 그대로).
  2. 아니고 그 채널의 비상 주소(LDAP은 `LdapCollectorUrls`, RPC는 `RpcCollectorUrls`)가 하나 이상 있으면 그 주소들입니다(설정 순서 그대로).
  3. 둘 다 없으면 전송 대상이 없습니다.
- BR-34: 찾은 목록의 노드는 `GrpcTls`에 따라 주소가 됩니다. `false`면 `http://<ip>:<포트>`, `true`면 `https://<ip>:<포트>`입니다. IPv6 주소는 대괄호로 감쌉니다. 주소 비교는 방식·호스트(소문자)·포트가 모두 같을 때 같은 노드입니다.

  | 노드(`ip`, 포트) | `GrpcTls` | 주소 |
  | --- | --- | --- |
  | `10.0.80.11`, 3030 | false | `http://10.0.80.11:3030` |
  | `10.0.80.11`, 3030 | true | `https://10.0.80.11:3030` |
  | `fd00::11`, 3030 | true | `https://[fd00::11]:3030` |
  | `collector-a.corp.example`, 3030 | false | `http://collector-a.corp.example:3030` |

- BR-35: 에이전트는 서비스 모드에서 시작 때 한 번 포털에 묻고(PORTAL-003 BR-51), 그 뒤 `ClusterDiscoveryIntervalSec`마다 다시 묻습니다(FR-COLLECT-02). 간격은 앞의 묻기(BR-37의 Collector 묻기 포함)가 끝난 때부터 잽니다. 묻기는 동시에 하나만 합니다.
  - `ClusterDiscoveryIntervalSec`이 0 이하면 다시 묻지 않습니다. 시작 때의 한 번(BR-36·BR-37)은 그대로 합니다.
  - 1~4면 5초를 씁니다. 경고를 남기지 않습니다.
  - 요청과 응답 읽기 규칙(주소, 헤더, 포털 TLS, 5,000ms, 1MB, 노드 읽기)은 PORTAL-003 BR-44~BR-50을 그대로 씁니다.
- BR-36: 포털 묻기가 성공하고 실행 중인 노드가 하나 이상이면 에이전트는 찾은 목록을 그 노드들로 바꿉니다(응답 순서 그대로).
- BR-37: 포털 묻기가 실패하거나 실행 중인 노드가 0개면, 에이전트는 Collector에게 `GetClusterMembers`로 묻습니다(Q18).
  - 묻는 순서: 지금 찾은 목록의 노드 주소, `LdapCollectorUrls`, `RpcCollectorUrls`. 같은 주소는 한 번만 묻습니다.
  - 주소 하나에 5,000ms 안에 응답을 받아야 합니다. TLS는 Collector 규칙(3.8절)을 씁니다.
  - 응답의 구성원은 `ip`가 주소로 쓸 수 있는 글자이고(BR-84) `grpc_port`가 1~65535일 때만 씁니다. 아니면 그 구성원을 건너뛰고 경고 L413을 남깁니다. `node_id`가 비어 있어도 씁니다.
  - 쓸 수 있는 구성원이 하나 이상인 첫 응답에서 멈추고, 찾은 목록을 그 구성원들로 바꿉니다. 정보 L411을 남깁니다.
  - 모든 주소가 실패하면 찾은 목록을 바꾸지 않습니다. 곧 직전 목록을 계속 씁니다. 시작 직후라 직전 목록이 없으면 찾은 목록은 비어 있고, BR-33의 비상 주소로 넘어갑니다. 주소마다 경고 L410을 남깁니다.
  - 예: 찾은 목록이 `[A, B]`, 포털이 꺼짐. A가 시간 초과, B가 `[B, C]`를 돌려줌 → 찾은 목록은 `[B, C]`.
- BR-38: PORTAL-003 BR-62의 "가장 최근에 받은 노드 목록"(실패하면 비움)은 그대로 둡니다. 찾은 목록은 이와 따로, 마지막으로 성공한 목록을 남깁니다.
- BR-39: 묻기 한 번이 남기는 로그 묶음(L313~L317, L410, L411, L413, L415)이 바로 앞 묻기의 묶음과 글자까지 같으면 남기지 않습니다(FR-COLLECT-02 "목록이 바뀌었을 때만 로그"). 시작 때의 첫 묻기는 늘 남깁니다. 이것은 PORTAL-003의 로그를 10초마다 되풀이하지 않게 바꾸는 것입니다.
- BR-40: 채널의 전송 대상은 BR-33의 결과가 바뀐 뒤 `TopologyRefreshIntervalSec`(기본 60초) 안에 반영됩니다(FR-COLLECT-02). 에이전트는 이 주기마다 BR-33을 다시 계산해 바뀌었을 때만 바꿉니다. 단, 그 채널의 전송 대상이 지금 비어 있으면 결과가 바뀌는 즉시 반영합니다. 시작 직후 첫 목록을 60초 기다리지 않으려는 것입니다.
  - 남는 주소의 스트림은 그대로 씁니다. 빠진 주소의 스트림은 배경에서 닫습니다(BR-51의 닫기, 실패로 세지 않음).
  - 전송 대상이 바뀌면 정보 L401을, 비게 되면 경고 L402를 남깁니다. 같으면 남기지 않습니다.
- BR-41: 목록 묻기가 실패해도 보호, 포털 연결, 서비스 상태에는 영향이 없습니다(PORTAL-003 BR-52와 같음). 상태에 영향을 주는 것은 이벤트 보내기의 실패뿐입니다(3.7절).
- BR-42: 서비스가 멈추기 시작하면 진행 중인 묻기를 취소합니다. 취소는 로그를 남기지 않습니다.

### 3.5 보내기: 라운드 로빈, 다음 노드로 넘기기, 쉬는 시간

- BR-43: 채널마다 노드 하나에 클라이언트 스트림을 둘까지 엽니다. 하나는 새 이벤트용이고 다른 하나는 WAL 이벤트용입니다. 두 작업이 동시에 보내는데(PIPE-001 BR-25) gRPC 스트림 하나에는 동시에 쓸 수 없기 때문입니다. WAL에 쌓인 것이 없으면 WAL용 스트림은 열지 않습니다. 같은 노드 주소로 가는 스트림은 모두(많아야 4개) HTTP/2 연결 하나를 나눠 씁니다(FR-COLLECT-03). 두 작업이 같은 노드에 동시에 연결하더라도 하나만 남기고 나머지는 바로 닫습니다. 스트림은 그 노드로 첫 이벤트를 보낼 때 엽니다.
- BR-44: 채널마다 보낸 이벤트 수를 셉니다. k번째 이벤트(0부터)는 전송 대상의 `k mod n`번째 노드(n은 대상 수)부터 시도합니다. 쉬는 시간인 노드는 건너뜁니다. 시도한 노드가 실패하면 다음 노드(끝에서는 처음으로)를 시도합니다. 이벤트 하나에 노드마다 많아야 한 번 시도합니다(FR-COLLECT-04).
  - 예: 대상 `[A, B, C]`, 모두 정상 → 이벤트 0·1·2·3은 A·B·C·A로 갑니다. B가 죽었으면 이벤트 1은 B에서 실패하고 C로 갑니다.
  - LDAP과 RPC는 수를 따로 셉니다.
- BR-45: 아래 경우는 노드 시도 실패입니다. 어느 경우든 그 노드의 스트림은 응답을 기다리지 않고 버리고(BR-52), 노드는 쉬는 시간에 들어갑니다.
  - 연결을 5,000ms 안에 맺지 못함(원인 C5)
  - 이벤트 쓰기가 5,000ms 안에 끝나지 않음(C6). 노드 프로세스는 살아 있는데 응답이 없는 경우입니다.
  - 연결이 끊기거나 쓰기가 오류로 끝남(C7, C8). 노드 프로세스가 죽은 경우입니다.
  - mTLS 준비 실패(C1~C4, 3.8절)
- BR-46: 쉬는 시간은 노드가 연달아 실패할 때마다 늘어납니다. 첫 실패 뒤는 `ReconnectInitialDelaySec`(기본 1초), 그다음부터 두 배씩, 많아야 `ReconnectMaxDelaySec`(기본 60초)입니다(Q13). 그 노드에 한 번 성공하면 다시 처음부터 잽니다. 쉬는 시간이 끝난 노드는 다음 이벤트부터 다시 고를 수 있습니다.
  - 예: 기본값에서 같은 노드가 계속 실패하면 쉬는 시간은 1, 2, 4, 8, 16, 32, 60, 60…초입니다.
- BR-47: 전송 대상의 모든 노드가 쉬는 시간이면 에이전트는 네트워크를 쓰지 않고 바로 "다시 보낼 수 있음"(원인 C10)을 돌려줍니다. 전송 대상이 없으면 바로 "다시 보낼 수 있음"(원인 C9)입니다.
- BR-48: 이벤트 쓰기가 오류 없이 끝나면 그 이벤트는 "보냄"입니다. 그 노드의 연속 실패 수와 쉬는 시간이 처음으로 돌아갑니다.
- BR-49: 노드가 정상에서 실패로 바뀌거나, 실패 중에 원인 글자가 바뀌면 경고 L403을 남깁니다. 같은 원인으로 계속 실패하면 남기지 않습니다. 실패에서 정상으로 돌아오면 정보 L404를 남깁니다.
- BR-50: 에이전트는 채널마다 새 이벤트와 WAL 이벤트를 작업 둘로 나눠, 모두 네 작업이 동시에 보내고, 작업 하나 안에서는 하나씩 차례로 보냅니다(PIPE-001 BR-25). 그래서 응답 없는 노드를 기다리는 동안 같은 작업의 다음 이벤트는 기다리지만, 다른 작업은 계속 보냅니다. 이벤트 하나가 기다리는 시간은 많아야 대상 노드 수 × 5,000ms이고, 그 뒤에는 BR-46의 쉬는 시간 때문에 바로 건너뜁니다.

### 3.6 스트림 교체

스트림 하나를 오래 쓰면 노드 사이 부하가 한쪽으로 쏠리고, 끊긴 연결을 늦게 알아챕니다(FR-COLLECT-05).

- BR-51: 스트림 하나에 쓴 이벤트 수가 `GrpcStreamMaxMessages`(기본 10,000)에 이르면, 에이전트는 그 쓰기 바로 뒤에 스트림을 닫습니다. 스트림을 연 지 `GrpcStreamMaxAgeMinutes`(기본 60분) 이상 지났으면, 다음 이벤트를 쓰기 전에 스트림을 닫고 새로 엽니다.
  - 닫기는 요청 쪽을 끝내고 Collector의 응답(`IngestSummary`)을 10,000ms까지 기다리는 일입니다. 닫기는 배경에서 하고, 다음 이벤트는 기다리지 않고 새 스트림을 엽니다.
  - 응답을 받으면 정보 L405를 남깁니다. 받은 수와 실패한 수의 합이 쓴 수보다 작거나 실패한 수가 0보다 크면 경고 L406도 남깁니다.
  - 10,000ms 안에 응답이 없거나 닫기가 오류로 끝나면 경고 L408을 남깁니다. 이미 "보냄"으로 돌려준 이벤트의 결과는 바꾸지 않습니다(Q14).
  - 예: `GrpcStreamMaxMessages`가 3이고 이벤트 7개를 한 노드로 보내면 스트림은 3개, 3개, 1개를 받습니다.
- BR-52: 스트림에 gRPC 오류나 그 밖의 예외가 나면 에이전트는 예외 종류와 관계없이 그 스트림을 버립니다. 응답을 기다리지 않고, 다음 전송 때 새로 엽니다. 이 규칙은 PRD Q-2(특정 예외에서만 죽은 스트림을 닫던 문제)를 닫습니다.
- BR-53: 스트림을 버리거나 닫기가 실패하면, 그 스트림에 이미 써서 "보냄"으로 돌려준 이벤트가 Collector에 저장되었는지 에이전트는 알 수 없습니다. 이 스펙은 그 이벤트를 다시 보내지 않습니다(Q14, 5절 남는 위험).

### 3.7 상태 사유

- BR-54: 에이전트는 채널마다 연속으로 실패한 노드 시도 수를 셉니다. BR-47의 "전송 대상 없음"(C9)도 시도 한 번으로 셉니다. "모든 노드가 쉬는 시간"(C10)은 세지 않습니다. 이미 실패를 센 노드들이기 때문입니다. 두 작업이 같은 노드에 동시에 시도하다 함께 실패하면 한 번으로 셉니다. 장애 한 번을 두 번 세면 쉬는 시간이 두 배로 늘고 사유도 일찍 켜지기 때문입니다.
- BR-55: 연속 실패 수가 3이 되면 상태 사유를 켭니다(FR-COLLECT-04, FR-HEALTH-02). 글자는 아래와 같습니다. `<원인>`은 가장 최근 실패의 원인 글자(4.7절)이고, 사유가 켜져 있는 동안 새 실패가 오면 그 원인으로 바꿉니다.
  - LDAP: `Collector disconnected after 3 consecutive attempts: LDAP gRPC - <원인>`
  - RPC: `Collector disconnected after 3 consecutive attempts: RPC gRPC - <원인>`
  - 예: `Collector disconnected after 3 consecutive attempts: LDAP gRPC - 연결 시간 초과 (5000ms)`
- BR-56: 그 채널에 이벤트 하나를 보내면(BR-48) 연속 실패 수는 0이 되고 사유가 꺼집니다(FR-HEALTH-06).
- BR-57: 두 사유는 상태 사유를 이어 붙이는 순서(FR-HEALTH-02)에서 `RPC platform filters partially applied: …` 다음, `Collector disconnected: WebSocket` 앞에 옵니다. LDAP 사유가 RPC 사유보다 앞입니다. 켜지지 않은 보호(`ProtectionMode`)의 채널은 이벤트가 없으므로 사유도 켜지지 않습니다.

### 3.8 암호화(mTLS)

- BR-58: `GrpcTls`가 `false`면 에이전트는 `http://` 주소로 암호화 없이 HTTP/2를 씁니다. 인증서 설정 키는 쓰지 않습니다. `true`면 `https://` 주소로 TLS를 쓰고 클라이언트 인증서를 내밉니다(FR-COLLECT-06).
- BR-59: `GrpcTls`가 `true`일 때 에이전트는 새 연결을 맺을 때마다 `GrpcTlsCertPath`(인증서)와 `GrpcTlsKeyPath`(개인키) 파일을 읽습니다. 그래서 운영자나 설치 프로그램이 파일을 고치면 서비스를 다시 시작하지 않아도 다음 연결부터 반영됩니다. 파일은 PEM 형식이고 개인키는 암호가 없는 PKCS#8, PKCS#1(RSA), SEC1(EC) 중 하나입니다.
  - 인증서 경로가 비어 있으면 원인 C1, 개인키 경로가 비어 있으면 C2, 파일을 읽지 못하거나 형식이 틀리거나 짝이 맞지 않으면 C3입니다. 이때 에이전트는 원인을 오류 로그에 남기고 **클라이언트 인증서 없이** TLS 연결을 합니다. 암호화 없이 보내지는 않습니다.
  - `GrpcTlsCertPath`·`GrpcTlsKeyPath`·`GrpcTlsCaCertPath`가 비어 있으면 각각 `TlsCertPath`·`TlsKeyPath`·`TlsCaCertPath`를 대신 씁니다. 서버가 허용 발급자 목록을 보내도 설정한 클라이언트 인증서를 내밉니다.
- BR-60: 에이전트는 Collector 서버 인증서를 아래 셋 중 하나로 검증합니다. 포털과 같은 규칙입니다(PORTAL-001 BR-13).

  | 설정 | 수락하는 인증서 |
  | --- | --- |
  | `GrpcInsecureSkipVerify`가 `true` | 모든 인증서. 시작할 때 경고 L409를 한 번 남깁니다 |
  | 위가 아니고 CA 경로가 비어 있지 않음 | 그 CA를 유일한 신뢰 뿌리로 삼아 체인을 만들 수 있는 인증서(서버가 보낸 중간 인증서 사용, 이름은 보지 않음, 폐기 확인은 하지 않음). Windows가 신뢰해도 이 CA로 이어지지 않으면 거부 |
  | 둘 다 아님 | Windows 기본 검증을 통과한 인증서 |

  - CA를 지정하면 인증서 이름이 주소와 달라도 수락합니다. 지정하지 않으면 Windows 기본 검증이라 이름도 확인합니다. 원본 제품과 같습니다(2026-12-10).
- BR-61: CA 파일도 연결할 때마다 읽습니다. 읽지 못하면 원인 C4를 오류 로그에 남기고 **서버 인증서를 검증하지 않고** 연결합니다(원본 제품과 같음).
- BR-62: 인증서, 개인키, CA의 내용은 어떤 로그·원인 글자·상태 사유에도 넣지 않습니다. 경로와 예외 형식만 넣습니다(FR-LOG-05).
- BR-63: `GetClusterMembers`(BR-37)도 같은 TLS 규칙을 씁니다.
- BR-64: `GrpcTls`가 `false`인데 `GrpcInsecureSkipVerify`가 `true`이면 경고를 남기지 않습니다. 검증할 인증서가 없기 때문입니다.

### 3.9 전송 결과와 지금의 실패 처리

- BR-65: 전송 창구는 이벤트 하나마다 아래 결과 하나를 돌려줍니다. Collector 쪽 오류로는 예외를 던지지 않습니다. 서비스가 멈추는 중에 취소되면 취소 예외만 던집니다(지금처럼 실패로 세지 않음).

  | 결과 | 뜻 | 원인 글자 |
  | --- | --- | --- |
  | 보냄 | 어느 노드의 스트림에 쓰기를 마침(BR-48) | 없음 |
  | 다시 보낼 수 있음 | 시도한 노드가 모두 실패했거나, 대상이 없거나, 모두 쉬는 시간임 | 마지막 원인(C1~C10) |
  | 보낼 수 없음 | 이벤트 자체를 보낼 수 없음. 지금은 크기 초과(BR-32)뿐 | `메시지가 상한 4194304바이트를 넘음 (<n>바이트)` |

- BR-66: PIPE-001은 "다시 보낼 수 있음"만 WAL에 쓰고, "보낼 수 없음"은 WAL에 쓰지 않고 유실로 세게 됩니다. 이 스펙은 그 자리를 비워 둡니다.
- BR-67: PIPE-001 전까지 consumer는 "다시 보낼 수 있음"과 "보낼 수 없음"을 모두 실패 수에 더하고 그 이벤트를 버립니다(LDAP-001 BR-88). 그래서 Collector가 모두 꺼져 있는 동안의 이벤트는 잃습니다. 이 실패 수는 포털 상태의 `failedCountHour`에 들어갑니다(PORTAL-001 BR-52).
  - PIPE-001로 바뀜: "다시 보낼 수 있음"인 이벤트는 실패로 세지 않고 WAL 쓰기 대기열에 넣습니다. "보낼 수 없음"만 실패(잃음)로 셉니다. 전송 창구가 예상하지 못한 예외를 던진 이벤트도 "다시 보낼 수 있음"과 같이 WAL로 갑니다(PIPE-001 BR-7·BR-40).
- BR-68: consumer는 실패할 때마다 경고를 남기지 않습니다. 원인 로그는 전송 쪽이 상태가 바뀔 때만 남깁니다(BR-49). Collector가 꺼진 동안 이벤트마다 경고가 쌓여 로그가 넘치지 않게 하려는 것입니다. 전송 창구가 예상하지 못한 예외를 던지면 consumer는 실패로 세고 경고 L414를 60초에 한 줄까지 남깁니다.
  - PIPE-001로 바뀜: 예외를 던진 이벤트는 실패로 세지 않고 WAL 쓰기 대기열에 넣습니다. L414를 60초에 한 줄까지 남기는 것은 그대로입니다(PIPE-001 BR-7).

### 3.10 보낸 이벤트 기록

- BR-69: `SentEventLogEnabled`가 `false`(기본)면 에이전트는 보낸 이벤트 기록 폴더와 파일을 만들지 않습니다.
- BR-70: `true`면 에이전트는 "보냄" 결과를 받은 이벤트마다 한 줄을 남깁니다(FR-COLLECT-12). 파일은 `C:\ProgramData\PurpleXAgent\sent-logs\ldap-sent-YYYYMMDD.log`(LDAP)와 `…\sent-logs\rpc-sent-YYYYMMDD.log`(RPC)입니다. 날짜는 에이전트 주 로그와 같은 로컬 날짜입니다(AGT-001 BR-31). 폴더가 없으면 만듭니다.
- BR-71: 한 줄은 `<보낸 시각>\t<message_id>\t<event_type>\t<노드 주소>`이고 끝에 LF가 하나 붙습니다. UTF-8(BOM 없음)입니다. 보낸 시각은 UTC `yyyy-MM-ddTHH:mm:ss.fffZ`입니다. message_id가 `""`이면 `-`를 씁니다. 이벤트 내용(사용자, DN, 검색 조건 등)은 넣지 않습니다(FR-LOG-05, Q16).
  - 예: `2026-11-30T01:02:03.456Z	3f2b8c1e-6a4d-4f0b-9c2e-7d1a5b6e8f90	LDAP_SEARCH_CALL	https://10.0.80.11:3030`
- BR-72: 기록은 보내기를 기다리게 하지 않습니다. 에이전트는 줄을 모아 1초 안에 파일에 씁니다. 서비스가 멈출 때 남은 줄을 씁니다. 쓰지 못하면 그 줄은 버리고 경고 L412를 원인이 바뀔 때만 남깁니다. 기록 실패는 전송 결과를 바꾸지 않습니다.
- BR-73: 이 파일의 정리와 압축은 Phase 7이 합니다(FR-LOG-02). 켜 둔 채 오래 두면 디스크를 씁니다(10절 운영 문서).

### 3.11 설정 키

- BR-74: 에이전트는 4.6절의 키 11개를 `Agent` 구역에서 읽고 검증합니다. 값이 허용 밖이면 다른 설정 오류와 같은 문구 `설정 오류: Agent:<키> 값 '<값>'이(가) 올바르지 않습니다 (허용: <허용>)`로 시작하지 않습니다(AGT-001). 목록 키의 항목은 `Agent:<키>:<번호>`로 적습니다.
- BR-75: 목록 키(`LdapCollectorUrls`, `RpcCollectorUrls`)의 항목(`Agent:LdapCollectorUrls:0` 등)은 모르는 키로 경고하지 않습니다.
- BR-76: `ServerGrpcUrls`는 더하지 않습니다(Q3). 설정 파일에 있으면 지금처럼 모르는 키 경고만 남깁니다. FR-COLLECT-01이 "Collector 주소는 설정 파일에 두지 않고 비상용 키만 남긴다"고 정했기 때문입니다.

### 3.12 시작과 멈춤

- BR-77: 서비스 모드에서 보호가 하나라도 시작되면 에이전트는 수만 세던 전송 창구(Phase 2) 대신 이 스펙의 Collector 전송 창구를 씁니다. 서비스 시작은 Collector 연결이나 목록 묻기를 기다리지 않습니다.
- BR-78: 서비스가 멈출 때 순서는 아래와 같습니다. 포털 종료(PORTAL-001 BR-56)가 먼저인 것은 바뀌지 않습니다.
  1. 목록 묻기와 전송 대상 갱신을 멈춥니다(BR-42).
  2. consumer가 지금 보내는 이벤트까지만 처리하고 끝납니다(LDAP-001 BR-88). 메모리 큐에 남은 이벤트는 버립니다(PIPE-001 전까지).
  3. 열린 스트림을 모두 닫습니다. 닫기와 배경에서 진행 중이던 닫기를 합쳐 5,000ms까지 기다리고, 넘으면 버립니다. 실패로 세지 않습니다.
  4. 보낸 이벤트 기록의 남은 줄을 씁니다(BR-72).
  - PIPE-001로 바뀜: 2단계에서 보내던 이벤트의 전송을 취소하고 WAL 쓰기 대기열에 넣습니다. 메모리 큐에 남은 이벤트는 버리지 않고 WAL로 옮깁니다. WAL 옮기기와 3단계 스트림 닫기는 함께 진행하고 각각 5,000ms 상한입니다. 마지막에 두 채널의 진행 위치를 파일에 쓰고 WAL 파일을 닫습니다(PIPE-001 BR-44~BR-47).

### 3.13 시험

- BR-79: unit 등급(`@unit`, `@feature`) 시험은 소켓을 쓰지 않습니다. 아래 가짜를 씁니다.
  - 메모리 gRPC 호출 가짜: Communication 어댑터의 gRPC 호출 자리를 메모리에서 흉내 냅니다. 받은 호출 경로, 메시지 바이트, 연결 수를 기록하고, 테스트가 정한 연결 실패, 쓰기 지연, 끊김, `IngestSummary` 값, 닫기 지연을 돌려줍니다.
  - 가짜 시계(`TimeProvider`), 가짜 IP 원천, 메모리 REST 모의 포털(PORTAL-003 BR-55), 임시 폴더(인증서 파일, 보낸 이벤트 기록).
  - 테스트가 메모리에서 만든 인증서(서버 인증서 검증 판단, BR-60).
- BR-80: 같은 테스트 프로세스 안이라도 실제 TCP 포트를 여는 루프백 모의 Collector(`127.0.0.1`의 gRPC 서버)를 쓰는 시험은 integration 등급입니다. 운영체제 소켓은 외부 시스템이기 때문입니다(HAR-002 BR-2, PORTAL-001 BR-65와 같은 판단, Q20). 설정 값 `collector.mockLoopback`이 `true`일 때만 돕니다. 서버는 빈 포트에만 열고 시험이 끝나면 닫습니다. 관리자 권한이 필요하지 않아야 합니다.
- BR-81: 시험용 인증서로 하는 루프백 mTLS 시험은 integration이고 `collector.tlsCertPath`, `collector.tlsKeyPath`, `collector.tlsCaCertPath`가 모두 있을 때만 돕니다. 실제 Collector 시험은 integration이고 `collector.url`이 있을 때만 돕니다. 이 값에 비밀을 넣지 않습니다.
- BR-82: 테스트 DC와 실제 Collector로 하는 확인(라운드 로빈, 프로세스 종료·네트워크 차단 때 넘기기, 설치 인증서로 mTLS, 새 서비스 이름과 필드 30 예약 호환)은 `@manual`입니다.
- BR-83: proto 번호 표(BR-16)와 메시지 바꾸기 예시(4.5절)는 Collector 쪽 코드가 저장소에 없으므로 C#만 읽습니다. 시나리오 태그는 `@unit @csharp`입니다(PORTAL-001 BR-69와 같은 방식). LDAP 이벤트 줄의 변경(3.1절)은 C++와 C#이 같은 예시를 읽는 `@contract`입니다.
- BR-84: 노드의 `ip`가 IPv4·IPv6 주소나 호스트 이름이 아니어서 gRPC 주소(`http(s)://<ip>:<grpc_port>`)를 만들 수 없으면(예 `10.0.80.11:3030`, 공백이 든 값), 그 노드는 포털 목록이든 `GetClusterMembers` 응답이든 읽을 때 L413(`ip가 주소가 아님`)으로 건너뜁니다. 그래도 연결을 만드는 중에 예외가 나면, 그 시도는 원인 C8로 "다시 보낼 수 있음" 실패가 되고 BR-44~BR-47(다음 노드로 넘기기, 쉬는 시간, 연속 실패 수, L403)을 그대로 따릅니다. 목록 다시 묻기 반복은 한 번의 묻기에서 어떤 예외가 나도 멈추지 않고 다음 주기에 다시 묻습니다(BR-35). 반복은 이때 L415를 남깁니다. 코드 리뷰(2026-11-30)에서 찾은 빈틈을 막으려는 것입니다(S-73).

## 4. 경계 계약

### 4.1 계약 목록

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| LDAP 이벤트 파이프 NDJSON(일반 이벤트 줄) | `purplex-ldap/core/event_line.h`·`event_line.cpp`(줄 만들기), `purplex-ldap/host/request_dispatch.cpp`(판정 값 채우기) | `purplex-agent/src/Purplex.Agent.Core/Events/LdapEventLineReader.cs` → `LdapEventEntry.cs` | 키 21개 → 20개, `MatchedRuleJson` 없앰(4.3절). 읽는 쪽은 이 키가 있어도 무시(BR-4) |
| LDAP 이벤트 예시 | `contracts/ldap-event/*.jsonl`·`*.fields.tsv`(test-engineer), `purplex-ldap-tests`가 같은 바이트를 만듦 | `Purplex.Agent.Core.Tests`가 읽음 | 일반 이벤트 6쌍 수정(BR-8) |
| `purplex-rules.dll` C 내보내기 | `purplex-rules/core/policy_exports.cpp`, `purplex-rules/core/purplex_rules.h` | `purplex-ldap/host/request_dispatch.cpp`(지금 유일한 사용처), `purplex-rules/tests/` | `purplex_rules_policy_rule_json` 없앰, 37개 → 36개, ABI 버전 1 유지(BR-6) |
| Collector gRPC 규격 | `contracts/collector-grpc/purplex_collector_v1.proto`. 에이전트 Communication(`purplex-agent/src/Purplex.Agent.Communication/`)이 빌드 때 클라이언트 코드를 만들어 씀 | Collector(저장소 밖). 이 파일을 복사해 서버를 만듦 | 새로 생김(4.2절). 서비스 경로가 기존과 다름(BR-10) |
| Collector로 보내는 값 | 에이전트 Core(`purplex-agent/src/Purplex.Agent.Core/`, 새 코드)가 값을 정하고 Communication이 옮김 | Collector | 새로 생김(4.4절) |
| 목록 조회 응답 `ClusterMembersReply` | Collector | 에이전트 Core(구성원 검사, BR-37), Communication(호출) | 새로 생김 |
| 전송 결과(에이전트 안의 경계) | Communication의 Collector 전송 창구 | Core의 consumer(지금), PIPE-001의 WAL(다음) | 성공·실패 두 값 → 세 값(BR-65) |
| 상태 사유 | 에이전트 Core | 포털 `health` 메시지의 `status`·`message`, 포털 화면 | 새 사유 두 개(BR-55), 자리 순서(BR-57) |
| 설정 키 11개 | 운영자·설치 프로그램(`appsettings.override.json`) | 에이전트 Core 설정 읽기(`purplex-agent/src/Purplex.Agent.Core/Settings/`) | 새로 생김(4.6절) |
| 보낸 이벤트 기록 파일 | 에이전트 Infrastructure(새 코드) | 운영자 | 새로 생김(BR-70·BR-71) |
| 로그 L401~L415, 원인 C1~C10 | 에이전트 | 운영자 | 새로 생김(4.7절) |
| Collector 목록 로그(L313~L317) | 에이전트 | 운영자 | 반복할 때 같은 묶음이면 남기지 않음(BR-39) |

- 규칙 공유 메모리, RPC 이벤트 파이프 NDJSON, 관리 이벤트 줄, `injection` 출력, 포털 WebSocket 메시지의 글자, 포털 REST 요청은 바뀌지 않습니다.
- 공유 메모리 머리말과 이중 버퍼(`purplex-hostkit/core/shared_rule_header.*`)는 바뀌지 않습니다.

### 4.2 `contracts/collector-grpc/purplex_collector_v1.proto` (글자 그대로)

주석은 짧은 한국어로 "왜"만 적습니다. 기존 규격 파일의 주석과 설명은 옮기지 않습니다(clean-room). 파일은 UTF-8(BOM 없음), 줄 끝 LF입니다.

```proto
syntax = "proto3";

package purplex.collector.v1;

option csharp_namespace = "Purplex.Agent.Grpc";

import "google/protobuf/timestamp.proto";

// 필드 번호는 기존 Collector와 같아야 한다. 번호를 바꾸거나 예약 번호를 다시 쓰지 않는다(FR-COLLECT-11).

service LdapEventCollector {
  rpc IngestEvents(stream LdapEvent) returns (IngestSummary);
}

service RpcEventCollector {
  rpc IngestRpcEvents(stream RpcEvent) returns (IngestSummary);
}

service AgentClusterService {
  rpc GetClusterMembers(ClusterMembersRequest) returns (ClusterMembersReply);
}

message LdapEvent {
  // 30은 맞은 규칙 JSON이 쓰던 자리다. 2026-11-30에 없앴다(COLL-001).
  reserved 30;
  reserved "matched_rule_json";

  string message_id = 1;
  string agent_id = 2;
  string agent_ip = 3;
  google.protobuf.Timestamp timestamp = 4;
  string event_type = 5;

  string operation = 10;
  string source_ip = 11;
  string source_port = 12;
  string user = 13;
  string dn = 14;
  string filter = 15;
  string scope = 16;
  string oid = 17;
  repeated string attributes = 18;
  string action = 19;
  string new_dn = 20;
  int32 request_value_size = 21;

  string matched_rule_name = 31;
}

message RpcEvent {
  // 기존 Collector가 비워 둔 번호다. 다른 뜻으로 쓰지 않게 막는다.
  reserved 10, 16, 24;

  string message_id = 1;
  string agent_id = 2;
  string agent_ip = 3;
  google.protobuf.Timestamp timestamp = 4;
  string event_type = 5;

  string protocol = 11;
  string endpoint = 12;
  string source_address = 13;
  string src_port = 14;
  string dest_address = 15;
  string rpc_service_uuid = 17;
  int32 operation_num = 18;
  string client_name = 19;
  string authn_level = 20;
  string authn_svc = 21;
  string client_sid = 22;
  string function_name = 23;

  string action = 30;
  string level = 31;
  string matched_rule_name = 32;
}

// 스트림을 닫으면 Collector가 돌려준다. LDAP·RPC가 같은 모양이다.
message IngestSummary {
  int64 accepted_count = 1;
  int64 failed_count = 2;
}

message ClusterMembersRequest {}

message CollectorMember {
  string node_id = 1;
  string ip = 2;
  int32 grpc_port = 3;
}

message ClusterMembersReply {
  repeated CollectorMember members = 1;
}
```

- Java용 옵션(`java_package`, `java_multiple_files`)은 넣지 않습니다. Collector 담당이 자기 쪽 복사본에 정합니다(Q23).

### 4.3 LDAP 일반 이벤트 줄 키 (바뀐 뒤) — 승인 지점

LDAP-001 4.4절 표에서 16번 `MatchedRuleJson`을 뺀 표입니다. "없을 때"와 뜻은 LDAP-001·LDAP-004와 같습니다.

| 순서 | 키 | JSON 형식 | 없을 때 |
| --- | --- | --- | --- |
| 1 | `Operation` | 문자열 | 필수 |
| 2 | `SourceIp` | 문자열 | `""` |
| 3 | `SourcePort` | 문자열 | `""` |
| 4 | `User` | 문자열 | `""` |
| 5 | `Dn` | 문자열 | `""` |
| 6 | `Filter` | 문자열 | `""` |
| 7 | `Scope` | 문자열 | `""` |
| 8 | `Oid` | 문자열 | `""` |
| 9 | `Attributes` | 문자열 배열 | `[]` |
| 10 | `Action` | 문자열 | 필수 |
| 11 | `NewDn` | 문자열 | `""` |
| 12 | `RequestValueSize` | 숫자 | `0` |
| 13 | `MatchedRuleName` | 문자열 | `""` |
| 14 | `Overrode` | 불리언 | `false` |
| 15 | `RulesetHash` | 문자열 | `""` |
| 16 | `ExemptedRuleIndex` | 숫자 | `-1` |
| 17 | `ExemptedRuleName` | 문자열 | `""` |
| 18 | `InputLimit` | 문자열 | `""` |
| 19 | `NativeEventId` | 숫자 | 필수 |
| 20 | `Timestamp` | 숫자 | 필수 |

바뀐 뒤 `contracts/ldap-event/search-blocked.jsonl`은 아래 한 줄입니다(끝에 LF).

```text
{"Operation":"search","SourceIp":"10.0.0.5","SourcePort":"49152","User":"CORP\\alice","Dn":"DC=corp,DC=example","Filter":"(&(objectClass=computer)(ms-Mcs-AdmPwd=*))","Scope":"subtree","Oid":"","Attributes":["ms-Mcs-AdmPwd","cn"],"Action":"Blocked","NewDn":"","RequestValueSize":0,"MatchedRuleName":"LAPS 비밀번호 읽기 차단","Overrode":false,"RulesetHash":"a9ee143f9e6e3aaa","ExemptedRuleIndex":-1,"ExemptedRuleName":"","InputLimit":"","NativeEventId":17,"Timestamp":1700000000123}
```

### 4.4 Collector로 보내는 값

에이전트가 채우는 값의 표입니다(BR-18·BR-19). "출처"는 정규화된 이벤트의 값입니다.

LDAP(`LdapEvent`)

| 번호 | 필드 | 출처와 바꾸기 |
| --- | --- | --- |
| 1 | `message_id` | 이벤트마다 한 번 만든 UUID(BR-20) |
| 2 | `agent_id` | 에이전트 ID(BR-29) |
| 3 | `agent_ip` | 포털 봉투와 같은 `agentIp`(BR-29) |
| 4 | `timestamp` | `Timestamp` 밀리초 → 초·나노초(BR-25) |
| 5 | `event_type` | `Operation` 표(BR-21) |
| 10 | `operation` | `Operation` 그대로 |
| 11 | `source_ip` | `SourceIp`를 IPv4 통일(BR-26) |
| 12 | `source_port` | `SourcePort` 그대로 |
| 13 | `user` | `User` 그대로 |
| 14 | `dn` | `Dn` 그대로 |
| 15 | `filter` | `Filter` 그대로 |
| 16 | `scope` | `Scope` 그대로(`base`, `onelevel`, `subtree`) |
| 17 | `oid` | `Oid` 그대로 |
| 18 | `attributes` | `Attributes` 그대로(순서 유지) |
| 19 | `action` | `allow` 또는 `block`(BR-22) |
| 20 | `new_dn` | `NewDn` 그대로 |
| 21 | `request_value_size` | `RequestValueSize`, 상한 2,147,483,647(BR-27) |
| 31 | `matched_rule_name` | `MatchedRuleName` 그대로(BR-24) |

RPC(`RpcEvent`)

| 번호 | 필드 | 출처와 바꾸기 |
| --- | --- | --- |
| 1~5 | `message_id`, `agent_id`, `agent_ip`, `timestamp`, `event_type` | LDAP과 같은 규칙. `event_type`은 RPC 표(BR-21) |
| 11 | `protocol` | `Protocol` |
| 12 | `endpoint` | `Endpoint` |
| 13 | `source_address` | `SourceAddress`를 IPv4 통일(BR-26) |
| 14 | `src_port` | `SrcPort` |
| 15 | `dest_address` | `DestAddress`를 IPv4 통일(BR-26) |
| 17 | `rpc_service_uuid` | `UuidString` |
| 18 | `operation_num` | `OpNum`(0~65535) |
| 19 | `client_name` | `ClientName` |
| 20 | `authn_level` | `AuthnLevel` 번호 → 이름(BR-28) |
| 21 | `authn_svc` | `AuthnSvc` 번호 → 이름(BR-28) |
| 22 | `client_sid` | `ClientSID` |
| 23 | `function_name` | `FunctionName` |
| 30 | `action` | `allow` 또는 `block`(BR-22) |
| 31 | `level` | `Warning` 또는 `Information`(BR-23) |
| 32 | `matched_rule_name` | `MatchedRuleName` 그대로(BR-24) |

### 4.5 `contracts/collector-grpc/` 예시 파일

파일 하나에 예시 하나, UTF-8(BOM 없음), 줄 끝 LF입니다. `.fields.tsv`는 한 줄에 `<번호>\t<필드>\t<값>`이고, 글자 풀기 규칙은 `contracts/README.md`의 `.fields.tsv`와 같습니다. 시각은 `<초>/<나노초>`, 목록은 `|`로 잇고, `<uuid-v4>`는 BR-20 형식인지만 봅니다. 시험은 `agent_id` `DC01`, `agent_ip` `10.0.70.5`(포털 예시와 같은 값)를 넣습니다.

| 파일 | 입력 | 내용 |
| --- | --- | --- |
| `purplex_collector_v1.proto` | — | 4.2절 |
| `README.md` | — | 이 폴더의 쓰는 쪽(에이전트)·읽는 쪽(Collector), 바꿀 때의 절차(BR-13) |
| `field-numbers.tsv` | — | `<메시지>\t<필드>\t<번호>\t<형식>\t<반복>` 행과 `<메시지>\treserved\t<번호 또는 이름>` 행. 4.2절의 모든 필드와 예약 |
| `ldap-search-blocked.fields.tsv` | `contracts/ldap-event/search-blocked.jsonl` | 아래 표 |
| `rpc-call-blocked-tcp.fields.tsv` | `contracts/rpc-event/call-blocked-tcp.jsonl` | 아래 표 |
| `rpc-call-ipv6.fields.tsv` | `contracts/rpc-event/call-ipv6.jsonl` | `source_address` `2001:db8::1`, `dest_address` `2001:db8::10`, `authn_svc` `KERBEROS`, `action` `allow`, `level` `Information`, `matched_rule_name` `IPv6 허용` |

`ldap-search-blocked.fields.tsv`의 값

| 번호 | 필드 | 값 |
| --- | --- | --- |
| 1 | `message_id` | `<uuid-v4>` |
| 2 | `agent_id` | `DC01` |
| 3 | `agent_ip` | `10.0.70.5` |
| 4 | `timestamp` | `1700000000/123000000` |
| 5 | `event_type` | `LDAP_SEARCH_CALL` |
| 10 | `operation` | `search` |
| 11 | `source_ip` | `10.0.0.5` |
| 12 | `source_port` | `49152` |
| 13 | `user` | `CORP\alice` |
| 14 | `dn` | `DC=corp,DC=example` |
| 15 | `filter` | `(&(objectClass=computer)(ms-Mcs-AdmPwd=*))` |
| 16 | `scope` | `subtree` |
| 17 | `oid` | `""` |
| 18 | `attributes` | `ms-Mcs-AdmPwd\|cn` |
| 19 | `action` | `block` |
| 20 | `new_dn` | `""` |
| 21 | `request_value_size` | `0` |
| 31 | `matched_rule_name` | `LAPS 비밀번호 읽기 차단` |

`rpc-call-blocked-tcp.fields.tsv`의 값

| 번호 | 필드 | 값 |
| --- | --- | --- |
| 1 | `message_id` | `<uuid-v4>` |
| 2 | `agent_id` | `DC01` |
| 3 | `agent_ip` | `10.0.70.5` |
| 4 | `timestamp` | `1700000000/123000000` |
| 5 | `event_type` | `RPC_CALL` |
| 11 | `protocol` | `ncacn_ip_tcp` |
| 12 | `endpoint` | `49667` |
| 13 | `source_address` | `10.0.0.9` |
| 14 | `src_port` | `50123` |
| 15 | `dest_address` | `10.0.0.1` |
| 17 | `rpc_service_uuid` | `e3514235-4b06-11d1-ab04-00c04fc2dcd2` |
| 18 | `operation_num` | `3` |
| 19 | `client_name` | `CORP\alice` |
| 20 | `authn_level` | `PKT_PRIVACY` |
| 21 | `authn_svc` | `WINNT` |
| 22 | `client_sid` | `S-1-5-21-1111111111-2222222222-3333333333-1105` |
| 23 | `function_name` | `NdrServerCall2` |
| 30 | `action` | `block` |
| 31 | `level` | `Warning` |
| 32 | `matched_rule_name` | `DRSUAPI 차단 - 그 밖` |

- 이 폴더의 파일을 바꾸는 것은 Collector와의 계약 변경입니다(BR-13).

### 4.6 설정 키

| 키 | 기본값 | 허용 | 뜻 |
| --- | --- | --- | --- |
| `LdapCollectorUrls` | 빈 목록 | 문자열 목록. 각 항목은 아래 "비상 주소 형식" | LDAP 비상 주소(BR-33) |
| `RpcCollectorUrls` | 빈 목록 | 같음 | RPC 비상 주소 |
| `ClusterDiscoveryIntervalSec` | `10` | 86400 이하의 정수. 0 이하는 다시 묻기를 끔, 1~4는 5로 씀 | 목록 다시 묻기 주기(BR-35) |
| `TopologyRefreshIntervalSec` | `60` | `10~3600` 정수 | 전송 대상 반영 주기(BR-40) |
| `GrpcStreamMaxMessages` | `10000` | `1~1000000` 정수 | 스트림 하나의 이벤트 수(BR-51) |
| `GrpcStreamMaxAgeMinutes` | `60` | `1~1440` 정수 | 스트림 하나의 수명(분) |
| `GrpcTls` | `false` | `true`, `false` | Collector 통신 암호화(BR-58) |
| `GrpcTlsCertPath` / `GrpcTlsKeyPath` / `GrpcTlsCaCertPath` | `""` | 빈 값 또는 절대 경로 | 클라이언트 인증서, 개인키, 서버 검증용 CA(BR-59~BR-61). 설치 프로그램이 `<ProgramData>\certs\client.crt`·`client.key`·`collector-ca.crt`로 채움(Phase 8) |
| `GrpcInsecureSkipVerify` | `false` | `true`, `false` | 서버 인증서 검증 생략(운영에서 금지, BR-60) |
| `SentEventLogEnabled` | `false` | `true`, `false` | 보낸 이벤트 기록(BR-69~BR-73) |

- 비상 주소 형식: `GrpcTls`가 `false`면 `http://`, `true`면 `https://`로 시작하고, 포트가 있으며, 경로(`/` 하나는 허용)·쿼리·조각·사용자 정보가 없는 절대 URL입니다(Q19). 허용 글자는 `GrpcTls에 맞는 http:// 또는 https://로 시작하고 포트가 있으며 경로·쿼리·조각·사용자 정보가 없는 절대 URL`입니다.
  - 예: `GrpcTls` false에서 `http://10.0.80.11:3030`은 받고, `https://10.0.80.11:3030`(방식이 다름), `http://10.0.80.11`(포트 없음), `http://10.0.80.11:3030/ingest`(경로)는 오류입니다.
- 정수 키가 정수가 아니거나 허용 밖이면 오류입니다. 예: `TopologyRefreshIntervalSec` `5`, `GrpcStreamMaxMessages` `0`, `ClusterDiscoveryIntervalSec` `86401`.
- `ServerGrpcUrls`는 더하지 않습니다(BR-76, Q3).
- `ReconnectInitialDelaySec`·`ReconnectMaxDelaySec`(PORTAL-001)는 노드 쉬는 시간에도 씁니다(BR-46, Q13). 키와 허용 범위는 바뀌지 않습니다.

### 4.7 로그 문구와 원인 글자 (글자 그대로)

번호는 다른 스펙과 겹치지 않게 L401부터 씁니다. `<채널>`은 `LDAP gRPC` 또는 `RPC gRPC`, `<주소>`는 BR-34의 주소입니다. 로그에 이벤트 내용, 인증서·개인키 내용, 포털 토큰을 넣지 않습니다.

| ID | 수준 | 문구 |
| --- | --- | --- |
| L401 | 정보 | `Collector 전송 대상을 바꿨습니다: <채널> <n>개 (<주소>, …)` |
| L402 | 경고 | `Collector 전송 대상이 없습니다: <채널>` |
| L403 | 경고 | `Collector로 보내지 못했습니다: <채널> <주소>: <원인>` |
| L404 | 정보 | `Collector로 다시 보내기 시작했습니다: <채널> <주소>` |
| L405 | 정보 | `Collector 스트림을 닫았습니다: <채널> <주소> (보냄 <w>, 받음 <a>, 실패 <f>)` |
| L406 | 경고 | `Collector가 일부 이벤트를 받지 못했습니다: <채널> <주소> (보냄 <w>, 받음 <a>, 실패 <f>)` |
| L407 | 경고 | `너무 큰 이벤트를 Collector로 보내지 않았습니다: <채널> <event_type> (<n>바이트, 상한 4194304)` |
| L408 | 경고 | `Collector 스트림 닫기를 마치지 못했습니다: <채널> <주소>: <원인>` |
| L409 | 경고 | `Collector 인증서 검증을 생략합니다 (GrpcInsecureSkipVerify=true). 운영 환경에서는 쓰지 마세요` |
| L410 | 경고 | `Collector에게서 목록을 받지 못했습니다: <주소>: <원인>` |
| L411 | 정보 | `Collector에게서 목록을 받았습니다: <주소> 실행 중 <k>개 (<ip>:<grpc_port>, …)` |
| L412 | 경고 | `보낸 이벤트 기록을 쓰지 못했습니다: <경로> (<예외 형식>)` |
| L413 | 경고 | `형식이 잘못된 Collector 구성원을 건너뜁니다: <i>번째 (node_id <id>): <원인>` |
| L414 | 경고 | `이벤트 전송 중 예상하지 못한 예외가 났습니다: <예외 형식>` |
| L415 | 경고 | `Collector 목록을 묻다가 예상하지 못한 예외가 났습니다: <원인>` (원인은 C8, BR-84) |

- L408의 `<원인>`은 `응답 시간 초과 (10000ms)` 또는 C7·C8입니다. L410의 `<원인>`은 `구성원이 없음`, `응답 시간 초과 (5000ms)`, C1~C4, C7, C8입니다. L413의 `<원인>`은 `ip 없음`, `ip가 주소가 아님`(BR-84) 또는 `grpc_port가 1~65535가 아님`이고, `<i>`는 1부터 셉니다.

원인 글자(L403, L410, 상태 사유의 `<원인>`, 전송 결과에 들어감)

| ID | 경우 | 글자 |
| --- | --- | --- |
| C1 | 인증서 경로가 빔(`GrpcTls` true) | `mTLS 클라이언트 인증서가 설정되지 않았습니다 (GrpcTlsCertPath가 비어 있음)` |
| C2 | 개인키 경로가 빔 | `mTLS 클라이언트 개인키가 설정되지 않았습니다 (GrpcTlsKeyPath가 비어 있음)` |
| C3 | 인증서·개인키를 읽지 못함, 형식 오류, 짝이 맞지 않음 | `mTLS 클라이언트 인증서를 읽지 못했습니다: <경로> (<예외 형식>)` |
| C4 | CA 파일을 읽지 못함 | `Collector CA 인증서를 읽지 못했습니다: <경로> (<예외 형식>)` |
| C5 | 연결 시간 초과 | `연결 시간 초과 (5000ms)` |
| C6 | 쓰기 시간 초과 | `쓰기 시간 초과 (5000ms)` |
| C7 | gRPC 상태 오류 | `gRPC <상태 이름>: <상세>` (예 `gRPC Unavailable: Error connecting to subchannel.`) |
| C8 | 그 밖의 예외 | `<예외 형식>: <예외 메시지>` |
| C9 | 전송 대상 없음 | `연결할 Collector가 없습니다` |
| C10 | 모든 노드가 쉬는 시간 | `모든 Collector가 다시 연결을 기다리는 중입니다` |

- C7의 `<상세>`와 C8의 `<예외 메시지>`는 줄바꿈과 제어 문자를 공백으로 바꾸고 앞에서 200글자까지만 씁니다. 상태 사유와 로그 한 줄이 길어지지 않게 하려는 것입니다.
- C1의 앞부분은 FR-COLLECT-06의 "mTLS 클라이언트 인증서가 설정되지 않았습니다…"와 같습니다.

## 5. 비기능·안전

- **보호에 주는 영향 없음**: Collector 전송은 DLL의 판정과 집행이 끝난 뒤의 일입니다. Collector가 모두 꺼져도 LDAP·RPC 보호와 포털 연결은 그대로입니다. 바뀌는 것은 상태 사유(3.7절)와 실패 수뿐입니다.
- **안전 방향**(8절 "사람 확인 권장"):
  - 인증서가 없거나 읽히지 않으면 암호화 없이 보내지 않고 계속 실패합니다(BR-59). 이벤트를 잃더라도 평문으로 보내지 않는 쪽을 골랐습니다(FR-COLLECT-06).
  - Collector 인증서의 이름(IP)이 주소와 다르면 거부합니다(BR-60). 기존 인증서에 IP가 없으면 연결되지 않습니다(Q15).
  - PIPE-001 전까지 Collector가 꺼진 동안의 이벤트는 잃습니다(BR-67). Phase 6 완료 기준의 "무손실"은 PIPE-001이 채웁니다.
  - 너무 큰 이벤트(4,194,304바이트 초과)는 보내지 않습니다(BR-32).
- **남는 위험**:
  - gRPC 스트림 쓰기는 네트워크 버퍼에 들어가면 끝납니다. 그 뒤 스트림이 끊기면 그 사이 이벤트가 Collector에 저장되지 않았을 수 있고, 에이전트는 어느 이벤트인지 모릅니다(BR-53). 닫기 응답의 수로 차이만 알립니다(L406). 이 차이를 없애려면 Collector가 이벤트마다 확인을 돌려주는 규격이 필요합니다(Q14).
  - 예전 LDAP DLL이 LSASS에 남은 동안(재부팅 전) 이벤트 줄에 `MatchedRuleJson`이 계속 실립니다. 에이전트는 무시하므로 Collector로 가지 않습니다(BR-4).
- **비밀**: 인증서·개인키·CA 내용(BR-62), 포털 토큰, 이벤트 내용은 로그·원인 글자·상태 사유·보낸 이벤트 기록에 넣지 않습니다(FR-LOG-05, BR-71). 보낸 이벤트 기록에는 message_id와 event_type만 남깁니다.
- **성능**:
  - 이벤트 하나를 메시지로 바꾸는 계산은 할당 몇 번과 문자열 복사뿐입니다. 정규화와 판정을 다시 하지 않습니다.
  - consumer가 하나라 응답 없는 노드 앞에서는 이벤트 하나가 많아야 노드 수 × 5,000ms를 기다리고, 그 뒤에는 쉬는 시간 때문에 바로 건너뜁니다(BR-50). 메모리 큐(100,000)가 그동안 받아 둡니다.
  - 스트림 닫기는 배경에서 해서 보내기를 멈추지 않습니다(BR-51).
- **동시성**: 시나리오로 확인하는 동시성은 세 가지입니다. 목록 묻기가 동시에 하나만 도는 것(BR-35), 배경에서 닫는 스트림이 새 스트림의 보내기를 막지 않는 것(BR-51), 새 이벤트와 WAL 이벤트가 서로 다른 스트림으로 동시에 나가는 것(BR-43)입니다.
- **구조 제한**: 새 코드는 R1~R3(300줄, 파라미터 3개, 주석 70%)와 A1~A12를 지킵니다. LDAP과 RPC 전송은 이벤트 종류만 다른 쌍둥이 타입을 만들지 않고 채널 하나를 정하는 값으로 나눕니다(A12). 새 C# 프로젝트는 없습니다.

## 6. 수락 기준

- AC-1: LDAP DLL의 일반 이벤트 줄에 `MatchedRuleJson` 키가 없고, 키 20개가 4.3절 순서이며, 고친 예시 6쌍을 C++가 같은 바이트로 만들고 C#이 같은 값으로 읽습니다. 4 MiB 상한은 그대로입니다 → S-01, S-02, S-03
- AC-2: 에이전트는 `MatchedRuleJson` 키가 있는 예전 줄도 버리지 않고 그 값만 무시합니다 → S-04
- AC-3: `purplex-rules.dll`에 `purplex_rules_policy_rule_json` 내보내기가 없고 ABI 버전은 1입니다 → S-05
- AC-4: 빌드한 메시지 정의가 `field-numbers.tsv`와 같고, LDAP 30과 `matched_rule_json`, RPC 10·16·24가 예약되어 있으며, 세 호출 경로와 C# 네임스페이스가 BR-10대로입니다 → S-06, S-07
- AC-5: LDAP 이벤트가 4.4절·4.5절 예시와 같은 값이 되고, event_type·action·matched_rule_name·시각·크기 상한이 BR-21~BR-27대로입니다 → S-08, S-10, S-14, S-17, S-79
- AC-6: RPC 이벤트가 4.5절 예시와 같은 값이 되고, event_type·level·인증 이름·주소 통일이 BR-21~BR-28대로입니다 → S-11, S-15, S-16, S-17
- AC-7: message_id는 UUID 버전 4 형식이고 이벤트 하나에 한 번만 정해지며, IPv4 통일이 BR-26 표대로입니다 → S-12, S-13
- AC-8: 요청이 아닌 이벤트는 보내지 않고, 4,194,304바이트를 넘는 메시지는 "보낼 수 없음"과 L407입니다 → S-77, S-19
- AC-9: 채널별 전송 대상이 찾은 목록 → 비상 주소 → 없음 순서로 정해지고, 노드 주소가 BR-34대로입니다 → S-20, S-21
- AC-10: 목록을 `ClusterDiscoveryIntervalSec`마다 다시 묻고, 값 규칙(0 이하 끔, 5 미만은 5)이 맞으며, 포털 실패나 0개일 때 `GetClusterMembers`를 정해진 순서로 묻고, 모두 실패하면 직전 목록을 씁니다 → S-22, S-23, S-24, S-25, S-26, S-66
- AC-11: 같은 결과의 묻기는 로그를 되풀이하지 않고, 목록 묻기 실패는 상태에 영향이 없습니다 → S-27, S-29
- AC-12: 전송 대상은 `TopologyRefreshIntervalSec` 안에 반영되고, 비어 있을 때는 바로 반영되며, 남는 노드의 스트림은 유지됩니다 → S-28
- AC-13: 라운드 로빈 순서, 다음 노드로 넘기기, 연결·쓰기 시간 초과, 쉬는 시간 늘이기와 되돌리기, 모든 노드가 쉬거나 대상이 없을 때의 결과가 BR-44~BR-49대로입니다 → S-30, S-31, S-32, S-33, S-34, S-35, S-36, S-64, S-65
- AC-14: LDAP과 RPC 스트림이 노드 하나의 연결을 나눠 쓰고, 어떤 예외든 스트림을 버리고 다시 엽니다. 새 이벤트와 WAL 이벤트는 스트림을 따로 써 동시에 나가고, 동시에 난 실패는 한 번으로 셉니다 → S-37, S-38, S-80, S-81, S-82
- AC-15: 스트림이 `GrpcStreamMaxMessages`·`GrpcStreamMaxAgeMinutes`에서 바뀌고, 닫기 응답에 따라 L405·L406·L408을 남기며, 닫기가 보내기를 막지 않습니다 → S-39, S-40, S-41
- AC-16: 채널별로 3번 연속 실패하면 정해진 글자의 상태 사유가 켜지고, 보내기에 성공하면 꺼지며, 사유 순서가 BR-57대로입니다 → S-42, S-43, S-44, S-45
- AC-17: mTLS는 인증서·개인키를 연결마다 읽고, 없거나 읽지 못하면 C1~C3로 실패하며 우회하지 않고, 서버 인증서 검증 세 갈래와 CA 읽기 실패가 BR-60·BR-61대로입니다 → S-46, S-47, S-48, S-49, S-50, S-63, S-68
- AC-18: 전송 결과는 세 가지이고 Collector 오류로 예외를 던지지 않으며, consumer는 실패를 세고 버리되 이벤트마다 경고하지 않습니다 → S-51, S-52, S-53
- AC-19: `SentEventLogEnabled`가 켜지면 보낸 이벤트만 정해진 형식으로 날짜별 파일에 남고, 꺼지면 파일이 없으며, 기록 실패는 전송에 영향이 없습니다 → S-54, S-55, S-56
- AC-20: 새 설정 키의 기본값, 허용 범위, 오류 문구, 목록 키 항목, `ServerGrpcUrls` 처리가 4.6절대로입니다 → S-57, S-58, S-59, S-60
- AC-21: 서비스 조립이 Collector 전송 창구를 쓰고 시작이 Collector를 기다리지 않으며, 멈출 때 정해진 순서와 5,000ms 안에 스트림을 닫습니다 → S-61, S-62
- AC-22: 루프백 모의 Collector와 실제 Collector, 실제 테스트 DC에서 전송, 넘기기, mTLS, 새 서비스 이름과 필드 30 예약이 동작합니다 → S-63, S-64, S-65, S-66, S-67, S-68, S-69, S-70, S-71, S-72

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| 네이티브 LDAP: 이벤트 줄 만들기(`purplex-ldap/core/event_line.*`, BR-1·BR-3), 판정 값 채우기(`purplex-ldap/host/request_dispatch.cpp`, BR-2) | native-engineer | `purplex-ldap-tests`(`@unit`·`@contract`, `contracts/ldap-event/`), 게이트 `build`가 hook DLL `purplex-ldap`을 빌드 |
| 네이티브 규칙 DLL: 내보내기 없애기(`purplex-rules/core/policy_exports.cpp`, `purplex_rules.h`, BR-6) | native-engineer | `purplex-rules-tests`, 게이트 `build`가 hook DLL 둘을 빌드 |
| 예시: `contracts/ldap-event/` 6쌍 고치기, `contracts/collector-grpc/` 새로 만들기(proto, `README.md`, `field-numbers.tsv`, `.fields.tsv` 6개) | test-engineer | `purplex-ldap-tests`, `Purplex.Agent.Core.Tests`, `Purplex.Agent.Communication.Tests` |
| Core: LDAP 이벤트 값의 JSON 자리 없애기(BR-5), 보낼 값 만들기(BR-17~BR-31), 크기 상한 판단(BR-32), IPv4 통일(BR-26), 인증 이름 표(BR-28), 전송 대상 고르기(BR-33·BR-34), 목록 갱신 판단(BR-36·BR-37·BR-39·BR-40), 라운드 로빈·넘기기·쉬는 시간·연속 실패 수(BR-44~BR-49·BR-54), 스트림 교체 판단(BR-51), 상태 사유 글자와 자리(BR-55~BR-57), 전송 결과(BR-65), consumer 바꾸기(BR-67·BR-68), 보낸 이벤트 기록 줄 형식(BR-71), 설정 키(4.6절), 로그·원인 글자(4.7절) | core-engineer | `Purplex.Agent.Core.Tests`(`@unit`, `contracts/ldap-event/`·`contracts/rpc-event/`·`contracts/collector-grpc/` 읽기) |
| Communication: proto에서 코드 만들기(BR-14), 보낼 값을 메시지로 옮기기(BR-17), HTTP/2 연결과 스트림(BR-43·BR-45·BR-51·BR-52), 시간 제한, mTLS 준비와 서버 인증서 검증 연결(BR-58~BR-63), `GetClusterMembers` 호출 | adapter-engineer | `Purplex.Agent.Communication.Tests`(`@unit`, 메모리 gRPC 호출 가짜), `Purplex.Agent.Integration.Tests`(`@integration`, 루프백 모의 Collector, 실제 Collector) |
| Infrastructure: 보낸 이벤트 기록 파일 쓰기(BR-70·BR-72) | adapter-engineer | `Purplex.Agent.Core.Tests`(`@unit`, 임시 폴더) |
| Service: 전송 창구 바꿔 끼우기(BR-77), 목록 다시 묻기 작업과 전송 대상 갱신 작업(BR-35·BR-40·BR-42), 상태 사유 연결, 멈춤 순서(BR-78), 조립 | adapter-engineer | `Purplex.Agent.Service.Tests`의 `Features/`(`@feature`, 메모리 gRPC 호출 가짜, 메모리 REST 모의 포털, 가짜 시계) |
| 의존 방향, 가변 콜백 속성 금지(A8), 협력자 묶음 금지(A11), 쌍둥이 타입 금지(A12) | adapter-engineer | `Purplex.Agent.Architecture.Tests` |
| 실제 Collector·테스트 DC 시험 | 사람 | `docs/e2e-test-scenario.md`(S-69~S-72) |

- Core는 NuGet 패키지를 참조하지 않습니다. 그래서 Core는 "필드 번호별 값"을 만들고, Communication이 생성된 protobuf 메시지에 옮깁니다(BR-17). 옮기는 코드가 번호를 섞지 않는지는 Communication 시험이 4.5절 예시로 확인합니다.
- gRPC 채널·스트림·인증서 파일 읽기는 Communication 안에 둡니다. Communication은 Infrastructure를 참조하지 않으므로, 보낸 이벤트 기록은 Core 포트를 거쳐 Infrastructure가 씁니다.
- 노드 주소를 만드는 IP와 `agent_ip`의 원천은 PORTAL-001이 만든 것 하나를 씁니다("같은 계산은 한 곳에").

### 7.1 clean-room

- Collector 통신에는 원본 소스 가져오기 허용(PORTAL-001 7.1절)이 없습니다. 기존 제품의 `agent\proto\*.proto`와 `Communication\Grpc\*.cs`는 필드 번호, 형식, 동작을 확인하는 데만 썼습니다. 타입·멤버 이름, 주석, 파일 나누기를 옮기지 않습니다.
- 기존 규격과 같게 둔 것은 통신에 필요한 글자뿐입니다: 필드 이름과 번호, 서비스 `AgentClusterService`, 메서드 `IngestEvents`·`IngestRpcEvents`·`GetClusterMembers`, event_type 값, 인증 이름 글자(BR-28).
- 기존 제품과 다르게 정한 것: 맞은 규칙 이름을 허용에도 채움(BR-24), RPC 차단도 `RPC_CALL`(BR-21), 링크 로컬 주소를 이 서버의 IPv4로 바꾸지 않음(BR-26, Q9), 어떤 예외든 스트림을 버림(BR-52), 쉬는 시간(BR-46).
- 기존 이름을 금지어 목록에 더합니다(Q28): `GrpcQuerySender`, `LoadBalancedGrpcSender`, `LoadBalancedRpcSender`, `RpcGrpcSender`, `IRefreshableGrpcSender`, `CollectorEventMapper`, `RpcEventMapper`, `IpAddressHelper`, `NormalizeToIPv4`, `RoundRobinNodeSelector`, `SendWithFailoverAsync`, `GrpcStreamRotationPolicy`, `GrpcChannelFactory`, `LdapfwCollectorService`, `RpcfwCollectorService`.

## 8. 승인 지점

`docs/harness-guide.md` 13.4절 기준입니다.

1. **스펙 승인**: 상태를 `approved`로 바꾸기 전에는 테스트도 구현도 시작하지 않습니다. 사용자 위임에 따라 메인 세션이 9절의 질문을 권장안으로 정하고 변경 이력에 남깁니다.
2. **경계 계약 변경**: LDAP 이벤트 줄(4.3절)과 `contracts/ldap-event/` 6쌍, `purplex-rules.dll` 내보내기(BR-6)는 C++와 C#을 한 변경에서 고칩니다. Collector gRPC 규격(4.2절)과 `contracts/collector-grpc/`, 설정 키 11개(4.6절), 상태 사유 두 개(BR-55)는 새 계약입니다.
3. **새 NuGet 의존성**: `Google.Protobuf`, `Grpc.Net.Client`, `Grpc.Tools`, (시험 전용) `Grpc.AspNetCore`(BR-15, Q21). `purplex-agent/Directory.Packages.props`에 이유와 함께 적습니다.
4. **테스트 기대값 변경**: LDAP-001 S-19 등 이벤트 예시 시험, RULE-002 S-05(`rule_json` 행)·S-06(시나리오 전체)·S-39(`rule_json` 확인 한 줄), LDAP 시험의 `matched_rule_json` 사용(`event_line_tests.cpp`, `diagnostic_journal_tests.cpp`, `request_flow_tests.cpp`, `event_fields.h`). 그 스펙의 시나리오와 변경 이력을 먼저 고칩니다(10절).
5. **안전 방향 — 사람 확인 권장**: 5절 "안전 방향"의 항목 전부. 특히 인증서가 없으면 평문으로 보내지 않음(BR-59), 인증서 이름 확인(BR-60, Q15), PIPE-001 전까지 이벤트 유실(BR-67).
6. **clean-room 목록 변경**: 금지어 추가(7.1절, Q28).
7. **하네스 변경**: `AffectedTargets.ps1`의 `collector-grpc` 매핑, `AGENTS.md` 계약 표와 Tests 표(10절).
8. **멈추는 관문 — 사람이 함**: Collector 쪽 서비스·패키지 이름 변경과 필드 30 예약의 호환 시험(FR-COLLECT-11, Q-16, S-71), 실제 Collector·mTLS 인증서 시험(S-69, S-70), 테스트 DC 시험. 개발 PC에서 서비스를 띄우지 않습니다. `git commit`·`push`는 사용자가 요청할 때만 합니다.

## 9. 확인 필요 질문

각 질문에 권장안을 적었습니다. 위의 BR은 권장안으로 썼습니다.

- **Q1. `purplex_rules_policy_rule_json`을 없앨까요?** 쓰는 제품 코드는 LDAP DLL의 `request_dispatch.cpp` 한 곳뿐이고, 이 스펙이 그 호출을 없앱니다. 권장: 없앱니다(BR-6). 쓰는 곳이 없는 내보내기를 남기면 rules-abi 문서와 시험을 계속 유지해야 하고, 없애면 LDAP DLL이 다시 부르려 할 때 빌드가 막아 줍니다. 대안: 내보내기는 남기고 LDAP DLL만 부르지 않습니다. 문서·시험은 그대로지만 쓰지 않는 함수가 남습니다.
- **Q2. 함수를 없애면 ABI 버전을 2로 올릴까요?** 권장: 1을 유지합니다. 에이전트(C#)는 이 함수를 부르지 않아 버전 확인이 잡을 대상이 없고, 세 DLL은 한 MSI로 함께 바뀌며, `cross-boundary-contracts`가 "배포 전 재작성이라 호환 분기를 두지 않는다"고 정했습니다. 대안: 2로 올립니다. 옛 DLL이 남은 경우를 드러내지만 AGT-001 BR-1과 시험 여러 개를 바꿔야 합니다.
- **Q3. `ServerGrpcUrls` 키를 더할까요?** PRD 5.9절 표에는 있지만 FR-COLLECT-01은 "Collector 주소는 설정 파일에 두지 않고 비상용 키만 남긴다"고 정했습니다. 권장: 더하지 않습니다(BR-76). 비상 주소 키 둘로 충분하고, 같은 일을 하는 키가 셋이면 어느 것이 이기는지 헷갈립니다. PRD 표에서 지웁니다. 대안: 두 채널이 함께 쓰는 비상 주소로 더합니다.
- **Q4. 메시지 이름과 목록 조회 패키지를 바꿀까요?** 기존 목록 조회 서비스는 다른 패키지(`collector.agent`)에 있었고 응답 메시지 이름도 서비스마다 달랐습니다. 권장: 세 서비스를 모두 `purplex.collector.v1`에 두고, 응답은 `IngestSummary` 하나, 목록 메시지는 `ClusterMembersRequest`·`ClusterMembersReply`·`CollectorMember`로 짓습니다(BR-10·BR-12). 메시지 이름은 바이트에 실리지 않아 호환에 지장이 없고, 서비스 경로는 PRD 14장대로 어차피 Collector와 함께 바꿔야 합니다. Collector 담당 확인이 필요합니다. 대안: 목록 조회는 기존 패키지 `collector.agent`에 그대로 둡니다. Collector의 목록 조회는 바꾸지 않아도 되지만 파일이 둘로 나뉩니다.
- **Q5. `raw`에도 `timestamp`를 채울까요?** FR-COLLECT-07은 timestamp를 메타 정보로 셌지만, 값은 DLL이 찍은 시각입니다. 권장: 채웁니다(BR-18, 기존 제품과 같음). 시각이 없으면 Collector가 이벤트를 놓을 자리가 없습니다. 대안: PRD 글자대로 10~21만 채웁니다. (2026-12-14: `raw` 모드를 없애 이 질문은 더 이상 해당하지 않습니다.)
- **Q6. RPC에도 `GrpcOutputMode`를 적용할까요?** 권장: 적용하지 않고 늘 모두 채웁니다(BR-19, 기존 제품과 같음). PRD는 LDAP에만 정했습니다. 대안: RPC도 `raw`면 메타 정보와 판정 값을 비웁니다. (2026-12-14: `GrpcOutputMode`를 없애 이 질문은 더 이상 해당하지 않습니다.)
- **Q7. LDAP 메시지에 `level` 필드를 더할까요?** FR-COLLECT-10은 LDAP·RPC 모두 심각도를 정하지만 LDAP 규격에는 자리가 없습니다. 권장: 더하지 않습니다(BR-23). 새 필드는 Collector 변경과 호환 시험이 필요하고, Collector는 `action`으로 같은 정보를 압니다. LDAP 심각도는 Windows 이벤트 로그(PIPE-001)에 씁니다. 대안: 쓰지 않은 번호 32에 `string level`을 더합니다.
- **Q8. IPv4 통일을 RPC 주소에도 적용할까요?** PRD는 LDAP `source_ip`만 적었습니다. 권장: RPC `source_address`·`dest_address`에도 적용합니다(BR-26, 기존 제품과 같음). Collector 화면에서 같은 주소가 같은 글자로 보이게 하려는 것입니다. 대안: LDAP에만 적용합니다.
- **Q9. 링크 로컬 IPv6(`fe80::…`)를 이 서버의 IPv4로 바꿀까요?** 기존 제품은 바꿨습니다. 권장: 바꾸지 않습니다(BR-26 7단계). 상대 주소를 이 서버의 주소로 바꾸면 요청자를 잘못 기록하기 때문입니다. 대안: 기존 제품처럼 바꿉니다.
- **Q10. 인증 번호를 어떤 글자로 보낼까요?** DLL은 번호를 보내고(RPC-001 4.3절), 기존 Collector는 `PKT_PRIVACY` 같은 이름을 받았습니다. 권장: BR-28 표의 이름, 모르는 수준은 `UNKNOWN`, 모르는 서비스 번호는 10진수 글자로 보냅니다. 정보를 잃지 않으면서 기존 이름과 맞춥니다. Collector 담당 확인(Q-16에 더함)이 필요합니다. 대안: 번호를 그대로 10진수 글자로 보냅니다.
- **Q11. `agent_ip`는 어떤 값을 쓸까요?** 권장: 포털 봉투의 `agentIp`와 같은 값(포털로 가는 경로의 로컬 IPv4)을 씁니다(BR-29). 포털과 Collector가 같은 에이전트를 같은 주소로 보고, 계산이 한 곳에 있습니다. 대안: Collector 노드로 가는 경로의 로컬 IPv4를 노드마다 구합니다. 네트워크가 나뉜 현장에서 더 정확하지만 노드마다 값이 달라질 수 있습니다.
- **Q12. 관리 이벤트의 값(누적 수, 일련번호, 상태)을 보낼 자리를 만들까요?** 권장: 이번에는 만들지 않고, 관리 이벤트는 event_type과 공통 필드만 보냅니다(BR-30). 새 필드는 Collector와 함께 정해야 합니다. 대안: 새 번호(예 40~49)에 필드를 더합니다.
- **Q13. 노드 쉬는 시간에 포털 재연결 키를 함께 쓸까요?** 권장: `ReconnectInitialDelaySec`(1)·`ReconnectMaxDelaySec`(60)을 씁니다(BR-46). PRD 표가 이 키를 "재연결 대기 시작값/최대값"으로 적었고 포털 전용이라고 하지 않았습니다. 새 키를 만들지 않습니다. 대안: `GrpcReconnectInitialDelaySec` 같은 새 키를 둡니다.
- **Q14. 스트림이 끊길 때 이미 쓴 이벤트를 다시 보낼까요?** 쓰기가 끝났어도 Collector가 저장했는지는 닫기 응답의 수로만 압니다. 권장: 다시 보내지 않고 수의 차이만 경고합니다(BR-51·BR-53). 다시 보내려면 스트림마다 쓴 이벤트를 모두 들고 있어야 하고, 어느 것이 빠졌는지 몰라 중복이 생깁니다. Collector가 이벤트마다 확인을 돌려주는 규격은 Collector와 함께 정할 일입니다. 대안: 끊긴 스트림의 마지막 N개를 "다시 보낼 수 있음"으로 돌려 PIPE-001이 WAL에 쓰게 합니다(중복은 message_id로 Collector가 가려냄).
- **Q15. Collector 인증서의 이름(IP)을 확인할까요?** 권장: 확인합니다(BR-60, 포털과 같은 규칙). 같은 CA가 서명한 다른 서버가 Collector 행세를 하지 못하게 합니다. 기존 Collector 인증서에 노드 IP가 들어 있는지 Collector 담당 확인이 필요합니다. 대안: 체인만 확인하고 이름은 보지 않습니다.
- **Q16. 보낸 이벤트 기록에 무엇을 남길까요?** 권장: 시각, message_id, event_type, 노드 주소만 남깁니다(BR-71). FR-LOG-05가 이벤트 내용을 로그에 넣지 말라고 정했고, message_id로 Collector 쪽 기록과 맞춰 볼 수 있습니다. 대안: 메시지 전체를 JSON 한 줄로 남깁니다. 증거로는 더 낫지만 사용자·검색 조건이 디스크에 남습니다.
- **Q17. 시간 제한 값이 맞을까요?** PRD에 숫자가 없습니다. 권장: 연결 5,000ms, 쓰기 5,000ms, 스트림 닫기 응답 10,000ms, 멈출 때 모든 닫기 5,000ms, 목록 조회 5,000ms. 연결 5초는 기존 제품과 같고, 나머지는 포털 REST(5초)와 멈춤 시간(PORTAL-001)에 맞췄습니다. 대안: 쓰기 제한을 두지 않습니다. 응답 없는 노드에서 이벤트가 끝없이 기다립니다.
- **Q18. 포털이 실행 중인 노드 0개를 돌려주면 직전 목록을 쓸까요?** 권장: 실패와 같이 다루고 Collector에게 묻고, 안 되면 직전 목록을 씁니다(BR-37). Collector가 잠깐 재시작하는 동안 대상을 비우지 않으려는 것입니다. 대안: 0개면 찾은 목록을 비우고 비상 주소로 넘어갑니다.
- **Q19. 비상 주소의 방식(`http`·`https`)이 `GrpcTls`와 다르면 오류로 볼까요?** 권장: 시작할 때 설정 오류로 봅니다(4.6절). 주소는 평문인데 TLS를 기대하는 식의 어긋남을 시작 전에 드러냅니다. 대안: `GrpcTls`를 따르고 경고만 남깁니다(포털의 `PortalTls` 방식).
- **Q20. 같은 프로세스 안의 모의 gRPC 서버는 어느 등급일까요?** 권장: 실제 포트를 여는 서버(Kestrel 루프백)는 integration입니다(BR-80). HAR-002 BR-2가 운영체제 자원(소켓)을 외부 시스템으로 정했고, PORTAL-001 BR-65가 루프백 모의 포털을 integration으로 둔 것과 같은 판단입니다. unit은 소켓 없이 gRPC 호출 자리를 메모리에서 흉내 내는 가짜를 씁니다(BR-79). 대안: ASP.NET Core의 메모리 시험 서버(`Microsoft.AspNetCore.TestHost`, 소켓 없음)를 unit에서 씁니다. HTTP/2 처리까지 시험하지만 시험 전용 패키지와 ASP.NET Core 참조가 더 듭니다.
- **Q21. 새 NuGet 패키지와 코드 생성 방식이 맞을까요?** 권장: `Google.Protobuf`·`Grpc.Net.Client`·`Grpc.Tools`를 Communication에, `Grpc.AspNetCore`를 Integration.Tests에만 더하고, 코드는 빌드할 때 `Grpc.Tools`로 만듭니다(BR-14·BR-15). 생성 코드를 저장소에 넣으면 proto와 어긋날 수 있습니다. `Grpc.Tools`는 빌드 때만 쓰여 배포 파일에 들어가지 않고, 서비스는 한 파일로 게시되므로(INS-001) 설치 파일 수도 그대로입니다. 대안: 생성한 C# 파일을 저장소에 넣고 `Grpc.Tools`를 빼고, proto와 생성 코드가 맞는지 시험으로 확인합니다. 인터넷 없는 빌드 PC에서 패키지 캐시가 덜 필요합니다.
- **Q22. RPC의 빈 번호 10·16·24를 예약할까요?** 기존 규격은 이 번호를 주석으로만 "뺀 필드"라고 적었습니다. 권장: 예약합니다(BR-11). 바이트 호환에는 영향이 없고, 나중에 다른 뜻으로 잘못 쓰는 일을 막습니다. 대안: 비워 둡니다.
- **Q23. proto에 Java용 옵션을 넣을까요?** 권장: 넣지 않습니다(4.2절). Collector 쪽 언어와 패키지 이름은 Collector 담당이 정할 일입니다. 대안: `option java_multiple_files = true;`와 새 Java 패키지를 넣습니다.
- **Q24. 보안 로그 5712를 Collector로 보낼까요?** D-44가 Phase 6에서 정하라고 미뤘습니다. 권장: COLL-001에서는 보내지 않고, 보내려면 새 메시지와 Collector 변경이 필요하므로 별도 스펙으로 정합니다. 대안: `RpcEvent`의 새 event_type(`RPC_PLATFORM_FILTER`)으로 실어 보냅니다.
- **Q25. 새 정수 키의 상한이 맞을까요?** 권장: `ClusterDiscoveryIntervalSec` 86400 이하, `TopologyRefreshIntervalSec` 10~3600(기존 제품의 하한 10), `GrpcStreamMaxMessages` 1~1,000,000, `GrpcStreamMaxAgeMinutes` 1~1440. 잘못 적은 큰 값으로 사실상 기능이 꺼지는 일을 막습니다. 대안: 하한만 둡니다.
- **Q26. 메시지 크기 상한 4,194,304바이트가 맞을까요?** gRPC 서버의 기본 받기 상한이 4 MiB입니다. 권장: 이 값으로 두고 Collector의 실제 설정을 확인합니다(BR-32). 대안: Collector가 상한을 늘렸으면 그 값에 맞춥니다.
- **Q27. 이벤트가 없을 때도 Collector 연결을 미리 확인할까요?** 권장: 미리 확인하지 않고 첫 이벤트 때 엽니다(BR-43). DC에서는 LDAP 검색 이벤트가 끊이지 않아 곧 확인되고, 빈 스트림을 오래 열어 두면 Collector가 끊을 수 있습니다. 대안: 전송 대상이 바뀔 때마다 `GetClusterMembers`로 노드를 확인하고 실패를 상태에 셉니다.
- **Q28. 기존 gRPC 코드의 이름을 금지어 목록에 더할까요?** 권장: 7.1절의 이름을 `tools/cleanroom/legacy-identifiers.txt`에 더합니다(PORTAL-001 Q22, PORTAL-003 Q15와 같은 결정). 대안: 목록은 그대로 두고 리뷰로만 봅니다.

## 10. 승인 뒤 함께 고칠 기준 문서 (PRD 반영 필요 목록)

이 스펙은 아래 문서를 고치지 않았습니다. 승인 뒤 메인 세션이 같은 변경에서 고치도록 맡깁니다.

| 문서·위치 | 지금 | 바꿀 내용 | 근거 |
| --- | --- | --- | --- |
| PRD FR-COLLECT-01 | 포털이 꺼지면 직전 목록 또는 `GetClusterMembers` | 묻는 순서(찾은 목록 → 비상 주소), 비상 주소는 찾은 목록이 빌 때만 | BR-33·BR-37 |
| PRD FR-COLLECT-02 | 주기와 값 규칙 | 간격은 앞 묻기가 끝난 때부터, 같은 결과는 로그 없음, 대상이 비면 즉시 반영, 상한 86400 | BR-35·BR-39·BR-40 |
| PRD FR-COLLECT-04 | 3번 연속 실패 | 시도의 뜻, 쉬는 시간(1초부터 두 배, 60초), 시간 제한 5초 | BR-44~BR-47·BR-54 |
| PRD FR-COLLECT-05 | gRPC 오류면 스트림을 버림 | 어떤 예외든 버림, 닫기는 배경에서 10초 | BR-51·BR-52 |
| PRD FR-COLLECT-06 | 오류 문구 예 | 연결마다 파일을 읽음, 서버 검증 세 갈래, 이름 확인, 원인 C1~C4 | BR-59~BR-61 |
| PRD FR-COLLECT-07 | "맞은 규칙 정보(matched_rule_json, matched_rule_name)" | `matched_rule_name`만, `raw`도 timestamp를 채움, IPv4 통일 규칙 | BR-7·BR-18·BR-26 |
| PRD FR-COLLECT-08 | `matched_rule_json`의 설명과 예시 | `matched_rule_json` 문장과 예시를 지움. `matched_rule_name`(LDAP·RPC)만 남김 | BR-2·BR-7 |
| PRD FR-COLLECT-10 | LDAP·RPC 동일 | Collector 메시지의 level은 RPC만, LDAP 심각도는 Windows 이벤트 로그(PIPE-001) | BR-23 |
| PRD FR-COLLECT-11 | 예약 원칙 | 예약 번호: LDAP 30·`matched_rule_json`, RPC 10·16·24. 규격 파일 위치 `contracts/collector-grpc/` | BR-11 |
| PRD FR-COLLECT-12 | 파일 이름 | 줄 형식, 내용을 넣지 않음, 정리는 Phase 7 | BR-70~BR-73 |
| PRD 5.3절 비교 표 "맞은 규칙 내용" 행 | JSON 한 줄(`matched_rule_json`) | "만들지 않음(규칙 이름만)" | BR-1 |
| PRD 5.9절 설정 표 | `ServerGrpcUrls` [] | `ServerGrpcUrls` 행 지움(Q3), 새 키의 허용 범위와 `ReconnectInitialDelaySec`·`ReconnectMaxDelaySec`의 노드 쉬는 시간 용도 | 4.6절 |
| PRD 7장 "규칙 해석 DLL" 행 | 내보내는 함수 37개, `_rule_json` 포함 | 36개, `_rule_json` 지움 | BR-6 |
| PRD 7장 "LDAP 이벤트 파이프" 행 | 필드에 MatchedRuleJson | MatchedRuleJson 지움 | BR-1 |
| PRD 7장 "Collector gRPC" 행 | 30 matched_rule_json | 30은 예약, 패키지·경로, 규격 파일 `contracts/collector-grpc/purplex_collector_v1.proto` | 4.2절 |
| PRD 12장 Phase 6 행 완료 기준 | "`matched_rule_json`을 채웁니다" | "`matched_rule_json`을 만들지도 보내지도 않고 필드 30은 예약합니다" | BR-7 |
| PRD 14장 이름 표 | "맞은 규칙 내용" 행, gRPC 메시지 행 | 맞은 규칙 내용 행은 "없앰(필드 30 예약)", 메시지 이름 `LdapEvent`·`RpcEvent`·`IngestSummary`·`ClusterMembersRequest`·`ClusterMembersReply`·`CollectorMember` | BR-12 |
| PRD D-15 | `matched_rule_json`은 JSON 한 줄 | "D-47로 대체" 표시 | BR-7 |
| PRD 결정 표 | 없음 | D-47(2026-11-30 사용자 지시): 맞은 규칙 JSON을 만들지 않고 Collector로 보내지 않으며 필드 30은 예약 | 배경 |
| PRD Q-2 | 열림 | 닫음: 어떤 예외든 스트림을 버림 | BR-52 |
| PRD Q-16 | Collector가 새 값을 받는지 | 새 서비스 경로, 필드 30 예약, RPC 10·16·24 예약, 인증 이름(Q10), 응답 메시지 이름, 인증서 IP(Q15) 추가 | 8절 8번 |
| `docs/dev/rules-abi.md` | `purplex_rules_policy_rule_json` 선언과 설명(211·294행), 함수 수 | 지움, 36개 | BR-6 |
| RULE-002 스펙·시나리오 | S-05의 `rule_json` 행, S-06, S-39의 한 줄, BR-6의 JSON 부분 | 해당 행과 시나리오를 "COLL-001로 없앰"으로 표시, 변경 이력 | BR-6 |
| LDAP-001 스펙 4.4절 표 | 16번 `MatchedRuleJson` | 행 지움(키 20개), 변경 이력 | BR-1 |
| LDAP-001 BR-88 | 실패하면 실패 수를 늘림(경고 포함) | 실패마다 경고하지 않음, 결과 세 가지 | BR-67·BR-68 |
| LDAP-004 스펙 BR-1 근처와 예시 줄(78·267행) | `MatchedRuleJson` 언급과 예시 줄 | 지움 | BR-1 |
| PORTAL-003 BR-51·BR-62 | 다시 묻지 않음(Phase 6) | 다시 묻기는 COLL-001 BR-35, 같은 결과 로그 생략 BR-39 | BR-35·BR-39 |
| `docs/operations.md` | Collector 전송 설명 없음 | 설정 키 11개, 전송 대상 정하는 순서, 상태 사유, 로그 L401~L415와 원인 C1~C10, 인증서에 노드 IP가 있어야 함, 보낸 이벤트 기록을 켜 두면 디스크를 씀 | 3장·4.6절·4.7절 |
| `contracts/README.md` | `collector-grpc/` 없음 | 행 추가: 쓰는 쪽 에이전트(Communication이 빌드 때 생성), 읽는 쪽 Collector(저장소 밖)와 `Purplex.Agent.Core.Tests`·`Communication.Tests`. `ldap-event/` 설명에서 `MatchedRuleJson` 지움 | 4.5절 |
| `.claude/skills/cross-boundary-contracts/SKILL.md` 계약 표 | Collector 행 없음 | "Collector gRPC 규격" 행 추가, LDAP 이벤트 행은 그대로 | 4.1절 |
| `AGENTS.md` 계약 표·Tests 표(하네스) | Collector 행 없음 | 계약 표 "Collector gRPC: 에이전트 → Collector(`contracts/collector-grpc/`, COLL-001 4.2절)", Tests 표 "`contracts/collector-grpc/` → 네이티브 테스트 없음, `Purplex.Agent.Core.Tests`·`Communication.Tests`·`Service.Tests` + 두 등급 프로젝트 컴파일" | 7절 |
| `tools/gates/AffectedTargets.ps1`(하네스) | `collector-grpc` 없음(모르는 종류는 네이티브 전부를 돌림) | `'collector-grpc' = @()`, 덧붙일 C# 시험 `Communication.Tests`·`Service.Tests`, proto 변경 때 `Integration.Tests` 컴파일. `tools/tests/Test-RunGates.ps1` 사례 | 7절 |
| `tools/integration/integration-tests.example.json` | `collector.url`만 | `collector.mockLoopback`, `collector.tlsCertPath`, `collector.tlsKeyPath`, `collector.tlsCaCertPath` | BR-80·BR-81 |
| `tools/cleanroom/legacy-identifiers.txt` | 기존 gRPC 이름 없음 | 7.1절의 이름(Q28) | Q28 |
| `purplex-agent/Directory.Packages.props` | gRPC 패키지 없음 | BR-15의 패키지와 승인 이유 주석 | Q21 |
| `docs/specs/README.md` | 이 스펙의 행과 `COLL` 접두어 없음 | 접두어 `COLL`(Collector 전송·이벤트 파이프라인) 추가, 이 스펙의 행(이번 작업 범위가 스펙 두 파일이라 고치지 않음) | 스펙 목록 |
| `docs/glossary.md` | gRPC 용어 없음 | gRPC, protobuf, proto 파일, 필드 번호, 예약, 클라이언트 스트리밍, 라운드 로빈, mTLS, 찾은 목록, 비상 주소 | 2절 |
| `docs/e2e-test-scenario.md` | 없음 | `@manual` S-69~S-72 항목 | 3.13절 |

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-30 | 초안 작성(draft). 기존 Collector 규격 3개(`ldapfw_collector.proto`, `rpcfw_collector.proto`, `agent_cluster_service.proto`)에서 필드 번호·형식·서비스·메서드를 확인하고, 기존 gRPC 전송 코드(`Communication\Grpc\`)에서 동작(주소 통일, 모드별 필드, 넘기기)만 확인함. 이름·주석·구조는 옮기지 않음. 지금 코드의 전송 창구(`IEventTransport`, `CountingEventTransport`, `EventConsumer`, `SharedChannelWiring`), 이벤트 값(`LdapEventEntry`, `RpcEventEntry`, `NormalizedEvent`, `EventNormalizer`), 줄 읽기(`LdapEventLineReader`, `EventLineParser`, `RpcEntryBuilder`), Collector 목록(`Portal/Collectors/*`, `CollectorListClient`), 상태 사유 자리(`StatusReasonSlot`), 설정 키(`SettingKeys`, `UnknownKeyFinder`), LDAP DLL 줄 만들기(`event_line.*`, `request_dispatch.cpp`), 규칙 DLL 내보내기와 사용처(`policy_exports.cpp`, `purplex_rules.h`, 시험), `contracts/ldap-event/`·`contracts/rpc-event/`를 읽고 맞춤 | 사용자 요청(2026-11-30), `artifacts/00-input.md`, PRD 12장 Phase 6 |
| 2026-11-30 | 승인(approved). 사용자 위임(2026-11-04)에 따라 메인 세션이 9절 Q1~Q28을 모두 권장안으로 정함. 근거는 각 질문의 권장 이유와 같음: Q1 쓰는 곳 없는 내보내기는 없앰, Q14 중복을 만들지 않으려고 이미 쓴 이벤트는 다시 보내지 않음(PIPE-001에서 다시 볼 수 있음), Q20 소켓을 여는 모의 Collector는 integration(HAR-002 BR-2), Q21 Grpc 패키지 추가. Collector 쪽 이름·예약 호환(S-71), 인증서 이름 확인(Q15), 이벤트 유실(BR-67)은 사람 확인 권장으로 최종 보고에 남김 | 사용자 위임, `CLAUDE.md` 작업 방식 |
| 2026-11-30 | 리뷰 반영: BR-29에 "agent_ip는 메시지를 만들 때마다 포털과 같은 원천에서 읽음"을, 새 BR-84(주소가 아닌 노드 ip 건너뛰기, 연결 만들기 예외는 C8 실패로 넘기기, 다시 묻기 반복은 예외에도 계속)를 더하고 L413 원인에 `ip가 주소가 아님` 추가. 시나리오 S-73·S-74 추가. S-69 수동 시험의 기대(C3)는 새 연결이 필요하므로 Collector 노드를 다시 시작해 연결을 끊은 뒤 확인하도록 고침 | code-reviewer Major 2건·Minor 1건(`artifacts/final/review-report.md`) |
| 2026-11-30 | L415(목록 묻기 반복의 예상하지 못한 예외)를 4.7절 표에 더함. 남은 일: agent_ip가 바뀐 뒤 같은 이벤트를 다시 만들면 message_id가 새로 정해질 수 있음. 지금은 다시 보내기가 없어 드러나지 않으므로, message_id를 이벤트와 함께 보관하는 일을 PIPE-001(WAL)에서 정함 | adapter 리뷰 반영 보고 |
| 2026-11-30 | 재리뷰 Minor 반영: BR-37 구성원 조건을 BR-84와 맞춤, BR-39 되풀이 막기 목록에 L415 추가, 로그 범위 표기를 L401~L415로 고침. 문서만 바뀌고 동작은 그대로 | code-reviewer 재리뷰 |
| 2026-11-30 | 재리뷰 Minor 반영: S-75(L415 문구와 다시 묻기), S-76(agent_ip 처음 값이 새 값을 덮지 않음)과 BR-29 문장 추가 | code-reviewer 재리뷰 Minor 3·4, 사용자 요청 |
| 2026-11-30 | PIPE-001 승인 반영: BR-20(message_id를 메모리 큐에 넣을 때 정함, PIPE-001 BR-1~BR-3), BR-67·BR-68("다시 보낼 수 있음"과 예외는 실패로 세지 않고 WAL로, PIPE-001 BR-7·BR-40), BR-78(멈출 때 메모리 큐를 WAL로 옮김, PIPE-001 BR-44)에 "PIPE-001로 바뀜"을 적음. 테스트 기대값 변경: S-12의 Given을 "메모리 큐에 넣으며 message_id를 붙인 이벤트"로(PIPE-001 BR-1·BR-2), S-51 실패 수 2 → 1과 쓰기 대기열 1개(BR-7), S-52 예외 3번의 실패 수 3 → 0과 쓰기 대기열 3개(BR-7), 멈추는 중 취소된 이벤트 하나는 쓰기 대기열로(BR-8), S-53 `failedCountHour` 1000 → 0과 WAL의 못 보낸 이벤트 1000개(BR-7·BR-39·BR-40) | PIPE-001 10절, 8절 승인 지점 4 |
| 2026-12-01 | 설명 보탬(BR-55 뜻은 그대로): PIPE-001로 "다시 보낼 수 있음" 이벤트를 WAL에서 다시 보내게 되어, WAL 다시 보내기 시도도 BR-54의 연속 실패 수에 들어감. 그래서 Collector가 꺼져 있으면 이벤트 하나만 들어와도(메모리 큐에서 한 번, 그 뒤 WAL에서 쉰 뒤마다 다시 시도) 연속 실패 수가 3이 되어 BR-55 사유가 켜질 수 있음. S-45가 실패 수를 "3 이상"으로 확인하는 것은 이 때문 | PIPE-001 BR-27(2026-12-01 리뷰 반영), code-reviewer 리뷰의 S-45 확인 권장 |
| 2026-12-10 | 누적 수 보고(`dll_counters`)를 Collector로 보내지 않음(BR-85 새로, BR-21·BR-30·4.5절에서 뺌, S-77 새로, S-10·S-11·S-15·S-71의 해당 값 뺌, `rpc-dll-counters.fields.tsv` 삭제). proto와 필드 번호는 그대로 | 사용자 지시("dll_counters는 grpc로 보낼 필요가 없으니 제거바람"). 승인 위임에 따라 메인 세션이 상태 implemented 그대로 고침 |
| 2026-12-10 | 사용자 지시("TLS 관련 통신 로직이 다른 점이 있으면 원본소스와 동일하도록")로 BR-59~BR-61을 원본과 같게 바꿈: 클라이언트 인증서가 없거나 읽히지 않아도 연결, CA를 읽지 못하면 검증 생략, CA 지정 때 이름 불일치 수락, `Tls*` 경로 대신 쓰기. Q15와 5절의 해당 안전 방향 결정을 대체함. 인증서 검증이 약해지므로 사람 확인 권장 |
| 2026-12-10 | 사용자 지시로 Collector에는 LDAP·RPC 요청 이벤트만 보냄: 관리 이벤트(`config_*`, `protection_*`)도 보내지 않음(BR-21, BR-30, BR-85, AC-8). S-77 넓힘, S-18과 `ldap-config-updated.fields.tsv` 삭제, S-10·S-15의 해당 값 뺌. Q12를 대체함 |
| 2026-12-14 | 사용자 지시("raw 모드 없애고 PRD, 스펙, 운영 문서도 같이 고쳐줘")로 `GrpcOutputMode` 설정과 `raw` 모드를 없앰(BR-18·BR-19·BR-20·BR-71, 4.4·4.6·4.9절, AC-5). 테스트 기대값 변경: S-09 삭제, S-08·S-11·S-17·S-56의 모드 표현 삭제, S-57·S-58의 `GrpcOutputMode` 행 삭제, S-79 새로(남은 키는 모르는 키). `ldap-search-blocked-raw.fields.tsv` 삭제. 9절 Q5·Q6은 해당 없음 | 사용자 지시 |
| 2026-12-28 | 새 이벤트와 WAL 이벤트를 동시에 보냄: BR-43(채널·노드마다 스트림 둘까지, 연결은 하나), BR-50, BR-54(겹친 실패는 한 번), 5절 동시성, AC-14. S-80~S-82를 더함. 기존 시나리오의 기대값은 그대로. 승인 위임에 따라 메인 세션이 검토하고 진행함 | 사용자 지시(2026-12-28), PIPE-001 BR-25 |
