# Purplex.Agent.Integration.Tests

외부 시스템 하나와 주고받는 일만 시험하는 프로젝트입니다. 예를 들어 "Collector에 이벤트 한 건을 보내고 응답을 확인한다"는 여기에 둡니다. 제품의 업무 흐름은 시험하지 않습니다. 그런 시험은 `Purplex.Agent.Functional.Tests`에 둡니다.

## 돌리는 방법

이 프로젝트는 기본 `dotnet test`와 게이트가 돌리지 않습니다. 빌드 단계에는 컴파일만 확인합니다. 테스트는 아래 스크립트로 돌립니다.

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-integration-tests.ps1 -Target csharp
```

스크립트가 `tools/integration/integration-tests.local.json`의 값을 환경 변수로 넘깁니다. 그래서 스크립트 없이 직접 돌리면 값을 요구하는 테스트가 실패합니다. 이것은 의도한 동작입니다.

## 테스트를 더하는 방법

- 시스템 이름으로 폴더를 만들고 그 안에 테스트를 둡니다. 지금은 테스트가 없습니다. 첫 외부 연동 스펙이 더합니다.
- 시나리오는 `@integration` 태그를 쓰고, 테스트에는 `[Trait("Scenario", "<ID>/S-NN")]`을 붙입니다.
- 설정 값은 `Purplex.Agent.TestEnvironment`의 `IntegrationValues.Require("collector.url")`로 읽습니다. 값이 없으면 그 케이스만 건너뜁니다. 값이 있는데 연결이 안 되면 실패입니다.
- 새 설정 키는 같은 변경에서 `tools/integration/integration-tests.example.json`에 더합니다.
- 비밀 값은 설정 파일에 넣지 않습니다. 실행하는 사람이 환경 변수 `PURPLEX_IT_SECRET_<이름>`으로 줍니다.
- 서비스 등록, DLL 주입, LSASS 접근은 하지 않습니다. 이런 시험은 사람이 하는 `@manual`입니다.

규칙의 기준은 `docs/specs/HAR-002-test-tiers/spec.md`입니다.
