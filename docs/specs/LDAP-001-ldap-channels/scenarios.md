# LDAP-001 시나리오

이 문서는 LDAP 통로와 계약의 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있고, 이 문서는 그 규칙의 입력과 기대 결과를 보여 줍니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나(`@unit` / `@contract` / `@integration`), 언어(`@native` / `@csharp`)를 적습니다. When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다. 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳과 등급입니다.

- 등급은 HAR-002의 표와 같습니다. `@unit`과 `@contract`는 unit 등급이고 빌드 단계에서 돕니다. `@integration`은 integration 등급이고 `tools/run-integration-tests.ps1`로만 돕니다.
- `@integration` 태그는 HAR-002가 `tools/check-spec-trace.ps1`의 수준 목록에 더한 뒤에 쓸 수 있습니다. 그 전에는 이 파일이 `spec-trace`에서 실패합니다.
- 이 스펙은 LSASS, 주입, hook 본문을 쓰지 않으므로 `@manual`이 없습니다. functional 등급은 지금 구현하지 않으므로 `@functional`도 없습니다.
- integration 테스트는 SYSTEM이 아닌 계정으로 돕니다. 그래서 운영 프로필의 "접근 거부"를 개발 PC에서 그대로 확인할 수 있습니다.

표기 약속입니다.

- `h(x)`는 바이트 `x`의 FNV-1a 64비트 해시를 해시 글자로 쓴 값입니다.
- `문서A`, `문서B`, `문서C`는 서로 다른 후킹 설정 문서입니다. `규칙A`는 `문서A`의 규칙 묶음입니다.
- `칸(n)`은 일련번호 `n`이 가리키는 칸입니다.
- "Fake 메모리 창"은 메모리 배열로 만든 공유 메모리 대역입니다. 쓴 순서를 기록하고, 지정한 단계에서 실패할 수 있습니다.
- "Fake 시계"는 테스트가 시간을 직접 옮기는 `TimeProvider` 또는 네이티브 시계입니다.
- "시험 프로필"은 BR-98의 이름 앞머리와 현재 사용자를 쓰는 통로 프로필입니다. "운영 프로필 권한"은 BR-15의 권한을 쓰되 이름만 시험용으로 바꾼 통로 프로필입니다.

시나리오를 검증 수준별로 나누면 아래와 같습니다.

| 수준 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @native` | unit | 26 | S-02~S-06, S-12~S-16, S-18, S-20~S-22, S-25~S-35, S-91 |
| `@unit @csharp` | unit | 57 | S-07~S-10, S-17, S-23, S-24, S-36~S-77, S-89, S-90, S-92~S-95, S-98, S-99 |
| `@contract @native @csharp` | unit | 3 | S-01, S-11, S-19 |
| `@integration @csharp` | integration | 13 | S-78~S-88, S-96, S-97 |
| 합계 | | 99 | |

## 1. 공유 메모리 형식

이 절은 머리말 바이트, 읽는 쪽의 판단, 쓰는 쪽의 순서를 확인합니다. 근거는 BR-1~12입니다. 스레드 시험(S-06, S-89)은 메모리 배열을 쓰므로 unit 등급입니다.

```gherkin
Feature: 에이전트가 쓴 공유 메모리를 DLL이 같은 뜻으로 읽는다

  # 위치: Purplex.Agent.Core.Tests, purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-01 @contract @native @csharp
  Scenario Outline: 머리말 예시 파일을 양쪽이 같게 만들고 읽는다
    Given contracts/shared-rule-memory/<sample>.hex와 <sample>.doc
    When C#이 같은 문서를 일련번호 <seq>로 바이트 배열에 쓰고 네이티브가 그 예시를 읽는다
    Then C#이 만든 머리말 128바이트는 예시 파일과 같다
    And 네이티브는 일련번호 <seq>, 칸 <slot>, 문서 길이, 문서 해시, 확인 주기 1, 줄 상한 65536을 얻는다
    And 문서는 위치 <offset>에서 시작한다

    Examples:
      | sample      | seq | slot | offset  |
      | sample-seq1 | 1   | 1    | 1048704 |
      | sample-seq2 | 2   | 0    | 128     |

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-02 @unit @native
  Scenario Outline: 읽을 문서가 없으면 거부하지 않는다
    Given 머리말 일련번호가 <seq>인 메모리 구간
    When 마지막 일련번호 <last>로 읽는다
    Then 결과는 <result>이다
    And 호출자의 버퍼는 바뀌지 않는다

    Examples:
      | seq | last | result    |
      | 0   | 0    | 문서 없음 |
      | 3   | 3    | 바뀜 없음 |

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-03 @unit @native
  Scenario Outline: 머리말이나 칸 정보가 틀리면 이유를 들어 거부한다
    Given 일련번호 1의 올바른 메모리 구간에서 <field>를 <value>로 바꾼다
    When 마지막 일련번호 0으로 읽는다
    Then 결과는 거부이고 이유는 "<reason>"이다

    Examples:
      | field             | value    | reason                                          |
      | 식별자            | XXRULMEM | 공유 메모리 형식이 다릅니다 (식별자 또는 버전)  |
      | 형식 버전         | 2        | 공유 메모리 형식이 다릅니다 (식별자 또는 버전)  |
      | 칸 크기           | 1024     | 공유 메모리 형식이 다릅니다 (식별자 또는 버전)  |
      | 칸 정보 일련번호  | 9        | 공유 메모리 칸 정보가 머리말과 다릅니다         |
      | 칸 정보 확인 주기 | 0        | 공유 메모리 칸 정보가 머리말과 다릅니다         |
      | 문서 길이         | 0        | 문서 길이가 범위를 벗어났습니다 (0바이트)       |
      | 문서 길이         | 1048577  | 문서 길이가 범위를 벗어났습니다 (1048577바이트) |

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-04 @unit @native
  Scenario: 문서 바이트가 칸 정보의 해시와 다르면 거부한다
    Given 일련번호 1의 올바른 메모리 구간에서 문서 첫 바이트를 바꾼다
    When 마지막 일련번호 0으로 읽는다
    Then 결과는 거부이고 이유는 "문서 해시가 머리말과 다릅니다"이다

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-05 @unit @native
  Scenario Outline: 복사하는 동안 일련번호가 바뀌면 다시 읽고 3번까지만 한다
    Given 복사가 끝날 때마다 일련번호가 <changes>번까지 바뀌는 메모리 구간
    When 마지막 일련번호 0으로 읽는다
    Then 결과는 <result>이다
    And 복사 횟수는 <copies>번이다

    Examples:
      | changes | result    | copies |
      | 1       | 문서      | 2      |
      | 2       | 문서      | 3      |
      | 3       | 다음 주기 | 3      |

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-06 @unit @native
  Scenario: 쓰기 스레드와 읽기 스레드가 겹쳐도 찢어진 문서를 돌려주지 않는다
    Given 메모리 배열 하나와 크기가 다른 문서 두 개를 번갈아 쓰는 쓰기 스레드
    When 읽기 스레드가 쓰기 10,000번이 끝날 때까지 계속 읽는다
    Then 읽기 결과는 문서, 바뀜 없음, 다음 주기 중 하나이다
    And 돌려받은 문서는 언제나 두 문서 중 하나와 바이트가 같다
    And 거부 결과는 0번이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-07 @unit @csharp
  Scenario: 에이전트는 문서, 칸 정보, 일련번호, 알림 순서로 쓴다
    Given 일련번호 4인 Fake 메모리 창
    When 문서A를 쓴다
    Then 기록된 순서는 칸(5) 문서, 칸(5) 정보, 일련번호 5, 변경 알림이다
    And 칸(4)의 내용은 바뀌지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-08 @unit @csharp
  Scenario Outline: 쓰는 도중 실패하면 머리말이 그대로이고 다음 쓰기가 성공한다
    Given 일련번호 4인 Fake 메모리 창이 <step> 단계에서 한 번 실패한다
    When 문서A를 쓰고 이어서 문서B를 쓴다
    Then 첫 쓰기는 오류이고 그 직후 일련번호는 4이고 변경 알림은 켜지지 않는다
    And 둘째 쓰기 뒤 일련번호는 5이고 칸(5)의 문서는 문서B이다

    Examples:
      | step    |
      | 문서    |
      | 칸 정보 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-09 @unit @csharp
  Scenario Outline: 칸 크기를 넘는 문서는 쓰지 않는다
    Given 일련번호 4인 Fake 메모리 창
    When <size>바이트 문서를 쓴다
    Then 결과는 <result>이다
    And 일련번호는 <seq>이다

    Examples:
      | size    | result                                                                        | seq |
      | 1048576 | 성공                                                                          | 5   |
      | 1048577 | 오류 "후킹 설정 문서: 크기가 상한 1048576바이트를 넘었습니다 (1048577바이트)" | 4   |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-10 @unit @csharp
  Scenario Outline: 기존 메모리를 이어서 쓸지 머리말로 판단한다
    Given <header> Fake 메모리 창
    When 에이전트가 이 창을 열고 문서A를 쓴다
    Then 결과는 <result>이다

    Examples:
      | header              | result                                                |
      | 모두 0인(처음 만든) | 일련번호 1, 칸 1에 씀                                 |
      | 일련번호 5인        | 일련번호 6, 칸 0에 씀                                 |
      | 식별자가 다른       | 쓰지 않고 오류 "공유 메모리 형식이 다릅니다 (<이름>)" |
      | 형식 버전이 2인     | 쓰지 않고 오류 "공유 메모리 형식이 다릅니다 (<이름>)" |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-89 @unit @csharp
  Scenario: 겹친 쓰기는 차례로 일어난다
    Given 문서 쓰기 도중에 멈출 수 있는 Fake 메모리 창
    When 두 스레드가 문서A와 문서B를 동시에 쓴다
    Then 한 쓰기의 네 단계가 끝난 뒤에 다른 쓰기의 첫 단계가 기록된다
    And 일련번호는 2 늘어난다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-99 @unit @csharp
  Scenario: 일련번호를 공개한 뒤 알림만 실패하면 쓰기는 성공이고 경고를 돌려준다
    Given 일련번호 4인 Fake 메모리 창과 "변경 알림을 켜지 못했습니다 (오류 6)"로 실패하는 Fake 변경 알림
    When 문서A를 쓴다
    Then 쓰기 결과는 성공이고 일련번호는 5이다
    And 결과의 경고는 "변경 알림을 켜지 못했습니다 (오류 6)"이다
    And 칸(5)의 문서는 문서A이다
    And 문서를 올린 쪽의 경고 로그에 이 문구가 있다
```

## 2. 후킹 설정 문서

이 절은 `LdapHookConfig`를 만들고 해석하는 ABI를 확인합니다. 근거는 BR-19~24와 4.2·4.3절입니다. 새 함수 8개 중 `purplex_rules_result_updated_at`은 7절의 S-91이 확인합니다.

```gherkin
Feature: 후킹 설정 문서는 규칙 묶음 바이트를 바꾸지 않고 담는다

  # 위치: Purplex.Agent.Core.Tests(P/Invoke), purplex-rules-tests(ABI) / 등급: unit
  @LDAP-001/S-11 @contract @native @csharp
  Scenario Outline: 같은 입력이면 C#과 네이티브가 같은 문서를 얻는다
    Given contracts/rules/<rules>.canonical.json, contracts/hook-config/offsets.tsv, log-path.txt
    When purplex_rules_hook_config_build를 부른다
    Then 결과 바이트는 contracts/hook-config/<doc>.hook-config.json과 같다
    And 결과 해시는 <doc>.hook-config.hash와 같다
    And 결과 kind는 4이다

    Examples:
      | rules           | doc        |
      | ldap-empty      | ldap-empty |
      | appendix-b/b1-1 | b1-1       |

  # 위치: purplex-rules-tests / 등급: unit
  @LDAP-001/S-12 @unit @native
  Scenario: 규칙 묶음 구간의 바이트와 해시가 그대로 유지된다
    Given contracts/rules/appendix-b/b1-1.canonical.json과 그 .hash
    When 후킹 설정 문서를 만들어 해석하고 규칙 묶음 구간을 정책으로 컴파일한다
    Then purplex_rules_hook_config_rule_set_bytes의 바이트는 canonical 파일과 같다
    And 구간의 해시는 .hash와 같다
    And 컴파일한 정책의 해시도 .hash와 같다

  # 위치: purplex-rules-tests / 등급: unit
  @LDAP-001/S-13 @unit @native
  Scenario Outline: 잘못된 입력으로는 문서를 만들지 않는다
    Given 올바른 입력에서 <field>를 <value>로 바꾼다
    When purplex_rules_hook_config_build를 부른다
    Then 상태는 실패이고 오류 목록은 "<error>"를 담는다

    Examples:
      | field                  | value         | error                                                       |
      | addRequest             | 0             | offsets.addRequest: 함수 위치는 1~4294967295여야 합니다 (0) |
      | searchRequestVersion   | 3             | offsets.searchRequestVersion: 1 또는 2여야 합니다 (3)       |
      | extendedRequestVersion | 3             | offsets.extendedRequestVersion: 4 또는 5여야 합니다 (3)     |
      | logPath                | 빈 값         | logPath: 빈 문자열은 사용할 수 없습니다                     |
      | logPath                | 바이트 0xFF   | logPath: 올바른 UTF-8이 아닙니다                            |
      | 규칙 묶음              | 공백이 든 문서 | 문서: 정규화 문서가 아닙니다 (offset <n>에서 다름)         |

  # 위치: purplex-rules-tests / 등급: unit
  @LDAP-001/S-14 @unit @native
  Scenario: 문서를 해석하면 값을 조회할 수 있다
    Given contracts/hook-config/b1-1.hook-config.json
    When purplex_rules_hook_config_parse를 부른다
    Then 상태는 성공이다
    And offsets 구조체의 16개 값은 offsets.tsv와 같다
    And log_path는 log-path.txt와 같다
    And rule_set_length는 b1-1.canonical.json의 길이와 같다

  # 위치: purplex-rules-tests / 등급: unit
  @LDAP-001/S-15 @unit @native
  Scenario Outline: 형식이 틀린 문서는 해석하지 않는다
    Given contracts/hook-config/<sample>.json과 <sample>.errors.txt
    When purplex_rules_hook_config_parse를 부른다
    Then 상태는 실패이고 config는 NULL이다
    And 오류 목록은 .errors.txt와 같다

    Examples:
      | sample           | 뜻                                   |
      | reject-kind      | kind가 LdapRuleSet                   |
      | reject-missing   | offsets에 키 하나가 없음             |
      | reject-order     | 키 순서가 다름(정규화 문서가 아님)   |
      | reject-space     | 공백이 들어 있음(정규화 문서가 아님) |
      | reject-duplicate | 중복 키                              |
      | reject-version   | searchRequestVersion이 3             |

  # 위치: purplex-rules-tests / 등급: unit
  @LDAP-001/S-16 @unit @native
  Scenario Outline: 문서 크기 상한의 경계
    Given 완성된 문서가 <size>바이트가 되도록 맞춘 규칙 묶음
    When purplex_rules_hook_config_build를 부른다
    Then 결과는 <result>이다

    Examples:
      | size    | result                                                                        |
      | 1048576 | 성공                                                                          |
      | 1048577 | 실패 "후킹 설정 문서: 크기가 상한 1048576바이트를 넘었습니다 (1048577바이트)" |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-17 @unit @csharp
  Scenario Outline: 에이전트는 규칙 파일 바이트를 후킹 설정 문서로 바꿔 쓴다
    Given 규칙 파일 바이트 <rules>, Fake 함수 위치 포트 <port>, Fake SID 조회, Fake 메모리 창
    When 규칙을 적용한다
    Then 결과는 <result>이다
    And 공유 메모리 쓰기 횟수는 <writes>번이다

    Examples:
      | rules                | port | result                                | writes |
      | 올바른 문서          | 성공 | logPath가 ldap-hook.log로 끝나는 문서 | 1      |
      | 검증에 실패하는 문서 | 성공 | RULE-001의 오류 목록                  | 0      |
      | 올바른 문서          | 실패 | 오류 "함수 위치를 구하지 못했습니다"  | 0      |

  # 위치: purplex-rules-tests / 등급: unit
  @LDAP-001/S-18 @unit @native
  Scenario: 함수가 늘어도 ABI 버전은 그대로이다
    Given 테스트 실행 파일에 링크한 purplex-rules ABI
    When 후킹 설정 문서의 새 함수 7개를 부르고 ABI 버전과 구조체 크기를 조회한다
    Then 후킹 설정 문서의 새 함수 7개가 모두 호출된다
    And ABI 버전은 1이다
    And PURPLEX_RULES_KIND_LDAP_HOOK_CONFIG는 4이다
    And sizeof(PurplexRulesHookOffsets)는 64이다
```

## 3. 이벤트 줄

이 절은 DLL이 만드는 줄과 에이전트가 읽는 줄이 같은 형식인지 확인합니다. 근거는 BR-25~32, BR-48~50, 4.4절입니다.

```gherkin
Feature: DLL이 만든 이벤트 줄을 에이전트가 같은 값으로 읽는다

  # 위치: purplex-ldap-tests, Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-19 @contract @native @csharp
  Scenario Outline: 이벤트 예시를 양쪽이 같게 만들고 읽는다
    Given contracts/ldap-event/<id>.jsonl과 <id>.fields.tsv
    When 네이티브가 필드 값으로 줄을 만들고 C#이 예시 줄을 읽는다
    Then 네이티브가 만든 바이트는 .jsonl과 같고 끝에 줄바꿈이 하나 있다
    And C#이 읽은 값은 .fields.tsv와 같다

    Examples:
      | id                 |
      | search-blocked     |
      | add-allowed        |
      | modifydn           |
      | extended           |
      | protection-added   |
      | protection-removed |
      | config-updated     |
      | config-rejected    |
      | escape             |

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-001/S-20 @unit @native
  Scenario Outline: 문자열을 RULE-001 표기로 쓰고 잘못된 UTF-8은 대체 문자로 바꾼다
    Given Dn 입력 바이트 <input>
    When 줄을 만든다
    Then 줄의 Dn 값은 <output>이다

    Examples:
      | input          | output             |
      | a"b            | a\"b               |
      | a\b(역슬래시)  | a\\b               |
      | 줄바꿈 U+000A  | \n                 |
      | U+0001         | \u0001             |
      | 한글           | 한글(UTF-8 그대로) |
      | 0x61 0xFF 0x62 | a U+FFFD b         |

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-001/S-21 @unit @native
  Scenario Outline: 속성 개수 상한의 경계
    Given 속성 <count>개인 이벤트
    When 줄을 만든다
    Then 결과는 <result>이다

    Examples:
      | count | result |
      | 1024  | 줄     |
      | 1025  | 버림   |

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-001/S-22 @unit @native
  Scenario Outline: 줄 크기 상한의 경계
    Given 줄바꿈을 포함해 <size>바이트가 되는 이벤트
    When 줄을 만든다
    Then 결과는 <result>이다

    Examples:
      | size    | result |
      | 4194304 | 줄     |
      | 4194305 | 버림   |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-23 @unit @csharp
  Scenario Outline: 읽지 못한 줄은 버리고 내용을 로그에 남기지 않는다
    Given 문자열 "PRIVATEDN"이 든 줄 <line>
    When 에이전트가 줄을 읽는다
    Then 이벤트는 만들어지지 않고 실패 수는 1 늘어난다
    And 로그에는 줄의 바이트 길이가 있고 "PRIVATEDN"은 없다

    Examples:
      | line                                |
      | 닫히지 않은 JSON                    |
      | Action 키가 없는 줄                 |
      | NativeEventId가 문자열인 줄         |
      | Operation이 unknown인 줄            |
      | Dn 값에 잘못된 바이트 0xFF가 든 줄  |
      | ConfigSequence가 없는 config_updated 줄 |
      | ConfigSequence가 없는 config_rejected 줄 |

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @LDAP-001/S-24 @unit @csharp
  Scenario Outline: 바이트 조각을 이어 줄로 나눈다
    Given 조각 <chunks>를 차례로 받는 줄 나누기
    When 받은 바이트를 처리한다
    Then 나온 줄은 <lines>이고 실패 수는 <failed>이다

    Examples:
      | chunks                                   | lines  | failed |
      | "a\n"                                    | a      | 0      |
      | "ab", "c\nd\n"                           | abc, d | 0      |
      | "a\n\n"                                  | a      | 0      |
      | 4194304바이트(줄바꿈 없음), "x\n", "b\n" | b      | 1      |
      | "a"(그 뒤 연결 끊김)                     | 없음   | 0      |
```

## 4. 이벤트 큐, 번호, 재시도

이 절은 DLL 안에서 쓸 순수 코드를 확인합니다. 근거는 BR-34~40입니다. 큐 상한은 시험을 빠르게 하려고 작은 값을 주입합니다. S-29는 여러 스레드를 쓰지만 메모리만 쓰므로 unit 등급입니다.

```gherkin
Feature: 이벤트 큐는 후킹 스레드를 막지 않고 상한을 지킨다

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-25 @unit @native
  Scenario: 줄 수 상한에서 새 줄을 버린다
    Given 줄 상한 3인 큐에 줄 a, b, c가 있다
    When 줄 d를 넣는다
    Then 넣기 결과는 버림이다
    And 유실 수는 1이다
    And 큐에서 꺼낸 줄은 a, b, c이다

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-26 @unit @native
  Scenario Outline: 바이트 상한이 먼저 닿아도 새 줄을 버린다
    Given 줄 상한 65536, 바이트 상한 67108864인 큐에 67108860바이트가 있다
    When <size>바이트 줄을 넣는다
    Then 넣기 결과는 <result>이다

    Examples:
      | size | result |
      | 4    | 성공   |
      | 5    | 버림   |

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-27 @unit @native
  Scenario: 전송이 성공해야 줄이 빠진다
    Given 줄 a, b가 있는 큐
    When 줄 a를 보기만 하고 빼지 않은 뒤 다시 본다
    Then 두 번 모두 같은 줄 a이고 NativeEventId도 같다
    And 큐의 줄 수는 2이다

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-28 @unit @native
  Scenario Outline: 관리 줄은 따로 세고 먼저 나온다
    Given 일반 줄이 상한까지 찬 큐와 관리 줄 <count>개
    When 관리 줄 m을 넣는다
    Then 넣기 결과는 <result>이다
    And 다음에 보는 줄은 <next>이다

    Examples:
      | count | result | next       |
      | 0     | 성공   | m          |
      | 1023  | 성공   | 첫 관리 줄 |
      | 1024  | 버림   | 첫 관리 줄 |

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-29 @unit @native
  Scenario: 여러 생산자가 넣어도 유실과 번호 겹침이 없다
    Given 상한이 충분한 큐와 넣는 스레드 8개
    When 스레드마다 번호를 받아 줄 10,000개를 넣는다
    Then 큐의 줄 수는 80,000이다
    And NativeEventId는 1부터 80000까지 하나씩 있다
    And 줄의 내용은 깨지지 않는다

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-30 @unit @native
  Scenario: 번호와 시각은 넣기 전에 찍히고 재전송해도 같다
    Given Fake 시계가 1700000000123을 돌려준다
    When 이벤트 둘을 찍고 시계를 옮긴 뒤 첫 줄을 다시 본다
    Then 번호는 1과 2이다
    And 첫 줄의 Timestamp는 1700000000123이다

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-31 @unit @native
  Scenario Outline: 재시도 간격은 두 배로 늘어 3초에서 멈춘다
    Given 재시도 계산기
    When <events> 뒤에 다음 간격을 묻는다
    Then 간격은 <delay>밀리초이다

    Examples:
      | events                   | delay |
      | 실패 1번                 | 100   |
      | 실패 2번                 | 200   |
      | 실패 3번                 | 400   |
      | 실패 4번                 | 800   |
      | 실패 5번                 | 1600  |
      | 실패 6번                 | 3000  |
      | 실패 7번                 | 3000  |
      | 실패 5번, 성공, 실패 1번 | 100   |
```

## 5. `fault_barrier`

이 절은 FR-LDAP-15의 네 규칙을 확인합니다. 근거는 BR-41~44입니다. 시험은 후킹 함수 대신 호출 횟수를 세는 원래 함수와 판정 함수를 씁니다. 하드웨어 오류는 해당 코드로 올린 구조적 예외로 시험합니다.

```gherkin
Feature: 후킹 함수 안의 오류가 호출자를 죽이지 않는다

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-32 @unit @native
  Scenario Outline: 판정 전 오류는 원래 함수를 한 번 부른다
    Given 판정 전에 <fault>를 내는 본문
    When fault_barrier 안에서 실행한다
    Then 원래 함수 호출 수는 1이다
    And 돌려준 값은 원래 함수의 값이다
    And 잡은 횟수는 1 늘어난다

    Examples:
      | fault           |
      | C++ 예외        |
      | 코드 0xC0000005 |
      | 코드 0x80000002 |
      | 코드 0xC000008C |
      | 코드 0xC0000006 |
      | 코드 0xC000001D |
      | 코드 0xC0000096 |
      | 코드 0xC00000FD |
      | 코드 0xC0000094 |

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-33 @unit @native
  Scenario Outline: 판정 뒤 오류는 판정을 유지한다
    Given 판정이 <verdict>이고 기록 단계에서 <fault>를 내는 본문
    When fault_barrier 안에서 실행한다
    Then 돌려준 값은 그 판정의 결과이다
    And 원래 함수 호출 수는 <calls>이다

    Examples:
      | verdict | fault           | calls |
      | 차단    | C++ 예외        | 0     |
      | 차단    | 코드 0xC0000005 | 0     |
      | 허용    | C++ 예외        | 1     |

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-34 @unit @native
  Scenario Outline: 원래 함수의 예외는 그대로 통과한다
    Given <fault>를 내는 원래 함수
    When fault_barrier 안에서 실행한다
    Then 같은 예외가 호출자에게 전달된다
    And 원래 함수 호출 수는 1이다
    And 잡은 횟수는 늘어나지 않는다

    Examples:
      | fault           |
      | C++ 예외        |
      | 코드 0xC0000005 |

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-001/S-35 @unit @native
  Scenario: 하드웨어 오류가 아닌 특수 예외는 그대로 통과한다
    Given BR-42의 표에 없는 코드 0x000006BA를 내는 본문
    When fault_barrier 안에서 실행한다
    Then 같은 코드가 호출자에게 전달된다
    And 잡은 횟수는 늘어나지 않는다
```

## 6. 규칙 파일

이 절은 규칙 파일의 저장, 시작 때 고르기, 변경 처리를 확인합니다. 근거는 BR-51~62입니다. 임시 폴더의 파일을 쓰고, 파일 변경 알림은 Fake로 줍니다. 실제 파일 감시는 S-88입니다.

```gherkin
Feature: 규칙 파일이 없거나 깨져도 안전한 규칙으로 동작한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-36 @unit @csharp
  Scenario: 받은 그대로 저장하고 이전 파일을 .bak으로 남긴다
    Given 내용이 "old"인 규칙 파일
    When 들여쓰기와 "*"가 든 문서 바이트를 저장한다
    Then 규칙 파일의 바이트는 받은 바이트와 같다
    And .bak의 내용은 "old"이다
    And 임시 파일은 남지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-37 @unit @csharp
  Scenario: 저장이 실패하면 원래 파일이 남는다
    Given 내용이 "old"인 규칙 파일과 이름 바꾸기가 실패하는 파일 포트
    When 새 바이트를 저장한다
    Then 결과는 오류이다
    And 규칙 파일의 내용은 "old"이다
    And 임시 파일은 남지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-38 @unit @csharp
  Scenario Outline: 시작 때 규칙을 고른다
    Given 규칙 파일이 <file>이고 .bak이 <bak>이다
    When 에이전트가 시작 규칙을 고른다
    Then 쓰는 규칙은 <rules>이다
    And 상태 사유는 <reason>이다
    And 규칙 파일과 .bak의 바이트는 그대로이다

    Examples:
      | file                          | bak  | rules     | reason                                                         |
      | 정상                          | 없음 | 규칙 파일 | 없음                                                           |
      | 정상                          | 깨짐 | 규칙 파일 | 없음                                                           |
      | 없음                          | 정상 | 빈 규칙   | 없음                                                           |
      | 없음                          | 없음 | 빈 규칙   | 없음                                                           |
      | 문법 오류                     | 정상 | .bak      | LDAP rules file invalid: .bak 규칙으로 시작했습니다            |
      | 검증 실패                     | 정상 | .bak      | LDAP rules file invalid: .bak 규칙으로 시작했습니다            |
      | 읽기 실패                     | 정상 | .bak      | LDAP rules file invalid: .bak 규칙으로 시작했습니다            |
      | 후킹 문서 크기 초과           | 정상 | .bak      | LDAP rules file invalid: .bak 규칙으로 시작했습니다            |
      | 문법 오류                     | 깨짐 | 빈 규칙   | LDAP rules file invalid: 빈 규칙으로 시작했습니다              |
      | 문법 오류                     | 없음 | 빈 규칙   | LDAP rules file invalid: 빈 규칙으로 시작했습니다              |
      | 정상, 함수 위치를 구하지 못함 | 정상 | 없음      | LDAP rules not applied by hook: 함수 위치를 구하지 못했습니다  |
      | 문법 오류, 함수 위치를 구하지 못함 | 깨짐 | 없음 | LDAP rules not applied by hook: 함수 위치를 구하지 못했습니다  |
      | 없음, 함수 위치를 구하지 못함 | 없음 | 없음      | LDAP rules not applied by hook: 함수 위치를 구하지 못했습니다  |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-39 @unit @csharp
  Scenario: 빈 규칙은 재시작해도 해시가 같고 파일을 만들지 않는다
    Given 규칙 파일이 없는 폴더
    When 에이전트가 시작 규칙을 두 번 고른다
    Then 두 규칙 묶음 해시는 같다
    And 폴더에 규칙 파일이 생기지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-40 @unit @csharp
  Scenario Outline: 시작 때의 적용은 파일을 다시 쓰지 않는다
    Given updatedAt이 없는 <source>를 쓰게 되는 폴더
    When 에이전트가 시작 규칙을 고른다
    Then 규칙 파일과 .bak의 바이트와 수정 시각은 그대로이다
    And 정규화 문서의 updatedAt은 <source>의 수정 시각이다

    Examples:
      | source    |
      | 규칙 파일 |
      | .bak      |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-41 @unit @csharp
  Scenario: 깨진 파일이 고쳐지면 사유가 사라진다
    Given 사유 "LDAP rules file invalid: 빈 규칙으로 시작했습니다"가 있는 상태
    When 올바른 내용으로 고쳐진 파일을 처리한다
    Then 상태 사유 목록에 "LDAP rules file invalid:"로 시작하는 항목이 없다
    And 출처가 운영자 편집인 문서 쓰기가 한 번 일어난다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-42 @unit @csharp
  Scenario Outline: 알림을 모아 처리하고 같은 내용은 건너뛴다
    Given 마지막 처리 바이트가 "A"이고 Fake 시계가 있다
    When <events>
    Then 파일 처리 횟수는 <reads>번이다
    And 문서 쓰기 횟수는 <writes>번이다

    Examples:
      | events                                               | reads | writes |
      | 내용 "B"로 알림 3번을 100ms 간격으로 주고 500ms 지남 | 1     | 1      |
      | 내용 "B"로 알림 1번을 주고 499ms 지남                | 0     | 0      |
      | 내용 "A"로 알림 1번을 주고 500ms 지남                | 1     | 0      |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-43 @unit @csharp
  Scenario: 검증에 실패한 편집은 이전 규칙을 유지한다
    Given 적용 중인 문서A와 오류 2개가 나는 편집
    When 변경을 처리한다
    Then 문서 쓰기는 일어나지 않는다
    And 경고 로그에 오류 2개가 모두 있다
    And 규칙 파일은 편집한 내용 그대로이다
    And 함수 위치를 구하지 못하는 때에도 경고 로그에 오류 2개가 모두 있다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-44 @unit @csharp
  Scenario Outline: 실행 중 파일이 사라져도 이전 규칙을 유지한다
    Given 적용 중인 문서A
    When <event> 뒤 변경을 처리한다
    Then 문서 쓰기는 일어나지 않는다
    And 경고 로그가 하나 남는다

    Examples:
      | event               |
      | 규칙 파일 삭제      |
      | 규칙 파일 읽기 실패 |
```

## 7. 적용 보고와 되돌리기

이 절은 DLL의 보고를 받아 무엇을 해야 할지 판단하는 Core 코드를 확인합니다. 근거는 BR-17, BR-65~78입니다. "쓴다"는 Fake 쓰기 포트에 기록된 호출입니다. 특별히 적지 않으면 DLL은 연결돼 있고, `LdapRuleApplyTimeoutSec`은 10입니다.

```gherkin
Feature: 에이전트는 DLL이 실제로 적용했는지 확인하고 아니면 드러낸다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-45 @unit @csharp
  Scenario: 값이 모두 같은 보고는 확인이다
    Given 일련번호 7로 쓴 문서A, 규칙 수 3, 이전 적용 실패 사유 하나
    When 일련번호 7, h(문서A), h(규칙A), 규칙 수 3의 config_updated를 받는다
    Then 문서A는 마지막 적용 문서이다
    And 적용 이력 기록은 1번이다
    And 적용 실패 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-46 @unit @csharp
  Scenario Outline: 일련번호가 같은데 값이 다르면 fail이고 되돌리지 않는다
    Given 일련번호 7로 쓴 문서A
    When <field>만 다른 config_updated를 받는다
    Then 상태 사유는 "LDAP rules not applied by hook: 해시 불일치 (일련번호 7)"이다
    And 공유 메모리와 파일 쓰기는 일어나지 않는다
    And 문서A는 마지막 적용 문서가 아니다

    Examples:
      | field        |
      | DocumentHash |
      | RulesetHash  |
      | RuleCount    |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-47 @unit @csharp
  Scenario Outline: DLL이 거부하면 출처별로 처리한다
    Given 마지막 적용 문서가 <last>이고 출처가 <source>인 일련번호 8의 문서B
    When 일련번호 8, h(문서B), 이유 "bad"의 config_rejected를 받는다
    Then 상태 사유는 "LDAP rules not applied by hook: DLL이 거부함 (일련번호 8, 해시 h(문서B)): bad"이다
    And 규칙 파일 처리는 <file>이다
    And 공유 메모리 쓰기는 <memory>이다
    And 로그에 일련번호 8, h(문서B), "bad", 거부라는 구분이 있다

    Examples:
      | last  | source      | file          | memory                          |
      | 없음  | 시작        | 그대로        | 없음                            |
      | 문서A | 운영자 편집 | 그대로        | 문서A를 일련번호 9, 출처 되돌림 |
      | 문서A | 포털 배포   | .bak으로 복원 | 문서A를 일련번호 9, 출처 되돌림 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-48 @unit @csharp
  Scenario Outline: 보고가 없으면 같은 문서를 3번 다시 쓴 뒤 출처별로 처리한다
    Given 마지막 적용 문서가 <last>이고 출처가 <source>인 일련번호 8의 문서B
    When Fake 시계가 <elapsed>초 지난다
    Then 처음 쓰기 뒤의 공유 메모리 쓰기는 <memory>이다
    And 규칙 파일 처리는 <file>이다
    And 경고 사유는 <warn>이고 적용 실패 사유는 없다

    Examples:
      | last  | source      | elapsed | memory                                              | file          | warn                                      |
      | 문서A | 포털 배포   | 9       | 없음                                                | 없음          | 없음                                      |
      | 문서A | 포털 배포   | 10      | 문서B 일련번호 9                                     | 없음          | LDAP rule config not updated: waiting     |
      | 문서A | 포털 배포   | 39      | 문서B 일련번호 9, 10, 11                             | 없음          | LDAP rule config not updated: waiting     |
      | 문서A | 포털 배포   | 40      | 문서B 9, 10, 11과 문서A 일련번호 12(출처 되돌림)         | .bak으로 복원 | LDAP rule config not updated: no_response |
      | 문서A | 운영자 편집 | 40      | 문서B 9, 10, 11과 문서A 일련번호 12(출처 되돌림)         | 그대로        | LDAP rule config not updated: no_response |
      | 없음  | 시작        | 40      | 문서B 일련번호 9, 10, 11                             | 그대로        | LDAP rule config not updated: no_response |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-49 @unit @csharp
  Scenario Outline: DLL이 연결돼 있는 동안만 시간을 잰다
    Given 일련번호 8의 문서B를 쓴 시점의 연결 상태가 <start>이다
    When <events>
    Then 다시 쓰기 수는 <rewrites>이고 응답 없음은 <decided>이다

    Examples:
      | start | events                               | rewrites | decided |
      | 없음  | 1시간 지남                           | 0        | 없음    |
      | 없음  | 연결되고 9초 지남                    | 0        | 없음    |
      | 없음  | 연결되고 10초 지남                   | 1        | 없음    |
      | 없음  | 연결되고 40초 지남                   | 3        | 있음    |
      | 있음  | 9초 지나고 끊긴 뒤 1시간 지남        | 0        | 없음    |
      | 있음  | 9초 지나고 끊겼다 연결되고 9초 지남  | 0        | 없음    |
      | 있음  | 9초 지나고 끊겼다 연결되고 10초 지남 | 1        | 없음    |
      | 있음  | 9초 지나고 끊겼다 연결되고 40초 지남 | 3        | 있음    |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-50 @unit @csharp
  Scenario: 포털 배포인데 .bak이 없으면 파일을 두고 그 사실을 알린다
    Given 마지막 적용 문서 문서A, .bak이 없는 출처 포털 배포의 문서B
    When config_rejected를 받는다
    Then 규칙 파일은 그대로이다
    And 결과에 "파일을 되돌리지 못함"이 있다
    And 공유 메모리에는 문서A가 새 일련번호로 쓰인다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-51 @unit @csharp
  Scenario: 되돌릴 마지막 적용 문서가 없으면 공유 메모리를 그대로 둔다
    Given 서비스 시작 뒤 확인된 문서가 없고, 출처 운영자 편집의 문서B
    When config_rejected를 받는다
    Then 공유 메모리 쓰기는 일어나지 않는다
    And 결과에 "공유 메모리를 되돌리지 못함"이 있다
    And 상태 사유는 거부 문구이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-52 @unit @csharp
  Scenario: 새 문서가 대기 문서를 대체하고 옛 보고는 무시한다
    Given 일련번호 8의 문서B가 대기 중이고 이어서 일련번호 9의 문서C를 썼다
    When 일련번호 8의 config_updated를 받는다
    Then 대기 문서는 문서C이다
    And 상태 사유와 마지막 적용 문서는 바뀌지 않는다
    And 공유 메모리 쓰기는 더 일어나지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-53 @unit @csharp
  Scenario: 응답 없음 뒤 늦은 config_updated는 성공이 아니다
    Given 문서B가 일련번호 8~11로 응답 없음이 되어 문서A를 일련번호 12로 되돌렸다
    When 일련번호 8(또는 11)의 config_updated를 받는다
    Then 문서B는 마지막 적용 문서가 아니다
    And 공유 메모리에 문서A가 일련번호 13, 출처 되돌림으로 한 번 쓰인다
    And 경고 사유 "LDAP rule config not updated: no_response"는 그대로이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-98 @unit @csharp
  Scenario: 운영자의 새 문서가 대기 중이면 실패한 일련번호의 늦은 보고를 무시한다
    Given 문서B가 일련번호 8~11로 응답 없음이 되어 문서A를 일련번호 12로 되돌렸다
    And 출처 운영자 편집의 문서C를 일련번호 13으로 써서 대기 중이다
    When 일련번호 8(또는 11)의 config_updated를 받는다
    Then 공유 메모리 쓰기는 더 일어나지 않는다
    And 대기 문서는 일련번호 13의 문서C이다
    And 문서B는 마지막 적용 문서가 아니다
    And 경고 사유는 그대로이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-54 @unit @csharp
  Scenario Outline: 되돌린 문서가 적용되지 않아도 더 되돌리지 않는다
    Given 문서B가 거부되어 문서A를 일련번호 9, 출처 되돌림으로 썼다
    When <event>
    Then 처음 되돌림 뒤의 공유 메모리 쓰기는 <memory>이고 파일 쓰기는 더 일어나지 않는다
    And 상태는 fail이다

    Examples:
      | event                                 | memory                          |
      | Fake 시계가 40초 지난다               | 문서A의 다시 쓰기 10, 11, 12뿐   |
      | 일련번호 9의 config_rejected를 받는다 | 없음                            |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-55 @unit @csharp
  Scenario Outline: 되돌린 문서가 확인돼도 fail은 다음 새 문서까지 남는다
    Given 거부 사유가 있고 일련번호 9에 출처 <source>인 문서를 썼다
    When 일련번호 9의 일치하는 config_updated를 받는다
    Then 거부 사유는 <reason>이다

    Examples:
      | source      | reason |
      | 되돌림      | 그대로 |
      | 운영자 편집 | 없어짐 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-56 @unit @csharp
  Scenario: 되돌린 파일은 운영자 편집으로 다시 처리하지 않는다
    Given 포털 배포 되돌림으로 규칙 파일을 .bak 내용으로 복원했다
    When 그 파일의 변경 알림이 오고 500ms 지난다
    Then 문서 쓰기는 일어나지 않는다
    And 대기 문서는 바뀌지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-94 @unit @csharp
  Scenario Outline: 공유 메모리에 쓰지 못하면 상태 사유가 켜지고 다음 새 문서가 확인되면 사라진다
    Given 쓰기가 "객체 소유자가 허용되지 않습니다 (Global\PurplexLdapRules)"로 실패하는 Fake 쓰기 포트
    When <events>
    Then 적용 실패 사유는 <reason>이다

    Examples:
      | events                                                                                              | reason                                                                                              |
      | 출처 운영자 편집의 문서B를 쓴다                                                                     | LDAP rules not applied by hook: 객체 소유자가 허용되지 않습니다 (Global\PurplexLdapRules)           |
      | 출처 운영자 편집의 문서A가 대기 중일 때 문서B의 쓰기가 실패하고, 그 뒤 문서A가 확인된다 | LDAP rules not applied by hook: 객체 소유자가 허용되지 않습니다 (Global\PurplexLdapRules)           |
      | 출처 운영자 편집의 문서B를 쓰고, 쓰기가 회복된 뒤 출처 운영자 편집의 문서C를 써서 확인된다          | 없음                                                                                                |
      | 출처 운영자 편집의 문서B를 쓰고, 쓰기가 회복된 뒤 출처 되돌림의 문서A를 써서 확인된다               | LDAP rules not applied by hook: 객체 소유자가 허용되지 않습니다 (Global\PurplexLdapRules)           |
      | 거부 사유 "LDAP rules not applied by hook: 해시 불일치 (일련번호 7)"이 있고 출처 되돌림의 문서A를 쓴다 | LDAP rules not applied by hook: 해시 불일치 (일련번호 7)                                            |

  # 위치: purplex-rules-tests / 등급: unit
  @LDAP-001/S-91 @unit @native
  Scenario Outline: 규칙 결과는 updatedAt을 version과 같은 방식으로 돌려준다
    Given <input>
    When purplex_rules_result_updated_at을 부른다
    Then 결과는 <value>이다

    Examples:
      | input                                                     | value                  |
      | updatedAt이 2026-11-02T09:00:00Z인 문서의 정규화 결과      | "2026-11-02T09:00:00Z" |
      | updatedAt이 없는 문서를 기본 시각 1778371200으로 정규화한 결과 | 그 시각의 ISO 8601 글자 |
      | updatedAt이 없는 문서의 검증 결과                          | NULL                   |
      | 거부된 문서의 결과                                         | NULL                   |
      | NULL 결과 인자                                             | NULL                   |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-92 @unit @csharp
  Scenario Outline: 후킹 설정 문서는 규칙 묶음의 updatedAt을 이력에 넘긴다
    Given <file>이고 수정 시각이 2026-11-05T01:02:03Z인 규칙 파일
    When 실제 purplex-rules.dll로 후킹 설정 문서를 만든다
    Then 문서의 UpdatedAt은 <value>이다

    Examples:
      | file                                  | value                |
      | updatedAt이 2026-11-02T09:00:00Z인 문서 | 2026-11-02T09:00:00Z |
      | updatedAt이 없는 문서                  | 2026-11-05T01:02:03Z |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-57 @unit @csharp
  Scenario: 적용 이력은 새 항목이 앞이고 100개까지 남는다
    Given 항목 100개가 있는 rule-apply-history.json
    When 일련번호 101의 확인을 기록한다
    Then history의 개수는 100이다
    And history[0]의 sequence는 101이다
    And 항목의 키는 sequence, documentHash, rulesetHash, ruleCount, version, updatedAt, appliedAt이다
    And 임시 파일은 남지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-58 @unit @csharp
  Scenario Outline: 이력 파일 문제로 처리가 멈추지 않는다
    Given 이력 파일이 <state>이다
    When 일련번호 7의 확인을 기록한다
    Then 예외는 나지 않는다
    And 경고 로그가 하나 남는다
    And 파일 내용은 <result>이다

    Examples:
      | state                | result             |
      | 깨진 JSON            | 항목 1개인 새 이력 |
      | 쓰기가 실패하는 경로 | 바뀌지 않음        |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-59 @unit @csharp
  Scenario Outline: dllUpdated는 규칙 묶음 해시로 판단한다
    Given 현재 파일의 규칙 묶음 해시 <current>, 이력 맨 앞의 rulesetHash <applied>
    When 적용 여부를 묻는다
    Then 답은 <answer>이다

    Examples:
      | current | applied | answer |
      | h1      | h1      | true   |
      | h2      | h1      | false  |
      | h1      | 없음    | false  |
```

## 8. 이벤트 경로

이 절은 producer와 consumer를 확인합니다. 근거는 BR-79~93입니다. 전송 창구는 mock이고, 파이프 대신 줄을 직접 넣습니다.

```gherkin
Feature: 이벤트는 메모리 큐를 거쳐 전송 창구까지 흘러간다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-60 @unit @csharp
  Scenario: 이벤트가 순서대로 전송 창구에 도착한다
    Given mock 전송 창구와 줄 a, b, c
    When producer가 세 줄을 받고 consumer가 돈다
    Then 전송 창구가 받은 이벤트는 a, b, c 순서이다
    And 실패 수는 0이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-61 @unit @csharp
  Scenario Outline: 수신 버퍼가 차면 버리고 90% 아래에서 회복한다
    Given 용량 10인 수신 버퍼에 이벤트 10개가 있다
    When <event>
    Then 적재량은 <count>개이다
    And 실패 수는 <failed>이다
    And "Queue full"은 <state>이다

    Examples:
      | event                                 | count | failed | state |
      | 이벤트 하나를 더 받는다               | 10    | 1      | 켜짐  |
      | 이벤트 하나를 더 받고 하나를 꺼낸다   | 9     | 1      | 켜짐  |
      | 이벤트 하나를 더 받고 둘을 꺼낸다     | 8     | 1      | 꺼짐  |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-62 @unit @csharp
  Scenario: 메모리 큐가 차면 가장 오래된 이벤트를 버린다
    Given 용량 2인 메모리 큐에 a, b가 있다
    When c를 넣는다
    Then 넣는 쪽은 기다리지 않는다
    And 큐의 내용은 b, c이다
    And 버린 수는 1이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-63 @unit @csharp
  Scenario Outline: 전송이 실패해도 다음 이벤트로 넘어간다
    Given 첫 이벤트에서 <failure> mock 전송 창구와 LDAP 이벤트 a, b
    When consumer가 돈다
    Then 전송 창구는 a와 b를 모두 받는다
    And 실패 수는 <failed>이고 LDAP 쓰기 대기열의 이벤트는 <queued>개다

    Examples:
      | failure                         | failed | queued |
      | 보낼 수 없음을 돌려주는         | 1      | 0      |
      | 다시 보낼 수 있음을 돌려주는    | 0      | 1      |
      | 예외를 던지는                   | 0      | 1      |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-90 @unit @csharp
  Scenario: 종료 요청을 받으면 consumer는 남은 이벤트를 기다리지 않는다
    Given 메모리 큐에 a, b, c가 있고 a를 넘기는 중에 멈춘 mock 전송 창구
    When 종료를 요청하고 전송 창구를 풀어 준다
    Then consumer는 끝난다
    And 전송 창구가 받은 이벤트는 a뿐이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-64 @unit @csharp
  Scenario Outline: 정규화는 번호와 판정 값을 맞춘다
    Given Operation이 <operation>이고 Action이 <action>인 이벤트, AgentId "agent-1"
    When 정규화한다
    Then 이벤트 번호는 <number>이다
    And 판정 값은 <verdict>이다
    And AgentId는 "agent-1"이다

    Examples:
      | operation          | action  | number | verdict |
      | protection_added   | Allowed | 257    | allow   |
      | protection_removed | Allowed | 258    | allow   |
      | add                | Allowed | 259    | allow   |
      | delete             | Blocked | 260    | block   |
      | modify             | Allowed | 261    | allow   |
      | modifydn           | Blocked | 262    | block   |
      | search             | Blocked | 263    | block   |
      | compare            | Allowed | 264    | allow   |
      | extended           | Blocked | 265    | block   |
      | config_updated     | Allowed | 266    | allow   |
      | config_rejected    | Allowed | 267    | allow   |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-65 @unit @csharp
  Scenario Outline: 초당 처리량을 넘으면 실패로 센다
    Given MaxEventsPerSecond가 <limit>이고 Fake 시계가 있다
    When 같은 1초 창에 일반 이벤트 <count>개를 처리하고 <next>
    Then 통과 수는 <passed>이고 실패 수는 <failed>이다

    Examples:
      | limit | count | next                               | passed | failed |
      | 0     | 100   | 멈춘다                             | 100    | 0      |
      | 2     | 3     | 멈춘다                             | 2      | 1      |
      | 2     | 2     | 1초 지나 이벤트 하나를 더 처리한다 | 3      | 0      |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-66 @unit @csharp
  Scenario Outline: 관리 이벤트는 수신 버퍼와 처리량 제한을 건너뛴다
    Given <condition>
    When config_updated를 받는다
    Then 적용 보고 처리가 한 번 일어난다
    And 실패 수는 늘어나지 않는다

    Examples:
      | condition                               |
      | 수신 버퍼가 가득 찼다                   |
      | MaxEventsPerSecond가 1이고 이미 다 썼다 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-67 @unit @csharp
  Scenario: 관리 버퍼의 상한을 넘으면 버리고 오류 로그를 남긴다
    Given 관리 이벤트 1,024개가 있는 관리 버퍼
    When 관리 이벤트 하나를 더 받는다
    Then 실패 수는 1이다
    And 오류 로그가 하나 남는다
    And 관리 버퍼의 개수는 1,024이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-68 @unit @csharp
  Scenario Outline: 보호 시작과 해제 이벤트에 상태를 첨부한다
    Given 규칙 수 3, 가동 120초, 처리 수 10, 차단 수 2인 상태
    When <operation>을 처리한다
    Then 전송 창구가 받은 이벤트의 상태 첨부는 규칙 수 3, 가동 120초, 처리 수 10, 차단 수 2이다

    Examples:
      | operation          |
      | protection_added   |
      | protection_removed |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-69 @unit @csharp
  Scenario Outline: 판정에 쓴 규칙이 최근 문서가 아니면 경고만 남긴다
    Given 최근 쓴 규칙 묶음 해시가 h1, h2, h3, h4 순서이다
    When RulesetHash가 <hash>인 이벤트를 <times>번 <gap> 간격으로 처리한다
    Then 경고 수는 <warnings>이다
    And 이벤트는 모두 전송 창구까지 간다
    And 경고에 Filter와 Dn의 값은 없다

    Examples:
      | hash  | times | gap  | warnings |
      | h4    | 1     | 0초  | 0        |
      | h2    | 1     | 0초  | 0        |
      | h1    | 1     | 0초  | 1        |
      | 빈 값 | 1     | 0초  | 0        |
      | h1    | 2     | 59초 | 1        |
      | h1    | 2     | 60초 | 2        |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-70 @unit @csharp
  Scenario Outline: 최근 이벤트를 모아서 쓴다
    Given 빈 recent-events.jsonl과 Fake 시계
    When <events>
    Then 파일의 줄 수는 <lines>이다
    And 쓴 줄의 키는 timestamp, operation, sourceIp, user, action, dn, filter, matchedRuleName이다

    Examples:
      | events                          | lines |
      | 이벤트 49개를 받는다            | 0     |
      | 이벤트 50개를 받는다            | 50    |
      | 이벤트 1개를 받고 1초 지난다    | 1     |
      | 이벤트 1개를 받고 정상 종료한다 | 1     |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-71 @unit @csharp
  Scenario Outline: 최근 이벤트 파일은 회전하고 실패해도 흐름을 막지 않는다
    Given <state>
    When 이벤트 50개를 받는다
    Then <result>
    And 전송 창구는 이벤트 50개를 받는다

    Examples:
      | state                | result                                             |
      | 2,000줄이 있는 파일  | 파일의 줄 수는 1,000이고 마지막 줄이 새 이벤트이다 |
      | 쓰기가 실패하는 경로 | 경고 로그가 하나 남는다                            |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-72 @unit @csharp
  Scenario Outline: 설정 키의 기본값
    Given <key>가 없는 설정
    When 설정을 읽는다
    Then 값은 <value>이다

    Examples:
      | key                      | value  |
      | PipeEventBufferCapacity  | 8192   |
      | MaxQueueItems            | 100000 |
      | MaxEventsPerSecond       | 0      |
      | NativeEventQueueMaxLines | 65536  |
      | RuleCheckIntervalSec     | 1      |
      | LdapRuleApplyTimeoutSec  | 10     |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-73 @unit @csharp
  Scenario Outline: 범위 밖 값은 정해진 문구로 거부한다
    Given <key>가 <value>인 설정
    When 설정을 읽는다
    Then 오류는 "설정 오류: Agent:<key> 값 '<value>'이(가) 올바르지 않습니다 (허용: <allowed>)"이다

    Examples:
      | key                      | value | allowed       |
      | PipeEventBufferCapacity  | 0     | 1 이상의 정수 |
      | MaxQueueItems            | 0     | 1 이상의 정수 |
      | MaxEventsPerSecond       | -1    | 0 이상의 정수 |
      | NativeEventQueueMaxLines | 0     | 1 이상의 정수 |
      | RuleCheckIntervalSec     | 0     | 1 이상의 정수 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-001/S-74 @unit @csharp
  Scenario Outline: 보고 대기 시간은 확인 주기보다 커야 한다
    Given RuleCheckIntervalSec이 <interval>이고 LdapRuleApplyTimeoutSec이 <value>인 설정
    When 설정을 읽는다
    Then 결과는 <result>이다
    And 오류 줄 수는 <errors>이다

    Examples:
      | interval | value | result                                                                                                                      | errors |
      | 5        | 6     | 성공                                                                                                                        | 0      |
      | 5        | 5     | 오류 "설정 오류: Agent:LdapRuleApplyTimeoutSec 값 '5'이(가) 올바르지 않습니다 (허용: RuleCheckIntervalSec(5)보다 큰 정수)"   | 1      |
      | 5        | -1    | 오류 "설정 오류: Agent:LdapRuleApplyTimeoutSec 값 '-1'이(가) 올바르지 않습니다 (허용: RuleCheckIntervalSec(5)보다 큰 정수)"   | 1      |
      | 5        | abc   | 오류 "설정 오류: Agent:LdapRuleApplyTimeoutSec 값 'abc'이(가) 올바르지 않습니다 (허용: RuleCheckIntervalSec보다 큰 정수)"    | 1      |
      | 10       | abc   | 오류 "설정 오류: Agent:LdapRuleApplyTimeoutSec 값 'abc'이(가) 올바르지 않습니다 (허용: RuleCheckIntervalSec보다 큰 정수)"    | 1      |
```

## 9. 파이프 재시도와 프로젝트 배치

이 절은 파이프 서버의 재시도, LDAP 운영 프로필의 이름, 코드 배치를 unit 등급으로 확인합니다. 근거는 BR-15, BR-47, BR-94~97입니다.

```gherkin
Feature: 2a의 구성 요소는 호스트를 바꾸지 않고 준비된다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @LDAP-001/S-75 @unit @csharp
  Scenario Outline: 파이프 만들기가 실패하면 10초마다 계속 다시 시도한다
    Given 3번 실패한 뒤 성공하는 Fake 파이프 포트와 Fake 시계
    When 파이프 서버를 시작하고 시계를 <elapsed>초 옮긴다
    Then 시도 횟수는 <tries>번이다
    And 서버 상태는 <state>이다

    Examples:
      | elapsed | tries | state       |
      | 29      | 3     | 재시도 대기 |
      | 30      | 4     | 연결 대기   |

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @LDAP-001/S-95 @unit @csharp
  Scenario Outline: 접근 거부로 파이프를 만들지 못해도 서버는 멈추지 않고 10초마다 다시 시도한다
    Given 접근 거부로 3번 실패한 뒤 성공하는 Fake 파이프 포트와 Fake 시계
    When 파이프 서버를 시작하고 시계를 <elapsed>초 옮긴다
    Then 시도 횟수는 <tries>번이다
    And 서버 상태는 <state>이다

    Examples:
      | elapsed | tries | state       |
      | 29      | 3     | 재시도 대기 |
      | 30      | 4     | 연결 대기   |

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @LDAP-001/S-93 @unit @csharp
  Scenario Outline: LDAP 운영 프로필의 이름은 정해진 값과 글자까지 같다
    Given LDAP 운영 프로필
    When <object>의 이름을 읽는다
    Then 이름은 글자까지 <name>이다

    Examples:
      | object        | name                          |
      | 공유 메모리   | Global\PurplexLdapRules       |
      | 변경 알림     | Global\PurplexLdapRulesChanged |
      | 이벤트 파이프 | \\.\pipe\PurplexLdapEvents    |

  # 위치: Purplex.Agent.Architecture.Tests / 등급: unit
  @LDAP-001/S-76 @unit @csharp
  Scenario: 새 프로젝트가 의존 방향을 지킨다
    Given 솔루션의 프로젝트 참조와 어셈블리
    When 아키텍처 테스트 A1~A12를 돌린다
    Then Purplex.Agent.Communication은 Core만 참조한다
    And Core는 Communication과 Infrastructure를 참조하지 않는다
    And P/Invoke 선언은 NativeMethods 타입에만 있다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-001/S-77 @unit @csharp
  Scenario: 호스트 시작은 공유 메모리와 파이프를 만들지 않는다
    Given 기본 호스트 조립과, Fake 함수 위치 포트·mock 전송 창구를 넘긴 구성 요소 등록 함수
    When 기본 호스트를 시작했다가 멈추고 등록 함수의 컨테이너를 만든다
    Then 기본 호스트의 공유 메모리와 파이프 포트 만들기 호출은 0번이다
    And 컨테이너에서 규칙 적용, 적용 추적, 이벤트 경로의 구성 요소를 꺼낼 수 있다
```

## 10. 실제 Windows 자원 (integration)

이 절은 실제 공유 메모리, 변경 알림, named pipe, OS 계정 조회, 파일 시스템 감시와의 연동만 시험합니다. 판단 로직은 위의 unit 시나리오가 맡습니다. PRD 9.1절의 동시성 항목은 S-78, S-80, S-81입니다. 테스트 위치는 모두 `purplex-agent/tests/Purplex.Agent.Integration.Tests/`이고, 값은 BR-98의 설정 키에서 읽습니다. 읽는 쪽은 BR-10의 절차를 테스트 안에서 그대로 따릅니다.

```gherkin
Feature: 어댑터가 실제 Windows 자원과 바르게 연동한다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-78 @integration @csharp
  Scenario: 변경 알림을 켜면 1초 안에 새 문서가 보인다
    Given 시험 프로필의 실제 공유 메모리·변경 알림과, 알림을 10초까지 기다리는 읽는 스레드
    When 문서A를 쓴다
    Then 읽는 스레드는 1초 안에 문서A를 얻는다
    And 일련번호는 1이다
    And 알림을 다시 기다리면 시간 초과가 난다(자동 리셋)

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-79 @integration @csharp
  Scenario: 알림을 놓쳐도 확인 주기 안에 새 문서가 보인다
    Given 알림을 기다리지 않고 1초마다 일련번호만 보는 읽는 스레드
    When 문서A를 쓴다
    Then 읽는 스레드는 2초 안에 문서A를 얻는다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-80 @integration @csharp
  Scenario: 실제 매핑에서 쓰기와 읽기가 겹쳐도 찢어진 문서가 없다
    Given 시험 프로필의 실제 공유 메모리와 크기가 다른 문서 두 개
    When 쓰는 스레드가 5초 동안 번갈아 쓰고 다른 핸들로 연 읽는 스레드가 계속 읽는다
    Then 읽은 문서는 언제나 두 문서 중 하나와 바이트가 같고 해시가 맞다
    And 거부 결과는 0번이다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-81 @integration @csharp
  Scenario: 쓰는 쪽이 다시 시작해도 객체와 일련번호가 유지된다
    Given 시험 프로필로 일련번호 5까지 쓴 공유 메모리와 그것을 연 읽는 쪽 핸들
    When 쓰는 쪽 핸들을 모두 닫고 새 어댑터로 다시 열어 문서B를 쓴다
    Then 읽는 쪽은 같은 핸들로 일련번호 6의 문서B를 얻는다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-82 @integration @csharp
  Scenario Outline: 운영 프로필의 객체는 SYSTEM만 쓸 수 있다
    Given 운영 프로필 권한으로 만든 시험 이름의 <object>
    When 현재 계정이 새 핸들로 열기를 시도하고 DACL을 읽는다
    Then 열기는 접근 거부이다
    And DACL은 상속이 끊겨 있고 ACE는 SYSTEM 전체 권한 하나이다
    And DACL은 NULL이 아니다

    Examples:
      | object      |
      | 공유 메모리 |
      | 변경 알림   |

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-83 @integration @csharp
  Scenario Outline: 먼저 있던 객체가 프로필과 다르면 쓰지 않는다
    Given 시험이 <state>로 미리 만든 객체와, 그 이름을 쓰는 어댑터
    When 어댑터가 같은 이름으로 열고 문서A를 쓴다
    Then 오류는 "<error>"이다
    And 먼저 있던 객체의 내용은 바뀌지 않는다

    Examples:
      | state                                 | error                                        |
      | 허용 소유자에서 현재 계정을 뺀 프로필 | 객체 소유자가 허용되지 않습니다 (<이름>)     |
      | 모두에게 쓰기를 허용한 DACL           | 객체 권한이 기대와 다릅니다 (<이름>)         |
      | NULL DACL                             | 객체 권한이 기대와 다릅니다 (<이름>)         |
      | 4,096바이트 크기                      | 공유 메모리 크기가 작습니다 (<이름>)         |
      | 식별자가 다른 머리말                  | 공유 메모리 형식이 다릅니다 (<이름>)         |
      | 같은 이름의 이벤트 객체               | 객체를 열지 못했습니다 (<이름>, 오류 <코드>) |

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-84 @integration @csharp
  Scenario: 실제 파이프로 줄을 받는다
    Given 시험 프로필로 연 이벤트 파이프 서버
    When 클라이언트가 contracts/ldap-event/search-blocked.jsonl을 두 번의 쓰기로 나눠 보낸다
    Then 서버는 줄 하나를 받는다
    And 받은 바이트는 예시 파일과 같다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-85 @integration @csharp
  Scenario: 연결이 끊기면 새 클라이언트를 받는다
    Given 클라이언트가 연결돼 줄 하나를 보낸 파이프 서버
    When 클라이언트를 닫고 새 클라이언트가 줄 하나를 보낸다
    Then 서버는 줄 둘을 받는다
    And 연결 상태 변화는 연결, 끊김, 연결 순서이다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-86 @integration @csharp
  Scenario Outline: 파이프의 권한을 확인한다
    Given <profile>의 파이프 서버를 만든다
    When <action>
    Then <result>

    Examples:
      | profile                               | action                     | result                                                      |
      | 운영 프로필 권한                      | 현재 계정이 클라이언트로 연다 | 접근 거부이고 ACE는 SYSTEM 하나이다                      |
      | 허용 소유자에서 현재 계정을 뺀 프로필 | 만들기 결과를 본다         | 핸들을 닫고 오류 "객체 소유자가 허용되지 않습니다 (<이름>)" |

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-96 @integration @csharp
  Scenario Outline: 먼저 있던 파이프가 프로필과 다르면 그 인스턴스로 받지 않고 재시도 상태로 남는다
    Given 시험이 인스턴스를 2개까지 허용해 <pipe>로 먼저 만들고 연결을 기다리게 둔 파이프와, <profile>의 어댑터
    When 같은 이름으로 이벤트 파이프 서버를 시작하고 클라이언트가 줄 하나를 보낸다
    Then 어댑터의 만들기는 오류 "<error>" 또는 접근 거부로 실패한다
    And 서버 상태는 재시도 대기이다
    And 서버가 받은 줄은 0개이다

    Examples:
      | pipe                        | profile                               | error                                    |
      | 현재 계정 소유              | 허용 소유자에서 현재 계정을 뺀 프로필 | 객체 소유자가 허용되지 않습니다 (<이름>) |
      | 모두에게 쓰기를 허용한 DACL | 시험 프로필                           | 객체 권한이 기대와 다릅니다 (<이름>)     |

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-97 @integration @csharp
  Scenario: 옛 클라이언트가 연결을 쥐고 있어도 접근 거부 없이 파이프를 다시 만든다
    Given 시험 프로필의 파이프 서버에 클라이언트가 연결돼 있고, 클라이언트를 열어 둔 채 서버만 멈췄다
    When 같은 이름으로 새 서버를 시작하고, 옛 클라이언트를 닫은 뒤 새 클라이언트가 줄 하나를 보낸다
    Then 옛 클라이언트가 열려 있는 동안의 만들기는 성공한다
    And 그동안 새 서버의 상태는 연결 대기이다
    And 옛 클라이언트를 닫은 뒤 15초 안에 새 서버는 새 클라이언트의 줄 하나를 받는다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-87 @integration @csharp
  Scenario Outline: OS로 이름을 SID로 바꾼다
    Given 이름 <name>
    When SID 조회 어댑터로 표를 만든다
    Then 표의 값은 <sid>이다

    Examples:
      | name                         | sid          |
      | 설정 값 accounts.adminsName  | S-1-5-32-544 |
      | 설정 값 accounts.systemName  | S-1-5-18     |
      | BA                           | S-1-5-32-544 |
      | SY                           | S-1-5-18     |
      | 설정 값 accounts.missingName | 표에 없음    |

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-001/S-88 @integration @csharp
  Scenario Outline: 실제 파일 감시가 변경을 알린다
    Given 임시 폴더의 ldap-rules.json을 감시한다
    When <change>
    Then 5초 안에 변경 알림을 받는다

    Examples:
      | change                                       |
      | 파일 내용을 고쳐 쓴다                        |
      | 다른 이름의 파일을 만들고 이름을 바꿔 덮는다 |
      | 파일을 지운다                                |

  @LDAP-001/S-100 @unit @csharp
  Scenario: 수신 버퍼가 가득 차면 경고 로그를 한 번만 남긴다
    Given 용량이 2인 LDAP 수신 버퍼
    When 일반 이벤트 4개를 차례로 넣는다
    Then 경고 로그 "이벤트 수신 버퍼가 가득 차 새 이벤트를 버립니다 (상한 2개)"가 한 번만 남는다
    And 서비스가 조립한 LDAP 수신 버퍼도 가득 차면 같은 경고를 남긴다

  @LDAP-001/S-101 @unit @csharp
  Scenario: 가득 참이 풀리면 버린 수와 함께 정보 로그를 한 번 남긴다
    Given 용량이 2이고 이벤트 2개를 버려 가득 찬 LDAP 수신 버퍼
    When 가득 참이 꺼질 때까지 이벤트를 꺼낸다
    Then 정보 로그 "이벤트 수신 버퍼가 다시 이벤트를 받습니다 (가득 찬 동안 버린 이벤트 2개)"가 한 번만 남는다

  @LDAP-001/S-102 @unit @csharp
  Scenario: 가득 참이 풀린 뒤 다시 가득 차면 경고 로그를 다시 남긴다
    Given 가득 찼다가 다시 이벤트를 받게 된 용량 2의 LDAP 수신 버퍼
    When 다시 용량을 넘게 이벤트를 넣는다
    Then 경고 로그가 한 번 더 남아 모두 두 줄이 된다
```
