# PORTAL-001 시나리오

이 문서는 에이전트가 포털과 연결하고, 자신을 알리고, 상태를 보고하고, 멈출 때 종료 상태를 보내는 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있고, 이 문서는 그 규칙의 입력과 기대 결과를 보여 줍니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다. 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳과 등급입니다.

- `@unit`: Core의 순수 계산을 직접 부르는 단위 테스트입니다. unit 등급이며 빌드 단계에서 돕니다. 포털과의 계약 예시 파일(`contracts/portal-ws/`)을 바이트로 비교하는 시험도 여기에 듭니다. 포털 쪽 코드가 이 저장소에 없어 C# 한쪽만 시험하므로 `@contract`가 아닙니다(spec.md BR-69, Q3).
- `@feature`: 실제 Core와 Service 조립을 쓰고, 네트워크·토큰 파일·시계·난수·사용률·IP만 가짜로 바꾼 시험입니다. unit 등급입니다. `Purplex.Agent.Service.Tests`의 `Features/`에 둡니다.
- `@integration`: 실제 운영체제 자원을 쓰는 시험입니다. 루프백 모의 포털(`127.0.0.1`의 실제 WebSocket 서버), 실제 DPAPI, 실제 포털이 여기에 듭니다. `tools/run-integration-tests.ps1`로만 돌리고, 설정 값(spec.md 4.6절)이 있을 때만 돕니다.
- `@manual`: 사람이 테스트 DC와 실제 포털로 실행합니다. 같은 ID의 항목을 `docs/e2e-test-scenario.md`에 둡니다. 개발 PC에서는 실행하지 않습니다.
- functional 등급은 지금 구현하지 않으므로 `@functional`이 없습니다.

표기 약속입니다.

- "메모리 모의 포털"은 네트워크 없이 메모리에서 포털을 흉내 내는 가짜입니다. 핸드셰이크의 주소와 헤더를 기록하고, 받은 메시지를 순서대로 기록하고, 테스트가 정한 메시지를 에이전트에 넣습니다. 핸드셰이크를 HTTP 코드로 거부하거나, 응답하지 않거나, Close 프레임을 보내거나, 보내기를 늦추게 할 수 있습니다(spec.md BR-64).
- "가짜 토큰 원천"은 토큰 파일을 읽은 결과를 테스트가 정하는 가짜입니다. 결과는 풀어낸 글자, "파일 없음", "읽기 실패(예외 형식)", "복호화 실패(오류 코드)" 중 하나입니다. 읽은 횟수를 셉니다.
- "가짜 시계"는 테스트가 시간을 직접 옮기는 `TimeProvider`입니다. "난수 r"은 테스트가 정한 0 이상 1 미만의 값이고, 따로 적지 않으면 0.5입니다.
- "서비스 호스트"는 서비스 모드이고 계정이 SYSTEM인 것으로 꾸민 에이전트 호스트입니다. 따로 적지 않으면 보호 모드는 `Both`이고, LDAP·RPC 보호의 Windows 경계는 가짜입니다.
- "기본 설정"은 spec.md BR-1 표의 기본값입니다. 기본 설정의 연결 주소는 `wss://mgmt-server:443/ws/agent`입니다.
- "토큰 T"는 글자 `tok-9f3a-SECRET`입니다. 시험용 가짜 값이며 실제 토큰이 아닙니다.
- 계약 예시 파일은 `contracts/portal-ws/` 아래 파일 이름으로 부릅니다(spec.md 4.2절). "예시 값"은 `agentId` `DC01`, `agentIp` `10.0.70.5`, `startedAt` `2026-11-19T01:02:03Z`, 처리 수 3/120/5400/86000, 대기 수 2입니다.
- 로그는 spec.md 4.4절의 ID(L1~L21)로 부릅니다. "L3(원인 X)"는 L3 문구의 `<원인>` 자리가 X라는 뜻입니다.

시나리오를 검증 수준별로 나누면 아래와 같습니다.

| 수준 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @csharp` | unit | 34 | S-01~S-04, S-08, S-11, S-14, S-16, S-17, S-20~S-23, S-31~S-33, S-36~S-40, S-42, S-45~S-48, S-50, S-52~S-55, S-63, S-76, S-78 |
| `@feature @csharp` | unit | 33 | S-05~S-07, S-09, S-10, S-15, S-18, S-19, S-24~S-30, S-34, S-35, S-41, S-43, S-44, S-49, S-51, S-56~S-62, S-64~S-66, S-77 |
| `@integration @csharp` | integration | 7 | S-12, S-13, S-67~S-71 |
| `@manual @csharp` | 등급 밖(사람) | 4 | S-72~S-75 |
| 합계 | | 78 | |

## 1. 설정 키

이 절은 포털 설정 키 8개의 기본값과 잘못된 값의 처리를 확인합니다. 근거는 BR-1~BR-4입니다.

```gherkin
Feature: 에이전트는 포털 설정 키를 읽고 잘못된 값이면 시작하지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-01 @unit @csharp
  Scenario: 포털 키가 없는 설정 파일은 기본값을 쓴다
    Given Agent 구역에 포털 키가 하나도 없는 설정 값
    When 에이전트가 설정을 만든다
    Then 오류가 없다
    And ServerPortalUrl은 "https://mgmt-server:443", WebSocketPath는 "/ws/agent"이다
    And PortalTls는 true, PortalInsecureSkipVerify는 true, TlsCaCertPath는 ""이다
    And HeartbeatIntervalSec은 30, ReconnectInitialDelaySec은 1, ReconnectMaxDelaySec은 60이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-02 @unit @csharp
  Scenario Outline: 허용 밖의 값은 정해진 오류 문구가 된다
    Given Agent:<키>가 "<값>"인 설정 값
    When 에이전트가 설정을 만든다
    Then 설정은 만들어지지 않는다
    And 오류는 "설정 오류: Agent:<키> 값 '<값>'이(가) 올바르지 않습니다 (허용: <허용>)" 하나이다

    Examples:
      | 키 | 값 | 허용 |
      | ServerPortalUrl | ftp://portal | http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL |
      | ServerPortalUrl | https://admin:pw@portal | http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL |
      | ServerPortalUrl | https://portal/?a=1 | http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL |
      | ServerPortalUrl | https://portal/#x | http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL |
      | ServerPortalUrl | portal:443 | http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL |
      | WebSocketPath | ws/agent | /로 시작하고 ?와 #이 없는 경로 |
      | WebSocketPath | /ws/agent?x=1 | /로 시작하고 ?와 #이 없는 경로 |
      | PortalTls | yes | true, false |
      | PortalInsecureSkipVerify | 1 | true, false |
      | TlsCaCertPath | certs\ca.cer | 빈 값 또는 절대 경로 |
      | HeartbeatIntervalSec | 0 | 1~3600 |
      | HeartbeatIntervalSec | 3601 | 1~3600 |
      | ReconnectInitialDelaySec | 0 | 1~3600 |
      | ReconnectMaxDelaySec | 3601 | ReconnectInitialDelaySec 이상 3600 이하의 정수 |
      | ReconnectMaxDelaySec | abc | ReconnectInitialDelaySec 이상 3600 이하의 정수 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-03 @unit @csharp
  Scenario: 재연결 상한이 시작값보다 작으면 허용 자리에 지금 시작값이 나온다
    Given Agent:ReconnectInitialDelaySec이 "5"이고 Agent:ReconnectMaxDelaySec이 "4"인 설정 값
    When 에이전트가 설정을 만든다
    Then 오류는 "설정 오류: Agent:ReconnectMaxDelaySec 값 '4'이(가) 올바르지 않습니다 (허용: ReconnectInitialDelaySec(5) 이상 3600 이하의 정수)" 하나이다
    And 시작값과 상한이 둘 다 5이면 오류가 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-04 @unit @csharp
  Scenario: 설정 파일에 넣은 토큰 값은 모르는 키로만 다루고 값을 남기지 않는다
    Given Agent:PortalToken이 "tok-9f3a-SECRET"인 설정 값
    When 에이전트가 설정을 만든다
    Then 오류가 없다
    And 모르는 키 목록은 "Agent:PortalToken" 하나이다
    And 설정 결과의 어느 글자에도 "tok-9f3a-SECRET"이 없다
```

## 2. 포털 토큰

이 절은 토큰 파일의 상태별 결과와, 토큰 값이 새지 않는지를 확인합니다. 근거는 BR-5~BR-11입니다.

```gherkin
Feature: 에이전트는 토큰을 한 번 읽어 포털 연결 헤더에만 싣는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-05 @feature @csharp
  Scenario: 정상 토큰은 Bearer 헤더로 실린다
    Given 가짜 토큰 원천이 "  tok-9f3a-SECRET \n"을 돌려주는 서비스 호스트
    And 메모리 모의 포털이 핸드셰이크를 받는다
    When 서비스가 시작한다
    Then 핸드셰이크의 헤더 Authorization은 "Bearer tok-9f3a-SECRET"이다
    And L7 "포털 토큰을 읽었습니다: C:\ProgramData\PurpleXAgent\.portal-token"이 정보 수준으로 한 번 남는다
    And 가짜 토큰 원천을 읽은 횟수는 1이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-06 @feature @csharp
  Scenario: 토큰 파일이 없으면 헤더 없이 연결하고 경고는 한 번만 남는다
    Given 가짜 토큰 원천이 "파일 없음"을 돌려주는 서비스 호스트
    And 메모리 모의 포털이 핸드셰이크를 처음 두 번 HTTP 503으로 거부하고 세 번째에 받는다
    When 서비스가 시작하고 가짜 시계를 연결될 때까지 옮긴다
    Then 세 번의 핸드셰이크 모두 Authorization 헤더가 없다
    And L5 "포털 토큰 파일이 없어 인증 헤더 없이 연결합니다: C:\ProgramData\PurpleXAgent\.portal-token"이 경고 수준으로 한 번만 남는다
    And 서비스는 실행 중이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-07 @feature @csharp
  Scenario Outline: 토큰 파일을 쓸 수 없으면 오류 로그를 남기고 헤더 없이 연결한다
    Given 가짜 토큰 원천이 <결과>를 돌려주는 서비스 호스트
    When 서비스가 시작한다
    Then 핸드셰이크에 Authorization 헤더가 없다
    And L6 "포털 토큰 파일을 쓸 수 없어 인증 헤더 없이 연결합니다: C:\ProgramData\PurpleXAgent\.portal-token (<원인>)"이 오류 수준으로 한 번 남는다
    And 서비스는 실행 중이다

    Examples:
      | 결과 | 원인 |
      | 읽기 실패(UnauthorizedAccessException) | 파일을 읽지 못함 (UnauthorizedAccessException) |
      | 복호화 실패(오류 코드 0x8009000B) | 복호화 실패 (오류 0x8009000B) |
      | 풀어낸 글자 "tok 9f3a" | 토큰 형식이 올바르지 않음 |
      | 풀어낸 글자 "   " | 토큰 형식이 올바르지 않음 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-08 @unit @csharp
  Scenario Outline: 풀어낸 글자에서 토큰을 고른다
    Given 풀어낸 글자 <글자>
    When 에이전트가 토큰 형식을 검사한다
    Then 결과는 <결과>이다

    Examples:
      | 글자 | 결과 |
      | "tok-9f3a" | 토큰 "tok-9f3a" |
      | "  tok-9f3a \r\n" | 토큰 "tok-9f3a" |
      | "" | 형식 오류 |
      | " \t " | 형식 오류 |
      | "tok 9f3a" | 형식 오류 |
      | "tok\u0007abc" | 형식 오류 |
      | "tok\tabc" | 형식 오류 |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-09 @feature @csharp
  Scenario: 포털이 401로 거부하면 토큰을 확인하라는 원인으로 실패를 남긴다
    Given 가짜 토큰 원천이 토큰 T를 돌려주는 서비스 호스트
    And 메모리 모의 포털이 핸드셰이크를 HTTP 401로 거부한다
    When 서비스가 시작한다
    Then L3 "포털에 연결하지 못했습니다: HTTP 401 (포털 토큰을 확인하세요) (연속 실패 1번, 1.0초 뒤 다시 시도)"가 경고 수준으로 남는다
    And 1.0초 뒤 두 번째 핸드셰이크가 간다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-10 @feature @csharp
  Scenario: 토큰 값은 어떤 로그·예외·상태 사유·보낸 메시지에도 없다
    Given 가짜 토큰 원천이 토큰 T를 돌려주는 서비스 호스트
    And 로그를 디버그 수준까지 모두 모으는 기록기
    And 메모리 모의 포털이 첫 핸드셰이크를 HTTP 401로 거부하고, 두 번째는 받은 뒤 health 요청, 알 수 없는 메시지 "x", 처리 중 예외가 나는 메시지를 차례로 보내고 Close(코드 1011)로 닫는다
    When 서비스가 시작하고, 세 번째 연결이 된 뒤 서비스가 멈춘다
    Then 모은 로그 문장, 로그 인자, 로그에 붙은 예외의 메시지와 스택 어디에도 "tok-9f3a-SECRET"이 없다
    And 상태 사유 어디에도 "tok-9f3a-SECRET"이 없다
    And 메모리 모의 포털이 받은 메시지 어디에도 "tok-9f3a-SECRET"이 없다
    And "tok-9f3a-SECRET"은 핸드셰이크의 Authorization 헤더에만 있다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-11 @unit @csharp
  Scenario: 토큰을 담은 값을 글자로 바꾸면 숨김이 나온다
    Given 토큰 T를 담은 토큰 값
    When 그 값을 글자로 바꾼다(ToString, 문자열 보간, 구조화 로그 인자)
    Then 세 경우 모두 결과는 "(숨김)"이다
    And 결과에 "tok-9f3a-SECRET"이 없다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @PORTAL-001/S-12 @integration @csharp
  Scenario: 컴퓨터 범위 DPAPI와 정해진 엔트로피로 만든 파일을 풀 수 있다
    Given 설정 값 portal.dpapi가 "true"이다
    And 임시 폴더의 파일에, 테스트가 컴퓨터 범위 DPAPI와 엔트로피 "Purplex.Agent.PortalToken.v1"로 암호화한 "tok-it-0001"을 쓴다
    When 에이전트의 토큰 읽기가 그 파일을 읽는다
    Then 결과는 토큰 "tok-it-0001"이다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @PORTAL-001/S-13 @integration @csharp
  Scenario: 다른 엔트로피로 만든 파일은 복호화 실패와 오류 코드가 된다
    Given 설정 값 portal.dpapi가 "true"이다
    And 임시 폴더의 파일에, 테스트가 컴퓨터 범위 DPAPI와 엔트로피 "other"로 암호화한 "tok-it-0002"를 쓴다
    When 에이전트의 토큰 읽기가 그 파일을 읽는다
    Then 결과는 복호화 실패이고, 오류 코드는 0이 아닌 값이다
    And 결과를 글자로 바꾼 값에 "tok-it-0002"가 없다
```

## 3. 연결 주소와 TLS

이 절은 연결 주소를 만드는 방법, 시작 때의 경고, 인증서 검증 판단을 확인합니다. 근거는 BR-12~BR-16입니다.

```gherkin
Feature: 에이전트는 설정에서 연결 주소를 만들고 포털 인증서를 검증한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-14 @unit @csharp
  Scenario Outline: 포털 주소와 경로로 연결 주소를 만든다
    Given ServerPortalUrl이 "<주소>"이고 WebSocketPath가 "<경로>"이다
    When 에이전트가 연결 주소를 만든다
    Then 연결 주소는 "<연결 주소>"이다

    Examples:
      | 주소 | 경로 | 연결 주소 |
      | https://mgmt-server:443 | /ws/agent | wss://mgmt-server:443/ws/agent |
      | http://10.0.0.9:18080/ | /ws/agent | ws://10.0.0.9:18080/ws/agent |
      | https://portal.example/purplex | /ws/agent | wss://portal.example/purplex/ws/agent |
      | HTTPS://portal.example// | /agent | wss://portal.example/agent |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-15 @feature @csharp
  Scenario Outline: PortalTls와 주소 방식이 어긋나거나 http이면 시작 때 경고만 한다
    Given ServerPortalUrl이 "<주소>"이고 PortalTls가 <PortalTls>인 서비스 호스트
    When 서비스가 시작한다
    Then 경고 <경고>가 각각 한 번씩 남는다
    And 핸드셰이크 주소는 "<연결 주소>"이다
    And 서비스는 실행 중이다

    Examples:
      | 주소 | PortalTls | 경고 | 연결 주소 |
      | http://10.0.0.9:18080 | true | L12 "PortalTls(true)와 포털 주소의 방식(http)이 맞지 않아 주소의 방식을 따릅니다", L13 "포털 주소가 http://라서 토큰과 메시지가 암호화되지 않습니다" | ws://10.0.0.9:18080/ws/agent |
      | https://mgmt-server:443 | false | L12 "PortalTls(false)와 포털 주소의 방식(https)이 맞지 않아 주소의 방식을 따릅니다" | wss://mgmt-server:443/ws/agent |
      | http://10.0.0.9:18080 | false | L13 "포털 주소가 http://라서 토큰과 메시지가 암호화되지 않습니다" | ws://10.0.0.9:18080/ws/agent |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-16 @unit @csharp
  Scenario Outline: 인증서 검증 판단은 설정에 따라 세 갈래이다
    Given 테스트가 메모리에서 만든 사설 CA "CA1"과, 이름이 mgmt-server인 서버 인증서 "S1"(CA1이 서명)
    And PortalInsecureSkipVerify가 <건너뛰기>이고 TlsCaCertPath가 <CA 파일>이다
    And Windows 기본 검증 결과가 <기본 검증>이다
    When 에이전트가 호스트 mgmt-server로 받은 S1을 판단한다
    Then 결과는 <결과>이다

    Examples:
      | 건너뛰기 | CA 파일 | 기본 검증 | 결과 |
      | true | 없음 | 체인 오류 | 수락 |
      | false | CA1 | 오류 없음 | 수락 |
      | false | CA1 | 체인 오류 | 수락 |
      | false | 다른 CA "CA2" | 체인 오류 | 거부 |
      | false | 없음 | 체인 오류 | 거부 |
      | false | 없음 | 오류 없음 | 수락 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-17 @unit @csharp
  Scenario: 사설 CA가 서명했으면 이름이 달라도 수락한다
    Given 사설 CA "CA1"과 이름이 mgmt-server인 서버 인증서 "S1"(CA1이 서명)
    And PortalInsecureSkipVerify가 false이고 TlsCaCertPath가 CA1이다
    And Windows 기본 검증 결과가 체인 오류와 이름 불일치이다
    When 에이전트가 호스트 10.0.0.9로 받은 S1을 판단한다
    Then 결과는 수락이다

  # 위치: Purplex.Agent.Service.Tests/Portal / 등급: unit
  @PORTAL-001/S-78 @unit @csharp
  Scenario Outline: PortalTls에 따라 WebSocket의 검증 설정과 클라이언트 인증서를 정한다
    Given ServerPortalUrl이 https://mgmt-server:443이고 PortalTls가 <PortalTls>이며 TlsCertPath와 TlsKeyPath가 있다
    When 핸드셰이크 요청을 만든다
    Then 검증 생략은 <생략>이고 클라이언트 인증서 경로는 <인증서>이다
    Examples:
      | PortalTls | 생략  | 인증서 |
      | true      | true  | 담김   |
      | false     | false | 비어 있음 |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-18 @feature @csharp
  Scenario: 인증서 검증을 끄면 시작 때 경고를 한 번 남긴다
    Given PortalInsecureSkipVerify가 true인 서비스 호스트
    And 메모리 모의 포털이 핸드셰이크를 두 번 거부한 뒤 받는다
    When 서비스가 시작하고 가짜 시계를 연결될 때까지 옮긴다
    Then L11 "포털 인증서 검증을 끕니다(PortalInsecureSkipVerify=true). 운영 환경에서는 쓰지 마세요"가 경고 수준으로 한 번만 남는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-19 @feature @csharp
  Scenario: CA 파일은 시도마다 읽고, 읽지 못하면 그 시도가 실패한다
    Given TlsCaCertPath가 임시 폴더의 없는 파일 "ca.cer"인 서비스 호스트
    And 메모리 모의 포털이 핸드셰이크를 받는다
    When 서비스가 시작하고, 첫 실패 뒤 테스트가 그 경로에 CA 파일을 만들고, 가짜 시계를 대기만큼 옮긴다
    Then 첫 시도는 핸드셰이크를 보내지 않고 L3(원인 "포털 CA 인증서를 읽지 못했습니다: <경로> (FileNotFoundException)")를 남긴다
    And 두 번째 시도는 핸드셰이크를 보내고 연결된다
```

## 4. 연결과 재연결

이 절은 첫 연결, 실패와 끊김 뒤의 재연결 대기, 시간 제한, 상태 사유를 확인합니다. 근거는 BR-17~BR-26입니다.

```gherkin
Feature: 에이전트는 포털이 없어도 기다렸다가 다시 연결한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-20 @unit @csharp
  Scenario: 실패가 이어지면 기준 대기가 두 배씩 늘다 60초에서 멈춘다
    Given 시작값 1, 상한 60인 재연결 계산과 늘 0.5인 난수
    When 연결 시도가 8번 연속 실패한다
    Then 실패 뒤의 대기는 차례로 1, 2, 4, 8, 16, 32, 60, 60초이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-21 @unit @csharp
  Scenario Outline: 대기는 기준 대기에 0.5+r을 곱한 값이다
    Given 기준 대기가 <b>초인 재연결 계산
    When 난수 <r>로 대기를 계산한다
    Then 대기는 <대기>초이다

    Examples:
      | b | r | 대기 |
      | 1 | 0 | 0.5 |
      | 1 | 0.5 | 1.0 |
      | 1 | 0.999 | 1.499 |
      | 60 | 0 | 30.0 |
      | 60 | 0.999 | 89.94 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-22 @unit @csharp
  Scenario: 연결에 성공하면 기준 대기가 시작값으로 돌아간다
    Given 시작값 1, 상한 60이고 실패가 4번 이어져 기준 대기가 16인 재연결 계산
    When 연결에 성공한 뒤 연결이 끊긴다
    Then 끊긴 뒤의 대기는 난수 0.5에서 1.0초이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-23 @unit @csharp
  Scenario: 시작값과 상한을 바꾸면 그 값으로 계산한다
    Given 시작값 5, 상한 12인 재연결 계산과 늘 0.5인 난수
    When 연결 시도가 4번 연속 실패한다
    Then 실패 뒤의 대기는 차례로 5, 10, 12, 12초이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-24 @feature @csharp
  Scenario: 첫 연결은 기다리지 않고, 연결되면 register가 첫 메시지이다
    Given 기본 설정의 서비스 호스트와 핸드셰이크를 받는 메모리 모의 포털
    And 에이전트 IP 원천이 10.0.70.5를 돌려주고 AgentId가 DC01이다
    When 서비스가 시작한다(가짜 시계는 옮기지 않음)
    Then 핸드셰이크 주소는 "wss://mgmt-server:443/ws/agent"이다
    And 메모리 모의 포털이 받은 첫 메시지의 messageType은 register이다
    And L1 "포털에 연결합니다: wss://mgmt-server:443/ws/agent"와 L2 "포털에 연결했고 register를 보냈습니다 (에이전트 ID DC01, 에이전트 IP 10.0.70.5)"가 이 순서로 남는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-25 @feature @csharp
  Scenario: 핸드셰이크가 거부되면 대기 뒤 다시 시도하고 연결되면 register를 보낸다
    Given 기본 설정의 서비스 호스트, 난수 0.5
    And 메모리 모의 포털이 핸드셰이크를 처음 세 번 HTTP 503으로 거부하고 네 번째에 받는다
    When 서비스가 시작하고 가짜 시계를 7초 옮긴다
    Then L3가 차례로 "… HTTP 503 (연속 실패 1번, 1.0초 뒤 다시 시도)", "… (연속 실패 2번, 2.0초 뒤 다시 시도)", "… (연속 실패 3번, 4.0초 뒤 다시 시도)"로 남는다
    And 핸드셰이크는 0초, 1초, 3초, 7초에 갔다
    And 네 번째 연결 뒤 첫 메시지는 register이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-26 @feature @csharp
  Scenario: 핸드셰이크가 30초 안에 끝나지 않으면 시간 초과로 실패한다
    Given 기본 설정의 서비스 호스트와 핸드셰이크에 응답하지 않는 메모리 모의 포털
    When 서비스가 시작하고 가짜 시계를 30초 옮긴다
    Then L3 "포털에 연결하지 못했습니다: 시간 초과 (30000ms) (연속 실패 1번, 1.0초 뒤 다시 시도)"가 남는다
    And 29.9초 시점에는 L3가 아직 없다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-27 @feature @csharp
  Scenario: 연결 실패와 끊김 동안만 상태 사유가 켜진다
    Given 기본 설정의 서비스 호스트
    And 메모리 모의 포털이 첫 핸드셰이크를 거부하고, 두 번째를 받은 뒤 Close(코드 1001)로 닫고, 세 번째를 받는다
    When 서비스가 시작하고 가짜 시계를 세 번째 연결까지 옮긴다
    Then 서비스가 시작한 직후 첫 시도의 결과가 나오기 전에는 상태 사유 "Collector disconnected: WebSocket"이 없다
    And 첫 실패 뒤에는 있고, 두 번째 연결 뒤에는 없고, Close 뒤에는 있고, 세 번째 연결 뒤에는 없다
    And 상태 사유가 켜질 때 "상태 사유: Collector disconnected: WebSocket", 꺼질 때 "상태 사유 해제: Collector disconnected: WebSocket" 로그가 남는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-28 @feature @csharp
  Scenario: 포털이 닫으면 시작값 대기 뒤 다시 연결해 register를 다시 보낸다
    Given 기본 설정의 서비스 호스트, 난수 0.5
    And 메모리 모의 포털이 앞서 2번 거부한 뒤 연결을 받았다
    When 메모리 모의 포털이 Close(코드 1001)를 보낸다
    Then L4 "포털 연결이 끊겼습니다: 포털이 연결을 닫음 (코드 1001) (1.0초 뒤 다시 연결)"이 남는다
    And 1.0초 뒤 다음 핸드셰이크가 가고, 그 연결의 첫 메시지는 register이다
    And 그 사이 연결은 하나뿐이다(이전 소켓은 정리됨)

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-29 @feature @csharp
  Scenario: 메시지 하나를 보내는 데 10초가 넘으면 끊긴 것으로 본다
    Given 연결된 서비스 호스트, HeartbeatIntervalSec 30
    And 메모리 모의 포털이 다음 보내기를 끝내지 않는다
    When 가짜 시계를 heartbeat 차례까지 옮긴 뒤 10초 더 옮긴다
    Then L4 "포털 연결이 끊겼습니다: 보내기 시간 초과 (10000ms) (1.0초 뒤 다시 연결)"이 남는다
    And 상태 사유 "Collector disconnected: WebSocket"이 켜진다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-30 @feature @csharp
  Scenario: 다시 연결을 기다리는 중 서비스가 멈추면 더 시도하지 않는다
    Given 기본 설정의 서비스 호스트와 늘 거부하는 메모리 모의 포털
    And 실패가 5번 이어져 16초 대기 중이다
    When 서비스가 멈춘다
    Then 멈춤은 가짜 시계를 옮기지 않아도 끝난다
    And 멈춘 뒤 가짜 시계를 60초 옮겨도 핸드셰이크는 더 가지 않는다
```

## 5. 봉투와 메시지 종류

이 절은 메시지의 바깥 형식, 메시지 종류 표, 모르는 메시지·옛 이름·읽지 못하는 메시지, 크기 상한, 보내기 순서를 확인합니다. 근거는 BR-27~BR-41입니다.

```gherkin
Feature: 에이전트는 포털과 정해진 봉투와 14개 메시지 종류로만 이야기한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-31 @unit @csharp
  Scenario: register 봉투가 계약 예시와 바이트까지 같다
    Given 예시 값
    When 에이전트가 register 메시지를 만든다
    Then 결과의 UTF-8 바이트는 register.agent.json에서 끝 줄바꿈을 지운 바이트와 같다
    And 최상위 키는 차례로 messageType, agentId, agentIp, payload이다
    And payload 안에 messageType이 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-32 @unit @csharp
  Scenario Outline: 포털 메시지의 내용은 data가 있으면 data, 없으면 객체 전체이다
    Given 포털이 보낸 글자 <글자>
    When 에이전트가 메시지를 읽는다
    Then messageType은 <종류>이고 내용은 <내용>이다

    Examples:
      | 글자 | 종류 | 내용 |
      | {"messageType":"health","data":{"x":1}} | health | {"x":1} |
      | {"messageType":"health"} | health | {"messageType":"health"} |
      | {"messageType":"health","data":null} | health | null |
      | {"messageType":"ldap_config_push","data":{"document":{}}} | ldap_config_push | {"document":{}} |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-33 @unit @csharp
  Scenario: 에이전트가 아는 메시지 종류는 계약 목록 14개와 같다
    Given message-types.tsv의 14줄
    When 에이전트의 메시지 종류 표를 읽는다
    Then 표의 이름, 먼저 보내는 쪽, 맡는 스펙이 파일과 같은 순서로 같다
    And 표에 legacy-types.txt의 이름이 하나도 없다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-34 @feature @csharp
  Scenario Outline: 에이전트가 먼저 보내는 메시지의 응답은 디버그 로그만 남긴다
    Given 연결된 서비스 호스트, 로그 수준 디버그
    When 메모리 모의 포털이 {"messageType":"<종류>","data":{"result":"ok"}}를 보낸다
    Then 디버그 L18 "포털 응답을 받았습니다: <종류>"가 남는다
    And 에이전트는 아무 메시지도 보내지 않는다
    And 경고 이상의 로그가 없다

    Examples:
      | 종류 |
      | register |
      | unregister |
      | heartbeat |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-35 @feature @csharp
  Scenario: 모르는 메시지는 경고만 남기고 연결을 유지한다
    Given 연결된 서비스 호스트
    When 메모리 모의 포털이 {"messageType":"agent_restart"}를 보낸다
    Then L8 "알 수 없는 포털 메시지를 무시합니다: agent_restart"가 경고 수준으로 남는다
    And 에이전트는 응답하지 않는다
    And 이어서 보낸 health 요청에 health로 응답한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-36 @unit @csharp
  Scenario Outline: 옛 이름과 받을 일이 없는 이름은 모르는 메시지이다
    Given 포털이 보낸 {"messageType":"<이름>"}
    When 에이전트가 메시지를 나눈다
    Then 결과는 "모르는 메시지"이고 L8 "알 수 없는 포털 메시지를 무시합니다: <로그 이름>"이다
    And 응답할 메시지가 없다

    Examples:
      | 이름 | 로그 이름 |
      | health_request | health_request |
      | rule_config_pull | rule_config_pull |
      | config_pull | config_pull |
      | config_request | config_request |
      | log_download | log_download |
      | event_failure | event_failure |
      | log_runtime_appended | log_runtime_appended |
      | Health | Health |
      |  |  |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-37 @unit @csharp
  Scenario Outline: 읽지 못하는 메시지는 원인을 남기고 무시한다
    Given 포털이 보낸 <프레임>
    When 에이전트가 메시지를 읽는다
    Then 결과는 "읽지 못함"이고 L9 "포털 메시지를 읽지 못해 무시합니다: <원인>"이다

    Examples:
      | 프레임 | 원인 |
      | 바이너리 프레임 [0x01 0x02] | 텍스트 메시지가 아님 |
      | 텍스트 "hello" | JSON이 아님 |
      | 텍스트 "[1,2]" | JSON 객체가 아님 |
      | 텍스트 "{\"data\":{}}" | messageType 없음 |
      | 텍스트 "{\"type\":\"health\"}" | messageType 없음 |
      | 텍스트 "{\"messageType\":7}" | messageType이 문자열이 아님 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-38 @unit @csharp
  Scenario Outline: 조각을 모은 메시지 크기가 10485760바이트를 넘으면 상한 초과이다
    Given 모두 <조각 수>개 조각으로 온 텍스트 메시지, 합한 크기 <크기>바이트
    When 에이전트가 조각을 모은다
    Then 결과는 <결과>이다

    Examples:
      | 조각 수 | 크기 | 결과 |
      | 1 | 10485760 | 메시지 하나 |
      | 160 | 10485760 | 메시지 하나 |
      | 161 | 10485761 | 상한 초과(마지막 조각을 받는 순간) |
      | 1 | 10485761 | 상한 초과 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-39 @unit @csharp
  Scenario Outline: 뒤 스펙이 맡는 종류는 처리가 붙기 전까지 경고만 남긴다
    Given 처리가 하나도 붙지 않은 메시지 나누기 표
    When 포털이 보낸 {"messageType":"<종류>","data":{}}를 나눈다
    Then 결과는 "아직 처리하지 않음"이고 L17 "아직 처리하지 않는 포털 메시지를 무시합니다: <종류>"이다
    And 응답할 메시지가 없다

    Examples:
      | 종류 |
      | ldap_config_push |
      | ldap_config_pull |
      | rpc_config_push |
      | rpc_config_pull |
      | log_level_change |
      | log_runtime |
      | log_runtime_stop |
      | log_file_list |
      | log_file_download |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-40 @unit @csharp
  Scenario: 처리를 붙이면 그 처리가 대신하고, 한 자리에 두 번 붙일 수 없다
    Given ldap_config_pull 자리에 받은 내용을 기록하는 시험용 처리를 붙인 나누기 표
    When 포털이 보낸 {"messageType":"ldap_config_pull","data":{"a":1}}를 나눈다
    Then 시험용 처리가 내용 {"a":1}로 한 번 불린다
    And L17이 남지 않는다
    And 같은 자리에 처리를 하나 더 붙이려 하면 실패한다
    And register·heartbeat·unregister·health 자리에는 처리를 붙일 수 없다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-41 @feature @csharp
  Scenario: 에이전트는 event_failure를 보내지 않고 정해진 종류만 보낸다
    Given 처리 상한을 넘어 이벤트를 버리고, 메모리 큐가 넘치고, 전송 창구가 예외를 내는 서비스 호스트
    And 메모리 모의 포털이 health 요청과 모르는 메시지를 보낸다
    When 가짜 시계를 heartbeat 차례 세 번까지 옮긴 뒤 서비스가 멈춘다
    Then 메모리 모의 포털이 받은 메시지의 messageType은 모두 register, heartbeat, health 중 하나이다
    And 받은 메시지 어디에도 legacy-types.txt의 이름이 messageType으로 없다
    And 받은 메시지 어디에도 droppedCount 필드가 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-42 @unit @csharp
  Scenario Outline: 로그에 넣는 messageType은 다듬는다
    Given 포털이 보낸 messageType <값>
    When 에이전트가 L8 문구를 만든다
    Then 문구의 messageType 자리는 <로그 글자>이다

    Examples:
      | 값 | 로그 글자 |
      | "a\nb" | a\u000Ab |
      | "x\u001Bz" | x\u001Bz |
      | 'a' 300개 | 'a' 256개 뒤에 … |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-43 @feature @csharp
  Scenario: 상한을 넘는 메시지가 오면 1009로 닫고 다시 연결한다
    Given 연결된 서비스 호스트, 난수 0.5
    When 메모리 모의 포털이 합한 크기 10485761바이트인 텍스트 메시지를 조각 2개로 보낸다
    Then 에이전트가 Close(코드 1009)를 보낸다
    And L10 "포털 메시지가 상한 10485760바이트를 넘어 연결을 닫습니다"와 L4(원인 "메시지 상한 초과")가 남는다
    And 1.0초 뒤 다시 연결해 register를 보낸다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-44 @feature @csharp
  Scenario: heartbeat와 health 응답을 같은 순간에 보내도 프레임이 섞이지 않는다
    Given 연결된 서비스 호스트
    And 메모리 모의 포털이 보내기 하나가 진행 중일 때 다른 보내기가 시작되면 실패로 기록한다
    And 메모리 모의 포털이 각 보내기를 프레임 여러 개로 나눠 받는다
    When heartbeat 차례와 포털의 health 요청이 같은 가짜 시각에 온다
    Then 메모리 모의 포털은 겹친 보내기를 기록하지 않았다
    And 받은 두 메시지는 각각 JSON으로 읽힌다(heartbeat 하나, health 하나)
```

## 6. register, heartbeat, health, unregister

이 절은 네 메시지의 내용과 heartbeat 주기, health 응답, 사용률 계산을 확인합니다. 근거는 BR-42~BR-49입니다.

```gherkin
Feature: 에이전트는 포털에 정해진 형식으로 상태를 보고한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-45 @unit @csharp
  Scenario: 상태 사유가 없는 heartbeat가 계약 예시와 같고 droppedCount가 없다
    Given 예시 값, 상태 사유 없음, 유실 0
    When 에이전트가 heartbeat 메시지를 만든다
    Then 결과는 heartbeat-running.agent.json과 바이트까지 같다
    And payload의 키는 차례로 status, startedAt, message, eventsSecond, eventsMinute, eventsHour, acceptedPerDay, failedCountHour, pendingQueueCount이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-46 @unit @csharp
  Scenario Outline: 상태 사유가 있으면 fail과 이은 사유를 보내고 한글은 \u로 적는다
    Given 예시 값, 유실 7, 상태 사유 <사유>
    When 에이전트가 heartbeat 메시지를 만든다
    Then 결과는 <파일>과 바이트까지 같다

    Examples:
      | 사유 | 파일 |
      | "Collector disconnected: WebSocket" | heartbeat-fail.agent.json |
      | "LDAP rules file invalid: 빈 규칙으로 시작했습니다"와 "Collector disconnected: WebSocket"(사유 순서대로) | heartbeat-fail-korean.agent.json |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-47 @unit @csharp
  Scenario: health 응답이 계약 예시와 같다
    Given 예시 값, 상태 사유 없음, CPU 1.25, 디스크 75, 메모리 3.125
    When 에이전트가 health 응답을 만든다
    Then 결과는 health.agent.json과 바이트까지 같다
    And payload의 키는 차례로 header, status, message, eventsSecond, eventsMinute, eventsHour, acceptedPerDay, failedCountHour, pendingQueueCount, cpuUsage, diskUsage, memoryUsage, startedAt이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-48 @unit @csharp
  Scenario: 종료 heartbeat는 상태 사유가 있어도 off와 graceful shutdown이다
    Given 예시 값, 상태 사유 "Collector disconnected: WebSocket"
    When 에이전트가 종료 heartbeat 메시지를 만든다
    Then 결과는 heartbeat-off.agent.json과 바이트까지 같다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-49 @feature @csharp
  Scenario: heartbeat는 서비스 시작부터 주기마다, 연결된 동안만 나간다
    Given HeartbeatIntervalSec이 30인 서비스 호스트, 난수 0.5
    And 메모리 모의 포털이 0초에 연결을 받고, 45초에 Close로 닫고, 그 뒤 핸드셰이크를 100초까지 거부한 뒤 받는다
    When 가짜 시계를 0초에서 130초까지 1초씩 옮긴다
    Then heartbeat는 30초, 120초에만 간다
    And 60초와 90초의 차례는 건너뛰고, 다시 연결한 뒤 몰아서 보내지 않는다
    And 건너뛴 차례에 대한 로그가 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-50 @unit @csharp
  Scenario Outline: startedAt은 서비스 시작 시각을 UTC 초까지 적는다
    Given 서비스 시작 시각 <시작 시각>
    When 에이전트가 startedAt 글자를 만든다
    Then 결과는 "<startedAt>"이다

    Examples:
      | 시작 시각 | startedAt |
      | 2026-11-19 10:02:03.987 +09:00 | 2026-11-19T01:02:03Z |
      | 2026-11-19 01:02:03.000 +00:00 | 2026-11-19T01:02:03Z |
      | 2026-12-31 23:59:59.999 -05:00 | 2027-01-01T04:59:59Z |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-51 @feature @csharp
  Scenario Outline: health 요청에 같은 이름으로 한 번 응답한다
    Given 연결된 서비스 호스트, 상태 사유 없음
    When 메모리 모의 포털이 <요청>을 보낸다
    Then 에이전트는 messageType이 health인 메시지 하나를 보낸다
    And 그 payload의 header는 {"success":true,"message":""}, status는 running이다

    Examples:
      | 요청 |
      | {"messageType":"health"} |
      | {"messageType":"health","data":{}} |
      | {"messageType":"health","data":{"detail":true}} |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-52 @unit @csharp
  Scenario Outline: 사용률은 정해진 식으로 구하고 둘째 자리까지 반올림한다
    Given 측정 값 <측정>
    When 에이전트가 <항목> 사용률을 계산한다
    Then 결과는 JSON 숫자 <결과>이다

    Examples:
      | 항목 | 측정 | 결과 |
      | CPU | CPU 시간 2초, 지난 시간 10초, 논리 프로세서 4개 | 5 |
      | CPU | CPU 시간 1초, 지난 시간 3초, 논리 프로세서 8개 | 4.17 |
      | 디스크 | 전체 100GB, 남은 공간 25GB | 75 |
      | 디스크 | 전체 3바이트, 남은 공간 2바이트 | 33.33 |
      | 메모리 | 작업 집합 512MB, 실제 메모리 16384MB | 3.13 |
      | 메모리 | 작업 집합 1MB, 실제 메모리 800MB | 0.13 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-53 @unit @csharp
  Scenario: 사용률을 구하지 못하면 0을 보내고 경고는 다시 성공할 때까지 한 번만 남긴다
    Given 디스크 원천이 처음 두 번 IOException을 내고, 세 번째에 성공하고, 네 번째에 다시 IOException을 낸다
    When 에이전트가 health 응답을 네 번 만든다
    Then diskUsage는 차례로 0, 0, 측정 값, 0이다
    And L20 "디스크 사용률을 구하지 못해 0으로 보냅니다: IOException"은 첫 번째와 네 번째에만 남는다
```

## 7. 숫자 세기

이 절은 heartbeat·health의 다섯 숫자와 대기 수를 세는 방법을 확인합니다. 근거는 BR-50~BR-54입니다.

```gherkin
Feature: 에이전트는 처리 수와 유실 수를 시간 칸으로 나눠 센다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-54 @unit @csharp
  Scenario: 초·분 숫자는 1초 칸을 더한 값이다
    Given 서비스가 10:00:00.000에 시작한 숫자 세기와 가짜 시계
    And 10:00:00.2에 처리 수 누적이 3, 10:00:01.5에 5가 된다
    When 10:00:02.1에 다섯 숫자를 읽는다
    Then eventsSecond는 2, eventsMinute는 5, eventsHour는 5, acceptedPerDay는 5이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-55 @unit @csharp
  Scenario: 시간과 하루 숫자는 창을 벗어난 칸을 뺀다
    Given 서비스가 11월 19일 09:00:00에 시작한 숫자 세기
    And 09:10:00에 처리 10건과 유실 2건, 11월 20일 08:30:00에 처리 4건과 유실 1건이 있었다
    And 각 유실을 그 다음 10초 경계에서 집계했다
    When 11월 20일 08:59:59, 09:00:00, 09:30:01에 숫자를 읽는다
    Then 08:59:59에는 acceptedPerDay 14, failedCountHour 1, eventsHour 4이다
    And 09:00:00에는 acceptedPerDay 4, failedCountHour 1, eventsHour 4이다
    And 09:30:01에는 eventsHour 0이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-56 @feature @csharp
  Scenario: failedCountHour는 에이전트와 DLL의 이벤트 유실을 더한다
    Given 연결된 서비스 호스트, 보호 모드 Both
    And LDAP 파이프 수신 버퍼가 가득 차 1건, 읽지 못한 LDAP 줄 1건, 초당 처리 상한 초과 2건, 전송 창구가 보낼 수 없음을 돌려줘 1건, 읽지 못한 RPC 줄 1건을 잃는다
    And 메모리 큐가 넘친 1건은 WAL이 받아 잃지 않는다(PIPE-001 BR-6)
    And LDAP DLL이 dll_counters로 EventsLost 5를 보고한다
    When 가짜 시계를 heartbeat 차례까지 옮긴다
    Then heartbeat의 failedCountHour는 11이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-57 @feature @csharp
  Scenario: pendingQueueCount는 보내는 순간 메모리 큐에 든 수이다
    Given 연결된 서비스 호스트와 이벤트를 받지 않고 붙잡아 두는 가짜 전송 창구
    And LDAP 이벤트 3건과 RPC 이벤트 2건이 메모리 큐에 들어갔다
    When 메모리 모의 포털이 health를 요청한다
    Then 응답의 pendingQueueCount는 5이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-58 @feature @csharp
  Scenario Outline: 켜진 보호의 수만 세고, 다시 시작하면 0부터 센다
    Given 보호 모드 <모드>인 서비스 호스트에 LDAP 이벤트 4건과 RPC 이벤트 6건이 들어왔다
    When 메모리 모의 포털이 health를 요청한다
    Then 응답의 acceptedPerDay는 <수>이다
    And 같은 호스트를 멈췄다 다시 시작한 뒤 첫 heartbeat의 acceptedPerDay와 failedCountHour는 0이다

    Examples:
      | 모드 | 수 |
      | Both | 10 |
      | Ldap | 4 |
      | Rpc | 6 |
```

## 8. 서비스가 멈출 때

이 절은 종료 상태 전송의 순서, 시간 제한, 제거 때의 unregister를 확인합니다. 근거는 BR-55~BR-59입니다.

```gherkin
Feature: 에이전트는 멈출 때 포털에 종료 상태를 알린다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-59 @feature @csharp
  Scenario: 종료 heartbeat와 Close를 보호 경로보다 먼저 보낸다
    Given 연결된 서비스 호스트, 보호 모드 Both
    And 보호 경로가 멈추기 시작한 순간을 기록하는 가짜 Windows 경계
    When 서비스가 멈춘다
    Then 메모리 모의 포털이 받은 마지막 메시지는 status off, message "graceful shutdown"인 heartbeat이다
    And 그 뒤 에이전트가 Close(코드 1000, 설명 "shutdown")를 보낸다
    And 두 일은 보호 경로가 멈추기 시작하기 전에 끝난다
    And L15 "포털에 종료 상태(off)를 보냈습니다"가 남는다
    And unregister는 가지 않는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-60 @feature @csharp
  Scenario: 연결이 없으면 종료 상태를 보내려고 새로 연결하지 않는다
    Given 늘 거부하는 메모리 모의 포털과 서비스 호스트, 실패가 2번 이어졌다
    When 서비스가 멈춘다
    Then 멈춤이 시작된 뒤 핸드셰이크가 가지 않는다
    And L14 "포털에 종료 상태를 보내지 못했습니다: 연결되어 있지 않음"이 경고 수준으로 남는다
    And 보호 경로는 그대로 멈춘다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-61 @feature @csharp
  Scenario Outline: 종료 상태 보내기와 Close는 정해진 시간만 기다린다
    Given 연결된 서비스 호스트와 <늦는 일>을 끝내지 않는 메모리 모의 포털
    When 서비스가 멈춘다
    Then 포털 연결의 멈춤은 가짜 시계로 <기다린 시간>ms 뒤에 끝난다
    And <로그>
    And 보호 경로는 그 뒤에 멈춘다

    Examples:
      | 늦는 일 | 기다린 시간 | 로그 |
      | 종료 heartbeat 보내기 | 5000 | L14 "포털에 종료 상태를 보내지 못했습니다: 시간 초과 (5000ms)"가 남는다 |
      | 종료 heartbeat 보내기와 Close 보내기 | 7000 | L14 "포털에 종료 상태를 보내지 못했습니다: 시간 초과 (5000ms)"가 남는다 |
      | Close 보내기 | 2000 | L15가 남고 L14는 없다 |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-62 @feature @csharp
  Scenario Outline: 제거 중이면 종료 heartbeat 대신 unregister를 보낸다
    Given 연결된 서비스 호스트, "제거 중" 입력이 참이다
    And 메모리 모의 포털의 unregister 받기가 <받기>이다
    When 서비스가 멈춘다
    Then <결과>
    And 종료 heartbeat(status off)는 가지 않는다
    And Close(코드 1000)를 보낸다

    Examples:
      | 받기 | 결과 |
      | 성공 | 메모리 모의 포털이 받은 마지막 메시지는 unregister이고 L16 "포털에 unregister를 보냈습니다"가 남는다 |
      | 오류(IOException "broken") | L21 "포털에 unregister를 보내지 못했습니다: IOException: broken"이 남는다 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-63 @unit @csharp
  Scenario: unregister 봉투가 계약 예시와 같다
    Given 예시 값
    When 에이전트가 unregister 메시지를 만든다
    Then 결과는 unregister.agent.json과 바이트까지 같다
    And payload는 빈 객체 {}이다
```

## 9. 언제 동작하는가

이 절은 포털 연결이 어떤 실행 형태에서 동작하고, 보호 시작과 어떻게 엮이는지 확인합니다. 근거는 BR-60~BR-63입니다.

```gherkin
Feature: 에이전트는 서비스 모드에서만 포털에 연결하고 포털이 보호를 막지 않게 한다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-64 @feature @csharp
  Scenario Outline: 서비스 모드가 아니면 포털에 연결하지 않고 토큰도 읽지 않는다
    Given 실행 형태가 <실행 형태>인 에이전트 호스트
    When 에이전트가 시작한다
    Then 메모리 모의 포털에 핸드셰이크가 가지 않는다
    And 가짜 토큰 원천을 읽은 횟수는 0이다
    And L1·L5·L6·L7이 없다

    Examples:
      | 실행 형태 |
      | 콘솔 실행 |
      | validate 명령 |
      | injection 명령 |
      | filters 명령 |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-65 @feature @csharp
  Scenario: 두 안전 잠금이 모두 거절해도 서비스 모드면 포털에 연결해 fail을 알린다
    Given 서비스 모드이고 계정이 SYSTEM이 아닌 에이전트 호스트(두 보호 모두 시작하지 않음)
    And 핸드셰이크를 받는 메모리 모의 포털
    When 서비스가 시작하고 가짜 시계를 heartbeat 차례까지 옮긴다
    Then 메모리 모의 포털이 register와 heartbeat를 받는다
    And heartbeat의 status는 fail, message는 "DLL not injected into LSASS: 실행 계정이 SYSTEM이 아닙니다; RPC rules not applied by hook: 실행 계정이 SYSTEM이 아닙니다"이다
    And 다섯 숫자와 pendingQueueCount는 0이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-66 @feature @csharp
  Scenario: 포털이 응답하지 않아도 서비스 시작과 보호 시작 경로는 기다리지 않는다
    Given 핸드셰이크에 응답하지 않는 메모리 모의 포털과 서비스 호스트, 보호 모드 Both
    When 서비스가 시작한다(가짜 시계는 옮기지 않음)
    Then 서비스 시작이 끝난다
    And LDAP·RPC 보호 시작 경로가 시작된다
    And 토큰 읽기는 포털 핸드셰이크보다 먼저 일어난다
```

## 10. 실제 소켓과 실제 포털

이 절은 루프백 모의 포털과 실제 포털, 테스트 DC에서 확인할 것을 적습니다. 근거는 BR-65~BR-68입니다.

```gherkin
Feature: 에이전트의 WebSocket 어댑터는 실제 소켓과 실제 포털에서 같은 계약을 지킨다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @PORTAL-001/S-67 @integration @csharp
  Scenario: 루프백 모의 포털에 연결해 헤더를 싣고 register를 보낸다
    Given 설정 값 portal.mockLoopback이 "true"이다
    And 127.0.0.1의 빈 포트 P에서 경로 /ws/agent로 WebSocket을 받는 루프백 모의 포털
    And ServerPortalUrl "http://127.0.0.1:P", 토큰 "tok-it-loop"
    When 에이전트의 WebSocket 어댑터가 연결하고 register를 보낸다
    Then 루프백 모의 포털이 받은 요청 경로는 /ws/agent이고 Authorization 헤더는 "Bearer tok-it-loop"이다
    And 받은 첫 텍스트 프레임은 messageType이 register인 봉투이다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @PORTAL-001/S-68 @integration @csharp
  Scenario: 루프백 모의 포털이 401로 답하면 연결 실패 결과가 HTTP 401이다
    Given 설정 값 portal.mockLoopback이 "true"이다
    And WebSocket 요청에 HTTP 401로 답하는 루프백 모의 포털
    When 에이전트의 WebSocket 어댑터가 연결한다
    Then 결과는 연결 실패이고 원인은 "HTTP 401 (포털 토큰을 확인하세요)"이다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @PORTAL-001/S-69 @integration @csharp
  Scenario: 루프백 모의 포털이 닫으면 어댑터가 끊김을 알린다
    Given 설정 값 portal.mockLoopback이 "true"이다
    And 연결을 받은 뒤 Close(코드 1001)를 보내는 루프백 모의 포털
    When 에이전트의 WebSocket 어댑터가 연결하고 받기를 시작한다
    Then 어댑터는 "포털이 연결을 닫음 (코드 1001)" 끊김을 알린다
    And 어댑터로 다시 연결하면 두 번째 연결이 된다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @PORTAL-001/S-70 @integration @csharp
  Scenario: 루프백 모의 포털이 10MB를 넘는 메시지를 보내면 1009로 닫는다
    Given 설정 값 portal.mockLoopback이 "true"이다
    And 연결 뒤 10485761바이트 텍스트 메시지를 보내는 루프백 모의 포털
    When 에이전트의 WebSocket 어댑터가 받기를 시작한다
    Then 루프백 모의 포털이 받은 Close 코드는 1009이다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @PORTAL-001/S-71 @integration @csharp
  Scenario: 실제 포털에 토큰으로 연결해 register와 heartbeat를 보낸다
    Given 설정 값 portal.url이 있고 비밀 PURPLEX_IT_SECRET_PORTAL_TOKEN이 있다
    When 에이전트의 WebSocket 어댑터가 실제 포털에 연결해 register와 heartbeat를 보낸다
    Then 핸드셰이크가 101로 성공한다
    And 30초 안에 연결이 끊기지 않는다

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @PORTAL-001/S-72 @manual @csharp
  Scenario: 테스트 DC의 에이전트가 실제 포털에 running으로 보이고 health에 응답한다
    Given 테스트 DC에 MSI로 설치하고, 설치 때 넣은 토큰과 사내 CA를 TlsCaCertPath로 둔 에이전트
    And ServerPortalUrl이 https로 시작하는 실제 포털
    When 서비스를 시작하고 포털 화면에서 health를 요청한다
    Then 포털 화면에 에이전트가 running과 서비스 시작 시각으로 보인다
    And health 결과의 CPU·디스크·메모리 사용률이 작업 관리자 값과 크게 다르지 않다
    And 에이전트 로그 파일에 토큰 값이 없다

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @PORTAL-001/S-73 @manual @csharp
  Scenario: 서비스를 멈추면 포털 화면이 off를 보여 준다
    Given S-72의 상태
    When 서비스 관리자에서 서비스를 멈춘다
    Then 포털 화면의 상태가 off(graceful shutdown)로 바뀐다
    And 서비스 멈춤이 정상 종료로 끝난다

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @PORTAL-001/S-74 @manual @csharp
  Scenario: 포털이 몇 분 꺼졌다 돌아오면 에이전트가 저절로 다시 연결한다
    Given S-72의 상태
    When 포털 서버를 5분 멈췄다 다시 켠다
    Then 그동안 에이전트 로그의 L3 대기 값이 늘다가 90초 미만에서 멈춘다
    And 포털이 돌아온 뒤 90초 안에 L2가 남고 상태 사유 "Collector disconnected: WebSocket"이 풀린다
    And 그동안 LDAP·RPC 차단이 계속 동작한다

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @PORTAL-001/S-75 @manual @csharp
  Scenario: 사설 CA가 서명했으면 이름이 다른 주소로도 연결한다
    Given S-72의 상태에서 ServerPortalUrl을 포털 인증서에 없는 IP 주소로 바꾸고 서비스를 다시 시작한다
    When 에이전트가 포털에 연결을 시도한다
    Then 연결된다
    And L3는 남지 않는다
```

## 11. 계약 예시와 startedAt

이 절은 포털이 보내는 요청 예시를 읽는 쪽과, 재연결 뒤의 startedAt을 확인합니다. 근거는 BR-30, BR-43입니다.

```gherkin
Feature: 에이전트는 포털 요청 예시를 읽고 재연결해도 시작 시각을 바꾸지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-001/S-76 @unit @csharp
  Scenario Outline: 포털 요청 예시 파일을 health 요청으로 읽는다
    Given 예시 파일 <파일>의 내용
    When 에이전트가 메시지를 읽고 나눈다
    Then 결과는 health 처리이다

    Examples:
      | 파일 |
      | health-request.portal.json |
      | health-request-data.portal.json |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-001/S-77 @feature @csharp
  Scenario: 다시 연결해도 register의 startedAt은 서비스 시작 시각이다
    Given 가짜 시계 2026-11-19T01:02:03.500Z에 시작한 서비스 호스트
    And 메모리 모의 포털이 연결을 받은 뒤 10분 뒤에 Close로 닫고 다시 받는다
    When 가짜 시계를 두 번째 연결까지 옮긴다
    Then 두 register의 startedAt은 모두 "2026-11-19T01:02:03Z"이다
    And 두 연결 사이의 heartbeat의 startedAt도 같다
```
