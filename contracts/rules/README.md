# contracts/rules

규칙 JSON 문서 예시입니다(스펙 AGT-001 4.2절). 쓰는 쪽과 읽는 쪽 테스트가 같은 파일을 읽습니다.

| 파일 | 내용 | 쓰는 쪽(ctest) | 읽는 쪽(C#) |
| --- | --- | --- | --- |
| `ldap-empty.json` | 규칙이 없는 `LdapRuleSet` | `purplex-rules-tests` | `Purplex.Agent.Core.Tests` |
| `rpc-empty.json` | 규칙이 없는 `RpcRuleSet` | `purplex-rules-tests` | `Purplex.Agent.Core.Tests` |

- 형식: UTF-8(BOM 없음), 줄 끝 LF, 마지막 줄바꿈 하나. 읽는 쪽은 CRLF를 LF로 바꾸고 끝의 줄바꿈을 지운 뒤 씁니다.
- 두 파일은 설치 때 만드는 빈 규칙 파일(FR-INSTALL-04)과 같은 모양입니다.
- Phase 0의 검증은 빈 문서(0바이트)와 1MB 초과만 거부합니다(BR-6). 이 두 파일은 "통과해야 하는 입력"의 유일한 예시이며, Phase 1에서 정규화 결과 fixture가 따로 생겨도 입력 예시로 남습니다.
- 파일을 바꾸는 것은 계약 변경입니다(스펙과 사람 승인).
