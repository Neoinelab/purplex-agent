# C# 테스트의 BDD 표기 (xUnit)

새 라이브러리(Reqnroll 등) 없이 xUnit과 표기 규칙만 씁니다. 기준: `docs/harness-guide.md` 7장, `purplex-agent/AGENTS.md`의 테스트 절.

## 1. 단위 테스트 (`@unit`)

- 기존 규칙 그대로: 이름 `Method_Scenario_ExpectedResult`, Arrange / Act / Assert를 빈 줄로 구분, 표 케이스는 `[Theory]` + `[InlineData]`, 수작업 Fake(`Fakes/`).
- 시나리오에서 왔으면 `[Trait("Scenario", "<ID>/S-NN")]`을 붙입니다. 한 테스트가 시나리오 둘을 확인하면 Trait을 둘 붙입니다.
- 첫 특성(`[Fact]`/`[Theory]`) 바로 위에 Trait마다 `// Scenario: <ID>/S-NN <시나리오 설명>` 한 줄을 둡니다. 설명은 `scenarios.md`의 `Scenario:`/`Scenario Outline:` 문장 그대로입니다.
- 테스트 코드의 주석은 모두 한국어입니다. `Scenario:`·`Given`·`When`·`Then`·`And`는 표지어로 두고 뒤 문장을 한국어로 씁니다.

```csharp
// Scenario: RPC-014/S-01 조건 없는 allow 규칙은 오류다
[Theory]
[Trait("Scenario", "RPC-014/S-01")]
[InlineData("allow")]
[InlineData(null)]
public void Validate_AllowRuleWithoutAnyCondition_ReturnsError(string? action)
{
    var config = ConfigWith(new RpcRule { Action = action!, Audit = true });

    var errors = RpcRuleDocumentValidator.Validate(config);

    Assert.Contains("allow rule without any condition", Assert.Single(errors));
}
```

## 2. feature 테스트 (`@feature`)

feature 하나를 자동화 가능한 가장 깊은 경계까지 확인합니다: 실제 Core + 실제 어댑터를 조립하고 OS·원격 경계만 대체합니다.

| 요소 | 규칙 |
| --- | --- |
| 위치 | 대상 테스트 프로젝트의 `Features/<Feature>Feature.cs` |
| 클래스 | Feature 하나. `/// <summary>Feature: ...</summary>` 한 줄 |
| 메서드 | Scenario 하나. 이름 `<상황>_<기대결과>`(영문), `[Fact]` 또는 `[Theory]` + `[Trait("Scenario", ...)]` |
| 본문 | `// Given` → `// When`(정확히 하나) → `// Then`. 조건문·반복문 없음 |
| 단계 | `Given…`/`When…`/`Then…` private 메서드. 한 단계 = 한 가지 일 |
| 자원 | 임시 폴더(테스트마다 새로, `Dispose`에서 삭제), 테스트 고유 이름의 실제 named pipe, 시간은 `TimeProvider` 주입 |
| 대체 | 포털·Collector·purplex-agent.exe처럼 띄울 수 없는 것만 Core 포트의 Fake로. 클래스 summary에 "대체: <이유>" |
| Then | 관찰 가능한 결과만: 반환값·오류, 쓴 파일 내용, 파이프로 나간 JSON, 헬스 상태. 호출 횟수·순서 검증 피함 |

```csharp
/// <summary>Feature: 에이전트는 RPC 규칙 push를 받으면 rpc-rules.json를 다시 쓰고 매니저에 반영을 요청한다. 대체: purplex-agent.exe</summary>
public sealed class RpcConfigPushFeature : IDisposable
{
    // Scenario: RPC-020/S-01 올바른 push는 규칙 파일을 다시 쓰고 반영을 요청한다
    [Fact]
    [Trait("Scenario", "RPC-020/S-01")]
    public async Task ValidPush_RewritesConfAndRequestsUpdate()
    {
        // Given
        GivenEmptyInstallFolder();
        // When
        var result = await WhenPushed(OneBlockRule);
        // Then
        ThenConfContains("fw:uuid:");
        ThenManagerWasAskedTo("/update all");
    }
}
```

## 3. 계약 (`@contract`)

C#↔C++ 형식(파이프 JSON, `rpc-rules.json` 줄, `/injection` 출력)은 양쪽 테스트가 저장소 루트 `contracts/`의 **같은 fixture 파일**을 읽습니다.
C# 쪽은 `ContractSamples.ReadText("rpc-event/allow-full.jsonl")`(Core.Tests의 `Contracts/`)로 읽어 기대 필드를 확인합니다.
fixture를 바꾸는 것은 계약 변경입니다(`cross-boundary-contracts` Skill, 사람 승인).

## 4. 등급 테스트 (`@integration`, `@functional`)

외부 시스템을 쓰는 테스트입니다. 기본 `dotnet test`와 게이트가 돌리지 않으므로 `tools/run-integration-tests.ps1`로 돌립니다(`docs/harness-guide.md` 7.2절).

| 요소 | 규칙 |
| --- | --- |
| 위치 | `@integration`은 `tests/Purplex.Agent.Integration.Tests/<시스템>/`, `@functional`은 `tests/Purplex.Agent.Functional.Tests/UseCases/`. 다른 곳에 두면 게이트 `spec-trace`가 실패합니다 |
| 표시 | 다른 테스트처럼 `[Fact]`·`[Theory]`와 `[Trait("Scenario", ...)]`를 씁니다. 새 패키지와 `[SkippableFact]`는 쓰지 않습니다 |
| 설정 값 | `IntegrationValues.Require("collector.url")`로 읽습니다. 값이 없으면 스크립트가 그 케이스를 건너뜀으로 분류합니다 |
| 연결 실패 | 실패입니다. `catch`로 잡아 건너뜀으로 바꾸지 않습니다 |
| 금지 | 서비스 등록, DLL 주입, LSASS 접근. 이런 시험은 `@manual`입니다 |

새 설정 키는 같은 변경에서 `tools/integration/integration-tests.example.json`에 더합니다.

## 5. 체크리스트

- [ ] 시나리오 ID Trait이 있고, `tools/check-spec-trace.ps1`이 통과한다
- [ ] When이 하나이고 Then이 관찰 가능한 결과만 본다
- [ ] 구현을 지우면 실패한다(red를 실제로 봤다)
- [ ] 임시 자원을 정리하고, 다른 테스트와 이름(파이프·폴더)이 겹치지 않는다
