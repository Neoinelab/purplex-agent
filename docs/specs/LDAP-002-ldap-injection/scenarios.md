# LDAP-002 시나리오

이 문서는 함수 주소 확보와 LSASS 주입의 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있고, 이 문서는 그 규칙의 입력과 기대 결과를 보여 줍니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나(`@unit` / `@feature` / `@integration` / `@manual`), 언어(`@csharp`)를 적습니다. When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다. 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳과 등급입니다.

- `@unit`과 `@feature`는 unit 등급이고 빌드 단계에서 돕니다. `@integration`은 `tools/run-integration-tests.ps1`로만 돕니다. `@manual`은 사람이 2c의 테스트 DC에서 실행합니다.
- 자동 시험은 LSASS를 열지 않고 주입하지 않습니다(BR-4, BR-72). 주입의 순서와 재시도는 Fake 포트로만 시험합니다.
- C#·C++ 형식이 바뀌지 않으므로 `@contract`가 없습니다. functional 등급은 지금 구현하지 않으므로 `@functional`도 없습니다.

표기 약속입니다.

- "시험 PE"는 시험이 만든 작은 64비트 PE 바이트입니다. export 표, 이미지 크기, 실행 가능 섹션을 시험이 정합니다.
- "Fake 심볼 포트"는 이름을 받아 정해 둔 위치를 돌려주고, 받은 이름을 기록합니다.
- "Fake 주입 포트"는 주입 포트(3절 BR-34)의 일을 대신하고, 불린 순서를 기록합니다. 지정한 단계에서 지정한 오류 코드로 실패할 수 있습니다.
- "Fake 표시 파일"은 표시 파일을 대신하는 메모리 값입니다. 읽기·쓰기·지우기를 실패시킬 수 있습니다.
- "Fake 시계"는 테스트가 시간을 직접 옮기는 `TimeProvider`입니다.
- "시작 조건 충족"은 BR-1의 세 조건이 모두 참인 상태입니다.
- `P`는 `C:\ProgramData\PurpleXAgent\ldap-start-marker.json`입니다.
- `사유:`로 시작하는 값은 `DLL not injected into LSASS: ` 뒤의 글자입니다.

시나리오를 검증 수준별로 나누면 아래와 같습니다.

| 수준 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @csharp` | unit | 65 | S-01, S-03~S-17, S-21~S-29, S-32, S-33, S-35~S-42, S-44~S-54, S-56~S-59, S-62~S-71, S-78, S-80~S-83 |
| `@feature @csharp` | unit | 6 | S-02, S-43, S-55, S-60, S-61, S-79 |
| `@integration @csharp` | integration | 7 | S-18~S-20, S-30, S-31, S-34, S-84 |
| `@manual @csharp` | 등급 밖(2c) | 7 | S-72~S-77, S-85 |
| 합계 | | 85 | |

## 1. 안전 잠금

이 절은 개발 PC와 자동 시험에서 주입이 일어나지 않는지 확인합니다. 근거는 BR-1~4입니다.

```gherkin
Feature: 에이전트는 허락된 환경에서만 LDAP 보호를 시작한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-01 @unit @csharp
  Scenario Outline: 서비스 모드와 보호 모드와 계정이 모두 맞을 때만 시작한다
    Given 서비스 모드 <service>, ProtectionMode <mode>, 계정 <account>
    When 시작 여부를 판단한다
    Then 결과는 <result>이다
    And 정보 로그는 "<log>"이다

    Examples:
      | service | mode | account         | result    | log                                                                 |
      | 예      | Both | SYSTEM          | 시작      | 없음                                                                |
      | 예      | Ldap | SYSTEM          | 시작      | 없음                                                                |
      | 아니요  | Both | SYSTEM          | 시작 안 함 | 서비스로 실행되지 않아 LDAP 보호를 시작하지 않습니다                |
      | 예      | Rpc  | SYSTEM          | 시작 안 함 | 보호 모드가 Rpc여서 LDAP 보호를 시작하지 않습니다                   |
      | 예      | Both | NETWORK SERVICE | 시작 안 함 | SYSTEM 계정이 아니어서 LDAP 보호를 시작하지 않습니다 (계정 NETWORK SERVICE) |
      | 아니요  | Rpc  | NETWORK SERVICE | 시작 안 함 | 서비스로 실행되지 않아 LDAP 보호를 시작하지 않습니다                |

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-002/S-02 @feature @csharp
  Scenario: 서비스 모드가 아닌 호스트는 전역 객체도 파일도 건드리지 않는다
    Given 서비스 모드가 아닌 실행 환경과 호출을 세는 Fake 포트들
    When 호스트를 시작했다가 멈춘다
    Then 공유 메모리, 파이프, 제거 신호, 심볼, 주입 포트의 호출 수는 모두 0이다
    And 규칙 파일을 읽지 않는다

  # 위치: Purplex.Agent.Injection.Tests / 등급: unit
  @LDAP-002/S-03 @unit @csharp
  Scenario: 실제 주입 어댑터는 서비스가 아닌 프로세스에서 거부한다
    Given 테스트 프로세스(서비스가 아님)와 실제 주입 어댑터
    When 대상 열기를 부른다
    Then 결과는 실패이고 이유는 "서비스로 실행되지 않아 주입하지 않습니다"이다
    And 어떤 프로세스도 열리지 않는다

  # 위치: Purplex.Agent.Architecture.Tests / 등급: unit
  @LDAP-002/S-04 @unit @csharp
  Scenario: LSASS 이름은 제품 코드의 운영 조립 한 곳에만 있다
    Given purplex-agent/src의 C# 소스 파일 전부
    When 프로세스 이름 상수 "lsass" 또는 "lsass.exe"를 대소문자 무시로 찾는다
    Then 나오는 파일은 운영 조립 파일 하나뿐이다
    And 상태 사유에 들어 있는 LSASS 글자와 주석은 이 이름 상수 검사에서 제외한다
```

## 2. 함수 위치 계산

이 절은 export와 심볼에서 위치를 구하는 순서, 실패 때의 동작, 값 확인을 시험합니다. 근거는 BR-5~12입니다.

```gherkin
Feature: 에이전트는 ntdsai.dll에서 함수 위치를 구하고 불확실하면 쓰지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-05 @unit @csharp
  Scenario: 모든 함수가 export에 있으면 심볼을 쓰지 않는다
    Given 14개 키가 모두 export에 있는 시험 PE와 Fake 심볼 포트
    When 함수 위치를 계산한다
    Then 16개 값을 돌려준다
    And Fake 심볼 포트의 세션을 열지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-06 @unit @csharp
  Scenario: export에 없는 키만 심볼로 찾는다
    Given addRequest만 export에 없는 시험 PE와 addRequest를 아는 Fake 심볼 포트
    When 함수 위치를 계산한다
    Then Fake 심볼 포트가 받은 이름은 addRequest의 후보뿐이다
    And 16개 값을 돌려준다
    And 로그에 "export 13개, 심볼 1개"가 있다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-07 @unit @csharp
  Scenario Outline: 키가 하나라도 빠지면 함수 위치를 돌려주지 않는다
    Given 시험 PE와 Fake 심볼 포트에서 <missing>을 찾을 수 없다
    When 함수 위치를 계산한다
    Then 결과는 null이다
    And 오류 로그는 "<log>"이다

    Examples:
      | missing                    | log                                                                |
      | init                       | 함수 위치를 찾지 못했습니다: init                                  |
      | addRequest, searchRequest  | 함수 위치를 찾지 못했습니다: addRequest, searchRequest, searchRequestVersion |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-08 @unit @csharp
  Scenario Outline: 찾은 후보로 버전 표시를 정한다
    Given <key>의 <candidate> 후보만 찾을 수 있다
    When 함수 위치를 계산한다
    Then <versionKey>는 <version>이다

    Examples:
      | key             | candidate                    | versionKey             | version |
      | searchRequest   | _SEARCH_LOGGING이 없는 이름  | searchRequestVersion   | 1       |
      | searchRequest   | _SEARCH_LOGGING이 있는 이름  | searchRequestVersion   | 2       |
      | extendedRequest | PEAPEAUControls_가 있는 이름 | extendedRequestVersion | 5       |
      | extendedRequest | PEAPEAUControls_가 없는 이름 | extendedRequestVersion | 4       |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-09 @unit @csharp
  Scenario Outline: 후보 둘이 서로 다른 위치이면 불확실하다
    Given <key>의 두 후보가 위치 <first>와 <second>로 찾아진다
    When 함수 위치를 계산한다
    Then 결과는 <result>이다

    Examples:
      | key                        | first | second | result                             |
      | searchRequest              | 256   | 512    | null, 찾지 못한 키에 searchRequest |
      | getUserSIDFromCurrentToken | 256   | 256    | 16개 값, 그 키는 256               |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-10 @unit @csharp
  Scenario Outline: 범위와 섹션을 벗어난 위치는 쓰지 않는다
    Given 이미지 크기 1000, 실행 가능 섹션 100~500인 시험 PE의 init 위치가 <value>이다
    When 함수 위치를 계산한다
    Then 결과는 <result>이다

    Examples:
      | value      | result              |
      | 0          | null                |
      | 1000       | null                |
      | 4294967296 | null                |
      | 600        | null                |
      | 200        | 16개 값, init은 200 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-11 @unit @csharp
  Scenario: 시험 PE의 export 표를 읽는다
    Given export 이름 3개와 위치 3개를 넣은 시험 PE
    When export 표를 해석한다
    Then 이름마다 정해 둔 위치를 돌려준다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-12 @unit @csharp
  Scenario Outline: 읽지 못하는 PE는 찾지 못한 것으로 둔다
    Given <input>
    When export 표를 해석한다
    Then 찾은 이름은 없다

    Examples:
      | input                        |
      | 32비트 PE                    |
      | 잘린 파일                    |
      | PE 머리말 식별자가 틀린 파일 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-13 @unit @csharp
  Scenario Outline: ntdsai.dll을 읽지 못하면 함수 위치를 돌려주지 않는다
    Given ntdsai.dll 읽기 포트가 <failure>이다
    When 함수 위치를 계산한다
    Then 결과는 null이다
    And 오류 로그 첫 줄은 "ntdsai.dll을 읽지 못했습니다 (<경로>): <이유>"이다
    And 다음 오류 로그는 16개 키를 모두 나열한다

    Examples:
      | failure   |
      | 파일 없음 |
      | 접근 거부 |
```

## 3. 한 번 계산과 심볼 설정

이 절은 결과가 실행 동안 바뀌지 않는지, 심볼 설정과 파일 찾기를 확인합니다. 근거는 BR-13~21입니다.

```gherkin
Feature: 심볼 조회는 한 번만 하고 정해진 파일만 쓴다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-14 @unit @csharp
  Scenario Outline: 첫 결과를 서비스가 끝날 때까지 돌려준다
    Given 호출할 때마다 결과가 <first>, <second>로 바뀌는 계산
    When 함수 위치 포트를 세 번 부른다
    Then 세 호출의 결과는 모두 <first>이다
    And 계산은 한 번만 일어난다

    Examples:
      | first | second |
      | 성공  | 실패   |
      | 실패  | 성공   |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-15 @unit @csharp
  Scenario Outline: SymbolSearchPath 값을 그대로 쓴다
    Given 설정 Agent:SymbolSearchPath가 <input>이다
    When 설정을 읽어 함수 위치를 계산한다
    Then <result>

    Examples:
      | input    | result                                                                                                     |
      | 없음     | Fake 심볼 포트가 받은 경로는 srv*C:\Symbols*https://msdl.microsoft.com/download/symbols이다                |
      | srv*D:\S | Fake 심볼 포트가 받은 경로는 srv*D:\S이다                                                                  |
      | "   "    | 오류는 설정 오류: Agent:SymbolSearchPath 값 '   '이(가) 올바르지 않습니다 (허용: 비어 있지 않은 심볼 경로)이다 |

  # 위치: Purplex.Agent.Injection.Tests / 등급: unit
  @LDAP-002/S-16 @unit @csharp
  Scenario: symsrv.dll이 없으면 심볼 세션을 열지 않는다
    Given symsrv.dll이 없는 폴더를 가리킨 심볼 어댑터
    When 이름 하나를 찾는다
    Then 찾지 못했다고 돌려준다
    And 심볼 세션을 열지 않는다
    And 경고 로그는 "symsrv.dll이 없어 심볼을 조회할 수 없습니다 (<경로>)"이다

  # 위치: Purplex.Agent.Injection.Tests / 등급: unit
  @LDAP-002/S-17 @unit @csharp
  Scenario: 심볼 조회가 300초를 넘으면 남은 키를 찾지 못한 것으로 둔다
    Given 응답하지 않는 Fake 심볼 포트와 Fake 시계, export에 없는 키 하나
    When 함수 위치 계산을 시작하고 시계를 300초 옮긴다
    Then 결과는 null이다
    And 오류 로그는 "심볼 조회가 제한 시간 300초를 넘었습니다"이다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-002/S-18 @integration @csharp
  Scenario: 실제 시스템 DLL의 export 위치가 로더 결과와 같다
    Given C:\Windows\System32\kernel32.dll의 바이트
    When export 표에서 LoadLibraryW를 찾는다
    Then 위치는 실제로 로드한 kernel32.dll에서 구한 LoadLibraryW 위치와 같다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-002/S-19 @integration @csharp
  Scenario: 실제 심볼 경로에서 내부 함수 위치를 찾는다
    Given 설정 키 symbols.searchPath, symbols.symsrvPath, symbols.imagePath, symbols.knownName
    When symbols.imagePath에서 symbols.knownName을 찾는다
    Then 위치는 1 이상이고 파일의 이미지 크기보다 작다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-002/S-20 @integration @csharp
  Scenario: 심볼 경로에 URL이 없고 캐시가 비었으면 찾지 못한다
    Given 설정 키 symbols.symsrvPath, symbols.imagePath, symbols.knownName과 빈 임시 폴더를 쓴 srv*<폴더> 경로
    When symbols.knownName을 찾는다
    Then 찾지 못했다고 돌려준다
    And 임시 폴더에 PDB가 생기지 않는다
```

## 4. 시작 때 규칙 고르기

이 절은 LDAP-001 BR-58의 빈자리 두 개와 FR-LOG-06, 기준 바이트를 확인합니다. 근거는 BR-20, BR-22~26입니다.

```gherkin
Feature: 시작 때 규칙을 고르면서 실제와 맞는 상태를 남긴다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-21 @unit @csharp
  Scenario Outline: 빈 규칙 문서를 만들지 못하면 실제와 다른 사유를 쓰지 않는다
    Given 함수 위치는 있는데 빈 규칙 문서를 "라이브러리 오류"로 만들지 못한다
    And 규칙 파일은 <rules>이다
    When 시작 규칙을 고른다
    Then 문서는 <document>이다
    And 적용 실패 사유는 <reason>이다
    And LDAP rules file invalid 사유는 없다

    Examples:
      | rules | document     | reason                                                          |
      | 정상  | 규칙 파일 것 | 없음                                                            |
      | 없음  | 없음         | LDAP rules not applied by hook: 빈 규칙 문서를 만들지 못했습니다 |
      | 깨짐  | 없음         | LDAP rules not applied by hook: 빈 규칙 문서를 만들지 못했습니다 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-22 @unit @csharp
  Scenario: 함수 위치가 첫 호출 뒤 실패로 바뀌어도 규칙 파일은 깨짐으로 분류하지 않는다
    Given 첫 호출은 성공하고 다음 호출부터 실패하는 계산을 한 번 계산 포트로 감쌌다
    And 규칙 파일은 정상이다
    When 시작 규칙을 고른다
    Then 쓰는 규칙은 규칙 파일이다
    And 상태 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-23 @unit @csharp
  Scenario Outline: 시작 때 거부한 규칙 오류를 로그에 남긴다
    Given <state>이다
    When 시작 경로가 규칙을 고른다
    Then 경고 로그에 "<log>"가 있다
    And 규칙 파일이나 .bak 내용은 로그에 없다
    And 상태 사유는 <reason>이다

    Examples:
      | state                                      | log                                    | reason                                                       |
      | 규칙 파일이 오류 E로 거부됨                | 시작 때 규칙 파일을 거부했습니다: E    | LDAP rules file invalid: 빈 규칙으로 시작했습니다            |
      | 규칙 파일을 이유 R로 읽지 못함             | 시작 때 규칙 파일을 읽지 못했습니다: R | LDAP rules file invalid: 빈 규칙으로 시작했습니다            |
      | .bak이 오류 E로 거부됨                     | 시작 때 .bak 파일을 거부했습니다: E    | LDAP rules file invalid: 빈 규칙으로 시작했습니다            |
      | 함수 위치 실패, 규칙 파일이 오류 E로 거부됨 | 시작 때 규칙 파일을 거부했습니다: E    | LDAP rules not applied by hook: 함수 위치를 구하지 못했습니다 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-24 @unit @csharp
  Scenario Outline: 기준 바이트는 규칙 파일로 시작해 쓰기가 성공한 때만 정한다
    Given 쓰인 규칙은 <source>이고 첫 문서 쓰기는 <write>이다
    When 시작 경로가 기준 바이트를 정한다
    Then 기준은 <baseline>이다
    And 규칙 파일을 다시 읽지 않는다

    Examples:
      | source    | write | baseline                 |
      | 규칙 파일 | 성공  | 고르기 결과의 파일 바이트 |
      | 규칙 파일 | 실패  | 비어 있음                |
      | .bak      | 성공  | 비어 있음                |
      | 빈 규칙   | 성공  | 비어 있음                |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-25 @unit @csharp
  Scenario: .bak으로 시작한 뒤 규칙 파일을 .bak 내용으로 고치면 사유가 사라진다
    Given 규칙 파일이 깨져 .bak으로 시작했고 "LDAP rules file invalid: .bak 규칙으로 시작했습니다" 사유가 켜졌다
    When 규칙 파일을 .bak과 같은 바이트로 저장하고 500ms 뒤 주기 처리가 돈다
    Then 후킹 설정 문서를 새로 쓴다
    And LDAP rules file invalid 사유는 사라진다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-26 @unit @csharp
  Scenario: 규칙을 고른 뒤 파일이 바뀌어도 놓치지 않는다
    Given 규칙 파일로 문서A를 만드는 시작 경로가 고르기를 끝냈다
    And 그 뒤 주기 처리가 시작되기 전에 규칙 파일이 바뀌고 알림이 왔다
    When 주기 처리가 돈다
    Then 바뀐 파일로 문서를 새로 쓴다
```

## 5. 주입 전 준비

이 절은 준비 순서와 단계 실패 때의 동작, 제거 신호의 실제 동작을 확인합니다. 근거는 BR-27~30입니다.

```gherkin
Feature: 에이전트는 DLL이 들어오기 전에 통로를 준비한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-27 @unit @csharp
  Scenario: 준비는 제거 신호, 첫 문서, 파이프 순서이다
    Given 모두 성공하는 Fake 포트와 첫 문서
    When 준비를 한다
    Then 호출 순서는 제거 신호 끄기, 첫 문서 쓰기, 파이프 서버 시작이다
    And 파이프의 첫 만들기 결과를 받은 뒤에야 끝난다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-28 @unit @csharp
  Scenario Outline: 준비 단계가 실패해도 나머지를 계속하고 주입하지 않는다
    Given <failed>가 실패하고 나머지는 성공한다
    And DLL이 LSASS에 없다
    When 시작 경로가 준비와 경로 고르기를 한다
    Then 나머지 단계는 모두 호출된다
    And 주입 시도는 0번이다
    And 표시 파일을 쓰지 않는다
    And 사유: 주입 준비 실패 (<stage>)이다

    Examples:
      | failed             | stage             |
      | 제거 신호 끄기     | 제거 신호         |
      | 첫 문서 쓰기       | 규칙 문서         |
      | 파이프의 첫 만들기 | 파이프            |
      | 제거 신호와 파이프 | 제거 신호, 파이프 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-29 @unit @csharp
  Scenario: 첫 문서가 없으면 쓰지 않고 다른 준비는 계속한다
    Given 빈 규칙 문서를 만들지 못해 문서가 없다
    And DLL이 LSASS에 없다
    When 시작 경로가 준비와 경로 고르기를 한다
    Then 공유 메모리 쓰기는 0번이다
    And 제거 신호와 파이프 서버는 호출된다
    And 주입 시도는 0번이다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-002/S-30 @integration @csharp
  Scenario: 제거 신호를 만들면 수동 리셋이고 꺼져 있다
    Given 시험 프로필의 제거 신호 이름에 이전 실행이 켜 둔 이벤트가 있다
    When 제거 신호를 준비한다
    Then 신호는 꺼져 있다
    And 시험이 켜면 대기 두 번이 모두 신호를 받는다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-002/S-31 @integration @csharp
  Scenario: 권한이 다른 먼저 있던 제거 신호는 쓰지 않는다
    Given 시험 프로필의 제거 신호 이름에 프로필과 DACL이 다른 객체가 있다
    When 제거 신호를 준비한다
    Then 결과는 실패이고 문구는 "객체 권한이 기대와 다릅니다 (<이름>)"이다
```

## 6. 대상 확인과 경로 고르기

이 절은 주입 대상 선택과 경로 고르기, DLL 파일 확인을 Fake 포트로 확인합니다. 근거는 BR-31~33, BR-39입니다. 자동 시험은 실제 프로세스를 열지 않습니다.

```gherkin
Feature: 에이전트는 올바른 대상에만 넣고 이미 있으면 넣지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-32 @unit @csharp
  Scenario Outline: 주입 대상은 이미지 경로로 정확히 하나만 고른다
    Given 후보 프로세스 <processes>
    When 주입 대상을 정한다
    Then 결과는 <result>이다

    Examples:
      | processes                                                    | result                                         |
      | C:\Windows\System32\lsass.exe                                | 그 프로세스                                    |
      | C:\WINDOWS\system32\LSASS.EXE                                | 그 프로세스                                    |
      | 없음                                                         | 사유: 주입 대상을 정하지 못했습니다 (후보 0개) |
      | C:\Temp\lsass.exe                                            | 사유: 주입 대상을 정하지 못했습니다 (후보 0개) |
      | C:\Windows\System32\lsass.exe, C:\Windows\System32\lsass.exe | 사유: 주입 대상을 정하지 못했습니다 (후보 2개) |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-33 @unit @csharp
  Scenario Outline: 대상의 모듈 목록으로 경로를 고른다
    Given 대상의 모듈 목록 결과는 <modules>이고 LdapHookDllPath의 파일 이름은 purplex-ldap.dll이다
    When 경로를 고른다
    Then 경로는 <path>이다

    Examples:
      | modules                     | path    |
      | ntdll.dll, purplex-ldap.dll | 재연결  |
      | ntdll.dll, PURPLEX-LDAP.DLL | 재연결  |
      | ntdll.dll                   | 새 주입 |
      | 접근 거부 오류              | 새 주입 |

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-002/S-34 @integration @csharp
  Scenario: 실제 모듈 목록을 읽는다
    Given 시험 프로세스 자신
    When 모듈 목록을 읽는다
    Then 목록에 kernel32.dll이 있다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-35 @unit @csharp
  Scenario Outline: 넣을 DLL 파일이 없으면 시도도 표시도 없다
    Given <missing> 파일이 없다
    When 시작 경로가 새 주입 경로로 간다
    Then 주입 시도는 0번이다
    And 표시 파일을 쓰지 않는다
    And 사유: 주입할 DLL 파일이 없습니다 (<경로>)이다

    Examples:
      | missing           |
      | purplex-ldap.dll  |
      | purplex-rules.dll |
```

## 7. 주입 순서와 재시도

이 절은 주입 시도의 순서, 단계 실패 때의 정리, 재시도를 Fake 주입 포트로 확인합니다. 근거는 BR-34~40입니다. "단계"는 BR-35의 순서를 가리킵니다.

```gherkin
Feature: 주입 시도는 정해진 순서와 횟수를 지킨다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-36 @unit @csharp
  Scenario: 시도가 성공하려면 뒤 모듈 목록에 DLL이 있어야 한다
    Given Fake 주입 포트의 모든 단계가 성공하고 시도 뒤 모듈 목록에 DLL이 있다
    When 주입 시도를 한다
    Then 불린 단계는 BR-35의 1~9 순서이다
    And 넘긴 경로 바이트는 DLL 경로의 UTF-16LE와 끝의 NUL이다
    And 결과는 성공이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-37 @unit @csharp
  Scenario Outline: 한 단계가 실패하면 뒤 단계로 가지 않고 정리한다
    Given Fake 주입 포트의 <step>이 오류 <code>로 실패한다
    When 주입 시도를 3번까지 한다
    Then 사유: <reason>이다
    And 정리는 <cleanup>이다

    Examples:
      | step               | code | reason                                                      | cleanup     |
      | 모듈 목록 읽기     | 5    | 주입 실패 (단계 모듈 목록 읽기, 오류 5, RunAsPPL 확인 필요) | 없음        |
      | 대상 열기          | 5    | 주입 실패 (단계 대상 열기, 오류 5, RunAsPPL 확인 필요)      | 없음        |
      | 대상 열기          | 87   | 주입 실패 (단계 대상 열기, 오류 87)                         | 없음        |
      | 메모리 할당        | 8    | 주입 실패 (단계 메모리 할당, 오류 8)                        | 핸들 닫기   |
      | 경로 쓰기          | 299  | 주입 실패 (단계 경로 쓰기, 오류 299)                        | 메모리 해제 |
      | 함수 주소 얻기     | 127  | 주입 실패 (단계 함수 주소 얻기, 오류 127)                   | 메모리 해제 |
      | 스레드 만들기      | 8    | 주입 실패 (단계 스레드 만들기, 오류 8)                      | 메모리 해제 |
      | 시도 뒤 모듈 확인  | 0    | 주입 실패 (단계 모듈 확인, 오류 0)                          | 메모리 해제 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-38 @unit @csharp
  Scenario: 스레드가 30초 안에 끝나지 않으면 메모리를 해제하지 않는다
    Given Fake 주입 포트의 기다리기가 시간 초과를 돌려주고 모듈 목록은 비어 있다
    When 주입 시도를 3번까지 한다
    Then 메모리 해제는 0번이다
    And 사유: 주입 실패 (단계 스레드 대기, 오류 0)이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-39 @unit @csharp
  Scenario Outline: 시도가 실패하면 5초 간격으로 총 3번까지 한다
    Given 시도 결과가 차례로 <results>이고 Fake 시계를 쓴다
    When 새 주입 경로를 진행한다
    Then 시도 수는 <tries>이다
    And 5초 대기는 <waits>번이다
    And 경고 로그는 <warnings>줄이다
    And 최종 결과는 <final>이다

    Examples:
      | results          | tries | waits | warnings | final |
      | 성공             | 1     | 0     | 0        | 성공  |
      | 실패, 성공       | 2     | 1     | 1        | 성공  |
      | 실패, 실패, 성공 | 3     | 2     | 2        | 성공  |
      | 실패, 실패, 실패 | 3     | 2     | 3        | 실패  |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-40 @unit @csharp
  Scenario: 앞 시도가 시간 초과였어도 DLL이 들어 있으면 다시 넣지 않는다
    Given 첫 시도는 기다리기 시간 초과이고, 두 번째 시도 전 모듈 목록에 DLL이 있다
    When 새 주입 경로를 진행한다
    Then 두 번째 시도는 대상 열기를 부르지 않는다
    And 최종 결과는 성공이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-41 @unit @csharp
  Scenario: 각 시도는 먼저 모듈 목록을 다시 읽는다
    Given Fake 주입 포트의 모듈 목록 읽기가 두 번째 시도에서 오류 5로 실패한다
    And 첫 시도는 스레드 만들기에서 실패한다
    When 주입 시도를 2번 한다
    Then 두 번째 시도는 모듈 목록 읽기 단계로 실패한다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-002/S-42 @unit @csharp
  Scenario: 대기 중에 중지하면 재시도를 멈춘다
    Given 첫 시도가 실패해 5초를 기다리는 새 주입 경로
    When 중지 신호를 보낸다
    Then 두 번째 시도를 하지 않고 끝난다
    And 사유를 켜지 않는다
```

## 8. 크래시 반복 방지

이 절은 표시 파일로 주입 반복을 끊는 규칙을 확인합니다. 근거는 BR-41~50입니다. 표시 파일은 Fake로 대신하고, 실제 바이트와 권한은 S-52에서 봅니다.

```gherkin
Feature: 크래시가 반복되면 에이전트가 주입을 멈춘다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-43 @feature @csharp
  Scenario Outline: 연속 시작 수에 따라 주입하거나 건너뛴다
    Given Fake 표시 파일의 연속 시작 수가 <before>이다
    When 새 주입 경로가 표시를 확인한다
    Then 쓰는 값은 <written>이다
    And 주입 시도는 <inject>이다
    And 사유는 <reason>이다

    Examples:
      | before | written | inject | reason                                                                                      |
      | 없음   | 1       | 함     | 없음                                                                                        |
      | 1      | 2       | 함     | 없음                                                                                        |
      | 2      | 3       | 함     | 없음                                                                                        |
      | 3      | 그대로  | 안 함  | 크래시 반복이 의심되어 주입을 건너뛰었습니다 (연속 시작 3번, 표시 파일 P) |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-44 @unit @csharp
  Scenario: 표시는 서비스 시작 한 번에 한 번만 늘린다
    Given 연속 시작 수 0이고 주입 시도가 두 번 실패한 뒤 세 번째에 성공한다
    When 새 주입 경로가 끝난다
    Then 표시에 쓴 값은 1뿐이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-45 @unit @csharp
  Scenario Outline: 표시가 손상이거나 쓰지 못하면 주입하지 않는다
    Given Fake 표시 파일이 <state>이다
    When 새 주입 경로가 표시를 확인한다
    Then 주입 시도는 0번이다
    And 사유: <reason>이다

    Examples:
      | state                     | reason                                                      |
      | JSON이 깨짐               | 크래시 방지 표시 파일이 손상되었습니다 (P)                  |
      | schemaVersion이 2         | 크래시 방지 표시 파일이 손상되었습니다 (P)                  |
      | consecutiveStarts가 0     | 크래시 방지 표시 파일이 손상되었습니다 (P)                  |
      | 쓰기가 이유 R로 실패      | 크래시 방지 표시를 쓰지 못했습니다 (R)                      |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-46 @unit @csharp
  Scenario: 소유자가 다른 표시는 무시하고 새로 쓴다
    Given Fake 표시 파일의 소유자가 일반 사용자이고 값이 3이다
    When 새 주입 경로가 표시를 확인한다
    Then 경고 로그는 "크래시 방지 표시 파일의 소유자가 허용되지 않아 무시합니다 (P)"이다
    And 쓰는 값은 1이다
    And 주입 시도는 함이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-47 @unit @csharp
  Scenario: 첫 protection_added 뒤 10분이 지나면 표시를 지운다
    Given Fake 시계와 값 1인 Fake 표시 파일, 주입 성공
    When protection_added를 처리하고 시계를 10분 옮기고 주기 처리가 돈다
    Then 표시 파일을 지운다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-48 @unit @csharp
  Scenario: 10분 전에 protection_removed가 오면 재기를 멈춘다
    Given protection_added 뒤 5분이 지난 상태
    When protection_removed를 처리하고 시계를 다시 10분 옮긴다
    Then 표시 파일을 지우지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-49 @unit @csharp
  Scenario: 표시를 지우지 못하면 경고 한 번과 60초 재시도이다
    Given 지우기가 처음 두 번 실패하고 세 번째에 성공하는 Fake 표시 파일
    When 지울 때가 되어 주기 처리가 세 번 60초 간격으로 돈다
    Then 경고 로그 "크래시 방지 표시 파일을 지우지 못했습니다: <이유>"는 한 번만 남는다
    And 세 번째에 표시를 지운다
    And 상태 사유는 켜지지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-50 @unit @csharp
  Scenario Outline: 확실히 실패한 주입만 표시를 되돌린다
    Given 시작 전 값이 <before>이고 세 시도의 실패 단계가 <steps>이다
    When 새 주입 경로가 끝난다
    Then 표시의 최종 값은 <after>이다

    Examples:
      | before | steps                      | after        |
      | 0      | 대상 열기, 대상 열기, 대상 열기 | 없음(지움) |
      | 2      | 모듈 확인, 모듈 확인, 모듈 확인 | 2          |
      | 0      | 대상 열기, 스레드 대기, 대상 열기 | 1        |
      | 0      | 대상 열기, 모듈 목록 읽기(스레드가 끝난 뒤), 대상 열기 | 1 |
      | 0      | 대상 열기, 모듈 목록 읽기(시도 첫 단계), 대상 열기 | 없음(지움) |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-51 @unit @csharp
  Scenario: 재연결 경로는 표시 값을 늘리지 않고 10분 뒤 지운다
    Given DLL이 이미 있어 재연결 경로로 들어가고 값 2인 Fake 표시 파일
    When 재연결하고 시계를 10분 옮기고 주기 처리가 돈다
    Then 표시에 값을 쓰지 않는다
    And 표시 파일을 지운다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-52 @unit @csharp
  Scenario: 표시 파일의 바이트와 권한이 4.1절·BR-41과 같다
    Given 임시 폴더의 표시 파일 경로
    When 연속 시작 수 2로 표시를 쓴다
    Then 파일 바이트는 {"schemaVersion":1,"consecutiveStarts":2,"lastStartAt":<시각>} 모양이다
    And 소유자는 쓴 계정이고 상속이 끊겨 있다
    And 임시 파일이 남지 않는다
```

## 9. 주입 뒤 대기

이 절은 새 주입과 재연결의 30초 대기 차이를 확인합니다. 근거는 BR-51~53입니다.

```gherkin
Feature: 새 주입은 보고를 기다리고 재연결은 연결만 기다린다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-53 @unit @csharp
  Scenario Outline: 새 주입은 protection_added를 30초 기다린다
    Given 주입 시도가 성공하고 Fake 시계를 쓴다
    When <event>
    Then 상태 사유는 <reason>이다

    Examples:
      | event                                             | reason                                      |
      | 20초 뒤 protection_added가 온다                   | 없음                                        |
      | 파이프만 연결되고 30초가 지난다                   | protection_added 시간 초과 (30초)           |
      | 30초가 지난 뒤 protection_added가 늦게 온다       | 없음                                        |
      | 대기 중 protection_removed(Reason "함수 위치 없음")가 온다 | DLL이 보호를 해제했습니다 (함수 위치 없음) |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-54 @unit @csharp
  Scenario: 재연결은 30초가 지나도 fail이 아니고 다시 넣지 않는다
    Given DLL이 이미 있어 재연결 경로로 들어가고 파이프가 연결되지 않는다
    When 시계를 30초 옮긴다
    Then 경고 로그는 "LDAP DLL이 30초 안에 다시 연결되지 않았습니다. 배경에서 계속 기다립니다"이다
    And 상태 사유를 켜지 않는다
    And 주입 시도는 0번이다
```

## 10. 시작 경로와 종료

이 절은 전체 순서, 서비스 시작 지연 없음, 중지와 예외를 확인합니다. 근거는 BR-56~60입니다.

```gherkin
Feature: 시작 경로가 순서대로 돌고 서비스를 막지 않는다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-002/S-55 @feature @csharp
  Scenario: 시작 경로가 BR-56의 순서로 돈다
    Given 시작 조건 충족과 순서를 기록하는 Fake 포트들, 새 주입 경로
    When 시작 경로를 끝까지 돌린다
    Then 불린 순서는 안전 잠금, 파일 감시 시작, 규칙 고르기, 거부 오류 로그, 준비, 기준 바이트, 주기 처리와 consumer 시작, 대상 확인, 주입이다
    And 함수 위치 계산은 규칙 고르기 안에서 가장 먼저 불린다
    And ntdsai 빌드 확인은 대상 확인 뒤, 주입 시도 앞에 불린다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-002/S-56 @unit @csharp
  Scenario: 시작 함수는 주입을 기다리지 않는다
    Given 시작 경로가 2초 걸리는 함수 위치 계산을 쓴다
    When 서비스 시작 함수를 부른다
    Then 시작 함수는 100ms 안에 돌아온다
    And 시작 줄을 로그에 남긴다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-002/S-57 @unit @csharp
  Scenario: 중지하면 DLL을 남기고 제거 신호를 켜지 않는다
    Given 주입에 성공해 보호가 도는 상태
    When 서비스를 멈춘다
    Then 제거 신호 켜기는 0번이다
    And 표시 파일을 건드리지 않는다
    And 파이프 서버, 주기 처리, consumer를 멈춘다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-002/S-58 @unit @csharp
  Scenario: 중지하면 대기를 끝내고 사유를 켜지 않는다
    Given 30초 보고 대기 중인 새 주입 경로
    When 서비스를 멈춘다
    Then 대기는 바로 끝난다
    And 상태 사유를 켜지 않는다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-002/S-59 @unit @csharp
  Scenario: 시작 경로의 예외가 서비스를 끝내지 않는다
    Given 준비 단계에서 InvalidOperationException을 던지는 Fake 포트
    When 시작 경로를 돌린다
    Then 서비스는 계속 돈다
    And 오류 로그는 "LDAP 보호 시작 중 오류가 났습니다: InvalidOperationException"이다
    And 사유: 시작 경로 오류 (InvalidOperationException)이다
```

## 11. 함수 위치 실패와 이벤트 경로 연결

이 절은 함수 위치 실패 때의 두 경로와 파이프 관찰자·주기 처리·세기를 확인합니다. 근거는 BR-54, BR-61~66입니다.

```gherkin
Feature: 함수 위치가 없어도 서비스는 돌고 이벤트 경로가 이어진다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-002/S-60 @feature @csharp
  Scenario: 함수 위치를 못 구하면 새 주입을 하지 않는다
    Given 함수 위치 계산이 실패하고 DLL이 LSASS에 없다
    When 시작 경로를 돌린다
    Then 주입 시도는 0번이다
    And 주입 자리 사유는 "함수 위치를 구하지 못했습니다"이고 적용 자리 사유도 함께 켜진다
    And 서비스는 계속 돈다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-002/S-61 @feature @csharp
  Scenario: 함수 위치를 못 구해도 DLL이 이미 있으면 연결을 유지한다
    Given 함수 위치 계산이 실패하고 DLL이 LSASS에 있다
    When 시작 경로를 돌린다
    Then 재연결 경로로 들어간다
    And 주입 자리 사유를 켜지 않는다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-002/S-62 @unit @csharp
  Scenario: 파이프 관찰자가 줄과 연결 변화를 넘긴다
    Given 파이프 관찰자와 producer 입구, 적용 추적
    When 줄 하나와 연결 "켜짐"을 받는다
    Then producer 입구가 그 줄을 받는다
    And 적용 추적이 연결 "켜짐"을 받는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-63 @unit @csharp
  Scenario: 주기 처리의 한 항목이 예외여도 다음 항목을 계속한다
    Given 시간 초과 확인에서 예외를 던지도록 한 주기 처리
    When 주기 처리가 한 번 돈다
    Then 오류 로그는 "주기 처리 중 오류가 났습니다 (시간 초과 확인): <예외 종류>"이다
    And 그 뒤 항목(규칙 변경, 최근 이벤트 쓰기, 표시 확인)이 모두 불린다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-64 @unit @csharp
  Scenario Outline: 처리 수와 차단 수를 BR-63대로 센다
    Given 이벤트 <events>를 처리하고 처리량 제한은 없다
    When 상태 첨부를 읽는다
    Then 처리 수는 <processed>이고 차단 수는 <blocked>이다

    Examples:
      | events                                       | processed | blocked |
      | search Allowed, add Blocked, config_updated  | 2         | 1       |
      | 없음                                         | 0         | 0       |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-65 @unit @csharp
  Scenario: 처리량 제한에 걸린 이벤트는 처리 수에 넣지 않는다
    Given MaxEventsPerSecond가 1이고 1초 안에 일반 이벤트 3개가 온다
    When 상태 첨부를 읽는다
    Then 처리 수는 1이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-66 @unit @csharp
  Scenario: 수를 세는 전송 창구가 성공을 돌려준다
    Given 런타임 전송 창구
    When 이벤트 두 개를 넘긴다
    Then 두 호출 모두 성공을 돌려준다
    And 넘긴 수는 2이다
```

## 12. 2a 마무리

이 절은 LDAP-001이 2b로 넘긴 로그 세 가지를 확인합니다. 근거는 BR-67~69입니다.

```gherkin
Feature: 쓰기 실패와 되돌리기 실패가 로그에 남는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-67 @unit @csharp
  Scenario: 공유 메모리 쓰기 실패 경고는 정확히 한 번 남는다
    Given 쓰기가 "객체 소유자가 허용되지 않습니다 (Global\PurplexLdapRules)"로 실패하는 Fake 쓰기 포트
    When 출처 운영자 편집의 문서를 쓴다
    Then 경고 로그 "후킹 설정 문서를 공유 메모리에 쓰지 못했습니다: ..."는 한 번만 남는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-68 @unit @csharp
  Scenario: 되돌림 쓰기가 실패해도 경고를 남긴다
    Given 거부로 되돌리는 중 공유 메모리 쓰기가 실패한다
    When 되돌림을 처리한다
    Then 경고 로그 "후킹 설정 문서를 공유 메모리에 쓰지 못했습니다: ..."가 남는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-69 @unit @csharp
  Scenario Outline: 되돌리지 못한 일을 로그에 남긴다
    Given 처리 결과에 되돌리지 못한 일 <note>가 있다
    When 결과를 로그에 남긴다
    Then 경고 로그는 "규칙 되돌리기를 끝내지 못했습니다: <note>"이다

    Examples:
      | note                   |
      | 파일을 되돌리지 못함   |
      | 공유 메모리를 되돌리지 못함 |
```

## 13. 프로젝트 배치

이 절은 새 프로젝트의 의존 방향과 서비스 모드 호스트의 조립을 확인합니다. 근거는 BR-70, BR-71입니다.

```gherkin
Feature: 새 프로젝트가 의존 방향을 지킨다

  # 위치: Purplex.Agent.Architecture.Tests / 등급: unit
  @LDAP-002/S-70 @unit @csharp
  Scenario: Injection은 Core만 참조하고 P/Invoke는 NativeMethods에만 둔다
    Given 솔루션의 프로젝트 참조와 어셈블리
    When 아키텍처 테스트 A1~A12를 돌린다
    Then Purplex.Agent.Injection은 Core만 참조한다
    And Core는 Injection을 참조하지 않는다
    And P/Invoke 선언은 NativeMethods 타입에만 있다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-002/S-71 @unit @csharp
  Scenario Outline: 서비스 모드일 때만 실제 구성 요소를 조립한다
    Given 실행 환경이 <env>이다
    When 호스트를 만든다
    Then LDAP 통로 등록 함수 호출은 <wired>이다

    Examples:
      | env           | wired  |
      | 서비스 모드   | 함     |
      | 콘솔 실행     | 안 함  |
```

## 14. 실제 DC 확인 (manual, 2c)

이 절은 실제 LSASS와 실제 함수 위치가 필요한 확인입니다. 사람이 2c의 테스트 DC에서 실행하고 `docs/e2e-test-scenario.md`에 같은 ID로 둡니다. 개발 PC에는 `ntdsai.dll`이 없어 자동으로 돌릴 수 없습니다.

```gherkin
Feature: 실제 서버에서 함수 위치와 주입이 동작한다

  # 위치: docs/e2e-test-scenario.md / 등급: manual(2c)
  @LDAP-002/S-72 @manual @csharp
  Scenario: WS2022 DC에서 함수 위치 16개를 구한다
    Given 테스트 DC(WS2022)와 설치된 에이전트
    When 서비스를 시작하고 그날의 에이전트 로그(LogPath)를 연다
    Then 로그에 "함수 위치를 구했습니다 (export <n>개, 심볼 <m>개, searchRequestVersion <v>, extendedRequestVersion <v>)" 한 줄이 있다
    And <n>과 <m>의 합은 14이고, searchRequestVersion과 extendedRequestVersion이 그 빌드와 맞는다
    And 로그에 "함수 위치를 찾지 못했습니다"가 없다

  # 위치: docs/e2e-test-scenario.md / 등급: manual(2c)
  @LDAP-002/S-73 @manual @csharp
  Scenario: WS2016 DC에서 함수 위치 16개를 구한다
    Given 테스트 DC(WS2016)와 설치된 에이전트
    When 서비스를 시작하고 그날의 에이전트 로그(LogPath)를 연다
    Then 로그에 "함수 위치를 구했습니다 (export <n>개, 심볼 <m>개, ...)" 한 줄이 있고 <n>과 <m>의 합은 14이다
    And 로그에 "함수 위치를 찾지 못했습니다"가 없다

  # 위치: docs/e2e-test-scenario.md / 등급: manual(2c)
  @LDAP-002/S-74 @manual @csharp
  Scenario: 새 주입이 성공해 보호가 시작된다
    Given DLL이 없는 테스트 DC
    When 서비스를 시작한다
    Then 30초 안에 protection_added가 오고 상태가 running이다
    And 표시 파일이 10분 뒤 사라진다

  # 위치: docs/e2e-test-scenario.md / 등급: manual(2c)
  @LDAP-002/S-75 @manual @csharp
  Scenario: 에이전트만 재시작하면 다시 넣지 않고 재연결한다
    Given 보호가 도는 테스트 DC
    When 에이전트 서비스만 다시 시작한다
    Then 주입 로그가 없고 재연결 로그가 있다
    And 상태가 running이다

  # 위치: docs/e2e-test-scenario.md / 등급: manual(2c)
  @LDAP-002/S-76 @manual @csharp
  Scenario: 함수 위치를 못 구하면 주입하지 않고 서비스는 돈다
    Given 심볼 서버에 닿지 못하고 심볼 캐시가 비어 있는 테스트 DC
    When 서비스를 시작한다
    Then 주입하지 않고 상태 사유에 "함수 위치를 구하지 못했습니다"가 있다
    And 서비스는 계속 돈다

  # 위치: docs/e2e-test-scenario.md / 등급: manual(2c)
  @LDAP-002/S-77 @manual @csharp
  Scenario: RunAsPPL 서버에서는 주입을 건너뛰고 크래시 반복으로 멈추지 않는다
    Given RunAsPPL이 켜진 테스트 DC
    When 서비스를 네 번 시작한다
    Then 매번 주입을 시도하지 않고 사유에 "LSASS가 보호 프로세스라 주입을 건너뛰었습니다 (RunAsPPL 확인 필요)"가 있다
    And 같은 뜻의 WRN 로그가 있다
    And 크래시 방지 표시 파일이 생기지 않는다
    And 크래시 반복 사유로 건너뛰지 않는다
```

## 15. 상태 사유 로그

이 절은 Phase 7 전까지 운영자가 상태 사유를 로그로 볼 수 있는지 확인합니다. 사유를 켜거나 바꾸면 경고, 지우면 정보 로그가 한 번 남고, 같은 사유를 되풀이해 켜도 로그가 쌓이지 않아야 합니다. 근거는 BR-99입니다.

```gherkin
Feature: 상태 사유가 바뀌면 운영자가 로그로 본다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-78 @unit @csharp
  Scenario Outline: 상태 사유를 켜고 바꾸고 지울 때 바뀐 때만 로그가 남는다
    Given 주입 자리가 "<before>"인 상태 사유 모음
    When 주입 자리에 "<action>"을 한다
    Then 경고 로그는 "<warning>"이고 정보 로그는 "<info>"이다

    Examples:
      | before | action    | warning     | info             |
      | 비어 있음 | A로 켜기   | 상태 사유: A | 없음              |
      | A      | A로 켜기   | 없음         | 없음              |
      | A      | B로 켜기   | 상태 사유: B | 없음              |
      | A      | 지우기     | 없음         | 상태 사유 해제: A |
      | 비어 있음 | 지우기     | 없음         | 없음              |

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-002/S-79 @feature @csharp
  Scenario: 서비스 모드 호스트의 상태 사유는 에이전트 로그에 남는다
    Given 에이전트 로그를 등록하고 LDAP 통로를 등록한 서비스 구성
    When 그 구성의 상태 사유 모음에 주입 사유 "DLL not injected into LSASS: protection_added 시간 초과 (30초)"를 켠다
    Then 에이전트 로그에 경고 "상태 사유: DLL not injected into LSASS: protection_added 시간 초과 (30초)"가 한 번 남는다
```

## 16. ntdsai.dll 빌드 확인

이 절은 LSASS에 올라간 `ntdsai.dll`과 함수 위치를 계산한 파일이 다른 빌드일 때 주입하지 않는지 확인합니다. 근거는 BR-100~103입니다. "빌드 정보"는 만든 시각 표시, 이미지 크기, 검사 합 셋입니다.

```gherkin
Feature: 메모리와 디스크의 ntdsai.dll이 다르면 주입하지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-80 @unit @csharp
  Scenario Outline: PE 머리말에서 빌드 정보를 읽는다
    Given <input>
    When 빌드 정보를 읽는다
    Then 결과는 <result>이다

    Examples:
      | input                          | result           |
      | 시험 PE 전체                   | 정해 둔 값 셋    |
      | 시험 PE의 앞 512바이트만       | 정해 둔 값 셋    |
      | 32비트 PE                      | 읽지 못함        |
      | PE 머리말 식별자가 틀린 파일   | 읽지 못함        |
      | 앞 64바이트만 남은 파일        | 읽지 못함        |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-81 @unit @csharp
  Scenario: 함수 위치는 계산에 쓴 파일의 빌드 정보를 함께 가진다
    Given 모든 함수가 export에 있고 빌드 정보를 정해 둔 시험 PE
    When 함수 위치를 계산한다
    Then 함수 위치의 빌드 정보는 시험 PE에 정해 둔 값 셋이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-82 @unit @csharp
  Scenario Outline: 빌드가 같을 때만 주입 시도로 넘어간다
    Given LSASS에 올라간 ntdsai.dll이 "<loaded>"이다
    When 빌드를 확인하는 주입 시도를 한다
    Then 안쪽 주입 시도는 <inner>번 불린다
    And 결과는 "<step>" 단계, 오류 <code>이다

    Examples:
      | loaded                  | inner | step             | code |
      | 같은 빌드               | 1     | (성공)           | 0    |
      | 만든 시각 표시만 다름   | 0     | ntdsai 빌드 비교 | 0    |
      | 이미지 크기만 다름      | 0     | ntdsai 빌드 비교 | 0    |
      | 검사 합만 다름          | 0     | ntdsai 빌드 비교 | 0    |
      | 접근 거부               | 0     | ntdsai 빌드 읽기 | 5    |
      | 아직 올라가지 않음      | 0     | ntdsai 빌드 읽기 | 126  |
      | 머리말이 깨짐           | 0     | ntdsai 빌드 읽기 | 193  |
      | 파일 쪽 정보가 없음     | 0     | ntdsai 빌드 읽기 | 0    |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-002/S-83 @unit @csharp
  Scenario Outline: 빌드 확인에 세 번 실패하면 사유를 남기고 표시를 되돌린다
    Given 빌드 확인이 세 번 모두 <step> 단계, 오류 <code>로 실패한다
    When 새 주입 경로를 진행한다
    Then 사유: <reason>이다
    And 크래시 방지 표시는 이번 시작 전으로 되돌아간다

    Examples:
      | step             | code | reason                                                            |
      | ntdsai 빌드 비교 | 0    | 주입 실패 (단계 ntdsai 빌드 비교, 오류 0, 서버 재부팅 필요)       |
      | ntdsai 빌드 읽기 | 5    | 주입 실패 (단계 ntdsai 빌드 읽기, 오류 5, RunAsPPL 확인 필요)     |
      | ntdsai 빌드 읽기 | 126  | 주입 실패 (단계 ntdsai 빌드 읽기, 오류 126)                       |

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @LDAP-002/S-84 @integration @csharp
  Scenario: 실제 프로세스에 올라간 DLL의 빌드 정보는 디스크 파일과 같다
    Given 시험 프로세스 자신에 올라간 kernel32.dll
    When 메모리의 머리말과 시스템 폴더의 kernel32.dll에서 빌드 정보를 읽는다
    Then 두 빌드 정보가 같다
    And 올라가지 않은 DLL 이름으로 읽으면 오류 126이다

  # 위치: docs/e2e-test-scenario.md / 등급: 밖(사람)
  @LDAP-002/S-85 @manual @csharp
  Scenario: 업데이트 설치 뒤 재부팅 전에는 주입하지 않는다
    Given ntdsai.dll을 바꾸는 Windows 업데이트를 설치하고 아직 재부팅하지 않은 테스트 DC
    When 서비스를 다시 시작한다
    Then 주입하지 않고 사유에 "서버 재부팅 필요"가 있으며 LSASS는 죽지 않는다
    And 재부팅하면 주입되고 상태가 running이다
```
