# RULE-002 시나리오

이 문서는 규칙 판정 엔진의 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있고, 이 문서는 그 규칙의 입력과 기대 결과를 보여 줍니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나(`@unit` / `@feature` / `@contract` / `@manual`), 언어(`@native`)를 적습니다.
When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다. 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳입니다(`docs/harness-guide.md` 6장).

- 테스트는 모두 `purplex-rules-tests`(`purplex-rules/tests/`)에 있습니다. 표기는 `PURPLEX_TEST` / `check_that`이고, 함수 바로 위에 `// Scenario: RULE-002/S-NN`을 적습니다. "ABI로"는 `purplex_rules_*` 내보내기 함수를 부른다는 뜻입니다. "코어로"는 테스트 exe가 직접 링크한 순수 코어를 부른다는 뜻입니다.
- C#은 판정을 부르지 않으므로(D-1) C# 시나리오가 없습니다. `@contract`(S-02)는 RULE-001 S-44에서 C# 테스트가 읽는 같은 `.hash`·`.summary.txt`를 네이티브 컴파일 결과와 맞춥니다.
- hook 본체와 LSASS가 필요 없으므로 `@manual`이 없습니다.

표기 약속(Examples 안): Examples 표는 길어지지 않도록 아래 줄임 표기를 씁니다.

- `LDAP[…]`·`RPC[…]`는 RULE-001 시나리오와 같은 문서 줄임입니다. 대괄호 안의 규칙들을 담은 `LdapRuleSet` 문서와 `RpcRuleSet` 문서를 뜻합니다.
- **`P(<문서>)`**는 그 문서로 만든 정책입니다. 문서를 RULE-001 `purplex_rules_normalize`(문맥 = `contracts/rules/normalize-context.tsv`)로 정규화하고, 그 바이트를 `purplex_rules_policy_compile`(기대 kind = 문서 kind)로 컴파일한 결과입니다.
- **`P(b1-3)`**은 `contracts/rules/appendix-b/b1-3.canonical.json`을 컴파일한 정책입니다.
- `-512`처럼 쓴 SID는 `S-1-5-21-1111111111-2222222222-3333333333-512`입니다(문맥의 도메인).
- LDAP 요청은 `op=<작업> ip=<주소> user=<사용자> dn=<DN> filter=<조건식> scope=<base|one|subtree> oid=<OID> attrs=[…]`로 적습니다. 쓰지 않은 칸은 값 없음입니다(글자 길이 0, scope 0, 속성 0개). `(없음)`도 값 없음입니다.
- RPC 호출은 `uuid=<UUID 글자를 GUID 배치로> opnum=<n> ip=<주소> proto=<프로토콜>`로 적습니다.
- 요청자 SID는 SID 제공 콜백 함수(요청자의 SID를 판정에 돌려주는 함수)로 받습니다. 쓰지 않으면 SID 제공 콜백 함수가 사용자 `-1000`, 그룹 0개를 돌려줍니다. 나머지 표기는 다음과 같습니다.
  - `groups=[-512]`: 그룹 속성 0x7(켜짐)
  - `-512 deny`: 그룹 속성 0x10
  - `-512 off`: 그룹 속성 0x0
  - `-512 enabled+deny`: 그룹 속성 0x14
  - `sidUser=-516`: 사용자 SID를 바꿈
  - `groups=실패`: SID 제공 콜백 함수가 1을 돌려줌
  - `groups=없음`: SID 제공 콜백 함수가 NULL
  - `calls=<n>`: SID 제공 콜백 함수가 불린 횟수
- 판정은 `<allow|block> a<기록> o<Overrode> m<대표> e<면제 대표>`로 적습니다. 예를 들어 `allow a1 o1 m1 e-1`은 판정 allow, 기록 1, Overrode 1, 대표 규칙 1번, 면제 대표 없음(-1)입니다.
- 표 칸의 `\|`는 글자 `|`입니다. "구분" 칸은 판정이 원본(기존 제품)과 어떤 관계인지 적습니다. `유지`는 원본과 같은 판정입니다. `변경(D-xx/FR-xx)`은 PRD가 일부러 바꾼 판정입니다. `신규`는 원본에 없던 경우를 이 스펙이 정한 것입니다.

시나리오를 검증 수준별로 나누면 아래와 같습니다.

| 수준 | 수 | 시나리오 |
| --- | --- | --- |
| `@unit @native` | 34 | S-01, S-03~S-05, S-07~S-32, S-36, S-39, S-40, S-41 (S-06은 COLL-001로 없앰) |
| `@contract @native` | 1 | S-02 |
| `@feature @native` | 5 | S-33, S-34, S-35, S-37, S-38 |
| 합계 | 40 | |

## 1. 정책 컴파일과 조회

이 절은 정규화 문서가 정책으로 컴파일되는지 확인합니다. 정규화 문서가 아닌 입력을 거부하는지, 조회 함수가 이름을 바르게 돌려주는지도 봅니다(맞은 규칙 JSON 조회는 COLL-001로 없앰). 블록의 `P(b2-7)`은 부록 B 예시 `b2-7`을 컴파일한 정책이고, `P({...})`는 괄호 안의 문서로 만든 정책입니다.

```gherkin
Feature: 후킹 DLL은 정규화 문서를 변하지 않는 정책으로 컴파일하고, 같은 해시를 갖는다

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-01 @unit @native
  Scenario Outline: 정규화 문서는 정책이 된다
    Given 문서 <doc>를 문맥으로 정규화한 바이트 C와 그 해시 H
    When C를 기대 kind <kind>로 purplex_rules_policy_compile한다
    Then 상태 0, 결과는 통과·오류 0개이고 정책이 있다
    And 정책 해시는 H, 결과 해시도 H, 규칙 수는 <count>, kind는 <kind>, debug는 <debug>다
    And 결과의 경고는 C를 다시 정규화한 경고와 같고 결과의 정규화 바이트는 NULL·길이 0이다
    Examples:
      | doc | kind | count | debug |
      | contracts/rules/ldap-empty.json | 1 | 0 | 0 |
      | appendix-b/b1-1.json | 1 | 2 | 0 |
      | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","settings":{"debug":true},"rules":[{"action":"block","match":{"groups":["CORP\\Ghost Group"]}}]} | 1 | 1 | 1 |
      | appendix-b/b2-1.json | 2 | 2 | 0 |
      | contracts/rules/rpc-empty.json | 2 | 0 | 0 |
    # 셋째 행의 경고는 "rules[0].match.groups[0]: 그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다 (CORP\Ghost Group)" 하나다.

  # 위치: purplex-rules-tests (ABI로). RULE-001 S-44의 C# 테스트가 읽는 같은 fixture
  @RULE-002/S-02 @contract @native
  Scenario Outline: 에이전트가 정규화한 바이트와 DLL이 컴파일한 정책의 해시·규칙 수가 같다
    Given contracts/rules/appendix-b/<id>.canonical.json과 manifest의 kind
    When 그 바이트를 purplex_rules_policy_compile한다
    Then 통과이고, 정책 해시를 16자리 소문자 16진수로 적으면 <id>.hash와 같다
    And 정책 규칙 수와 kind는 <id>.summary.txt의 rules·kind와 같다
    Examples:
      | id |
      | b1-1 |
      | b1-2 |
      | b1-3 |
      | b1-4 |
      | b1-5 |
      | b1-6 |
      | b1-7 |
      | b1-8 |
      | b1-9 |
      | b1-10 |
      | b2-1 |
      | b2-2 |
      | b2-3 |
      | b2-4 |
      | b2-5 |
      | b2-6 |
      | b2-7 |
      | b2-8 |
      | b2-9 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-03 @unit @native
  Scenario Outline: 정규화 문서가 아니거나 kind가 다르면 정책을 만들지 않는다
    Given 입력 <input>과 기대 kind <kind>
    When purplex_rules_policy_compile한다
    Then 상태 0, 결과는 거부이고 오류는 정확히 "<error>"이며 *policy는 NULL이다
    Examples:
      | input | kind | error |
      | appendix-b/b1-1.json 원문 | 1 | 문서: 정규화 문서가 아닙니다 (offset 1에서 다름) |
      | rpc-empty.canonical.json | 1 | kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet) |
      | ldap-empty.canonical.json | 2 | kind: RPC 규칙 배포에는 RpcRuleSet 문서가 필요합니다 (LdapRuleSet) |
      | appendix-b/b3.canonical.json | 2 | kind: RPC 규칙 배포에는 RpcRuleSet 문서가 필요합니다 (RpcPlatformFilterSet) |
      | ldap-empty 정규화 모양에 규칙 {"action":"allow","audit":true} | 1 | rules[0]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다 |
      | 5B 22 C3 28 22 5D | 1 | offset 2: 잘못된 UTF-8 바이트입니다 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-04 @unit @native
  Scenario Outline: 컴파일 호출 인수 오류
    Given ldap-empty.canonical.json으로 만든 정상 호출에서 "<change>"만 바꾼 호출
    When purplex_rules_policy_compile한다
    Then 상태는 -1이고 주어진 *result와 *policy는 NULL이다
    Examples:
      | change |
      | input이 NULL |
      | result가 NULL |
      | policy가 NULL |
      | expected_kind가 0 |
      | expected_kind가 3 |
      | expected_kind가 4 |
      | bytes가 NULL, length가 5 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-05 @unit @native
  Scenario Outline: 정책 조회 함수
    Given 정책 <policy>
    When <call>을 부른다
    Then 값은 <value>다
    Examples:
      | policy | call | value |
      | P({"apiVersion":"purplex/v1","kind":"LdapRuleSet","settings":{"debug":true},"rules":[{"name":"n0","action":"block"},{"action":"block","match":{"operations":["delete"]}}]}) | rule_name(0) | "n0" |
      | 같은 정책 | rule_name(1) | "" |
      | 같은 정책 | rule_name(2) | NULL |
      | 같은 정책 | rule_verbose(0) | 0 |
      | 같은 정책 | debug | 1 |
      | P(b2-7) | rule_verbose(0) | 1 |
      | P(b2-7) | rule_verbose(1) | 0 |
      | P(b2-7) | rule_verbose(2) | 0 |
      | P(b2-7) | debug | 0 |
      | NULL | hash / rule_count / kind / debug | 0 / 0 / 0 / 0 |
      | NULL | rule_name(0) / rule_verbose(0) | NULL / 0 |
      | NULL | purplex_rules_policy_free | 아무 일도 없음 |

  # S-05의 rule_json 행 세 개는 COLL-001로 없앴습니다(2026-11-30, spec.md 변경 이력).

  # S-06 번호는 비워 둡니다. "맞은 규칙 JSON은 정규화 문서의 규칙 객체 그대로다"는 COLL-001이 맞은 규칙 JSON과
  # purplex_rules_policy_rule_json을 없애 시험할 대상이 없어졌습니다(COLL-001 BR-6, spec.md 변경 이력 2026-11-30).
  # 번호는 다시 쓰지 않습니다.
```

## 2. 판정 원칙

이 절은 판정의 기본 원칙을 확인합니다. allow가 block을 이기고, 같은 쪽에서는 목록 앞 규칙이 대표가 되며, 유효 규칙이 없으면 허용하고 기록합니다. 표의 `block a1 o0 m0 e-1`은 판정 block, 기록 1, Overrode 0, 대표 규칙 0번, 면제 대표 없음을 뜻합니다.

```gherkin
Feature: allow가 이기고, 같은 쪽은 앞 규칙이 대표이며, 안 맞으면 허용하고 기록한다

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-07 @unit @native
  Scenario Outline: PRD 5.3.1 LAPS 예시와 모든 속성 search (D-26)
    Given 정책 P(LDAP[{"name":"LAPS 비밀번호 읽기 차단","action":"block","match":{"operations":["search"],"attributes":["ms-Mcs-AdmPwd"]}},{"name":"LAPS 관리자 허용","action":"allow","match":{"operations":["search"],"attributes":["ms-Mcs-AdmPwd"],"users":["CORP\\laps-reader"]}}])
    When op=search <request>를 purplex_rules_evaluate_ldap로 판정한다
    Then 상태 0이고 판정은 <decision>이다
    Examples:
      | 구분 | request | decision |
      | 유지 | user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[ms-Mcs-AdmPwd] | block a1 o0 m0 e-1 |
      | 유지 | user=CORP\laps-reader sidUser=S-1-5-21-1-2-3-1401 attrs=[ms-Mcs-AdmPwd] | allow a1 o1 m1 e-1 |
      | 유지 | user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[cn] | allow a1 o0 m-1 e-1 |
      | 유지 | user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[MS-MCS-ADMPWD] | block a1 o0 m0 e-1 |
      | 변경(D-26) | user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[] | block a1 o0 m0 e-1 |
      | 변경(D-26) | user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[*] | block a1 o0 m0 e-1 |
      | 변경(D-26) | user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[cn, *] | block a1 o0 m0 e-1 |
      | 유지 | user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[+] | allow a1 o0 m-1 e-1 |
      | 유지 | user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[1.1] | allow a1 o0 m-1 e-1 |
      | 변경(D-26) | user=CORP\laps-reader sidUser=S-1-5-21-1-2-3-1401 attrs=[] | allow a1 o1 m1 e-1 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-08 @unit @native
  Scenario Outline: 기록 = audit || Overrode || 면제됨
    Given 정책 P(LDAP[{"action":"block","audit":false,"match":{"operations":["delete"]}},{"action":"allow","audit":false,"match":{"operations":["delete"],"users":["CORP\\ops"]}},{"action":"allow","audit":false,"match":{"operations":["compare"],"users":["CORP\\ops"]}},{"action":"block","audit":false,"match":{"operations":["modify"]},"except":{"users":["CORP\\ops"]}},{"action":"block","audit":true,"match":{"operations":["add"]}}])
    When <request>를 판정한다
    Then 판정은 <decision>이다
    Examples:
      | request | decision |
      | op=delete user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 | block a0 o0 m0 e-1 |
      | op=delete user=CORP\ops sidUser=S-1-5-21-1-2-3-1402 | allow a1 o1 m1 e-1 |
      | op=compare user=CORP\ops sidUser=S-1-5-21-1-2-3-1402 | allow a0 o0 m2 e-1 |
      | op=modify user=CORP\ops sidUser=S-1-5-21-1-2-3-1402 | allow a1 o0 m-1 e3 |
      | op=modify user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 | block a0 o0 m3 e-1 |
      | op=add user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 | block a1 o0 m4 e-1 |
      | op=search user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 | allow a1 o0 m-1 e-1 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-09 @unit @native
  Scenario Outline: 같은 쪽에서는 목록 앞 규칙이 대표다
    Given 정책 P(LDAP[{"name":"b0","action":"block","match":{"operations":["search"],"ips":["10.0.0.0/8"]}},{"name":"a1","action":"allow","match":{"operations":["search"],"ips":["10.1.0.0/16"]}},{"name":"b2","action":"block","match":{"operations":["search"]}},{"name":"a3","action":"allow","match":{"ips":["10.1.2.3"]}}])
    When <request>를 판정한다
    Then 판정은 <decision>이다
    Examples:
      | request | decision |
      | op=search ip=10.1.2.3 | allow a1 o1 m1 e-1 |
      | op=search ip=10.2.0.1 | block a1 o0 m0 e-1 |
      | op=search ip=192.168.0.1 | block a1 o0 m2 e-1 |
      | op=delete ip=10.1.2.3 | allow a1 o0 m3 e-1 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-10 @unit @native
  Scenario Outline: 빈 정책과 조건 없는 block
    Given 정책 <policy>
    When <request>를 판정한다
    Then 판정은 <decision>이고 calls=<calls>다
    Examples:
      | policy | request | decision | calls |
      | P(ldap-empty.json) | user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 groups=[-512], 7가지 작업 각각 | allow a1 o0 m-1 e-1 | 0 |
      | P(rpc-empty.json) | uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3 | allow a1 o0 m-1 e-1 | 0 |
      | P(b1-10) | 7가지 작업 각각 | block a1 o0 m0 e-1 | 0 |
      | P(RPC[{"action":"block","audit":false}]) | uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3 | block a0 o0 m0 e-1 | 0 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-11 @unit @native
  Scenario Outline: 조건끼리는 AND, 목록 안은 OR
    Given 정책 P(LDAP[{"action":"block","match":{"operations":["search","compare"],"users":["CORP\\a","CORP\\b"]}}])
    When <request>를 판정한다
    Then 판정은 <decision>이다
    Examples:
      | request | decision |
      | op=search user=CORP\a sidUser=S-1-5-21-1-2-3-1403 | block a1 o0 m0 e-1 |
      | op=compare user=CORP\b sidUser=S-1-5-21-1-2-3-1404 | block a1 o0 m0 e-1 |
      | op=search user=CORP\c | allow a1 o0 m-1 e-1 |
      | op=modify user=CORP\a sidUser=S-1-5-21-1-2-3-1403 | allow a1 o0 m-1 e-1 |
```

## 3. LDAP 조건

이 절은 LDAP 조건 9가지와 `except`를 조건별로 확인합니다. 표의 `IPB`·`IPA`·`ZB`·`ZA`·`ZE`·`RB`·`RA`는 각 시나리오 끝의 `#` 주석에서 정의한 정책입니다. `groups=[-512 deny]` 같은 표기는 이 문서 맨 앞의 표기 약속에 있습니다.

```gherkin
Feature: LDAP 요청의 조건 9가지와 except는 정해진 비교 방법으로 맞춘다

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-12 @unit @native
  Scenario Outline: operations
    Given 정책 P(LDAP[{"action":"block","match":{"operations":["modifydn","extended"]}}])
    When op=<op> 요청을 판정한다
    Then 판정은 <decision>이다
    Examples:
      | op | decision |
      | add | allow a1 o0 m-1 e-1 |
      | delete | allow a1 o0 m-1 e-1 |
      | modify | allow a1 o0 m-1 e-1 |
      | modifydn | block a1 o0 m0 e-1 |
      | search | allow a1 o0 m-1 e-1 |
      | compare | allow a1 o0 m-1 e-1 |
      | extended | block a1 o0 m0 e-1 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-13 @unit @native
  Scenario Outline: ips는 숫자로 비교하고, IP를 모르는 요청은 block 쪽이다
    Given 정책 <policy>
    When op=search ip=<ip> 요청을 판정한다
    Then 판정은 <decision>이다
    Examples:
      | 구분 | policy | ip | decision |
      | 유지 | IPB | 10.0.0.5 | block a1 o0 m0 e-1 |
      | 유지 | IPB | 10.0.0.6 | allow a1 o0 m-1 e-1 |
      | 유지 | IPB | 10.20.255.255 | block a1 o0 m0 e-1 |
      | 유지 | IPB | 10.21.0.0 | allow a1 o0 m-1 e-1 |
      | 변경(D-24) | IPB | 2001:DB8:0:0:0:0:0:1 | block a1 o0 m0 e-1 |
      | 유지 | IPB | 2001:db8::2 | allow a1 o0 m-1 e-1 |
      | 유지 | IPB | 2001:db8:1ff:ffff::1 | block a1 o0 m0 e-1 |
      | 유지 | IPB | 2001:db8:200::1 | allow a1 o0 m-1 e-1 |
      | 변경(FR-RULE-33) | IPB | ::ffff:10.0.0.5 | block a1 o0 m0 e-1 |
      | 변경(FR-RULE-33) | IPB | ::ffff:a00:6 | allow a1 o0 m-1 e-1 |
      | 유지 | IPB | ::a00:5 | allow a1 o0 m-1 e-1 |
      | 신규 | IPB | fe80::1%12 | block a1 o0 m0 e-1 |
      | 신규 | IPB | fe80::2%12 | allow a1 o0 m-1 e-1 |
      | 유지 | IPB | (없음) | block a1 o0 m0 e-1 |
      | 신규 | IPB | 010.0.0.5 | block a1 o0 m0 e-1 |
      | 유지 | IPB | dc01.corp.local | block a1 o0 m0 e-1 |
      | 유지 | IPB | 10.0.0.5:389 | block a1 o0 m0 e-1 |
      | 유지 | IPA | 10.0.0.5 | allow a1 o1 m0 e-1 |
      | 유지 | IPA | ::ffff:10.0.0.5 | allow a1 o1 m0 e-1 |
      | 유지 | IPA | (없음) | block a1 o0 m1 e-1 |
      | 신규 | IPA | 010.0.0.5 | block a1 o0 m1 e-1 |
    # IPB = P(LDAP[{"action":"block","match":{"ips":["10.0.0.5","10.20.0.0/16","2001:db8::1","2001:db8:100::/40","fe80::1"]}}])
    # IPA = P(LDAP[{"action":"allow","match":{"ips":["10.0.0.5"]}},{"action":"block","match":{"operations":["search"]}}])
    # ::a00:5는 IPv4 호환(대응 아님) IPv6라 IPv4 규칙 10.0.0.5와 맞지 않는다. (없음)·010.0.0.5·호스트 이름·포트가 남은 글자는 IP를 모르는 요청이다(4.2절).

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-41 @unit @native
  Scenario Outline: 존이 빈 IPv6 요청 주소는 IP를 모르는 요청이다 (LDAP·RPC)
    Given 정책 <policy>
    When <request>를 판정한다
    Then 판정은 <decision>이다
    Examples:
      | 구분 | policy | request | decision |
      | 신규 | ZB | op=search ip=fe80::1% | block a1 o0 m0 e-1 |
      | 신규 | ZB | op=search ip=fe80::2% | block a1 o0 m0 e-1 |
      | 신규 | ZB | op=search ip=fe80::2%12 | allow a1 o0 m-1 e-1 |
      | 신규 | ZA | op=search ip=fe80::1% | block a1 o0 m1 e-1 |
      | 신규 | ZA | op=search ip=fe80::1%12 | allow a1 o1 m0 e-1 |
      | 신규 | ZE | op=search ip=fe80::1% | block a1 o0 m0 e-1 |
      | 신규 | ZE | op=search ip=fe80::1%12 | allow a1 o0 m-1 e0 |
      | 신규 | RB | uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3 ip=fe80::1% | block a1 o0 m0 e-1 |
      | 신규 | RA | uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3 ip=fe80::1% | block a1 o0 m1 e-1 |
      | 신규 | RA | uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3 ip=fe80::1%12 | allow a1 o1 m0 e-1 |
    # ZB = P(LDAP[{"action":"block","match":{"ips":["fe80::1"]}}])
    # ZA = P(LDAP[{"action":"allow","match":{"ips":["fe80::1"]}},{"action":"block","match":{"operations":["search"]}}])
    # ZE = P(LDAP[{"action":"block","match":{"operations":["search"]},"except":{"ips":["fe80::1"]}}])
    # RB = P(RPC[{"action":"block","match":{"ip":"fe80::1"}}]), RA = P(RPC[{"action":"allow","match":{"ip":"fe80::1"}},{"action":"block","match":{"opnum":3}}])
    # op= 로 시작하는 요청은 purplex_rules_evaluate_ldap, uuid= 로 시작하는 호출은 purplex_rules_evaluate_rpc로 판정한다.
    # "%" 뒤가 빈 주소는 존을 떼지 않고 IP를 모르는 요청이다(4.2절): block의 ips·ip에는 맞고, allow의 ips·ip와 except.ips에는 맞지 않는다(BR-17·25·28, Q4). %12 행은 같은 정책에서 존이 있으면 떼고 비교함을 보이는 대조다.

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-14 @unit @native
  Scenario Outline: 사용자 조건은 요청자 SID로 비교한다
    Given 정책의 사용자 조건이 S-1-5-21-1-2-3-1105 또는 S-1-5-21-1-2-3-1500이다
    When <request> 요청을 판정한다
    Then 판정은 <decision>이다
    Examples:
      | request | decision |
      | op=search user=CORP\alice | allow a1 o0 m-1 e-1 |
      | op=search user=S-1-5-21-1-2-3-1105 groups=fail | allow a1 o0 m-1 e-1 |
      | op=search user=renamed sidUser=S-1-5-21-1-2-3-1105 | block a1 o0 m0 e-1 |
      | op=search sidUser=S-1-5-21-1-2-3-1500 | block a1 o0 m0 e-1 |
      | op=search sidUser=S-1-5-21-1-2-3-1501 | allow a1 o0 m-1 e-1 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-15 @unit @native
  Scenario Outline: groups는 켜진 그룹 SID만 본다
    Given 정책 P(LDAP[{"action":"block","match":{"operations":["search"],"groups":["CORP\\Domain Admins","S-1-5-32-544","CORP\\Ghost Group"]}}])
    When op=search <identity> 요청을 판정한다
    Then 판정은 <decision>이다
    Examples:
      | 구분 | identity | decision |
      | 유지 | groups=[-512] | block a1 o0 m0 e-1 |
      | 유지 | groups=[-513, -512] | block a1 o0 m0 e-1 |
      | 유지 | groups=[S-1-5-32-544] | block a1 o0 m0 e-1 |
      | 유지 | groups=[-513] | allow a1 o0 m-1 e-1 |
      | 신규 | groups=[-512 deny] | allow a1 o0 m-1 e-1 |
      | 신규 | groups=[-512 enabled+deny] | allow a1 o0 m-1 e-1 |
      | 신규 | groups=[-512 off] | allow a1 o0 m-1 e-1 |
      | 신규 | sidUser=-512 groups=[] | allow a1 o0 m-1 e-1 |
      | 유지 | groups=실패 | allow a1 o0 m-1 e-1 |
      | 유지 | groups=없음 | allow a1 o0 m-1 e-1 |
      | 신규 | groups=[바이트 01 05 00 (형식 틀림)] | allow a1 o0 m-1 e-1 |
    # "CORP\Ghost Group"은 문맥에 없어 이름으로 남고(RULE-001 경고), 어떤 요청에도 맞지 않는다(D-25 변경은 S-31).

  # 위치: purplex-rules-tests (ABI로, 호출 횟수를 세는 SID 제공 콜백 함수)
  @RULE-002/S-16 @unit @native
  Scenario Outline: 요청자 SID는 필요할 때만, 최대 한 번 읽는다
    Given 정책 P(LDAP[{"action":"block","match":{"operations":["modify"],"groups":["S-1-5-32-544"]}},{"action":"allow","match":{"operations":["modify"],"groups":["S-1-5-32-551"]}},{"action":"block","match":{"operations":["delete"]},"except":{"groups":["S-1-5-32-544"]}},{"action":"block","match":{"operations":["add"]}}])
    When <request>를 판정한다
    Then 판정은 <decision>이고 calls=<calls>다
    Examples:
      | request | decision | calls |
      | op=search groups=[S-1-5-32-544] | allow a1 o0 m-1 e-1 | 0 |
      | op=add groups=[S-1-5-32-544] | block a1 o0 m3 e-1 | 0 |
      | op=modify groups=[S-1-5-32-544] | block a1 o0 m0 e-1 | 1 |
      | op=modify groups=[S-1-5-32-544, S-1-5-32-551] | allow a1 o1 m1 e-1 | 1 |
      | op=delete groups=[S-1-5-32-544] | allow a1 o0 m-1 e2 | 1 |
      | op=delete groups=실패 | block a1 o0 m2 e-1 | 1 |
      | op=modify groups=실패 | allow a1 o0 m-1 e-1 | 1 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-17 @unit @native
  Scenario Outline: dn은 대소문자 무시 접미사다
    Given 정책 P(LDAP[{"action":"block","match":{"dn":"OU=Servers,DC=corp,DC=local"}}])
    When op=delete dn=<dn> 요청을 판정한다
    Then 판정은 <decision>이다
    Examples:
      | 구분 | dn | decision |
      | 유지 | CN=web01,OU=Servers,DC=corp,DC=local | block a1 o0 m0 e-1 |
      | 유지 | OU=Servers,DC=corp,DC=local | block a1 o0 m0 e-1 |
      | 유지 | cn=web01,ou=servers,dc=CORP,dc=LOCAL | block a1 o0 m0 e-1 |
      | 유지 | CN=a,OU=TestServers,DC=corp,DC=local | allow a1 o0 m-1 e-1 |
      | 유지 | OU=Servers,DC=corp,DC=local,DC=x | allow a1 o0 m-1 e-1 |
      | 유지 | OU=Workstations,DC=corp,DC=local | allow a1 o0 m-1 e-1 |
      | 유지 | (없음) | allow a1 o0 m-1 e-1 |
      | 유지 | CN=a\,OU=Servers,DC=corp,DC=local | block a1 o0 m0 e-1 |
    # 마지막 행: 글자 그대로의 접미사라서 이스케이프된 쉼표가 든 RDN도 맞는다(Q17).

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-18 @unit @native
  Scenario Outline: attributes
    Given 정책 P(LDAP[{"action":"block","match":{"attributes":["unicodePwd","ms-Mcs-AdmPwd"]}}])
    When op=<op> attrs=<attrs> 요청을 판정한다
    Then 판정은 <decision>이다
    Examples:
      | 구분 | op | attrs | decision |
      | 유지 | search | [unicodePwd] | block a1 o0 m0 e-1 |
      | 유지 | search | [UNICODEPWD] | block a1 o0 m0 e-1 |
      | 유지 | search | [cn, ms-mcs-admpwd] | block a1 o0 m0 e-1 |
      | 유지 | search | [cn] | allow a1 o0 m-1 e-1 |
      | 변경(D-26) | search | [] | block a1 o0 m0 e-1 |
      | 변경(D-26) | search | [*] | block a1 o0 m0 e-1 |
      | 유지 | search | [+] | allow a1 o0 m-1 e-1 |
      | 유지 | search | [1.1] | allow a1 o0 m-1 e-1 |
      | 유지 | modify | [unicodePwd] | block a1 o0 m0 e-1 |
      | 유지 | modify | [] | allow a1 o0 m-1 e-1 |
      | 신규 | modify | [*] | allow a1 o0 m-1 e-1 |
      | 유지 | add | [unicodePwd] | block a1 o0 m0 e-1 |
      | 유지 | compare | [unicodePwd] | block a1 o0 m0 e-1 |
      | 유지 | compare | [cn] | allow a1 o0 m-1 e-1 |
      | 유지 | delete | [] | block a1 o0 m0 e-1 |
      | 유지 | extended | [] | block a1 o0 m0 e-1 |
      | 유지 | modifydn | [] | block a1 o0 m0 e-1 |
    # 마지막 행은 Q5 결정(modifydn은 delete·extended처럼 속성 조건을 통과, 원본과 같음).

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-19 @unit @native
  Scenario Outline: oid는 정확히, scope는 요청에 없으면 통과
    Given 정책 P(LDAP[{"action":"block","match":{"operations":["extended"],"oid":"1.3.6.1.4.1.4203.1.11.3"}},{"action":"block","match":{"operations":["search"],"scope":"base"}}])
    When <request>를 판정한다
    Then 판정은 <decision>이다
    Examples:
      | request | decision |
      | op=extended oid=1.3.6.1.4.1.4203.1.11.3 | block a1 o0 m0 e-1 |
      | op=extended oid=1.3.6.1.4.1.4203.1.11.31 | allow a1 o0 m-1 e-1 |
      | op=extended | allow a1 o0 m-1 e-1 |
      | op=search scope=base | block a1 o0 m1 e-1 |
      | op=search scope=subtree | allow a1 o0 m-1 e-1 |
      | op=search (scope 0) | block a1 o0 m1 e-1 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-20 @unit @native
  Scenario Outline: 부록 B.1.3 검색 조건식 뜻 비교
    Given 정책 P(b1-3)
    When op=search filter=<filter> <identity> 요청을 판정한다
    Then 판정은 <decision>이다
    Examples:
      | filter | identity | decision |
      | (servicePrincipalName=*) | groups=[-513] | block a1 o0 m0 e-1 |
      | (&(objectClass=user)(servicePrincipalName=*)) | groups=[-513] | block a1 o0 m0 e-1 |
      | (&(servicePrincipalName=*)(!(cn=krbtgt))(objectCategory=person)) | groups=[-513] | block a1 o0 m0 e-1 |
      | (SERVICEPRINCIPALNAME=*) | groups=[-513] | block a1 o0 m0 e-1 |
      | (\|(servicePrincipalName=*)(mail=*)) | groups=[-513] | block a1 o0 m0 e-1 |
      | (objectClass=user) | groups=[-513] | allow a1 o0 m-1 e-1 |
      | (servicePrincipalName=*) | groups=[-1106] | allow a1 o0 m-1 e0 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-21 @unit @native
  Scenario Outline: 검색 조건식 정규화와 포함 판단의 세부
    Given 정책 P(LDAP[{"action":"block","match":{"filter":"<rule>"}}])
    When op=search filter=<request> 요청을 판정한다
    Then 판정은 <result>이다
    Examples:
      | 구분 | rule | request | result |
      | 유지 | (&(a=1)(b=2)) | (&(b=2)(a=1)) | block a1 o0 m0 e-1 |
      | 유지 | (&(a=1)(b=2)) | (&(a=1)(&(b=2)(c=3))) | block a1 o0 m0 e-1 |
      | 유지 | (&(a=1)(b=2)) | (&(a=1)(c=3)) | allow a1 o0 m-1 e-1 |
      | 유지 | (&(a=1)(a=1)) | (a=1) | block a1 o0 m0 e-1 |
      | 유지 | (&(a=1)) | (\|(a=1)(b=2)) | block a1 o0 m0 e-1 |
      | 유지 | (\|(a=1)(b=2)) | (\|(b=2)(a=1)) | block a1 o0 m0 e-1 |
      | 신규 | (\|(a=1)(b=2)) | (\|(a=1)(b=2)(c=3)) | allow a1 o0 m-1 e-1 |
      | 신규 | (cn=krbtgt) | (!(cn=krbtgt)) | block a1 o0 m0 e-1 |
      | 신규 | (cn=krbtgt) | (!(!(cn=krbtgt))) | block a1 o0 m0 e-1 |
      | 신규 | (cn=a\2ab) | (CN=A\2Ab) | block a1 o0 m0 e-1 |
      | 신규 | (cn=\61) | (cn=a) | block a1 o0 m0 e-1 |
      | 신규 | (cn=a*) | (cn=a\2a) | allow a1 o0 m-1 e-1 |
      | 유지 | (objectClass=*) | (objectclass=*) | block a1 o0 m0 e-1 |
      | 유지 | (a=1) | (없음) | allow a1 o0 m-1 e-1 |
    # rule·request 칸의 \는 JSON 해석 뒤 글자다(규칙 JSON에는 \\로 씀). "신규" 행은 Q7 권장안이다.

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-22 @unit @native
  Scenario Outline: 해석할 수 없는 조건식은 글자 포함 비교로 대신한다
    Given 정책 P(LDAP[{"action":"block","match":{"filter":"<rule>"}}])
    When op=search filter=<request> 요청을 판정한다
    Then 판정은 <result>이다
    Examples:
      | 구분 | rule | request | result |
      | 유지 | (servicePrincipalName=* | (&(objectClass=user)(servicePrincipalName=*)) | block a1 o0 m0 e-1 |
      | 유지 | (servicePrincipalName=* | (&(objectClass=user)(SERVICEPRINCIPALNAME=*)) | block a1 o0 m0 e-1 |
      | 유지 | (servicePrincipalName=* | (servicePrincipalName=x) | allow a1 o0 m-1 e-1 |
      | 유지 | (servicePrincipalName=*) | (&(servicePrincipalName=*) | block a1 o0 m0 e-1 |
      | 신규 | (cn=a) | "(!" 33번 + "(cn=a)" + ")" 33번 (깊이 34) | block a1 o0 m0 e-1 |
      | 신규 | (&(b=2)(a=1)) | "(&" + "(x=1)" 512번 + "(&(a=1)(b=2))" + ")" (항목 516) | allow a1 o0 m-1 e-1 |
    # 마지막 행: 상한을 넘은 요청은 뜻 비교를 하지 않으므로, 규칙 글자 "(&(b=2)(a=1))"이 요청 글자에 없으면 맞지 않는다.

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-23 @unit @native
  Scenario Outline: except는 규칙이 맞았을 때만 보고, 항목끼리 AND다
    Given 정책 <policy>
    When <request>를 판정한다
    Then 판정은 <decision>이다
    Examples:
      | 구분 | policy | request | decision |
      | 유지 | P(b1-1) | op=search attrs=[ms-Mcs-AdmPwd] groups=[-1105] | allow a1 o0 m-1 e0 |
      | 신규 | P(b1-1) | op=search attrs=[ms-Mcs-AdmPwd] groups=[-1105 deny] | block a1 o0 m0 e-1 |
      | 유지 | P(b1-1) | op=search attrs=[ms-Mcs-AdmPwd] groups=실패 | block a1 o0 m0 e-1 |
      | 유지 | P(b1-1) | op=search attrs=[ms-Mcs-AdmPwd] groups=[-513] | block a1 o0 m0 e-1 |
      | 유지 | P(b1-1) | op=modify attrs=[msDS-KeyCredentialLink] user=CORP\svc-entraconnect sidUser=S-1-5-21-1-2-3-1203 | allow a1 o0 m-1 e1 |
      | 유지 | P(b1-1) | op=modify attrs=[msDS-KeyCredentialLink] user=corp\SVC-EntraConnect sidUser=S-1-5-21-1-2-3-1203 | allow a1 o0 m-1 e1 |
      | 유지 | P(b1-1) | op=modify attrs=[msDS-KeyCredentialLink] user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 | block a1 o0 m1 e-1 |
      | 유지 | P(b1-1) | op=search attrs=[cn] groups=[-1105] | allow a1 o0 m-1 e-1 |
      | 유지 | P(b1-6) | op=delete dn=CN=s1,OU=Servers,DC=corp,DC=local user=CORP\svc-deploy sidUser=S-1-5-21-1-2-3-1202 ip=10.0.20.5 | allow a1 o0 m-1 e0 |
      | 유지 | P(b1-6) | op=delete dn=CN=s1,OU=Servers,DC=corp,DC=local user=CORP\svc-deploy sidUser=S-1-5-21-1-2-3-1202 ip=10.0.20.6 | block a1 o0 m0 e-1 |
      | 유지 | P(b1-6) | op=delete dn=CN=s1,OU=Servers,DC=corp,DC=local user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 ip=10.0.20.5 | block a1 o0 m0 e-1 |
      | 신규 | P(b1-6) | op=delete dn=CN=s1,OU=Servers,DC=corp,DC=local user=CORP\svc-deploy sidUser=S-1-5-21-1-2-3-1202 ip=(없음) | block a1 o0 m0 e-1 |
      | 유지 | P(b1-6) | op=modifydn dn=CN=s1,OU=Servers,DC=corp,DC=local user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 | block a1 o0 m0 e-1 |
      | 유지 | P(LDAP[{"action":"block","match":{"operations":["delete"]},"except":{"users":["*"]}}]) | op=delete user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 | block a1 o0 m0 e-1 |
    # 둘째 행: 차단 전용 그룹은 면제에도 쓰지 않는다. ip=(없음) 행은 Q4 권장안(IP를 모르면 except.ips로 면제 안 함).

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-24 @unit @native
  Scenario Outline: 면제 대표는 면제된 규칙 중 앞 번호
    Given 정책 P(LDAP[{"name":"allow-a","action":"allow","match":{"users":["CORP\\alice"]}},{"name":"block-ex1","action":"block","match":{"operations":["delete"]},"except":{"users":["CORP\\alice"]}},{"name":"block-ex2","action":"block","match":{"operations":["delete"]},"except":{"ips":["10.0.0.0/8"]}},{"name":"block3","action":"block","match":{"operations":["modify"]},"except":{"users":["CORP\\bob"]}}])
    When <request>를 판정한다
    Then 판정은 <decision>이다
    Examples:
      | request | decision |
      | op=delete user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 ip=10.0.0.5 | allow a1 o0 m0 e1 |
      | op=delete user=CORP\bob sidUser=S-1-5-21-1-2-3-1106 ip=10.0.0.5 | block a1 o0 m1 e2 |
      | op=delete user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 ip=192.168.0.1 | allow a1 o1 m0 e1 |
      | op=modify user=CORP\bob sidUser=S-1-5-21-1-2-3-1106 ip=10.0.0.5 | allow a1 o0 m-1 e3 |
      | op=delete user=CORP\bob sidUser=S-1-5-21-1-2-3-1106 ip=192.168.0.1 | block a1 o0 m1 e-1 |
    # Q3. 첫째 행: block-ex1·block-ex2가 함께 면제되어 앞 번호가 대표다. 둘째 행: block-ex1은 유효, block-ex2는 면제. 셋째 행: allow-a는 유효, block-ex1은 면제, block-ex2는 유효 → Overrode.
```

## 4. RPC 조건

이 절은 RPC 호출의 `uuid`, `opnum`, `ip`, `protocol`, `sid` 조건을 부록 B 예시와 작은 정책으로 확인합니다. S-26의 `bytes` 칸은 요청의 `interface_uuid`에 넣는 16바이트이고, `00 × 16`은 0x00이 16개라는 뜻입니다.

```gherkin
Feature: RPC 호출은 uuid·opnum·ip·protocol·sid로 맞춘다

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-25 @unit @native
  Scenario Outline: 부록 B.2.1 DCSync 방지
    Given 정책 P(b2-1)
    When uuid=<uuid> opnum=<opnum> <identity> 호출을 purplex_rules_evaluate_rpc로 판정한다
    Then 판정은 <decision>이고 calls=<calls>다
    Examples:
      | uuid | opnum | identity | decision | calls |
      | e3514235-4b06-11d1-ab04-00c04fc2dcd2 | 3 | groups=[-516] | allow a1 o1 m0 e-1 | 1 |
      | e3514235-4b06-11d1-ab04-00c04fc2dcd2 | 3 | groups=[-513] | block a1 o0 m1 e-1 | 1 |
      | e3514235-4b06-11d1-ab04-00c04fc2dcd2 | 3 | sidUser=-516 groups=[] | allow a1 o1 m0 e-1 | 1 |
      | e3514235-4b06-11d1-ab04-00c04fc2dcd2 | 3 | groups=[-516 deny] | block a1 o0 m1 e-1 | 1 |
      | e3514235-4b06-11d1-ab04-00c04fc2dcd2 | 3 | groups=실패 | block a1 o0 m1 e-1 | 1 |
      | e3514235-4b06-11d1-ab04-00c04fc2dcd2 | 4 | groups=[-516] | allow a1 o0 m-1 e-1 | 0 |
      | 12345678-1234-abcd-ef00-0123456789ab | 3 | groups=[-516] | allow a1 o0 m-1 e-1 | 0 |
    # 첫 행: allow 규칙은 audit false지만 같은 호출에 block도 맞아 Overrode로 기록된다(B.2.1 설명).

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-26 @unit @native
  Scenario Outline: uuid는 GUID 메모리 배치 16바이트, opnum은 0~65535
    Given 정책 P(RPC[{"action":"block","match":{"uuid":"E3514235-4B06-11D1-AB04-00C04FC2DCD2","opnum":65535}},{"action":"block","match":{"opnum":0}}])
    When interface_uuid=<bytes> opnum=<opnum> 호출을 판정한다
    Then 판정은 <decision>이다
    Examples:
      | bytes | opnum | decision |
      | 35 42 51 e3 06 4b d1 11 ab 04 00 c0 4f c2 dc d2 | 65535 | block a1 o0 m0 e-1 |
      | 35 42 51 e3 06 4b d1 11 ab 04 00 c0 4f c2 dc d2 | 65534 | allow a1 o0 m-1 e-1 |
      | e3 51 42 35 4b 06 11 d1 ab 04 00 c0 4f c2 dc d2 | 65535 | allow a1 o0 m-1 e-1 |
      | 00 × 16 | 0 | block a1 o0 m1 e-1 |
      | 00 × 16 | 65536 | allow a1 o0 m-1 e-1 |
      | 35 42 51 e3 06 4b d1 11 ab 04 00 c0 4f c2 dc d2 | 4294967295 | allow a1 o0 m-1 e-1 |
    # 셋째 행: RFC 4122 바이트 순서(큰 끝)로 넣으면 다른 UUID다(4.1절 배치 계약).

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-27 @unit @native
  Scenario Outline: 부록 B.2.2 IP 기준 복제 허용과 IP를 모르는 호출
    Given 정책 P(b2-2)
    When uuid=<uuid> ip=<ip> 호출을 판정한다
    Then 판정은 <decision>이다
    Examples:
      | 구분 | uuid | ip | decision |
      | 유지 | e3514235-4b06-11d1-ab04-00c04fc2dcd2 | 10.0.0.1 | allow a1 o1 m0 e-1 |
      | 유지 | e3514235-4b06-11d1-ab04-00c04fc2dcd2 | 10.0.0.2 | allow a1 o1 m1 e-1 |
      | 유지 | e3514235-4b06-11d1-ab04-00c04fc2dcd2 | 10.0.0.3 | block a1 o0 m2 e-1 |
      | 유지 | e3514235-4b06-11d1-ab04-00c04fc2dcd2 | (없음) | block a1 o0 m2 e-1 |
      | 유지 | e3514235-4b06-11d1-ab04-00c04fc2dcd2 | ::ffff:10.0.0.2 | allow a1 o1 m1 e-1 |
      | 신규 | e3514235-4b06-11d1-ab04-00c04fc2dcd2 | 10.0.0.01 | block a1 o0 m2 e-1 |
      | 유지 | 12345678-1234-abcd-ef00-0123456789ab | (없음) | allow a1 o0 m-1 e-1 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-28 @unit @native
  Scenario Outline: protocol은 대소문자 무시 부분 일치
    Given 정책 <policy>
    When <call> 호출을 판정한다
    Then 판정은 <decision>이다
    Examples:
      | 구분 | policy | call | decision |
      | 유지 | P(b2-4) | uuid=12345678-1234-abcd-ef00-0123456789ab opnum=65 proto=ncacn_np | block a1 o0 m1 e-1 |
      | 유지 | P(b2-4) | uuid=12345678-1234-abcd-ef00-0123456789ab opnum=65 proto=ncacn_ip_tcp | allow a1 o0 m-1 e-1 |
      | 신규 | P(b2-4) | uuid=12345678-1234-abcd-ef00-0123456789ab opnum=65 proto=NCACN_NP | block a1 o0 m1 e-1 |
      | 유지 | P(b2-4) | uuid=12345678-1234-abcd-ef00-0123456789ab opnum=65 proto=(없음) | allow a1 o0 m-1 e-1 |
      | 유지 | P(b2-4) | uuid=12345678-1234-abcd-ef00-0123456789ab opnum=89 proto=ncacn_ip_tcp | block a1 o0 m0 e-1 |
      | 유지 | P(RPC[{"action":"block","match":{"protocol":"ip_tcp"}}]) | proto=ncacn_ip_tcp | block a1 o0 m0 e-1 |
      | 유지 | P(RPC[{"action":"block","match":{"protocol":"ip_tcp"}}]) | proto=ncacn_np | allow a1 o0 m-1 e-1 |

  # 위치: purplex-rules-tests (ABI로, 호출 횟수를 세는 SID 제공 콜백 함수)
  @RULE-002/S-29 @unit @native
  Scenario Outline: sid는 사용자 SID와 켜진 그룹 SID로 맞춘다 (부록 B.2.6)
    Given 정책 P(b2-6)
    When <call> 호출을 판정한다
    Then 판정은 <decision>이고 calls=<calls>다
    Examples:
      | call | decision | calls |
      | uuid=338cd001-2244-31f1-aaaa-900038001003 proto=ncacn_np groups=[-512] | allow a1 o1 m0 e-1 | 1 |
      | uuid=338cd001-2244-31f1-aaaa-900038001003 proto=ncacn_np groups=[-512 off] | block a1 o0 m1 e-1 | 1 |
      | uuid=338cd001-2244-31f1-aaaa-900038001003 proto=ncacn_np sidUser=-512 | allow a1 o1 m0 e-1 | 1 |
      | uuid=338cd001-2244-31f1-aaaa-900038001003 proto=ncacn_np groups=없음 | block a1 o0 m1 e-1 | 0 |
      | uuid=338cd001-2244-31f1-aaaa-900038001003 proto=ncacn_ip_tcp groups=[-513] | allow a1 o0 m-1 e-1 | 1 |
      | uuid=86d35949-83c9-4044-b424-db363231fd0c opnum=1 groups=[-512] | block a1 o0 m2 e-1 | 0 |
```

## 5. 판정 범위 (원본 대조)

이 절은 판정이 원본(기존 제품)과 같아야 할 곳은 같고, PRD가 일부러 바꾼 곳만 달라지는지 표로 확인합니다. S-30은 같아야 하는 판정, S-31은 일부러 바꾼 판정, S-32는 그 밖의 부록 B 예시입니다. S-31의 `old` 칸은 원본의 동작을 적어 둔 것이고, 테스트는 `new` 칸만 확인합니다.

```gherkin
Feature: 원본과 같은 판정은 그대로 두고, PRD가 일부러 바꾼 판정만 바뀐다 (PRD 9.1)

  # 위치: purplex-rules-tests (ABI로, 표 기반 테스트)
  @RULE-002/S-30 @unit @native
  Scenario Outline: 판정 범위 유지 표
    Given 정책 P(<doc>)
    When <request>를 판정한다
    Then 판정은 <decision>이다 (원본과 같음)
    Examples:
      | 사례 | doc | request | decision |
      | allow는 목록 뒤에 있어도 이김 | LDAP[{"action":"block","match":{"operations":["search"]}},{"action":"allow","match":{"users":["CORP\\a"]}}] | op=search user=CORP\a sidUser=S-1-5-21-1-2-3-1403 | allow a1 o1 m1 e-1 |
      | 안 맞으면 허용·기록 | 같은 문서 | op=modify user=CORP\b sidUser=S-1-5-21-1-2-3-1404 | allow a1 o0 m-1 e-1 |
      | audit false block은 조용히 | LDAP[{"action":"block","audit":false,"match":{"operations":["delete"]}}] | op=delete | block a0 o0 m0 e-1 |
      | CIDR 범위 | LDAP[{"action":"block","match":{"ips":["10.0.0.0/24"]}}] | op=search ip=10.0.0.200 | block a1 o0 m0 e-1 |
      | CIDR 범위 밖 | 같은 문서 | op=search ip=10.0.1.1 | allow a1 o0 m-1 e-1 |
      | DN 접미사 대소문자 무시 | LDAP[{"action":"block","match":{"dn":"DC=corp,DC=local"}}] | op=add dn=cn=x,dc=CORP,dc=local | block a1 o0 m0 e-1 |
      | users는 정확히 일치 | LDAP[{"action":"block","match":{"users":["CORP\\alice"]}}] | op=search user=CORP\alice2 | allow a1 o0 m-1 e-1 |
      | 요청에 범위가 없으면 scope 통과 | LDAP[{"action":"block","match":{"scope":"one"}}] | op=modify | block a1 o0 m0 e-1 |
      | delete는 attributes 통과 | LDAP[{"action":"block","match":{"attributes":["unicodePwd"]}}] | op=delete | block a1 o0 m0 e-1 |
      | except 항목은 AND | LDAP[{"action":"block","match":{"operations":["delete"]},"except":{"users":["CORP\\svc"],"ips":["10.0.20.5"]}}] | op=delete user=CORP\svc sidUser=S-1-5-21-1-2-3-1405 ip=10.0.20.6 | block a1 o0 m0 e-1 |
      | 면제는 audit과 상관없이 기록 | LDAP[{"action":"block","audit":false,"match":{"operations":["delete"]},"except":{"users":["CORP\\svc"]}}] | op=delete user=CORP\svc sidUser=S-1-5-21-1-2-3-1405 | allow a1 o0 m-1 e0 |
      | filter 순서 무관·조건 추가 | LDAP[{"action":"block","match":{"filter":"(&(a=1)(b=2))"}}] | op=search filter=(&(b=2)(a=1)(c=3)) | block a1 o0 m0 e-1 |
      | filter 문법 오류는 글자 비교 | LDAP[{"action":"block","match":{"filter":"(cn=a"}}] | op=search filter=(&(cn=a)(x=1)) | block a1 o0 m0 e-1 |
      | RPC protocol 부분 일치 | RPC[{"action":"block","match":{"protocol":"ip_tcp"}}] | proto=ncacn_ip_tcp | block a1 o0 m0 e-1 |
      | RPC IP 모름은 ip block에 맞음 | RPC[{"action":"block","match":{"ip":"10.0.0.0/8"}}] | ip=(없음) | block a1 o0 m0 e-1 |
      | RPC IP 모름은 ip allow에 안 맞음 | RPC[{"action":"allow","match":{"ip":"10.0.0.0/8"}},{"action":"block","match":{"opnum":3}}] | opnum=3 ip=(없음) | block a1 o0 m1 e-1 |
      | RPC IP 숫자 비교 | RPC[{"action":"block","match":{"ip":"2001:db8::1"}}] | ip=2001:DB8:0:0:0:0:0:1 | block a1 o0 m0 e-1 |
      | SDDL 별칭 DD | RPC[{"action":"block","match":{"sid":"DD"}}] | groups=[-516] | block a1 o0 m0 e-1 |
      | 차단 전용 그룹은 sid에 안 맞음 | 같은 문서 | groups=[-516 deny] | allow a1 o0 m-1 e-1 |

  # 위치: purplex-rules-tests (ABI로, 표 기반 테스트)
  @RULE-002/S-31 @unit @native
  Scenario Outline: 의도적 변경 표
    Given 문서 <doc>
    When 문맥으로 정규화하고, 통과하면 컴파일해 <request>를 판정한다
    Then 결과는 <new>이다 (원본은 <old>)
    Examples:
      | 변경 | doc | request | old | new |
      | D-24 LDAP IPv6 표기 | LDAP[{"action":"block","match":{"ips":["2001:db8::1"]}}] | op=search ip=2001:DB8:0:0:0:0:0:1 | allow(글자가 달라 안 맞음) | block a1 o0 m0 e-1 |
      | FR-RULE-33 IPv4 대응 주소 | LDAP[{"action":"block","match":{"ips":["10.0.0.5"]}}] | op=search ip=::ffff:10.0.0.5 | allow | block a1 o0 m0 e-1 |
      | D-26 속성 목록 없는 search | LDAP[{"action":"block","match":{"operations":["search"],"attributes":["ms-Mcs-AdmPwd"]}}] | op=search attrs=[] | allow | block a1 o0 m0 e-1 |
      | D-26 `*` search | 같은 문서 | op=search attrs=[*] | allow | block a1 o0 m0 e-1 |
      | D-25 그룹 SID 변환 위치 | LDAP[{"action":"block","match":{"groups":["CORP\\Ghost Group"]}}] | op=search groups=[-1200] | DLL이 LSASS에서 이름을 조회해 맞으면 block | allow a1 o0 m-1 e-1 (에이전트가 못 바꾼 이름은 아무에게도 안 맞음) |
      | FR-RULE-14 action 대소문자 | LDAP[{"action":"Block","match":{"operations":["delete"]}}] | op=delete | allow(`Block`을 block으로 보지 않음) | block a1 o0 m0 e-1 |
      | RPC audit 기본값 | RPC[{"action":"block","match":{"opnum":3}}] | opnum=3 | block, 기록 0 | block a1 o0 m0 e-1 |
      | D-22 `"*"` 섞기 | LDAP[{"action":"allow","match":{"users":["CORP\\alice","*"]}},{"action":"block"}] | op=search user=CORP\bob sidUser=S-1-5-21-1-2-3-1106 | allow(모든 사용자) | 문서 거부, 이전 정책 유지(RULE-001 S-11) |
      | D-22 dn 빈 문자열 | LDAP[{"action":"block","match":{"operations":["delete"],"dn":""}}] | op=delete | block(조건 없음) | 문서 거부(RULE-001 S-12) |
      | 모르는 작업 | LDAP[{"action":"block","match":{"operations":["bind"]}}] | op=search | block(모르는 작업을 버려 조건 없음) | 문서 거부(RULE-001 S-09) |
      | scope 표기 | LDAP[{"action":"block","match":{"operations":["search"],"scope":"one level"}}] | op=search scope=one | block | 문서 거부(RULE-001 S-09) |
      | audit 값 | LDAP[{"action":"block","audit":"log","match":{"operations":["delete"]}}] | op=delete | block | 문서 거부(RULE-001 S-08) |
    # 원본 칸은 기존 제품 대조 결과(동작)이며 테스트는 new 칸만 확인한다. 바뀐 이유는 spec 8장 4와 PRD 12장.

  # 위치: purplex-rules-tests (ABI로, appendix-b canonical fixture)
  @RULE-002/S-32 @unit @native
  Scenario Outline: 그 밖의 부록 B 예시는 설명대로 판정된다
    Given 정책 P(<id>)
    When <request>를 판정한다
    Then 판정은 <decision>이다
    Examples:
      | id | request | decision |
      | b1-2 | op=search attrs=[adminCount] ip=10.0.50.10 | allow a1 o1 m1 e-1 |
      | b1-2 | op=search attrs=[adminCount] ip=10.0.0.9 | block a1 o0 m0 e-1 |
      | b1-2 | op=search attrs=[userPassword] ip=10.0.50.10 | block a1 o0 m0 e-1 |
      | b1-4 | op=modify attrs=[servicePrincipalName] groups=[-513] | block a1 o0 m0 e-1 |
      | b1-4 | op=modify attrs=[servicePrincipalName] groups=[-512] | allow a1 o0 m-1 e0 |
      | b1-4 | op=modify attrs=[msDS-AllowedToActOnBehalfOfOtherIdentity] groups=[-512] | allow a1 o0 m-1 e1 |
      | b1-5 | op=modify dn=CN=AdminSDHolder,CN=System,DC=corp,DC=local attrs=[nTSecurityDescriptor] | block a1 o0 m0 e-1 |
      | b1-5 | op=modify dn=CN=AdminSDHolder,CN=System,DC=corp,DC=local attrs=[description] | allow a1 o0 m-1 e-1 |
      | b1-7 | op=add ip=10.20.3.4 | block a1 o0 m0 e-1 |
      | b1-7 | op=search ip=10.20.3.4 | allow a1 o0 m-1 e-1 |
      | b1-7 | op=modify ip=10.22.0.1 | allow a1 o0 m-1 e-1 |
      | b1-8 | op=search groups=[-512] | allow a1 o0 m0 e-1 |
      | b1-8 | op=search groups=[-513] | allow a1 o0 m-1 e-1 |
      | b1-9 | op=search ip=10.0.60.21 | allow a0 o0 m0 e-1 |
      | b1-9 | op=extended oid=1.3.6.1.4.1.4203.1.11.3 ip=10.0.60.21 | allow a0 o0 m1 e-1 |
      | b1-9 | op=extended oid=1.3.6.1.4.1.1466.20037 ip=10.0.60.21 | allow a1 o0 m-1 e-1 |
      | b2-3 | uuid=c681d488-d850-11d0-8c52-00c04fd90f7e | block a1 o0 m0 e-1 |
      | b2-3 | uuid=df1941c5-fe89-4e79-bf10-463657acf44d | block a1 o0 m1 e-1 |
      | b2-5 | uuid=367abb81-9844-35f1-ad32-98f038001003 opnum=12 ip=10.0.70.3 | allow a1 o1 m0 e-1 |
      | b2-5 | uuid=367abb81-9844-35f1-ad32-98f038001003 opnum=12 ip=10.0.70.16 | block a1 o0 m1 e-1 |
      | b2-5 | uuid=367abb81-9844-35f1-ad32-98f038001003 opnum=12 ip=(없음) | block a1 o0 m1 e-1 |
      | b2-7 | uuid=12345678-1234-abcd-ef00-01234567cffb opnum=26 | allow a1 o0 m0 e-1 |
      | b2-7 | uuid=12345678-1234-abcd-ef00-01234567cffb opnum=30 | allow a1 o0 m1 e-1 |
      | b2-7 | uuid=12345678-1234-abcd-ef00-01234567cffb opnum=4 | allow a1 o0 m-1 e-1 |
      | b2-8 | proto=ncalrpc | allow a0 o0 m0 e-1 |
      | b2-8 | proto=ncacn_ip_tcp | allow a1 o0 m-1 e-1 |
      | b2-9 | proto=ncalrpc | allow a1 o1 m0 e-1 |
      | b2-9 | proto=ncacn_ip_tcp groups=[-516] | allow a1 o1 m1 e-1 |
      | b2-9 | proto=ncacn_ip_tcp groups=[-513] | block a1 o0 m2 e-1 |
    # b2-9 첫 두 행: 조건 없는 block이 언제나 함께 맞아 audit false인 allow도 Overrode로 기록된다(B.1.9·B.2.9 설명).
```

## 6. 품질·안전

이 절은 판정 엔진의 품질과 안전을 확인합니다. 결과가 전수 비교(모든 규칙을 차례로 비교하는 것)와 같은지, 힙 할당이 없는지, 시간 목표를 지키는지 봅니다. 잘못된 호출, SID 제공 콜백 함수의 예외, 동시 사용, 크거나 깨진 요청에도 정해진 결과를 돌려주는지 봅니다.

```gherkin
Feature: 판정 엔진은 빠르고, 할당하지 않고, 동시에 써도 같은 결과를 내며, 어떤 요청에도 죽지 않는다

  # 위치: purplex-rules-tests (테스트 안의 전수 비교 기준 구현과 비교)
  @RULE-002/S-33 @feature @native
  Scenario: 무작위 정책·요청에서 판정은 전수 비교와 같다
    Given 시드 20261105로 만든 정책 200개(각 규칙 1~64개, 작은 값 묶음에서 고른 조건으로 겹침이 잦게, LDAP·RPC 반반)와 정책마다 요청 500개, 그리고 규칙 8,192개 정책 하나와 요청 2,000개
    When 엔진과 기준 구현(모든 규칙을 차례로 BR-7~37대로 비교하는 테스트 코드)으로 각각 판정한다
    Then 모든 요청에서 action·audit·overrode·matched_rule·exempted_rule이 같다
    And 엔진의 SID 제공 콜백 함수 호출은 요청마다 0 또는 1번이다

  # 위치: purplex-rules-tests (전역 operator new를 바꿔 세는 테스트, 코어를 정적으로 링크)
  @RULE-002/S-34 @feature @native
  Scenario: 판정 함수는 힙 할당을 하지 않는다
    Given 규칙 8,192개 LDAP 정책과 RPC 정책, 그리고 조건식 해석·글자 비교 대체·SID 제공 콜백 함수·IPv6·면제를 모두 거치는 요청 묶음
    When 할당 횟수를 0으로 두고 각 요청을 10,000번 판정한다
    Then 판정 동안 할당 횟수는 0이다

  # 위치: purplex-rules-tests (ctest 라벨 perf, Release, 게이트 제외)
  @RULE-002/S-35 @feature @native
  Scenario Outline: 규칙 8,192개에서의 판정 시간
    Given 규칙 8,192개의 합성 <kind> 정책(<mix>)과 서로 다른 요청 1,000개, 그룹 50개를 바로 돌려주는 SID 제공 콜백 함수
    When 요청 1,000개를 100번 돌려 판정한다
    Then 판정 한 번의 평균 시간은 <limit> 이하다
    Examples:
      | kind | mix | limit |
      | LDAP | operations·users(이름 2,000개)·ips(CIDR)·attributes·dn이 고루, groups 10%, filter 5%, except 10% | 10µs |
      | RPC | uuid(인터페이스 200개)·opnum·ip·protocol이 고루, sid 10% | 1µs |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-36 @unit @native
  Scenario Outline: 판정 호출 인수 오류와 실패 결과
    Given P(b1-1)·P(b2-1)과 정상 요청에서 "<change>"만 바꾼 호출
    When <function>를 부른다
    Then 상태는 -1이고 결과가 주어졌다면 allow a1 o0 m-1 e-1, reserved 0으로 채워진다
    Examples:
      | function | change |
      | purplex_rules_evaluate_ldap | policy가 NULL |
      | purplex_rules_evaluate_ldap | request가 NULL |
      | purplex_rules_evaluate_ldap | decision이 NULL (채울 결과 없음) |
      | purplex_rules_evaluate_ldap | 정책이 P(b2-1) (kind 다름) |
      | purplex_rules_evaluate_ldap | operation이 0 |
      | purplex_rules_evaluate_ldap | operation이 8 |
      | purplex_rules_evaluate_ldap | scope가 4 |
      | purplex_rules_evaluate_ldap | user.data가 NULL, length가 3 |
      | purplex_rules_evaluate_ldap | attribute_count가 2, attributes가 NULL |
      | purplex_rules_evaluate_rpc | 정책이 P(b1-1) (kind 다름) |
      | purplex_rules_evaluate_rpc | reserved가 1 |
      | purplex_rules_evaluate_rpc | protocol.data가 NULL, length가 1 |

  # 위치: purplex-rules-tests (ABI로, 부르면 C++ 예외를 던지고 호출 횟수를 세는 SID 제공 콜백 함수)
  @RULE-002/S-40 @unit @native
  Scenario Outline: SID 제공 콜백 함수가 던진 C++ 예외는 판정 함수 밖으로 나오지 않는다
    Given 정책 <policy>, 부르면 <exception>을 던지는 SID 제공 콜백 함수, 모든 바이트를 0x5A로 채운 결과
    When <request>를 판정한다
    Then 상태는 <status>이고 결과는 allow a1 o0 m-1 e-1, reserved 0으로 채워지며 calls=1이다
    And 예외가 판정 함수를 부른 테스트 코드까지 오지 않고 테스트 프로세스가 비정상 종료하지 않는다
    Examples:
      | policy | request | exception | status |
      | P(LDAP[{"action":"block","match":{"operations":["modify"],"groups":["S-1-5-32-544"]}}]) | op=modify | std::runtime_error | -3 |
      | P(b1-1) | op=search attrs=[ms-Mcs-AdmPwd] | int 값 7 (표준 예외가 아닌 값) | -3 |
      | P(LDAP[{"action":"block","match":{"operations":["modify"],"groups":["S-1-5-32-544"]}}]) | op=modify | std::bad_alloc | -2 |
      | P(b2-1) | uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3 | std::runtime_error | -3 |
    # op= 로 시작하는 요청은 purplex_rules_evaluate_ldap, uuid= 로 시작하는 호출은 purplex_rules_evaluate_rpc로 판정한다.
    # 같은 요청을 예외 없는 SID 제공 콜백 함수(groups=[-513])로 판정하면 첫 행은 allow a1 o0 m-1 e-1, 둘째 행은 block a1 o0 m0 e-1(S-23), 넷째 행은 block a1 o0 m1 e-1(S-25)이다. 예외가 나면 BR-40·BR-42대로 판정 실패 allow+기록이다(fail-open, spec 8장 3).
    # SID 제공 콜백 함수 계약(BR-42)은 예외를 내보내지 않는 것이며, 이 시나리오는 계약을 어긴 SID 제공 콜백 함수에도 판정 함수가 안전함을 보인다. SEH(접근 위반)는 다루지 않는다(AGT-001 Q10).

  # 위치: purplex-rules-tests (std::thread 8개)
  @RULE-002/S-37 @feature @native
  Scenario: 한 정책을 여러 스레드가 동시에 판정해도 결과가 같다
    Given 규칙 8,192개 LDAP 정책 하나와 요청 1,000개, 각 요청을 한 스레드에서 판정한 기대 결과
    When 스레드 8개가 같은 정책으로 요청 1,000개를 서로 다른 순서로 각각 100번 판정한다
    Then 모든 판정이 기대 결과와 같고 테스트 프로세스가 비정상 종료하지 않는다

  # 위치: purplex-rules-tests (Release에서 시간 측정)
  @RULE-002/S-38 @feature @native
  Scenario Outline: 크거나 깨진 요청 값에도 정해진 결과를 돌려준다
    Given B.1 예시 규칙을 모두 합친 LDAP 정책과 <request>
    When 판정한다
    Then 상태 0이고 판정은 기준 구현과 같으며 한 번에 100ms 안에 끝난다
    Examples:
      | request |
      | op=search dn=1MiB 글자 |
      | op=search filter="(" 1,048,576개 (해석 상한 초과 → 글자 비교) |
      | op=search filter=1MiB 크기의 올바른 조건식(항목 512 이하, 긴 값) |
      | op=search user=FF FE 80 바이트(잘못된 UTF-8) |
      | op=search attrs=100,000개 |
      | op=search ip=1MiB 글자 |
      | op=search SID 제공 콜백 함수가 형식이 틀린 그룹 SID 1,000,000개를 돌려줌 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-002/S-39 @unit @native
  Scenario: 정책은 입력 버퍼·결과·다른 정책과 독립이다
    Given b1-1.canonical.json 바이트를 담은 버퍼로 컴파일한 정책 A와 그 결과, b2-1.canonical.json으로 컴파일한 정책 B, 같은 b1-1 바이트로 한 번 더 컴파일한 정책 A2
    When 버퍼를 0xCC로 덮어쓰고 해제하고, A의 결과와 정책 A2를 해제한 뒤 A와 B로 판정한다
    Then A로 한 op=search attrs=[ms-Mcs-AdmPwd] groups=[-513] 판정은 block a1 o0 m0 e-1이고 A의 해시는 그대로다
    And B로 한 uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3 groups=[-516] 판정은 allow a1 o1 m0 e-1이다
```
