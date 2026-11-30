# Collector gRPC 계약 (COLL-001)

에이전트가 Collector로 이벤트를 보낼 때 쓰는 통신 규격과, 이벤트를 Collector 메시지로 바꾼 값의 예시입니다. 기준 문서는 `docs/specs/COLL-001-collector-transport/spec.md` 4.2·4.5절입니다.

## 쓰는 쪽과 읽는 쪽

| 쪽 | 누가 | 무엇을 |
| --- | --- | --- |
| 쓰는 쪽 | 에이전트 | Communication 프로젝트가 빌드할 때 `purplex_collector_v1.proto`에서 클라이언트 코드를 만듭니다. 보낼 값은 Core가 정하고 Communication이 메시지에 옮깁니다 |
| 읽는 쪽 | Collector(이 저장소 밖) | 이 proto 파일을 복사해 서버를 만듭니다 |
| 시험 | `Purplex.Agent.Core.Tests`, `Purplex.Agent.Communication.Tests` | 필드 번호 표와 값 예시를 읽어 빌드한 메시지와 보낼 값을 비교합니다. Collector 코드가 저장소에 없으므로 C#만 읽습니다 |

## 파일

| 파일 | 내용 |
| --- | --- |
| `purplex_collector_v1.proto` | 세 서비스(`LdapEventCollector`, `RpcEventCollector`, `AgentClusterService`)와 모든 메시지. 스펙 4.2절과 글자까지 같습니다 |
| `field-numbers.tsv` | 줄마다 `<메시지>`, `<필드>`, `<번호>`, `<형식>`, `<반복>`을 탭으로 잇습니다. 반복은 `repeated` 또는 `single`입니다. 예약은 `<메시지>`, `reserved`, `<번호 또는 이름>` 세 칸입니다 |
| `ldap-search-blocked.fields.tsv` | `contracts/ldap-event/search-blocked.jsonl`을 `enriched`로 바꾼 값 |
| `ldap-search-blocked-raw.fields.tsv` | 같은 줄을 `raw`로 바꾼 값. 시각과 DLL 값 12개만 채우고 나머지는 빈 값입니다 |
| `ldap-config-updated.fields.tsv` | `contracts/ldap-event/config-updated.jsonl`(관리 이벤트)을 바꾼 값 |
| `rpc-call-blocked-tcp.fields.tsv` | `contracts/rpc-event/call-blocked-tcp.jsonl`을 바꾼 값. RPC는 `GrpcOutputMode`와 관계없이 같습니다 |
| `rpc-call-ipv6.fields.tsv` | `contracts/rpc-event/call-ipv6.jsonl`을 바꾼 값 |
| `rpc-dll-counters.fields.tsv` | `contracts/rpc-event/dll-counters.jsonl`(관리 이벤트)을 바꾼 값 |

값 예시(`*.fields.tsv`)의 읽는 법:

- 줄마다 `<번호>`, `<필드>`, `<값>`을 탭으로 잇습니다. 메시지의 모든 필드가 번호 순서로 한 줄씩 있습니다.
- 문자열 값은 `ldap-event/`의 `.fields.tsv`와 같이 역슬래시 두 개(역슬래시 하나), `\n`, `\t`, `\u00xx`만 풀어 읽습니다.
- 시각은 `<초>/<나노초>`, 목록은 `|`로 잇고, 빈 값은 빈 목록이나 빈 글자입니다. 숫자는 10진수입니다.
- `<uuid-v4>`는 값이 무작위라서 UUID 버전 4 형식(소문자 16진수와 하이픈 36글자)인지만 봅니다.
- 시험은 `agent_id`에 `DC01`, `agent_ip`에 `10.0.70.5`를 넣습니다.

## 바꿀 때의 절차 (COLL-001 BR-13)

이 폴더를 바꾸는 것은 Collector와의 계약 변경입니다.

1. 기존 필드의 번호와 형식을 바꾸지 않습니다. 예약한 번호(LdapEvent 30과 이름 `matched_rule_json`, RpcEvent 10·16·24)를 다시 쓰지 않습니다.
2. 필드를 없앨 때는 번호와 이름을 `reserved`로 남깁니다. 필드를 더할 때는 쓰지 않은 새 번호를 씁니다.
3. `field-numbers.tsv`와 값 예시를 같은 변경에서 고칩니다. 시험이 빌드한 메시지 정의를 이 표와 비교합니다.
4. 바꾼 뒤에는 Collector와 포털 담당과 함께 호환 시험을 해야 변경이 끝납니다(FR-COLLECT-11).
