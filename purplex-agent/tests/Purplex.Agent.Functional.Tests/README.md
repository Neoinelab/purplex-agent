# Purplex.Agent.Functional.Tests

업무 사용 사례 하나를 가능한 가장 높은 수준에서 끝까지 시험하는 프로젝트입니다. 예를 들어 "규칙을 배포하면 차단 이벤트가 Collector에 도착한다"를 여기에 둡니다. 지금은 Collector와 포털이 없어서 코드 구조만 있습니다.

## 돌리는 방법

이 프로젝트는 기본 `dotnet test`와 게이트가 돌리지 않습니다. 빌드 단계에는 컴파일만 확인합니다. 지금 `tools/run-integration-tests.ps1`은 integration 등급만 돌립니다. 첫 functional 스펙이 이 스크립트의 대상에 이 프로젝트를 더합니다. 그 뒤에는 이 프로젝트의 테스트도 스크립트로만 돌립니다.

## 폴더

| 폴더 | 하는 일 |
| --- | --- |
| `UseCases/` | 파일 하나에 업무 사용 사례 하나를 둡니다 |
| `Systems/` | 외부 시스템 창구 `IExternalSystem`을 둡니다 |
| `Systems/Collector/` | Collector의 mock과 실제 연결을 둡니다 |
| `Systems/Portal/` | 포털의 mock과 실제 연결을 둡니다 |

## 사용 사례를 더하는 방법

1. 시나리오에 `@functional` 태그를 답니다.
2. `Systems/` 아래에 필요한 시스템의 mock이나 실제 연결을 `IExternalSystem`으로 구현합니다.
3. `UseCases/`에 테스트를 더하고 `[Trait("Scenario", "<ID>/S-NN")]`을 붙입니다. 테스트는 `IExternalSystem`만 알면 됩니다. 그래서 mock을 쓰는지 실제 시스템을 쓰는지 몰라도 됩니다.

설정 값은 `Purplex.Agent.TestEnvironment`의 `IntegrationValues.Require`로 읽습니다. 서비스 등록, DLL 주입, LSASS 접근은 하지 않습니다.

규칙의 기준은 `docs/specs/HAR-002-test-tiers/spec.md`입니다.
