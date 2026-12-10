# PORTAL-002 시나리오

이 문서는 에이전트가 포털의 규칙 배포·조회를 처리하고, 시작할 때 REST로 규칙을 미리 받는 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있고, 이 문서는 그 규칙의 입력과 기대 결과를 보여 줍니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다. 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳과 등급입니다.

- `@unit`: Core의 순수 계산을 직접 부르는 단위 테스트입니다. unit 등급입니다. `contracts/portal-ws/` 예시 파일을 바이트로 비교하는 시험도 여기에 듭니다. 포털 쪽 코드가 이 저장소에 없어 `@contract`가 아닙니다(spec.md BR-50).
- `@feature`: 실제 Core와 Service 조립을 쓰고, 포털·REST·DLL 보고·공유 메모리·내장 필터 처리·시계만 가짜로 바꾼 시험입니다. unit 등급이고 `Purplex.Agent.Service.Tests`의 `Features/`에 둡니다. 규칙 파일은 임시 폴더의 실제 파일입니다.
- `@integration`: 루프백 모의 포털(`127.0.0.1`의 실제 HTTP·WebSocket 서버)이나 실제 포털을 쓰는 시험입니다. `tools/run-integration-tests.ps1`로만 돌리고 설정 값이 있을 때만 돕니다(spec.md BR-49).
- `@manual`: 사람이 테스트 DC와 실제 포털로 실행합니다. 같은 ID의 항목을 `docs/e2e-test-scenario.md`에 둡니다.
- functional 등급은 지금 구현하지 않으므로 `@functional`이 없습니다.

표기 약속입니다.

- "메모리 모의 포털"은 PORTAL-001과 같은 가짜입니다. 배포·조회 메시지를 에이전트에 넣고, 에이전트가 보낸 응답을 순서대로 기록합니다.
- "메모리 REST 원천"은 선적재 요청의 주소와 헤더를 기록하고, 시도마다 테스트가 정한 결과(HTTP 코드, `Content-Type`, 본문, 시간 초과, 예외)를 돌려주는 가짜입니다.
- "가짜 DLL 보고 공급자"는 LDAP·RPC 파이프의 연결 여부를 정하고, 테스트가 정한 때에 `config_updated`·`config_rejected` 줄을 넣는 가짜입니다. 따로 적지 않으면 LDAP DLL은 연결돼 있습니다.
- "가짜 공유 메모리"는 쓴 문서와 일련번호를 기록하고, 테스트가 정하면 쓰기를 오류 글자로 실패시킵니다.
- "가짜 내장 필터 처리"는 RPC-005의 처리를 부른 횟수를 세고, 테스트가 정한 결과(RPC-005 BR-21 표의 행과 사유 글자)를 돌려줍니다.
- "서비스 호스트"는 서비스 모드이고 SYSTEM 계정인 것으로 꾸민 에이전트 호스트입니다. 따로 적지 않으면 보호 모드는 `Both`이고, LDAP·RPC 시작 때 적용은 이미 끝났고, `LdapRuleApplyTimeoutSec`은 10입니다.
- "문서 L1"은 `{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":"5"},"rules":[{"name":"LAPS 읽기 차단","action":"block","match":{"operations":["search"],"attributes":["ms-Mcs-AdmPwd"]}}]}`이고, "문서 L0"은 디스크에 이미 있던 다른 LDAP 문서입니다. "문서 R1"은 PRD 부록 B.5의 `RpcRuleSet` 문서입니다.
- 응답 문구는 spec.md 4.3절의 ID(M1~M21)로, 로그는 4.4절의 ID(D1~D15)로 부릅니다.

시나리오를 검증 수준별로 나누면 아래와 같습니다.

| 수준 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @csharp` | unit | 12 | S-01~S-07, S-38, S-40, S-43, S-46, S-56 |
| `@feature @csharp` | unit | 45 | S-08~S-37, S-39, S-41, S-42, S-44, S-45, S-47~S-55, S-57 |
| `@integration @csharp` | integration | 3 | S-58~S-60 |
| `@manual @csharp` | 등급 밖(사람) | 3 | S-61~S-63 |
| 합계 | | 63 | |

## 1. 배포 메시지 읽기와 응답 글자

이 절은 배포 메시지에서 규칙 문서를 꺼내는 방법과, 응답의 글자가 포털과의 약속과 같은지 확인합니다. 근거는 BR-1·BR-2·BR-30·BR-31·BR-50입니다.

```gherkin
Feature: 에이전트는 배포 메시지에서 document 문자열을 꺼내고 정해진 글자로 답한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-01 @unit @csharp
  Scenario Outline: 배포 메시지의 document 문자열이 규칙 문서가 된다
    Given 포털 메시지 <메시지>
    When 에이전트가 배포 메시지를 읽는다
    Then 규칙 문서의 바이트는 "<문서>"의 UTF-8 바이트이다

    Examples:
      | 메시지 | 문서 |
      | {"messageType":"rpc_config_push","data":{"document":"{\"kind\":\"RpcRuleSet\"}"}} | {"kind":"RpcRuleSet"} |
      | {"messageType":"ldap_config_push","document":"{\"rules\":[]}"} | {"rules":[]} |
      | {"messageType":"ldap_config_push","data":{"document":""}} | (빈 글자) |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-02 @unit @csharp
  Scenario Outline: document가 없거나 문자열이 아니면 M4로 답한다
    Given 포털 메시지 <메시지>
    When 에이전트가 배포 메시지를 읽는다
    Then 규칙 문서는 없다
    And 응답 payload는 {"header":{"success":false,"message":"규칙 배포 요청에 document 문자열이 없습니다"}}이다

    Examples:
      | 메시지 |
      | {"messageType":"ldap_config_push","data":{"rules":[]}} |
      | {"messageType":"ldap_config_push","data":{"document":{"rules":[]}}} |
      | {"messageType":"rpc_config_push","data":{"document":null}} |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-03 @unit @csharp
  Scenario Outline: 배포·조회 응답의 글자가 계약 예시와 바이트까지 같다
    Given 예시 값 agentId "DC01", agentIp "10.0.70.5"와 <입력>
    When 에이전트가 응답 봉투를 만든다
    Then 만든 바이트가 contracts/portal-ws/<파일>과 같다

    Examples:
      | 입력 | 파일 |
      | LDAP 배포 결과 M1 | ldap-config-push-ok.agent.json |
      | RPC 배포 결과 M2 | rpc-config-push-ok.agent.json |
      | ldap-config-push-kind.portal.json의 검증 결과 | ldap-config-push-kind.agent.json |
      | 오류 두 줄의 검증 결과 | ldap-config-push-invalid.agent.json |
      | ProtectionMode Ldap에서 RPC 배포 | rpc-config-push-off.agent.json |
      | PRD B.5 조회 결과(dllUpdated true) | ldap-config-pull.agent.json |
      | version 없는 RPC 조회 결과(dllUpdated false) | rpc-config-pull-noversion.agent.json |
```

## 2. 원인 나누기와 응답 문구

이 절은 검증 오류 목록으로 원인을 나누는 계산과 응답 문구의 글자를 확인합니다. 근거는 BR-14·BR-21과 4.3절입니다.

```gherkin
Feature: 에이전트는 실패 원인을 나누고 정해진 문구로 적는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-04 @unit @csharp
  Scenario Outline: 검증 오류 목록으로 원인을 나눈다
    Given 배포 종류 LDAP과 검증 오류 목록 <오류들>
    When 에이전트가 실패 응답을 만든다
    Then 응답 메시지는 "<메시지>"이다
    And validation_errors는 오류 목록과 같은 순서의 같은 글자이다

    Examples:
      | 오류들 | 메시지 |
      | ["offset 12: 예상하지 못한 문자입니다 (})"] | JSON 문법 오류: offset 12: 예상하지 못한 문자입니다 (}) |
      | ["kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet)"] | 문서 종류가 맞지 않습니다: kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet) |
      | ["apiVersion: 알 수 없는 형식 버전입니다 (purplex/v2)", "kind: 알 수 없는 문서 종류입니다 (X)"] | 문서 종류가 맞지 않습니다: apiVersion: 알 수 없는 형식 버전입니다 (purplex/v2); kind: 알 수 없는 문서 종류입니다 (X) |
      | ["문서: 최상위는 JSON 객체여야 합니다 (배열)"] | Validation failed: 1 error |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-05 @unit @csharp
  Scenario: 검증 실패 문구는 오류 수를 적고 오류는 받은 순서 그대로 싣는다
    Given 검증 오류 "rules[1].match.atributes: 알 수 없는 키입니다"와 "rules[3]: LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다"
    When 에이전트가 실패 응답을 만든다
    Then 응답 메시지는 "Validation failed: 2 errors"이다
    And validation_errors는 두 오류를 이 순서로 담는다
    And payload의 키 순서는 header, validation_errors이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-06 @unit @csharp
  Scenario Outline: 되돌림 결과 글자는 남은 표시로 정해진다
    Given 되돌리기가 남긴 표시 <표시>
    When 에이전트가 LDAP DLL 거부 응답을 이유 "bad rule"로 만든다
    Then 응답 메시지는 "LDAP DLL이 규칙을 거부했습니다: bad rule (<결과>)"이다

    Examples:
      | 표시 | 결과 |
      | 없음 | 규칙 파일과 공유 메모리를 이전 규칙으로 되돌렸습니다 |
      | 파일을 되돌리지 못함 | 공유 메모리는 되돌렸지만 규칙 파일은 되돌리지 못했습니다 |
      | 공유 메모리를 되돌리지 못함 | 규칙 파일은 되돌렸지만 공유 메모리는 되돌리지 못했습니다 |
      | 둘 다 | 규칙 파일과 공유 메모리를 되돌리지 못했습니다 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-07 @unit @csharp
  Scenario Outline: 응답 문구가 4.3절 글자와 같다
    Given 응답 경우 <경우>
    When 에이전트가 응답 header를 만든다
    Then success는 <성공>이고 message는 "<문구>"이다

    Examples:
      | 경우 | 성공 | 문구 |
      | LDAP DLL 연결 없음 | true | Configuration updated successfully (LDAP DLL이 연결되어 있지 않아 적용은 DLL이 연결된 뒤 확인합니다) |
      | LDAP 보호 꺼짐, 모드 Rpc | false | LDAP 보호가 꺼져 있습니다 (ProtectionMode=Rpc) |
      | RPC 시작 안 됨, 시작 경로 오류 | false | RPC 보호가 시작되지 않았습니다 (시작 경로 오류) |
      | LDAP 차례 없음 | false | LDAP 규칙 처리 차례를 60초 안에 얻지 못해 배포하지 않았습니다 |
      | 파일 저장 실패 IOException | false | 규칙 파일을 저장하지 못해 이전 규칙을 유지합니다: IOException |
      | LDAP 응답 없음 4번 40초, 표시 없음 | false | LDAP DLL의 적용 보고가 없습니다 (no_response, 같은 규칙을 4번 쓰고 40초 기다림) (규칙 파일과 공유 메모리를 이전 규칙으로 되돌렸습니다) |
      | 해시 불일치 | false | LDAP DLL이 보고한 해시가 에이전트와 다릅니다 (DLL은 이 규칙을 적용했고 되돌리지 않았습니다) |
      | 거부 이유 "a\nb" | false | LDAP DLL이 규칙을 거부했습니다: a\u000Ab (규칙 파일과 공유 메모리를 이전 규칙으로 되돌렸습니다) |
      | 처리 예외 InvalidOperationException | false | 규칙 배포를 처리하다 오류가 났습니다 (InvalidOperationException) |
```

## 3. LDAP 배포

이 절은 LDAP 배포의 처리 순서, DLL 보고를 기다리는 방법, 되돌림과 응답을 확인합니다. 근거는 BR-5~BR-9, BR-12~BR-16입니다.

```gherkin
Feature: 에이전트는 LDAP 배포를 저장하고 DLL의 적용을 확인한 뒤 답한다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-08 @feature @csharp
  Scenario: 정상 LDAP 배포는 저장과 공유 메모리 쓰기 뒤 DLL 확인을 받고 성공으로 답한다
    Given 서비스 호스트, 디스크의 ldap-rules.json은 문서 L0
    And 가짜 DLL 보고 공급자는 쓴 문서에 같은 네 값의 config_updated를 보낸다
    When 메모리 모의 포털이 문서 L1을 담은 ldap_config_push를 보낸다
    Then ldap-rules.json의 바이트는 문서 L1 글자의 UTF-8 바이트 그대로이다
    And ldap-rules.json.bak의 바이트는 문서 L0이다
    And 가짜 공유 메모리에 출처 "포털 배포"의 문서가 한 번 쓰였다
    And 응답은 ldap_config_push, payload {"header":{"success":true,"message":"Configuration updated successfully"}} 하나이다
    And 로그에 D1과 D2가 한 번씩 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-09 @feature @csharp
  Scenario: 파일 감시는 배포가 저장한 파일을 운영자 편집으로 다시 처리하지 않는다
    Given S-08처럼 문서 L1의 배포가 성공한 서비스 호스트
    When ldap-rules.json의 변경 알림이 오고 가짜 시계가 500ms 지난다
    Then 가짜 공유 메모리에 더 쓰인 문서가 없다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-10 @feature @csharp
  Scenario: LDAP DLL이 거부하면 되돌리고 거부와 되돌린 사실을 답한다
    Given 서비스 호스트, 디스크는 문서 L0이고 L0이 마지막 적용 문서이다
    And 가짜 DLL 보고 공급자는 새 문서에 이유 "rule parse failed"의 config_rejected를 보낸다
    When 메모리 모의 포털이 문서 L1을 담은 ldap_config_push를 보낸다
    Then ldap-rules.json의 바이트는 문서 L0이다
    And 가짜 공유 메모리에 마지막으로 쓰인 문서는 L0의 문서이고 출처는 "되돌림"이다
    And 응답 메시지는 "LDAP DLL이 규칙을 거부했습니다: rule parse failed (규칙 파일과 공유 메모리를 이전 규칙으로 되돌렸습니다)"이고 success는 false이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-11 @feature @csharp
  Scenario: LDAP 보고가 없으면 같은 규칙을 3번 다시 쓴 뒤 되돌리고 응답 없음으로 답한다
    Given 서비스 호스트, 디스크는 문서 L0이고 L0이 마지막 적용 문서이다
    And 가짜 DLL 보고 공급자는 연결돼 있지만 보고를 보내지 않는다
    When 메모리 모의 포털이 문서 L1을 담은 ldap_config_push를 보내고 가짜 시계가 40초 지난다
    Then 10초, 20초, 30초에 문서 L1이 일련번호를 하나씩 올려 다시 쓰인다
    And ldap-rules.json의 바이트는 문서 L0이다
    And 응답 메시지는 "LDAP DLL의 적용 보고가 없습니다 (no_response, 같은 규칙을 4번 쓰고 40초 기다림) (규칙 파일과 공유 메모리를 이전 규칙으로 되돌렸습니다)"이다
    And 가짜 시계가 39.9초일 때는 아직 응답이 없었다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-12 @feature @csharp
  Scenario: .bak이 없는 첫 배포에 응답이 없으면 파일을 되돌리지 못한 사실을 밝힌다
    Given 서비스 호스트, ldap-rules.json과 .bak이 없고 확인된 문서가 없다
    And 가짜 DLL 보고 공급자는 연결돼 있지만 보고를 보내지 않는다
    When 메모리 모의 포털이 문서 L1을 담은 ldap_config_push를 보내고 가짜 시계가 40초 지난다
    Then ldap-rules.json의 바이트는 문서 L1이다
    And 응답 메시지는 "LDAP DLL의 적용 보고가 없습니다 (no_response, 같은 규칙을 4번 쓰고 40초 기다림) (규칙 파일과 공유 메모리를 되돌리지 못했습니다)"이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-13 @feature @csharp
  Scenario: 해시가 다른 보고는 되돌리지 않고 불일치로 답한다
    Given 서비스 호스트, 디스크는 문서 L0
    And 가짜 DLL 보고 공급자는 새 문서와 일련번호는 같고 RulesetHash가 다른 config_updated를 보낸다
    When 메모리 모의 포털이 문서 L1을 담은 ldap_config_push를 보낸다
    Then ldap-rules.json의 바이트는 문서 L1이다
    And 가짜 공유 메모리에 되돌림 쓰기가 없다
    And 응답 메시지는 M16의 글자이고 success는 false이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-14 @feature @csharp
  Scenario: LDAP DLL이 연결돼 있지 않으면 기다리지 않고 M3으로 답한다
    Given 서비스 호스트, 가짜 DLL 보고 공급자의 LDAP 파이프는 연결돼 있지 않다
    When 메모리 모의 포털이 문서 L1을 담은 ldap_config_push를 보낸다
    Then 가짜 시계를 옮기지 않아도 응답이 하나 있다
    And 응답 success는 true이고 message는 M3의 글자이다
    And ldap-rules.json은 문서 L1이고 가짜 공유 메모리에 새 문서가 쓰였다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-15 @feature @csharp
  Scenario: 보고를 기다리는 중 DLL 연결이 끊기면 바로 M3으로 답한다
    Given 서비스 호스트, 문서 L1의 LDAP 배포가 DLL 보고를 기다리는 중이다
    When 가짜 DLL 보고 공급자가 LDAP 파이프 연결을 끊는다
    Then 응답 success는 true이고 message는 M3의 글자이다
    And ldap-rules.json은 문서 L1 그대로이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-16 @feature @csharp
  Scenario Outline: 검증에 실패한 배포는 아무것도 바꾸지 않고 원인별로 답한다
    Given 서비스 호스트, 디스크는 문서 L0
    When 메모리 모의 포털이 document "<문서>"를 담은 ldap_config_push를 보낸다
    Then ldap-rules.json과 .bak은 바뀌지 않았고 가짜 공유 메모리에 쓰인 문서가 없다
    And 응답 메시지는 "<앞머리>"로 시작하고 validation_errors가 있다
    And 검증 오류마다 로그 D4가 하나씩 있다

    Examples:
      | 문서 | 앞머리 |
      | {"apiVersion":"purplex/v1", | JSON 문법 오류: offset |
      | {"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[]} | 문서 종류가 맞지 않습니다: kind: |
      | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[{"action":"allow"}]} | Validation failed: |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-17 @feature @csharp
  Scenario: 규칙 파일 저장이 실패하면 이전 규칙을 유지하고 M11로 답한다
    Given 서비스 호스트, 디스크는 문서 L0이고 규칙 폴더에 쓰기가 IOException으로 실패하게 꾸몄다
    When 메모리 모의 포털이 문서 L1을 담은 ldap_config_push를 보낸다
    Then ldap-rules.json은 문서 L0이고 임시 파일이 남지 않았다
    And 가짜 공유 메모리에 쓰인 문서가 없다
    And 응답 메시지는 "규칙 파일을 저장하지 못해 이전 규칙을 유지합니다: IOException"이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-18 @feature @csharp
  Scenario: LDAP 공유 메모리 쓰기가 실패하면 저장한 파일을 되돌리고 M12로 답한다
    Given 서비스 호스트, 디스크는 문서 L0이고 가짜 공유 메모리 쓰기는 "객체 권한이 기대와 다릅니다 (Global\PurplexLdapRules)"로 실패한다
    When 메모리 모의 포털이 문서 L1을 담은 ldap_config_push를 보낸다
    Then ldap-rules.json의 바이트는 문서 L0이다
    And 응답 메시지는 "공유 메모리에 쓰지 못했습니다: 객체 권한이 기대와 다릅니다 (Global\PurplexLdapRules) (규칙 파일을 이전 파일로 되돌렸습니다)"이다
    And 상태 사유 "LDAP rules not applied by hook: 객체 권한이 기대와 다릅니다 (Global\PurplexLdapRules)"가 켜져 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-19 @feature @csharp
  Scenario: updatedAt이 없는 배포 문서는 받은 시각을 초 단위로 쓰고 파일 수정 시각도 맞춘다
    Given 서비스 호스트, 가짜 시계는 2026-11-19T10:02:03.987Z이다
    When 메모리 모의 포털이 metadata.updatedAt이 없는 LDAP 문서를 보낸다
    Then 가짜 공유 메모리에 쓰인 문서의 metadata.updatedAt은 "2026-11-19T10:02:03Z"이다
    And ldap-rules.json의 수정 시각(UTC)은 2026-11-19T10:02:03.000Z이다
    And 같은 파일을 시작 때의 방법으로 다시 정규화한 문서 해시가 쓰인 문서의 해시와 같다
```

## 4. RPC 배포와 내장 필터

이 절은 RPC 배포가 DLL 보고를 기다리지 않고, 내장 필터를 다시 처리해 그 결과대로 답하는지 확인합니다. 근거는 BR-10·BR-16~BR-19입니다.

```gherkin
Feature: 에이전트는 RPC 배포 뒤 내장 필터를 다시 처리하고 결과를 답한다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-20 @feature @csharp
  Scenario: 정상 RPC 배포는 저장, 공유 메모리, 내장 필터 처리 뒤 바로 성공으로 답한다
    Given 서비스 호스트, 가짜 내장 필터 처리는 "모든 규칙을 만듦"을 돌려준다
    And 가짜 DLL 보고 공급자는 어떤 RPC 보고도 보내지 않는다
    When 메모리 모의 포털이 rpc-config-push.portal.json을 보낸다
    Then rpc-rules.json의 바이트는 문서 R1 글자 그대로이다
    And 가짜 공유 메모리(RPC)에 새 문서가 한 번 쓰였다
    And 가짜 내장 필터 처리가 공유 메모리 쓰기 뒤에 한 번 불렸다
    And 가짜 시계를 옮기지 않아도 응답 {"header":{"success":true,"message":"RPC rules updated successfully"}}가 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-21 @feature @csharp
  Scenario Outline: 내장 필터가 적용되지 않으면 M13으로 답하고 RPC 규칙은 새 문서로 둔다
    Given 서비스 호스트, 가짜 내장 필터 처리는 "<결과>"와 사유 "<사유>"를 돌려준다
    When 메모리 모의 포털이 rpc-config-push.portal.json을 보낸다
    Then rpc-rules.json은 문서 R1이고 가짜 공유 메모리(RPC)의 현재 문서도 R1이다
    And 응답 success는 false이고 message는 "RPC 규칙은 적용했지만 Windows 내장 RPC 필터를 적용하지 못했습니다: <사유>"이다

    Examples:
      | 결과 | 사유 |
      | 파일을 읽지 못함 | RPC platform filters not applied: 파일을 읽지 못했습니다 (IOException) |
      | 검증·정규화 실패 | RPC platform filters not applied: 파일 검증 실패 (오류 1개) |
      | Windows 적용 실패 | RPC platform filters not applied: 필터 추가 실패 (0x80320009) |
      | Windows 지우기 실패 | RPC platform filters not applied: 이전 필터 지우기 실패 (0x80070005) |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-22 @feature @csharp
  Scenario Outline: 내장 필터가 일부만 적용되거나 지워져도 배포는 성공이다
    Given 서비스 호스트, 가짜 내장 필터 처리는 "<결과>"를 돌려준다
    When 메모리 모의 포털이 rpc-config-push.portal.json을 보낸다
    Then 응답은 성공 M2이다

    Examples:
      | 결과 |
      | 정상이지만 만들지 않은 규칙이 있음 |
      | 경로에 파일이 없음 |
      | 정상이고 rules: [] |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-23 @feature @csharp
  Scenario: 응답 뒤에 온 RPC 거부 보고로 되돌리지 않고 다시 답하지 않는다
    Given 서비스 호스트, RPC 배포 R1이 M2로 응답됐다
    When 가짜 DLL 보고 공급자가 R1의 일련번호로 spoolsv.exe(2048)의 config_rejected를 보낸다
    Then rpc-rules.json과 가짜 공유 메모리(RPC)의 현재 문서는 R1 그대로이다
    And 상태 사유 "RPC rules not applied by hook: DLL이 거부함"으로 시작하는 사유가 켜져 있다
    And 메모리 모의 포털이 받은 rpc_config_push 응답은 하나뿐이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-24 @feature @csharp
  Scenario: RPC 공유 메모리 쓰기가 실패하면 파일을 되돌리고 내장 필터를 처리하지 않는다
    Given 서비스 호스트, 디스크의 rpc-rules.json은 이전 RPC 문서이고 가짜 공유 메모리(RPC) 쓰기는 "객체 권한이 기대와 다릅니다 (Global\PurplexRpcRules)"로 실패한다
    When 메모리 모의 포털이 rpc-config-push.portal.json을 보낸다
    Then rpc-rules.json의 바이트는 이전 RPC 문서이다
    And 가짜 내장 필터 처리는 불리지 않았다
    And 응답 메시지는 "공유 메모리에 쓰지 못했습니다: 객체 권한이 기대와 다릅니다 (Global\PurplexRpcRules) (규칙 파일을 이전 파일로 되돌렸습니다)"이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-25 @feature @csharp
  Scenario: 검증에 실패한 RPC 배포는 내장 필터를 처리하지 않는다
    Given 서비스 호스트
    When 메모리 모의 포털이 opnum 70000인 규칙의 RpcRuleSet 문서를 담은 rpc_config_push를 보낸다
    Then 응답 메시지는 "Validation failed: 1 error"이고 validation_errors에 "rules[0].match.opnum"으로 시작하는 오류가 있다
    And rpc-rules.json은 바뀌지 않았고 가짜 내장 필터 처리는 불리지 않았다
```

## 5. 보호 모드와 시작 상태

이 절은 보호가 꺼졌거나 시작하지 못한 종류의 배포·조회를 거부하는지 확인합니다. 근거는 BR-3·BR-20입니다.

```gherkin
Feature: 에이전트는 보호가 꺼지거나 시작하지 못한 종류의 배포를 받지 않는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-26 @feature @csharp
  Scenario Outline: ProtectionMode가 켜지 않은 종류의 배포와 조회는 M5로 답한다
    Given 보호 모드가 <모드>인 서비스 호스트
    When 메모리 모의 포털이 <메시지>를 보낸다
    Then 응답 payload는 {"header":{"success":false,"message":"<문구>"}}이다
    And 그 종류의 규칙 파일은 바뀌지 않았다

    Examples:
      | 모드 | 메시지 | 문구 |
      | Ldap | rpc-config-push.portal.json | RPC 보호가 꺼져 있습니다 (ProtectionMode=Ldap) |
      | Ldap | {"messageType":"rpc_config_pull"} | RPC 보호가 꺼져 있습니다 (ProtectionMode=Ldap) |
      | Rpc | 문서 L1의 ldap_config_push | LDAP 보호가 꺼져 있습니다 (ProtectionMode=Rpc) |
      | Rpc | ldap-config-pull.portal.json | LDAP 보호가 꺼져 있습니다 (ProtectionMode=Rpc) |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-27 @feature @csharp
  Scenario: SYSTEM이 아닌 계정이면 배포는 거부하고 조회는 파일을 돌려준다
    Given 서비스 모드이지만 실행 계정이 SYSTEM이 아닌 서비스 호스트, 디스크의 ldap-rules.json은 문서 L0
    When 메모리 모의 포털이 문서 L1의 ldap_config_push와 ldap-config-pull.portal.json을 차례로 보낸다
    Then 첫 응답 메시지는 "LDAP 보호가 시작되지 않았습니다 (실행 계정이 SYSTEM이 아닙니다)"이다
    And 둘째 응답은 success true, document는 문서 L0, dllUpdated는 false이다
    And ldap-rules.json은 문서 L0 그대로이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-28 @feature @csharp
  Scenario: LDAP 시작 경로가 함수 위치를 구하지 못했으면 배포를 거부한다
    Given 서비스 호스트, LDAP 시작 경로가 함수 위치를 구하지 못하고 끝났다
    When 메모리 모의 포털이 문서 L1의 ldap_config_push를 보낸다
    Then 응답 메시지는 "LDAP 보호가 시작되지 않았습니다 (함수 위치를 구하지 못했습니다)"이다
    And ldap-rules.json은 바뀌지 않았다
```

## 6. 배포 차례와 겹칠 때의 순서

이 절은 배포가 종류별 차례로 하나씩 처리되고, 시작 때 적용·파일 감시·다른 메시지와 겹칠 때 정해진 순서를 지키는지 확인합니다. spec.md BR-22~BR-29가 동시성을 명시했으므로 동시성 시나리오를 둡니다.

```gherkin
Feature: 에이전트는 배포를 종류별 차례로 하나씩 처리한다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-29 @feature @csharp
  Scenario: 시작 때 적용이 끝나지 않았으면 배포는 그 뒤에 처리된다
    Given 서비스 호스트, LDAP 시작 때 적용이 첫 문서를 아직 쓰지 않았다
    And 메모리 모의 포털이 문서 L1의 ldap_config_push를 보냈다
    When 가짜 시계가 20초 지난 뒤 LDAP 시작 때 적용이 첫 문서를 쓴다
    Then 가짜 공유 메모리(LDAP)에 쓰인 순서는 시작 문서, 문서 L1이다
    And 응답은 성공 M1이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-30 @feature @csharp
  Scenario: 60초 안에 차례가 오지 않으면 처리하지 않고 M7로 답한다
    Given 서비스 호스트, LDAP 시작 때 적용이 끝나지 않는다
    And 메모리 모의 포털이 문서 L1의 ldap_config_push를 보냈다
    When 가짜 시계가 60초 지난다
    Then 응답 메시지는 "LDAP 규칙 처리 차례를 60초 안에 얻지 못해 배포하지 않았습니다"이다
    And ldap-rules.json은 바뀌지 않았다
    And 가짜 시계가 59.9초일 때는 아직 응답이 없었다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-31 @feature @csharp
  Scenario: 같은 종류의 배포 둘은 받은 순서대로 하나씩 끝까지 처리된다
    Given 서비스 호스트, 가짜 DLL 보고 공급자는 쓴 문서마다 2초 뒤 config_updated를 보낸다
    When 메모리 모의 포털이 LDAP 배포 A와 B를 연달아 보낸다
    Then B의 공유 메모리 쓰기는 A의 config_updated 뒤에 있다
    And 응답은 A의 M1, B의 M1 순서로 둘이다
    And ldap-rules.json은 B의 문서이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-32 @feature @csharp
  Scenario: LDAP 배포가 DLL 보고를 기다리는 동안 health와 조회에 바로 답한다
    Given 서비스 호스트, 문서 L1의 LDAP 배포가 DLL 보고를 기다리는 중이다
    When 메모리 모의 포털이 {"messageType":"health"}와 ldap-config-pull.portal.json을 보낸다
    Then 가짜 시계를 옮기지 않아도 health 응답과 ldap_config_pull 응답이 있다
    And ldap_config_pull 응답의 document는 문서 L1이고 dllUpdated는 false이다
    And ldap_config_push 응답은 아직 없다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-33 @feature @csharp
  Scenario: 다른 종류의 배포는 서로 기다리지 않는다
    Given 서비스 호스트, 문서 L1의 LDAP 배포가 DLL 보고를 기다리는 중이다
    When 메모리 모의 포털이 rpc-config-push.portal.json을 보낸다
    Then 가짜 시계를 옮기지 않아도 rpc_config_push 응답 M2가 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-34 @feature @csharp
  Scenario: 배포 처리 중에 온 파일 변경은 배포가 끝난 뒤 처리된다
    Given 서비스 호스트, 문서 L1의 LDAP 배포가 DLL 보고를 기다리는 중이다
    And 운영자가 ldap-rules.json을 문서 L2로 고쳐 변경 알림이 왔고 가짜 시계가 500ms 지났다
    When 가짜 DLL 보고 공급자가 L1에 config_updated를 보낸다
    Then 응답은 성공 M1이다
    And 그 뒤 가짜 공유 메모리(LDAP)에 출처 "운영자 편집"의 문서 L2가 쓰였다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-35 @feature @csharp
  Scenario: 처리 중에 포털 연결이 끊기면 처리를 끝내고 응답은 다시 보내지 않는다
    Given 서비스 호스트, 문서 L1의 LDAP 배포가 DLL 보고를 기다리는 중이다
    And 메모리 모의 포털이 연결을 끊었다
    When 가짜 DLL 보고 공급자가 L1에 config_updated를 보내고, 에이전트가 다시 연결한다
    Then L1은 적용 이력 맨 앞에 있다
    And 다시 연결한 뒤 받은 메시지에 ldap_config_push 응답이 없다
    And 로그에 D2가 한 번 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-36 @feature @csharp
  Scenario: 서비스가 멈추면 저장 전의 배포는 그만두고 응답하지 않는다
    Given 서비스 호스트, LDAP 시작 때 적용이 끝나지 않아 문서 L1의 배포가 차례를 기다린다
    When 서비스가 멈추기 시작한다
    Then ldap-rules.json은 바뀌지 않았다
    And 가짜 공유 메모리에 문서 L1이 쓰이지 않았다
    And 메모리 모의 포털이 받은 ldap_config_push 응답이 없다
```

## 7. 조회와 dllUpdated

이 절은 조회 응답이 디스크 파일 그대로와 정규화한 값, `dllUpdated`를 담는지 확인합니다. 근거는 BR-31~BR-34입니다.

```gherkin
Feature: 에이전트는 조회에 디스크 파일 그대로와 dllUpdated를 답한다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-37 @feature @csharp
  Scenario: LDAP 조회는 파일 바이트 그대로(BOM 제외)와 정규화한 version·updatedAt을 답한다
    Given 서비스 호스트, ldap-rules.json은 UTF-8 BOM 뒤에 들여쓰기와 "*"가 있는 LDAP 문서이고 metadata.version "9", updatedAt "2026-11-02T18:00:00+09:00"이며 파일 수정 시각도 같은 때이다
    When 메모리 모의 포털이 ldap-config-pull.portal.json을 보낸다
    Then 응답 payload 키 순서는 header, document, version, updatedAt, dllUpdated, notInjectedReason이다
    And document는 BOM을 뺀 파일 내용 글자와 같고 들여쓰기와 "*"가 그대로이다
    And version은 "9", updatedAt은 "2026-11-02T09:00:00Z"이다
    And header는 {"success":true,"message":""}이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-38 @unit @csharp
  Scenario: version이 없으면 null을 적고 updatedAt이 없으면 파일 수정 시각을 쓴다
    Given metadata가 없는 RPC 파일 내용과 파일 수정 시각 2026-11-19T01:02:03.456Z
    When 에이전트가 rpc_config_pull 응답 payload를 만든다
    Then payload에 "version":null이 있다
    And updatedAt은 "2026-11-19T01:02:03Z"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-64 @unit @csharp
  Scenario Outline: 직접 고친 파일은 updatedAt에 파일 수정 시각을 답한다
    Given metadata.updatedAt이 <문서>이고 파일 수정 시각이 2026-11-19T01:02:03.456Z인 규칙 파일
    When 에이전트가 조회 응답 payload를 만든다
    Then updatedAt은 "<답>"이다
    Examples:
      | 문서                 | 답                   |
      | 2026-11-20T00:00:00Z | 2026-11-20T00:00:00Z |
      | 2026-11-02T09:00:00Z | 2026-11-19T01:02:03Z |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-65 @unit @csharp
  Scenario: 되돌린 파일은 이전 파일의 수정 시각을 그대로 가진다
    Given 수정 시각이 T0인 규칙 파일에 새 문서를 저장했다
    When .bak으로 되돌린다
    Then 규칙 파일의 수정 시각은 T0이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-39 @feature @csharp
  Scenario Outline: LDAP dllUpdated는 적용 이력 맨 앞의 규칙 묶음 해시로 판단한다
    Given 서비스 호스트, ldap-rules.json은 문서 L1이고 적용 이력은 <이력>이다
    And LDAP DLL은 이벤트 파이프에 연결돼 있다
    When 메모리 모의 포털이 ldap-config-pull.portal.json을 보낸다
    Then 응답의 dllUpdated는 <값>이다

    Examples:
      | 이력 | 값 |
      | 맨 앞 항목의 rulesetHash가 L1의 규칙 묶음 해시 | true |
      | 맨 앞 항목이 L0, 둘째 항목이 L1 | false |
      | 비어 있음 | false |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-40 @unit @csharp
  Scenario Outline: RPC dllUpdated는 세 조건이 모두 맞을 때만 참이다
    Given 파일 문서 해시와 현재 RPC 문서 해시가 <해시>, 적용 프로세스 <적용>, 거부 프로세스 <거부>, 불일치 프로세스 <불일치>
    When 에이전트가 RPC dllUpdated를 판단한다
    Then 결과는 <값>이다

    Examples:
      | 해시 | 적용 | 거부 | 불일치 | 값 |
      | 같음 | lsass.exe(712), spoolsv.exe(2048) | 없음 | 없음 | true |
      | 같음 | 없음 | 없음 | 없음 | false |
      | 같음 | lsass.exe(712) | svchost.exe(900) | 없음 | false |
      | 같음 | lsass.exe(712) | 없음 | svchost.exe(900) | false |
      | 다름 | lsass.exe(712) | 없음 | 없음 | false |
      | 현재 문서 없음 | 없음 | 없음 | 없음 | false |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-41 @feature @csharp
  Scenario Outline: 규칙 파일이 없거나 읽히지 않으면 실패로 답한다
    Given 서비스 호스트, ldap-rules.json이 <상태>
    When 메모리 모의 포털이 ldap-config-pull.portal.json을 보낸다
    Then 응답 payload는 {"header":{"success":false,"message":"<문구>"}}이다
    And 로그에 D14가 있다

    Examples:
      | 상태 | 문구 |
      | 없음 | 규칙 파일이 없습니다: <임시 폴더>\ldap-rules.json |
      | 다른 프로그램이 공유 없이 잠금 | 규칙 파일을 읽지 못했습니다: <임시 폴더>\ldap-rules.json (IOException) |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-42 @feature @csharp
  Scenario: 검증을 통과하지 못하는 파일도 내용 그대로 돌려준다
    Given 서비스 호스트, ldap-rules.json은 모르는 키 하나가 있는 LDAP 문서이고 수정 시각은 2026-11-19T01:02:03.456Z이다
    When 메모리 모의 포털이 ldap-config-pull.portal.json을 보낸다
    Then 응답 header는 {"success":true,"message":"규칙 파일이 검증을 통과하지 못했습니다 (오류 1개)"}이다
    And document는 파일 내용 그대로, version은 null, updatedAt은 "2026-11-19T01:02:03Z", dllUpdated는 false이다
    And dllUpdated 바로 뒤에 notInjectedReason 배열이 있다
```

## 8. 시작 때 REST로 미리 받기

이 절은 선적재의 요청, 재시도, 결과별 처리, 다른 시작 단계와의 순서를 확인합니다. 근거는 BR-35~BR-45입니다.

```gherkin
Feature: 에이전트는 시작할 때 포털 REST로 LDAP·RPC 규칙을 미리 받는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-43 @unit @csharp
  Scenario Outline: 선적재 요청 주소를 만든다
    Given ServerPortalUrl "<포털>", agentId "<ID>"
    When 에이전트가 <종류> 선적재 요청 주소를 만든다
    Then 주소는 "<주소>"이다

    Examples:
      | 포털 | ID | 종류 | 주소 |
      | https://mgmt-server:443 | DC01 | LDAP | https://mgmt-server:443/api/rule/config/export?agent_id=DC01&kind=LdapRuleSet |
      | http://10.0.0.9:18080/ | DC 01 | RPC | http://10.0.0.9:18080/api/rule/config/export?agent_id=DC%2001&kind=RpcRuleSet |
      | https://portal.example/purplex | dc&01 | LDAP | https://portal.example/purplex/api/rule/config/export?agent_id=dc%2601&kind=LdapRuleSet |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-44 @feature @csharp
  Scenario: 첫 시도에 받은 문서가 디스크와 다르면 포털 배포처럼 적용한다
    Given 서비스 호스트, 토큰 T, 디스크의 ldap-rules.json은 문서 L0
    And 메모리 REST 원천은 LDAP 요청에 200, Content-Type "application/json; charset=utf-8", 본문 문서 L1을 돌려준다
    When 서비스가 시작한다
    Then LDAP 요청은 한 번이고 헤더 Authorization "Bearer tok-9f3a-SECRET"와 Accept "application/json"이 있다
    And ldap-rules.json은 문서 L1이고 .bak은 문서 L0이다
    And 가짜 공유 메모리(LDAP)에 시작 문서 뒤에 출처 "포털 배포"의 문서 L1이 쓰였다
    And 로그에 D5와 D10이 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-45 @feature @csharp
  Scenario: 세 번 모두 실패하면 5초 간격 뒤 디스크 규칙으로 진행한다
    Given 서비스 호스트, 메모리 REST 원천은 LDAP 요청마다 HTTP 503을 돌려준다
    When 서비스가 시작하고 가짜 시계가 20초 지난다
    Then LDAP 요청은 세 번이고 시각은 0초, 5초, 10초이다
    And 로그에 D6이 두 번(시도 1/3, 2/3), D7이 한 번(원인 "HTTP 503") 있다
    And ldap-rules.json은 바뀌지 않았고 서비스는 실행 중이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-46 @unit @csharp
  Scenario Outline: 시도 결과를 다시 시도할 실패와 그렇지 않은 경우로 나눈다
    Given 시도 결과 <결과>
    When 에이전트가 시도 결과를 나눈다
    Then 다음 일은 <다음>이고 원인 글자는 "<원인>"이다

    Examples:
      | 결과 | 다음 | 원인 |
      | HTTP 500 | 다시 시도 | HTTP 500 |
      | HTTP 401 | 다시 시도 | HTTP 401 |
      | 10,000ms 초과 | 다시 시도 | 시간 초과 (10000ms) |
      | HttpRequestException "연결 거부" | 다시 시도 | HttpRequestException: 연결 거부 |
      | 200, Content-Type text/html | 디스크 규칙으로 진행 | 응답이 JSON이 아님 (Content-Type text/html) |
      | 200, Content-Type 없음 | 디스크 규칙으로 진행 | 응답이 JSON이 아님 (Content-Type 없음) |
      | 200, application/JSON, 본문 있음 | 받기 성공 | (없음) |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-47 @feature @csharp
  Scenario: 받은 문서가 디스크 파일과 바이트가 같으면 쓰지 않는다
    Given 서비스 호스트, 디스크의 ldap-rules.json은 문서 L1이고 수정 시각은 T0이다
    And 메모리 REST 원천은 LDAP 요청에 200, application/json, 본문 문서 L1(같은 바이트)을 돌려준다
    When 서비스가 시작한다
    Then ldap-rules.json의 수정 시각은 T0 그대로이고 .bak은 생기지 않았다
    And 가짜 공유 메모리(LDAP)에는 시작 문서만 쓰였다
    And 로그에 D8이 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-48 @feature @csharp
  Scenario Outline: 배포된 규칙이 없다는 응답은 다시 시도하지 않는다
    Given 서비스 호스트, 메모리 REST 원천은 LDAP 요청에 <응답>을 돌려준다
    When 서비스가 시작한다
    Then LDAP 요청은 한 번이다
    And 로그에 D9가 있고 ldap-rules.json은 바뀌지 않았다

    Examples:
      | 응답 |
      | 204, 본문 없음 |
      | 200, application/json, 0바이트 본문 |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-49 @feature @csharp
  Scenario: 검증에 실패한 선적재 문서는 거부하고 다시 받지 않는다
    Given 서비스 호스트, 디스크는 문서 L0
    And 메모리 REST 원천은 LDAP 요청에 200, application/json, 조건 없는 allow 규칙의 LdapRuleSet을 돌려준다
    When 서비스가 시작한다
    Then LDAP 요청은 한 번이다
    And ldap-rules.json은 문서 L0이고 가짜 공유 메모리에 시작 문서만 쓰였다
    And 로그에 D4와 "Validation failed: 1 error"가 든 D11이 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-50 @feature @csharp
  Scenario: 한 종류의 실패가 다른 종류를 막지 않는다
    Given 서비스 호스트, 메모리 REST 원천은 LDAP 요청마다 시간 초과, RPC 요청에 200과 문서 R1을 돌려준다
    When 서비스가 시작한다
    Then RPC 요청은 0초에 한 번이고 rpc-rules.json은 가짜 시계 0초 처리 안에 문서 R1이 된다
    And LDAP 요청은 세 번이고 ldap-rules.json은 바뀌지 않았다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-51 @feature @csharp
  Scenario: 보호가 꺼진 종류는 미리 받지 않는다
    Given 보호 모드가 Ldap인 서비스 호스트
    When 서비스가 시작한다
    Then 메모리 REST 원천이 받은 요청은 kind=LdapRuleSet 하나뿐이다
    And 로그에 "<종류>"가 RPC인 D12가 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-52 @feature @csharp
  Scenario: WebSocket 연결은 선적재 받기가 끝난 뒤 시작하고 적용은 기다리지 않는다
    Given 서비스 호스트, LDAP 시작 때 적용이 끝나지 않는다
    And 메모리 REST 원천은 두 요청 모두 200과 디스크와 다른 문서를 돌려준다
    When 서비스가 시작한다
    Then 메모리 모의 포털의 핸드셰이크는 두 REST 응답 뒤에 있다
    And 핸드셰이크 시점에 ldap-rules.json은 아직 바뀌지 않았다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-53 @feature @csharp
  Scenario: 본문이 1,048,576바이트를 넘으면 더 읽지 않고 거부한다
    Given 서비스 호스트, 메모리 REST 원천은 LDAP 요청에 200, application/json, 2,000,000바이트 본문을 돌려준다
    When 서비스가 시작한다
    Then 에이전트가 읽은 본문은 1,048,577바이트 이하이다
    And LDAP 요청은 한 번이고 로그에 "문서: 크기가 상한 1048576바이트를 넘었습니다"가 든 D4가 있다
    And ldap-rules.json은 바뀌지 않았다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-54 @feature @csharp
  Scenario: 5초 기다림 중에 서비스가 멈추면 바로 그만둔다
    Given 서비스 호스트, 메모리 REST 원천은 LDAP 요청마다 HTTP 503을 돌려주고 첫 실패 뒤 5초 기다리는 중이다
    When 서비스가 멈추기 시작한다
    Then LDAP 요청은 한 번뿐이다
    And D7은 남지 않았다
    And 메모리 모의 포털에 핸드셰이크가 없다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-55 @feature @csharp
  Scenario: 선적재 문서를 LDAP DLL이 거부하면 포털 배포처럼 되돌리고 로그로만 남긴다
    Given 서비스 호스트, 디스크는 문서 L0이고 L0이 마지막 적용 문서이다
    And 메모리 REST 원천은 LDAP 요청에 200과 문서 L1을, 가짜 DLL 보고 공급자는 L1에 config_rejected를 돌려준다
    When 서비스가 시작한다
    Then ldap-rules.json은 문서 L0이다
    And 로그에 "LDAP DLL이 규칙을 거부했습니다"가 든 D11이 있다
    And 메모리 모의 포털이 받은 메시지에 ldap_config_push가 없다
```

## 9. 로그와 비밀

이 절은 로그 문구의 글자와, 토큰·문서 내용이 로그에 들어가지 않는지 확인합니다. 근거는 BR-46·BR-47과 4.4절입니다.

```gherkin
Feature: 에이전트는 정해진 로그 문구만 남기고 비밀을 적지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-002/S-56 @unit @csharp
  Scenario Outline: 로그 문구가 4.4절 글자와 같다
    Given 로그 경우 <경우>
    When 에이전트가 로그 글자를 만든다
    Then 글자는 "<문구>"이다

    Examples:
      | 경우 | 문구 |
      | D1, RPC, 312바이트 | 포털 규칙 배포를 받았습니다: RPC (312바이트) |
      | D6, LDAP, HTTP 503, 시도 2 | 포털에서 규칙을 미리 받지 못했습니다: LDAP: HTTP 503 (시도 2/3, 5초 뒤 다시 시도) |
      | D7, LDAP, 시간 초과 | 포털에서 규칙을 미리 받지 못해 디스크 규칙으로 진행합니다: LDAP: 시간 초과 (10000ms) |
      | D12, RPC | 보호가 꺼져 있거나 시작하지 않아 포털에서 규칙을 미리 받지 않습니다: RPC |
      | D13, rpc_config_pull, true | 포털 규칙 조회에 응답했습니다: rpc_config_pull (dllUpdated true) |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-002/S-57 @feature @csharp
  Scenario: 토큰과 규칙 문서 내용은 어느 로그에도 없다
    Given 서비스 호스트, 토큰 T, 메모리 REST 원천은 LDAP 요청에 503을 두 번, 그 뒤 200과 규칙 이름 "SECRET-RULE-NAME"이 든 문서를 돌려준다
    When 서비스가 시작하고 메모리 모의 포털이 같은 문서의 ldap_config_push와 ldap-config-pull.portal.json을 보낸다
    Then 모든 수준의 로그 글자에 "tok-9f3a-SECRET"이 없다
    And 모든 로그 글자에 "SECRET-RULE-NAME"이 없다
```

## 10. 실제 HTTP·WebSocket과 실제 서버

이 절은 실제 소켓을 쓰는 연동과 테스트 DC에서의 끝에서 끝 동작을 확인합니다. 근거는 BR-49와 AC-20·AC-21입니다.

```gherkin
Feature: 실제 포털 연결 위에서 규칙 배포·조회·선적재가 동작한다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration (portal.mockLoopback)
  @PORTAL-002/S-58 @integration @csharp
  Scenario: 루프백 모의 포털의 REST에서 선적재 문서를 받는다
    Given 127.0.0.1의 빈 포트에 연 루프백 모의 포털이 /api/rule/config/export에 200과 rule-export-ldap.portal.json을 돌려준다
    When 에이전트의 REST 어댑터가 LDAP 선적재 요청을 보낸다
    Then 포털이 받은 요청 경로는 "/api/rule/config/export?agent_id=DC01&kind=LdapRuleSet"이다
    And 받은 본문 바이트는 rule-export-ldap.portal.json과 같다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration (portal.mockLoopback)
  @PORTAL-002/S-59 @integration @csharp
  Scenario: 루프백 모의 포털의 WebSocket으로 배포하고 조회하면 같은 문서가 돌아온다
    Given 루프백 모의 포털에 연결된 에이전트, 가짜 DLL 보고 공급자는 연결돼 있지 않다
    When 포털이 문서 L1의 ldap_config_push를 보낸 뒤 ldap_config_pull을 보낸다
    Then 첫 응답 success는 true이다
    And 둘째 응답의 document 글자는 문서 L1과 같다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration (portal.url, PURPLEX_IT_SECRET_PORTAL_TOKEN)
  @PORTAL-002/S-60 @integration @csharp
  Scenario: 실제 포털의 규칙 내보내기 REST가 JSON 규칙 문서를 돌려준다
    Given 설정 값 portal.url과 비밀 환경 변수의 토큰
    When 에이전트의 REST 어댑터가 LDAP 선적재 요청을 보낸다
    Then 응답은 2xx이고 Content-Type은 application/json이다
    And 본문이 비어 있지 않으면 kind가 LdapRuleSet인 JSON 문서이다

  # 위치: docs/e2e-test-scenario.md / 등급: 사람(테스트 DC)
  @PORTAL-002/S-61 @manual @csharp
  Scenario: 테스트 DC에서 포털 LDAP 배포가 차단에 반영되고 dllUpdated가 참이 된다
    Given 에이전트가 설치되어 실제 포털에 연결된 테스트 DC
    When 관리자가 포털에서 ms-Mcs-AdmPwd 검색 차단 LDAP 규칙을 배포한다
    Then 포털이 성공 응답 "Configuration updated successfully"를 보여 준다
    And 다른 PC에서 ms-Mcs-AdmPwd 검색이 막힌다
    And 포털 조회의 dllUpdated가 true이고 document가 배포한 글자와 같다

  # 위치: docs/e2e-test-scenario.md / 등급: 사람(테스트 DC)
  @PORTAL-002/S-62 @manual @csharp
  Scenario: 테스트 DC에서 RPC 배포가 내장 필터를 다시 적용한다
    Given 테스트 DC에서 관리자가 purplex-agent.exe filters remove로 우리 필터를 지웠고 rpc-platform-filters.json에 규칙이 있다
    When 관리자가 포털에서 RPC 규칙을 배포한다
    Then 포털이 성공 응답 "RPC rules updated successfully"를 보여 준다
    And purplex-agent.exe filters가 rpc-platform-filters.json의 규칙을 다시 보여 준다
    And 포털 조회의 dllUpdated가 RPC 프로세스의 적용 보고 뒤 true가 된다

  # 위치: docs/e2e-test-scenario.md / 등급: 사람(테스트 DC)
  @PORTAL-002/S-63 @manual @csharp
  Scenario: 서비스가 꺼진 동안 바뀐 포털 규칙을 재시작 때 미리 받는다
    Given 테스트 DC의 에이전트 서비스를 멈추고 포털에서 LDAP·RPC 규칙을 바꿨다
    When 관리자가 서비스를 시작한다
    Then 에이전트 로그에 LDAP·RPC의 D5와 D10이 있다
    And 두 규칙 파일이 포털의 새 문서와 같고 그 뒤 포털 연결 로그 L2가 있다
```
