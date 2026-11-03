# 경계 계약 예시 (contracts/)

C#(purplex-agent)↔C++(purplex-rules/ldap/rpc/hostkit) 사이를 오가는 형식의 예시입니다. **쓰는 쪽 테스트와 읽는 쪽 테스트가 같은 파일을 읽어** 한쪽만 바뀌면 양쪽이 함께 실패합니다.
절차와 계약 표: `.claude/skills/cross-boundary-contracts`, PRD 7장. 파일을 바꾸는 것은 계약 변경이므로 스펙과 사람 승인이 필요합니다.

| 폴더 | 계약 | 쓰는 쪽(ctest) | 읽는 쪽(C#) |
| --- | --- | --- | --- |
| `rules/` | 규칙 JSON 문서(검증·정규화). PRD 부록 B 예시 | `purplex-rules-tests` | `Purplex.Agent.Core.Tests` |
| `ldap-event/` | LDAP 이벤트 NDJSON 한 줄 | `purplex-ldap-tests` | `Purplex.Agent.Core.Tests`(LdapEventLineReader) |
| `rpc-event/` | RPC 이벤트 NDJSON 한 줄 | `purplex-rpc-tests` | `Purplex.Agent.Core.Tests`(RpcEventLineReader) |
| `shared-rule-memory/` | 규칙 공유 메모리 머리말·이중 버퍼 | `purplex-hostkit-tests` | (네이티브 LDAP·RPC가 같은 헤더를 컴파일) |
| `hook-config/` | `kind: LdapHookConfig` 문서 | `purplex-ldap-tests` | `Purplex.Agent.Core.Tests` |
| `rpc-injection/` | `purplex-agent injection` 출력 | `purplex-rpc-tests` | `Purplex.Agent.Core.Tests`(InjectionScanReader) |

규칙

- 파일 하나 = 예시 하나. UTF-8(BOM 없음), 줄 끝 LF. 읽는 쪽은 CRLF를 LF로 바꾸고 끝의 줄바꿈을 지운 뒤 비교합니다.
- 테스트는 실행 위치에서 위로 올라가며 이 폴더를 찾습니다(C# `ContractFixture`, C++ `purplex-hostkit/core/contract_fixture.h`).
- 이 폴더를 바꾸면 `tools/run-gates.ps1`이 양쪽 테스트(ctest 대상 + `Purplex.Agent.Core.Tests`)를 함께 돌립니다(`tools/gates/AffectedTargets.ps1`).
- 폴더와 fixture는 각 Phase에서 그 계약을 구현할 때 추가합니다.
