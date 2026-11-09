# purplex-agent/ — C# (.NET 8 Windows Service) 규칙

루트 `AGENTS.md`의 빌드/배포·clean-room 규칙에 더해 `purplex-agent/` 아래 코드에 적용됩니다.
형식(들여쓰기, 괄호, 이름 규칙)은 루트 `.editorconfig`가 강제하므로 여기서는 설계 규칙만 다룹니다.

## 아키텍처 — 의존 방향

```text
Purplex.Agent.Core            모델, 인터페이스(Interfaces/), 검증(Validators/), 순수 로직. I/O 구현 없음.
   ↑
Infrastructure / Communication / Injection    Core 인터페이스의 구현 (파일·FASTER 로그, gRPC/WebSocket, 주입·P/Invoke)
   ↑
Purplex.Agent.Service         컴포지션 루트. DI 등록은 Bootstrap/ 에서만.
```

- Core는 다른 agent 프로젝트를 참조하지 않습니다. 새 외부 I/O가 필요하면 Core에 인터페이스를 두고 바깥 프로젝트에서 구현합니다(포트/어댑터).
- Infrastructure, Communication, Injection끼리는 서로 참조하지 않습니다. 협력이 필요하면 Core 인터페이스를 통합니다.
- 규칙 판정은 `purplex-rules.dll`(P/Invoke)의 책임입니다. 에이전트에 규칙 평가 로직을 다시 만들지 않습니다(PRD D-1). 에이전트는 **정책 검증 + 정규화 + 전달**만 합니다.

## 객체지향 / SOLID

- **SRP**: 클래스 하나는 변경 이유 하나. 큰 모델은 `partial class` 파일로 관심사를 나눕니다.
- **OCP**: 이벤트 종류(LDAP/RPC)나 전송 방식이 늘면 `if/switch`를 늘리지 말고 인터페이스 구현을 추가합니다.
- **DIP**: 생성자 주입만 씁니다. `IServiceProvider`를 서비스 로케이터로 쓰지 않고, 가변 static 상태를 만들지 않습니다.
- 인터페이스는 소비자가 필요한 만큼 작게 만듭니다(ISP). 구현 하나뿐이어도 테스트 경계라면 인터페이스를 둡니다.

## 결합도 · 응집도 (아키텍처 테스트 A1~A12(HAR-001)가 강제, 기존 위반은 `KnownDebt.cs`)

- **협력자 묶음 객체를 주입하지 않습니다 (A11).** 필요한 포트만 생성자로 받고, 4개 이상이면 **역할별** record로 받습니다.
- **Service의 단계 클래스는 DI로 조립합니다.** `Bootstrap/`에 등록하고 `new`로 만들지 않습니다(값 객체·순수 계산기는 예외).
- **가변 콜백 속성 금지 (A8).** `Action<>`/`Func<>` 타입의 `{ get; set; }` 대신 C# `event` 또는 생성자 주입 인터페이스를 씁니다. 불변 record의 `init` 전용 전략 델리게이트는 허용합니다.
- **인터페이스는 계약만 (A9).** default 구현을 두지 않습니다.
- **빈 본문 구현 금지 (A10).** 구현할 일이 없는 멤버는 인터페이스에서 뺍니다.
- **LDAP/RPC 쌍둥이 타입 금지 (A12).** 이벤트 타입만 다른 클래스를 복사하지 말고 제네릭 `<TEvent>` + 프로파일 record로 하나만 둡니다.
- **같은 계산은 한 곳에.** 디스크 사용률, 로컬 IP 같은 OS 조회는 Core 포트 하나와 구현 하나로 둡니다.

## 도메인 모델 (전술적 DDD만)

- 설정/규칙/이벤트 값은 불변 값 객체로: `record` 또는 `init` 전용 속성.
- 입력 정규화는 전용 정규화기, 검증은 `Validators/`에 둡니다. 모델 생성자 곳곳에 흩지 않습니다.
- Aggregate, Repository, Domain Event 같은 전략적 DDD 구조는 도입하지 않습니다(에이전트 규모에 과함).

## 비동기 · 수명 · 오류

- `CancellationToken`은 끝까지 전달합니다(CA2016).
- `.Result` / `.Wait()` / `async void`(이벤트 핸들러 제외) 금지.
- 시간 의존 로직은 `TimeProvider`를 주입받아 테스트에서 제어합니다. 테스트에서 `Thread.Sleep` 대신 제어 가능한 시간을 씁니다.
- catch-all은 워커 루프 경계에서만 두고 반드시 로그를 남깁니다.
- `IDisposable`/`IAsyncDisposable` 구현 시 Dispose 패턴을 지킵니다(CA1816).

## 로깅

- 구조화 템플릿만 사용: `_logger.LogInformation("Applied {RuleCount} rules", count)`. 문자열 보간 금지(CA2254는 빌드 오류).

## 네이티브 경계

- P/Invoke 선언은 `NativeMethods.cs` / `*NativeMethods.cs`에만 둡니다. 핸들은 `SafeHandle`로 감쌉니다.
- `purplex-rules.dll` C 내보내기(검증·정규화·요약)를 P/Invoke로 부릅니다. 공유 메모리 레이아웃이나 이벤트 NDJSON을 바꾸면 네이티브 쪽도 같은 변경에서 함께 고치고 계약 테스트로 확인합니다(`cross-boundary-contracts` Skill).

## 설정 키

- 설정 모델에 키를 추가하거나 기본값을 바꾸면: 기본값 테스트 수정, `appsettings*.json` 확인, `docs/operations.md` 설정 표 갱신(PRD FR-CONFIG-04).

## 패키지

- 버전은 `purplex-agent/Directory.Packages.props`에서만 관리합니다. csproj에는 `<PackageReference Include="..." />`만 씁니다.
- 새 패키지는 결정 지점입니다(스펙에 이유를 적고 추가, `docs/harness-guide.md` 13.4절).

## 테스트 (xUnit)

- 이름: `Method_Scenario_ExpectedResult`. Given/When/Then을 이 세 부분에 담습니다.
- 본문은 Arrange / Act / Assert를 빈 줄로 구분합니다. 표 케이스는 `[Theory]` + `[InlineData]`.
- 목 라이브러리 없이 `tests/*/Fakes/`의 수작업 Fake를 씁니다.
- 스펙 시나리오에서 온 테스트는 `[Trait("Scenario", "<ID>/S-NN")]`을 붙입니다(`tools/check-spec-trace.ps1`이 확인).
- feature 테스트(`@feature`)는 `Features/<Feature>Feature.cs`에 두고 본문을 `// Given`/`// When`(하나)/`// Then`으로 나눕니다. 실제 Core + 어댑터를 조립하고 OS·원격 경계만 대체합니다(`.claude/skills/tdd/references/bdd-csharp.md`).
- 테스트는 세 등급입니다(루트 `AGENTS.md`의 "테스트 등급"). unit은 지금의 테스트 프로젝트에 둡니다.
- `@integration`은 `tests/Purplex.Agent.Integration.Tests/`, `@functional`은 `tests/Purplex.Agent.Functional.Tests/`에 둡니다. 두 프로젝트는 기본 `dotnet test`가 돌리지 않습니다. `tools/run-integration-tests.ps1`이 `-p:PurplexRunTierTests=true`로 돌립니다.
- 등급 테스트의 설정 값은 `Purplex.Agent.TestEnvironment`의 `IntegrationValues.Require("<값 이름>")`로 읽습니다. 값이 없으면 그 케이스만 건너뜁니다. 값이 있는데 연결이 실패하면 실패입니다. 연결 실패를 건너뜀으로 바꾸지 않습니다.
- 제품 프로젝트는 등급 프로젝트와 `Purplex.Agent.TestEnvironment`를 참조하지 않습니다.

## 주석

- 주석과 XML 문서 주석은 한국어, 식별자는 영어(clean-room 금지어 제외).
- 주석은 "왜"만. 멤버는 `///` 한 줄 요약, 파일 상단 설명은 역할·협력자 3줄 이내. C# 언어 설명·폐기된 설계 서술·코드를 되풀이하는 설명은 쓰지 않습니다.
