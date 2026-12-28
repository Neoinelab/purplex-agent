# contracts/rules

규칙 JSON 문서 예시와 검증·정규화 기대값입니다(스펙 AGT-001 4.2절, RULE-001 4.5절). 쓰는 쪽과 읽는 쪽 테스트가 같은 파일을 읽습니다. 형식 기준은 `docs/dev/rule-format.md`입니다.

| 파일 | 내용 | 쓰는 쪽(ctest) | 읽는 쪽(C#) |
| --- | --- | --- | --- |
| `ldap-empty.json` | 규칙이 없는 `LdapRuleSet` | `purplex-rules-tests` | `Purplex.Agent.Core.Tests` |
| `rpc-empty.json` | 규칙이 없는 `RpcRuleSet` | `purplex-rules-tests` | `Purplex.Agent.Core.Tests` |
| `ldap-empty.canonical.json`, `rpc-empty.canonical.json`, `*.hash` | 위 두 문서의 정규화 바이트(스펙 RULE-001 4.3절)와 FNV-1a 64 해시(16자리 소문자 16진수) | `purplex-rules-tests` | `Purplex.Agent.Core.Tests` |
| `normalize-context.tsv` | 정규화 입력. 첫 줄 `updatedAt<TAB><Unix 초>`, 그 뒤 `sid<TAB><이름><TAB><SID>` 줄 | `purplex-rules-tests` | `Purplex.Agent.Core.Tests` |
| `appendix-b/manifest.tsv` | 한 줄에 `<id><TAB><기대 kind 0~2><TAB>accepted\|rejected` | `purplex-rules-tests` | `Purplex.Agent.Core.Tests` |
| `appendix-b/<id>.json` | PRD 부록 B 예시 입력(`b1-1`~`b1-10`, `b2-1`~`b2-9`, `b3`, `b4-1`~`b4-7`, `b4-2a`, `b4-4a`) | 같음 | 같음 |
| `appendix-b/<id>.canonical.json`, `.hash`, `.summary.txt`, `.lookups.txt`, `.warnings.txt` | 통과 예시의 기대값. `.summary.txt`는 `kind=<이름>`·`version=<값 또는 null>`·`rules=<n>` 세 줄, `.lookups.txt`는 `<1\|2><TAB><값>` 줄(비면 빈 파일) | 같음 | 같음 |
| `appendix-b/<id>.errors.txt` | 거부 예시의 기대 오류(한 줄에 하나, 순서대로) | 같음 | 같음 |
| `extra/ldap-variant-a.json`, `ldap-variant-b.json`, `ldap-variant.canonical.json`, `ldap-variant.hash` | 표기만 다른 두 문서와 둘이 같아야 할 정규화 바이트·해시 | 같음 | 같음 |
| `extra/ldap-unresolved-group.*`, `extra/ldap-warnings.*` | SID 표에 없는 그룹(경고, 이름이 남은 정규화 문서), `deny`·이름 중복·검색 조건식 경고 | 같음 | 같음 |
| `extra/ldap-users-sid.*` | `users`·`except.users`가 이름으로 적힌 규칙 문서와, 이름 뒤에 SID 항목이 붙은 정규화 바이트·해시·조회 목록(LDAP-007 S-03). 이름→SID는 `normalize-context.tsv`의 `CORP\alice`·`CORP\bob` | 같음 | 같음 |
| `extra/rpc-target-mixed.json`, `.canonical.json`, `.hash` | `target`이 섞인 `RpcRuleSet`(없음·`platform`·`both`)과 그 정규화 바이트·해시. DLL 판정과 Windows 필터 계획이 각자의 규칙만 쓰는지 확인(설치하지 않음, RPC-006) | `purplex-rules-tests` | `purplex-rules-tests`, `Purplex.Agent.Core.Tests`, `Service.Tests` |
| `extra/rpc-sid-list.json`, `.canonical.json`, `.hash`, `.lookups.txt` | `sid`를 배열로 적은 `RpcRuleSet`(중복·별칭·값 하나인 배열)과 그 정규화 바이트·해시·조회 목록. 설치하지 않음(RPC-007) | `purplex-rules-tests` | `purplex-rules-tests`, `Purplex.Agent.Core.Tests` |
| `extra/rpc-sid-list-rejected.json`, `.errors.txt` | 빈 배열·틀린 타입·틀린 항목과 기대 오류(순서대로, RPC-007) | `purplex-rules-tests` | `purplex-rules-tests`, `Purplex.Agent.Core.Tests` |
| `extra/rpc-opnum-list.json`, `.canonical.json`, `.hash` | `opnum`을 배열로 적은 `RpcRuleSet`(중복·값 하나인 배열·`target` 섞임)과 그 정규화 바이트·해시. 별칭이 없어 조회 목록은 빔. Windows 필터 계획도 이 바이트로 확인. 설치하지 않음(RPC-008) | `purplex-rules-tests` | `purplex-rules-tests`, `Purplex.Agent.Core.Tests` |
| `extra/rpc-opnum-list-rejected.json`, `.errors.txt` | 빈 배열·틀린 타입·틀린 항목과 기대 오류(순서대로, RPC-008) | `purplex-rules-tests` | `purplex-rules-tests`, `Purplex.Agent.Core.Tests` |
| `extra/rpc-alias-unresolved.json`, `.errors.txt` | 표에 없는 RPC 별칭 `CA`(정규화 거부) | 같음 | 같음 |
| `ldap-install-default.json` | 설치 때 만드는 `ldap-rules.json` 바이트. 입력 상한 기본값 여섯 개를 적은 빈 LDAP 규칙 문서이며, 정규화 결과와 해시는 `ldap-empty.canonical.json`·`ldap-empty.hash`와 같음(LDAP-008) | `Purplex.Agent.Core.Tests`(`setup`이 만드는 바이트) | `purplex-rules-tests`, `Purplex.Agent.Core.Tests` |
| `extra/ldap-input-limits.json`, `.canonical.json`, `.hash` | 입력 상한 일부만 순서를 섞어 적은 문서와 그 정규화 바이트·해시(LDAP-008) | `purplex-rules-tests` | `purplex-rules-tests`, `Purplex.Agent.Core.Tests` |
| `extra/ldap-input-limits-rejected.*`, `extra/rpc-input-limits.*` | 거부해야 하는 상한 문서와 기대 오류(`.errors.txt`, 순서대로. LDAP-008) | `purplex-rules-tests` | `purplex-rules-tests`, `Purplex.Agent.Core.Tests` |

- 형식: UTF-8(BOM 없음), 줄 끝 LF, 마지막 줄바꿈 하나. 읽는 쪽은 CRLF를 LF로 바꾸고 끝의 줄바꿈을 지운 뒤 씁니다.
- 설치 때 만드는 빈 규칙 파일(FR-INSTALL-04)은 LDAP이 `ldap-install-default.json`, RPC가 `rpc-empty.json`입니다.
- 기대값 파일(`.canonical.json`, `.hash`)의 내용은 끝 줄바꿈을 뺀 바이트입니다. `.hash`는 `.canonical.json` 바이트에서 독립 계산(예: PowerShell)한 값입니다.
- 정규화 기대값은 `normalize-context.tsv`의 기본 시각 `1793750400`(= `2026-11-04T00:00:00Z`)과 SID 표(`CORP\LAPS Readers`·`CORP\SPN Admins`·`CORP\Domain Admins`·`DA`·`DD`)로 만든 것입니다.
- `appendix-b/`는 B.4 (7)만 기대 kind 1로, 나머지는 기대 kind 0으로 검증합니다(`manifest.tsv`). 규칙 조각뿐인 PRD 예시는 `apiVersion`·`kind`·`rules`로 감싸 만들었습니다(RULE-001 4.5절).
- Phase 0의 임시 규칙(AGT-001 BR-6, 빈 문서·1MB 초과만 거부하고 나머지 통과)은 RULE-001이 대체했습니다. 이제 빈 객체·JSON이 아닌 문서도 거부합니다. `ldap-empty.json`·`rpc-empty.json`은 입력 예시로 그대로 남습니다.
- 파일을 바꾸는 것은 계약 변경입니다(스펙과 사람 승인).
