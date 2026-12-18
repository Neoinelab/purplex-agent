# PORTAL-005 시나리오

## S-01 DLL의 실제 이벤트 유실 증가분

누적 보고를 반복해서 더하지 않고 DLL 시작과 프로세스를 구분합니다.

@PORTAL-005/S-01 @unit @csharp
```gherkin
Scenario: DLL별 유실 증가분을 센다
  Given 여러 DLL의 누적 보고와 시작 보고가 있다
  When 에이전트가 보고를 처리한다
  Then EventsLost와 OtherLost의 증가분만 더하고 반복 보고는 더하지 않는다
```

## S-02 완료된 10초 칸의 최근 1시간 합계

집계 경계 전에는 유실 합계를 바꾸지 않고 오래된 칸은 제외합니다.

@PORTAL-005/S-02 @unit @csharp
```gherkin
Scenario: 10초마다 유실 수를 합친다
  Given 에이전트와 DLL의 유실 누적 수가 늘었다
  When 집계 시각과 읽는 시각이 바뀐다
  Then 완료된 최근 10초 칸 360개의 유실만 보고한다
```

## S-03 새 포털 필드 이름

같은 예시로 heartbeat와 health의 필드 이름을 확인합니다. 포털 읽기 코드는 저장소 밖에 있으므로 기존 PORTAL-001과 같은 C# 단위 검사로 예시를 대조합니다.

@PORTAL-005/S-03 @unit @csharp
```gherkin
Scenario: 새 필드 이름으로 보고한다
  Given heartbeat와 health 계약 예시가 있다
  When 에이전트가 메시지를 만든다
  Then 새 필드만 있고 acceptedPerDay는 유지된다
```
