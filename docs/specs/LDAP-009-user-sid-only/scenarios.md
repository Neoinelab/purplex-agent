# LDAP-009 시나리오

## 정규화 계약

사용자와 예외 사용자는 표시 이름 없이 SID로 전달합니다.

@LDAP-009/S-01 @contract @csharp @native
```gherkin
Scenario: 사용자와 예외 사용자 정규화에는 SID만 남는다
  Given 사용자와 예외 사용자 이름의 SID를 알고 있다
  When 규칙 문서를 정규화한다
  Then 사용자 목록에는 중복 없는 SID만 남는다
  And C#과 C++는 같은 바이트와 해시를 읽는다
```

## 변환 실패

일부 사용자만 변환된 문서는 전달하지 않습니다.

@LDAP-009/S-02 @unit @native
```gherkin
Scenario: 사용자 하나의 변환 실패는 문서 전체를 거부한다
  Given 여러 사용자 중 하나의 SID를 모른다
  When 규칙 문서를 정규화한다
  Then 문서 전체가 거부되고 실패 위치와 계정이 오류에 있다
```

## SID 판정

표시 이름은 판정 근거가 아닙니다.

@LDAP-009/S-03 @unit @native
```gherkin
Scenario: 표시 이름이 같아도 사용자 SID만 비교한다
  Given 사용자 SID 조건이 있는 차단 규칙이 있다
  When SID가 없거나 다르거나 같은 요청을 판정한다
  Then SID가 같은 요청만 조건에 맞는다
```

## 이전 값 재사용

그룹과 사용자는 실패 정책이 다릅니다.

@LDAP-009/S-04 @unit @csharp
```gherkin
Scenario: 사용자 조회 실패는 이전 SID로 성공 처리하지 않는다
  Given 이전에 계정 SID 조회가 성공했다
  When 같은 계정의 사용자 조회와 그룹 조회가 실패한다
  Then 사용자 조회는 실패하고 그룹 조회는 이전 SID를 반환한다
```

## 포털 보고

마지막 배포 실패는 옛 문서의 적용 이력에 가려지지 않습니다.

@LDAP-009/S-05 @unit @csharp
```gherkin
Scenario: 사용자 변환 실패 후 조회는 실패 사유를 반환한다
  Given 옛 정책은 적용됐고 새 배포의 사용자 변환이 실패했다
  When config pull 응답을 만든다
  Then ruleUpdated는 false이고 message에 실패 계정과 위치가 있다
```

## 재시도

복구는 실제 적용과 구분합니다.

@LDAP-009/S-06 @unit @csharp
```gherkin
Scenario: 조회 복구만으로 적용 성공을 보고하지 않는다
  Given 사용자 변환에 실패한 갱신이 있다
  When 계정 조회만 성공한다
  Then 실패는 실제 적용 확인 전까지 성공으로 바뀌지 않는다
```

## 실제 DC

요청자 토큰은 실제 DC에서 확인합니다.

@LDAP-009/S-07 @manual
```gherkin
Scenario: 실제 요청자 SID로 사용자와 예외 사용자를 판정한다
  Given SID 전용 사용자 차단 규칙과 예외가 적용됐다
  When 이름 캐시가 빈 상태에서 각 사용자가 LDAP 요청을 보낸다
  Then 사용자 SID에 따라 차단하거나 면제한다
```

## 배포와 조회 연결

실패한 문서의 일부를 집행하지 않고, 실제 적용 보고 뒤에만 성공으로 답합니다.

@LDAP-009/S-08 @feature @csharp
```gherkin
Scenario: 사용자 변환 실패는 기존 집행 정책을 유지하고 조회에 보고한다
  Given 기존 정책이 적용됐고 새 문서의 사용자 하나를 변환하지 못한다
  When 새 문서를 포털에서 배포한다
  Then 공유 메모리는 바뀌지 않고 조회는 false와 실패 위치를 반환한다
  And 계정 조회가 복구돼도 재시도한 문서의 DLL 적용 보고 전에는 성공이 아니다
```
