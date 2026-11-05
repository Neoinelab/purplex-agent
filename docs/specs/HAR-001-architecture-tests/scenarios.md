# HAR-001 시나리오

이 문서는 `spec.md`의 동작을 Given(준비), When(행동), Then(결과)으로 적은 시나리오 모음입니다. 테스트는 이 시나리오를 코드로 옮깁니다.

읽기 전에 알아 둘 표기 약속은 아래와 같습니다.

- 시나리오마다 첫 줄에 태그를 답니다. 태그는 ID 하나, 검증 수준 하나(`@unit` / `@functional` / `@contract` / `@manual`), 언어(`@csharp` / `@powershell`)입니다.
- When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다.
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳을 알려 줍니다(`docs/harness-guide.md` 6장).
- 테스트 프로젝트는 `purplex-agent/tests/Purplex.Agent.Architecture.Tests`이고 담당은 메인 세션입니다. 테스트에는 `[Trait("Scenario", "HAR-001/S-NN")]`을 붙입니다.
- 아래 `<S>`는 그 규칙의 표본 이름공간입니다. 표본은 검사기를 시험하려고 테스트 어셈블리 안에 둔 타입이고, 이름공간은 규칙마다 하나입니다.
- 표본 타입 이름은 예시이며 테스트가 다른 이름을 써도 됩니다.
- 단언은 "결과 키 집합이 정확히 이것"입니다(spec BR-44). 키는 위반 하나를 가리키는 문자열입니다. 기대한 키보다 많아도 적어도 실패합니다.
- 검사기 테스트(S-01~S-32)는 제품 코드를 보지 않고 임시 폴더나 표본으로 검사 범위를 한정합니다. 실제 검사(S-33)는 제품 어셈블리를 보고, S-34는 `KnownDebt.cs`의 항목 수를 봅니다.
- `@manual` 시나리오는 승인 뒤 `docs/e2e-test-scenario.md`에 같은 ID 항목을 둡니다. 실행은 사람이 합니다.

아래 표는 검증 수준별 시나리오 수입니다.

| 수준 | 수 | 시나리오 |
| --- | --- | --- |
| `@unit @csharp` | 33 | S-01~S-32, S-34 |
| `@functional @csharp` | 1 | S-33 (Examples 12행, 규칙마다 테스트 하나) |
| `@manual @powershell` | 1 | S-35 |
| 합계 | 35 | |

## 1. 검사 대상 찾기 (AC-1)

검사기가 `purplex-agent/src`에서 검사할 어셈블리를 빠짐없이 찾는지 확인합니다. 찾지 못하거나 불러올 수 없으면 아무것도 검사하지 않은 채 통과하지 않고 실패해야 합니다. S-01 표의 `(없음)`은 csproj에 `AssemblyName`을 적지 않았다는 뜻이고, `-`는 csproj가 없는 폴더라서 해당하지 않는다는 뜻입니다.

```gherkin
Feature: 아키텍처 게이트는 purplex-agent/src에 있는 프로젝트를 빠짐없이 검사 대상으로 삼는다

  # 위치: Architecture.Tests (임시 폴더에 가짜 src 구조를 만듦)
  @HAR-001/S-01 @unit @csharp
  Scenario: csproj에서 제품 어셈블리 이름을 만든다
    Given 임시 폴더 "purplex-agent/src" 아래에
      | 폴더                          | 파일                                  | AssemblyName  |
      | Purplex.Agent.Core            | Purplex.Agent.Core.csproj             | (없음)        |
      | Purplex.Agent.Infrastructure  | Purplex.Agent.Infrastructure.csproj   | (없음)        |
      | Purplex.Agent.Service         | Purplex.Agent.Service.csproj          | purplex-agent |
      | notes                         | README.md                             | -             |
    And 시작 폴더는 그 아래 "purplex-agent/tests/X/bin/Debug"다
    When 검사 대상 목록을 만든다
    Then 목록은 정확히 ["Purplex.Agent.Core", "Purplex.Agent.Infrastructure", "purplex-agent"]다
    And Communication·Injection 폴더가 없으므로 그 이름은 목록에 없다

  # 위치: Architecture.Tests
  @HAR-001/S-02 @unit @csharp
  Scenario: 폴더는 있는데 불러올 수 없는 어셈블리는 실패한다
    Given 검사 대상 목록에 테스트 프로젝트가 참조하지 않는 "Purplex.Agent.Ghost"가 있다
    When 검사 대상 어셈블리를 불러온다
    Then 실패 메시지는 "검사 대상 어셈블리를 불러올 수 없습니다: Purplex.Agent.Ghost (Purplex.Agent.Architecture.Tests에 ProjectReference를 추가하세요)"다

  # 위치: Architecture.Tests
  @HAR-001/S-03 @unit @csharp
  Scenario Outline: 대상을 찾지 못하면 아무것도 검사하지 않고 통과하지 않는다
    Given <상황>
    When 검사 대상 목록을 만든다
    Then 실패 메시지는 "<메시지>"다
    Examples:
      | 상황                                              | 메시지                                                                   |
      | 시작 폴더 위 어디에도 purplex-agent/src가 없다     | purplex-agent/src 폴더를 찾지 못했습니다 (시작: <시작 폴더>)              |
      | purplex-agent/src는 있지만 csproj가 있는 폴더가 0개 | 검사 대상 어셈블리를 찾지 못했습니다 (purplex-agent/src 아래 csproj 0개) |
```

## 2. 부채 비교 (AC-2, AC-3)

현재 위반 키와 `KnownDebt.cs` 목록을 비교한 결과와 실패 메시지 형식을 확인합니다. 컴파일러나 도구가 만든 코드가 규칙 대상에서 빠지는지도 확인합니다. `N.T::_a`는 타입 `N.T`의 멤버 `_a`를 가리키는 예시 키입니다. 규칙 머리는 실패 메시지 맨 앞의 `[A7 인터페이스 크기]` 같은 부분입니다.

```gherkin
Feature: 위반은 부채 목록과 비교되고, 목록은 줄어들기만 한다

  # 위치: Architecture.Tests (비교 단언을 입력 집합으로 직접 부름)
  @HAR-001/S-04 @unit @csharp
  Scenario Outline: 위반 집합과 부채 목록이 같으면 통과한다
    Given 규칙 A4의 현재 위반 키 <위반>
    And KnownDebt A4 목록 <부채>
    When 부채 비교를 한다
    Then 통과한다
    Examples:
      | 위반             | 부채             |
      | []               | []               |
      | ["N.T::_a"]      | ["N.T::_a"]      |

  # 위치: Architecture.Tests
  @HAR-001/S-05 @unit @csharp
  Scenario: 새 위반은 규칙 머리와 함께 실패한다
    Given 규칙 A7의 현재 위반 [("N.IBig", 세부 "멤버 9개"), ("N.IAlpha", 세부 "멤버 8개")]
    And KnownDebt A7 목록 []
    When 부채 비교를 한다
    Then 실패 메시지는 정확히 아래 세 줄이다
      """
      [A7 인터페이스 크기] 새 위반 2건 — 코드를 고치세요(KnownDebt에 더하지 않습니다)
        N.IAlpha  (멤버 8개)
        N.IBig  (멤버 9개)
      """

  # 위치: Architecture.Tests
  @HAR-001/S-06 @unit @csharp
  Scenario: 해소된 부채가 목록에 남아 있으면 실패한다
    Given 규칙 A4의 현재 위반 []
    And KnownDebt A4 목록 ["N.T::_a"]
    When 부채 비교를 한다
    Then 실패 메시지는 "[A4 가변 static 금지] 해소된 부채 1건 — KnownDebt.cs의 A4 목록에서 지우세요"로 시작한다
    And 다음 줄은 "  N.T::_a"다

  # 위치: Architecture.Tests
  @HAR-001/S-07 @unit @csharp
  Scenario: 새 위반·해소·중복이 함께 있으면 세 블록을 정해진 순서로 쓴다
    Given 규칙 A4의 현재 위반 ["N.T::_b", "N.T::_c"]
    And KnownDebt A4 목록 ["N.T::_a", "N.T::_c", "N.T::_c"]
    When 부채 비교를 한다
    Then 실패 메시지의 블록 머리는 순서대로 "새 위반 1건", "해소된 부채 1건", "KnownDebt 중복 항목 1건"이다
    And 새 위반 블록의 키는 "N.T::_b", 해소 블록의 키는 "N.T::_a", 중복 블록의 키는 "N.T::_c"다

  # 위치: Architecture.Tests
  @HAR-001/S-08 @unit @csharp
  Scenario: 한 블록이 30건을 넘으면 나머지를 한 줄로 줄인다
    Given 규칙 A4의 현재 위반 키 45개("N.T::_f00"~"N.T::_f44")와 빈 KnownDebt 목록
    When 부채 비교를 한다
    Then 머리 줄은 "[A4 가변 static 금지] 새 위반 45건 — 코드를 고치세요(KnownDebt에 더하지 않습니다)"다
    And 키 줄은 서수 정렬된 처음 30개이고 31번째 줄은 "  … 외 15건"이다

  # 위치: Architecture.Tests (표본: 람다·async를 가진 타입, [GeneratedCode] 타입, [GeneratedRegex] 부분 메서드)
  @HAR-001/S-09 @unit @csharp
  Scenario: 컴파일러·도구 생성 코드는 규칙 대상이 아니다
    Given <S>에 정적 람다를 쓰는 사용자 타입, async 메서드를 가진 사용자 타입, [GeneratedCode]가 붙고 쓰기 가능한 정적 필드와 public set 대리자 속성을 가진 타입, [GeneratedRegex] 부분 메서드를 가진 타입이 있다
    When <S>를 범위로 A4와 A8을 검사한다
    Then 두 규칙의 결과 키 집합은 모두 비어 있다
```

## 3. 규칙별 검사기 (AC-4 ~ AC-15)

아래 절들은 규칙마다 검사기가 위반 표본을 정확한 키로 잡는지, 허용 표본은 잡지 않는지 확인합니다.

### A1 `의존 방향`

어셈블리 참조가 스펙의 허용표를 따르는지 확인합니다. Feature 문장의 `←`는 오른쪽이 왼쪽을 참조한다는 뜻입니다. Examples의 `[]`는 위반이 없다는 뜻입니다. `Serilog`는 에이전트 어셈블리가 아니어서 A1이 보지 않습니다.

```gherkin
Feature: 어셈블리 참조는 Core ← 어댑터 ← Service 방향만 허용된다

  # 위치: Architecture.Tests (입력: 제품 어셈블리 이름·역할과 참조 이름 목록)
  @HAR-001/S-10 @unit @csharp
  Scenario Outline: 허용표대로 참조를 판정한다
    Given 제품 어셈블리 Core, Infrastructure, Communication, Injection, Service(어셈블리 이름 purplex-agent)
    And "<참조하는 쪽>"이 "<참조된 쪽>"을 참조한다
    When A1을 검사한다
    Then 결과 키 집합은 <결과>다
    Examples:
      | 참조하는 쪽                  | 참조된 쪽                     | 결과                                                            |
      | Purplex.Agent.Infrastructure | Purplex.Agent.Core            | []                                                              |
      | purplex-agent                | Purplex.Agent.Infrastructure  | []                                                              |
      | purplex-agent                | Purplex.Agent.Injection       | []                                                              |
      | Purplex.Agent.Infrastructure | Serilog                       | []                                                              |
      | Purplex.Agent.Core           | Purplex.Agent.Infrastructure  | ["Purplex.Agent.Core -> Purplex.Agent.Infrastructure"]          |
      | Purplex.Agent.Infrastructure | Purplex.Agent.Communication   | ["Purplex.Agent.Infrastructure -> Purplex.Agent.Communication"] |
      | Purplex.Agent.Injection      | purplex-agent                 | ["Purplex.Agent.Injection -> purplex-agent"]                    |
      | Purplex.Agent.Core           | Purplex.Agent.Core.Tests      | ["Purplex.Agent.Core -> Purplex.Agent.Core.Tests"]              |

  # 위치: Architecture.Tests
  @HAR-001/S-11 @unit @csharp
  Scenario: 역할을 정할 수 없는 제품 어셈블리는 위반이다
    Given 제품 어셈블리에 폴더 "Purplex.Agent.Telemetry"가 더해졌고 참조는 Purplex.Agent.Core 하나다
    When A1을 검사한다
    Then 결과 키 집합은 ["Purplex.Agent.Telemetry: 의존 방향 표에 없음"]이다
```

### A2 `Core I/O 금지`

Core가 공유 프레임워크 밖의 어셈블리를 참조하거나 금지 API를 쓰면 잡는지, 순수 API는 허용하는지 확인합니다. "Core 대역"은 표본을 Core 대신 검사한다는 뜻입니다. 키의 `get_UtcNow`는 `DateTime.UtcNow` 속성을 읽는 메서드의 이름입니다.

```gherkin
Feature: Core는 I/O·OS 조회를 직접 하지 않고 포트만 둔다

  # 위치: Architecture.Tests (입력: Core 참조 이름 목록, 프레임워크 이름 집합)
  @HAR-001/S-12 @unit @csharp
  Scenario: Core는 공유 프레임워크 밖 어셈블리를 참조하지 않는다
    Given Core 참조 ["System.Runtime", "System.Collections", "System.Text.Json", "Serilog", "Purplex.Agent.Infrastructure"]
    And 프레임워크 이름 집합은 ["System.Runtime", "System.Collections", "System.Text.Json"]이다
    When A2 참조 검사를 한다
    Then 결과 키 집합은 정확히 ["Purplex.Agent.Core -> Serilog"]다

  # 위치: Architecture.Tests (표본 타입이 Core 대역)
  @HAR-001/S-13 @unit @csharp
  Scenario Outline: 금지 API 사용을 감싼 사용자 타입 키로 잡는다
    Given <S>의 사용자 타입 "<타입>"이 <사용>
    When <S>를 Core 대역으로 A2 IL·P/Invoke 검사를 한다
    Then 결과 키 집합은 ["<키>"]다
    Examples:
      | 타입         | 사용                                               | 키                                                    |
      | FileUser     | File.ReadAllText를 부른다                          | <S>.FileUser -> System.IO.File::ReadAllText           |
      | EnvUser      | Environment.GetEnvironmentVariable을 부른다        | <S>.EnvUser -> System.Environment::GetEnvironmentVariable |
      | ClockUser    | DateTime.UtcNow를 읽는다                           | <S>.ClockUser -> System.DateTime::get_UtcNow          |
      | HttpUser     | new HttpClient()를 만든다                          | <S>.HttpUser -> System.Net.Http.HttpClient::.ctor     |
      | PathReader   | new StreamReader("a.txt")를 만든다                 | <S>.PathReader -> System.IO.StreamReader::.ctor       |
      | LambdaUser   | 람다 안에서 Directory.Exists를 부른다              | <S>.LambdaUser -> System.IO.Directory::Exists         |
      | AsyncUser    | async 메서드 안에서 File.ReadAllTextAsync를 기다린다 | <S>.AsyncUser -> System.IO.File::ReadAllTextAsync     |
      | NativeMethods | DllImport 메서드 Ping을 선언한다                  | <S>.NativeMethods::Ping -> P/Invoke                   |

  # 위치: Architecture.Tests
  @HAR-001/S-14 @unit @csharp
  Scenario: 순수 API는 Core에서 허용된다
    Given <S>의 사용자 타입이 Path.Combine, Environment.NewLine, new StreamReader(Stream), IPAddress.Parse, 주입받은 TimeProvider의 GetUtcNow를 쓴다
    When <S>를 Core 대역으로 A2 IL·P/Invoke 검사를 한다
    Then 결과 키 집합은 비어 있다
```

### A3 `서비스 로케이터 금지`

`IServiceProvider`를 가진 필드, 속성, 매개변수를 잡는지 확인합니다. 컴포지션 루트(객체를 만들어 연결하는 곳)의 이름공간과 그 아래만 예외인지도 확인합니다. 테스트에서는 `<S>.Bootstrap`이 실제 `Bootstrap` 이름공간을 대신합니다.

```gherkin
Feature: IServiceProvider는 컴포지션 루트(Bootstrap) 밖에서 쓰지 않는다

  # 위치: Architecture.Tests
  @HAR-001/S-15 @unit @csharp
  Scenario Outline: IServiceProvider를 받는 자리를 잡는다
    Given <S>의 타입 "Holder"가 <자리>로 IServiceProvider를 가진다
    When 컴포지션 루트 이름공간을 "<S>.Bootstrap"으로 두고 A3을 검사한다
    Then 결과 키 집합은 ["<키>"]다
    Examples:
      | 자리                          | 키                              |
      | 필드 _services                | <S>.Holder::_services           |
      | 속성 Services                 | <S>.Holder::Services            |
      | 생성자 매개변수 services       | <S>.Holder::.ctor/services      |
      | 메서드 Run의 매개변수 provider | <S>.Holder::Run/provider        |

  # 위치: Architecture.Tests
  @HAR-001/S-16 @unit @csharp
  Scenario Outline: 컴포지션 루트 이름공간과 그 아래만 예외다
    Given 이름공간 "<이름공간>"의 타입이 생성자로 IServiceProvider를 받는다
    When 컴포지션 루트 이름공간을 "<S>.Bootstrap"으로 두고 A3을 검사한다
    Then 그 타입의 위반 수는 <수>다
    Examples:
      | 이름공간                 | 수 |
      | <S>.Bootstrap            | 0  |
      | <S>.Bootstrap.Hosting    | 0  |
      | <S>.BootstrapTools       | 1  |
      | <S>.Workers              | 1  |
```

### A4 `가변 static 금지`

쓰기 가능한 정적 멤버와 가변 컬렉션을 잡는지, 만든 뒤 바뀌지 않는 정적 멤버는 허용하는지 확인합니다.

```gherkin
Feature: 사용자 타입은 쓰기 가능한 정적 상태를 두지 않는다

  # 위치: Architecture.Tests
  @HAR-001/S-17 @unit @csharp
  Scenario: 쓰기 가능한 정적 필드·속성과 가변 컬렉션을 잡는다
    Given <S>의 타입 "Holder"에 아래 정적 멤버가 있다
      | 선언                                              |
      | private static int _count (값을 바꾸는 메서드 있음) |
      | [ThreadStatic] private static int _slot           |
      | public static string Mode { get; set; }           |
      | public static int Level { get; private set; }     |
      | private static readonly List<string> _names       |
      | private static readonly string[] _allowed         |
      | public static event Action? Changed               |
    When <S>를 범위로 A4를 검사한다
    Then 결과 키 집합은 정확히 ["<S>.Holder::Changed", "<S>.Holder::Level", "<S>.Holder::Mode", "<S>.Holder::_allowed", "<S>.Holder::_count", "<S>.Holder::_names", "<S>.Holder::_slot"]다

  # 위치: Architecture.Tests
  @HAR-001/S-18 @unit @csharp
  Scenario: 불변 정적 멤버는 허용된다
    Given <S>의 타입에 const int, static readonly string, static readonly TimeSpan, static readonly IReadOnlyList<string>, static readonly FrozenSet<string>, static readonly ImmutableArray<int>, static 속성 "=> 1", static 속성 "{ get; }"이 있다
    When <S>를 범위로 A4를 검사한다
    Then 결과 키 집합은 비어 있다
```

### A5 `P/Invoke 위치`

P/Invoke(C#에서 네이티브 DLL 함수를 부르는 기능) 선언이 이름이 `NativeMethods`로 끝나는 타입에만 있는지 확인합니다. `SampleNativeMethods+Inner`는 `SampleNativeMethods` 안에 중첩된 타입 `Inner`를 뜻합니다.

```gherkin
Feature: P/Invoke 선언은 이름이 NativeMethods로 끝나는 타입에만 둔다

  # 위치: Architecture.Tests (LibraryImport 표본은 소스 생성기가 만든 내부 선언까지 포함)
  @HAR-001/S-19 @unit @csharp
  Scenario Outline: 선언 타입 이름으로 P/Invoke 위치를 판정한다
    Given <S>의 "<타입>"에 <선언> 메서드 Ping이 있다
    When <S>를 범위로 A5를 검사한다
    Then 결과 키 집합은 <결과>다
    Examples:
      | 타입                       | 선언          | 결과                                    |
      | NativeMethods              | DllImport     | []                                      |
      | SampleNativeMethods        | DllImport     | []                                      |
      | SampleNativeMethods+Inner  | DllImport     | []                                      |
      | SampleNativeMethods        | LibraryImport | []                                      |
      | NativeMethodsHelper        | DllImport     | ["<S>.NativeMethodsHelper::Ping"]       |
      | RulesWrapper               | DllImport     | ["<S>.RulesWrapper::Ping"]              |
      | RulesWrapper               | LibraryImport | ["<S>.RulesWrapper::Ping"]              |
```

### A6 `record 불변`

record의 값을 바꿀 수 있는 setter와 필드를 잡는지, 값을 바꿀 수 없는 record와 일반 클래스는 허용하는지 확인합니다.

```gherkin
Feature: record는 만든 뒤 바뀌지 않는다

  # 위치: Architecture.Tests
  @HAR-001/S-20 @unit @csharp
  Scenario: record의 init 아닌 setter와 가변 필드를 잡는다
    Given <S>에 아래 record가 있다
      | 선언                                                  |
      | record class Loose { public int A { get; set; } }     |
      | record class Hidden { public int B { get; private set; } } |
      | record struct Point(int X, int Y)                      |
      | record class Open { public int C; }                    |
    When <S>를 범위로 A6을 검사한다
    Then 결과 키 집합은 정확히 ["<S>.Hidden::B", "<S>.Loose::A", "<S>.Open::C", "<S>.Point::X", "<S>.Point::Y"]다

  # 위치: Architecture.Tests
  @HAR-001/S-21 @unit @csharp
  Scenario: 불변 record와 일반 클래스는 허용된다
    Given <S>에 위치 지정 record class, { get; init; } 속성 record, { get; } 속성 record, readonly record struct, { get; set; } 속성을 가진 일반 클래스가 있다
    When <S>를 범위로 A6을 검사한다
    Then 결과 키 집합은 비어 있다
```

### A7 `인터페이스 크기`

인터페이스에 선언된 멤버 수가 7개를 넘으면 잡는지 확인합니다. 상속한 멤버는 세지 않으므로 `IChild`는 4개로 셉니다.

```gherkin
Feature: 인터페이스는 소비자가 필요한 만큼만 작게 둔다

  # 위치: Architecture.Tests
  @HAR-001/S-22 @unit @csharp
  Scenario Outline: 선언 멤버가 7개를 넘으면 위반이다
    Given <S>의 인터페이스 "<인터페이스>"가 <구성>
    When <S>를 범위로 A7을 검사한다
    Then 결과는 <결과>다
    Examples:
      | 인터페이스 | 구성                                              | 결과                                     |
      | IEight     | 메서드 5개, 속성 2개, 이벤트 1개를 선언한다         | 키 "<S>.IEight", 세부 "멤버 8개"          |
      | ISeven     | 메서드 5개, 속성 2개를 선언한다                    | 위반 없음                                |
      | IChild     | 메서드 4개를 선언하고 메서드 4개인 IParent를 상속한다 | 위반 없음(IParent도 위반 없음)            |
```

### A8 `가변 콜백 금지`

밖에서 바꿀 수 있는 대리자(delegate) 속성과 필드를 잡는지, 바꿀 수 없는 형태는 허용하는지 확인합니다.

```gherkin
Feature: 콜백은 event나 생성자 주입으로 받고 바꿀 수 있는 속성으로 두지 않는다

  # 위치: Architecture.Tests
  @HAR-001/S-23 @unit @csharp
  Scenario: 바꿀 수 있는 대리자 속성·필드를 잡는다
    Given <S>의 클래스 "Hooks"에 아래 인스턴스 멤버가 있다
      | 선언                                        |
      | public Action? OnChanged { get; set; }      |
      | public Func<int>? Next { get; internal set; } |
      | public SampleHandler? Handler { get; set; } |
      | public Action? Raw;                          |
    When <S>를 범위로 A8을 검사한다
    Then 결과 키 집합은 정확히 ["<S>.Hooks::Handler", "<S>.Hooks::Next", "<S>.Hooks::OnChanged", "<S>.Hooks::Raw"]다

  # 위치: Architecture.Tests
  @HAR-001/S-24 @unit @csharp
  Scenario: event·init 전용·private set·readonly 필드는 허용된다
    Given <S>에 public event Action? Changed, record의 Func<int> Pick { get; init; }, Action? Inner { get; private set; }, private readonly Action _done(생성자에서 받음), Action Fixed { get; }가 있다
    When <S>를 범위로 A8을 검사한다
    Then 결과 키 집합은 비어 있다
```

### A9 `인터페이스 default 구현 금지`

인터페이스 안의 구현을 잡는지, 구현이 없는 선언은 허용하는지 확인합니다.

```gherkin
Feature: 인터페이스는 계약만 두고 구현을 담지 않는다

  # 위치: Architecture.Tests
  @HAR-001/S-25 @unit @csharp
  Scenario: default 구현과 정적 비추상 멤버를 잡는다
    Given <S>의 인터페이스 "IDefaults"가 default 메서드 F() => 1, default 속성 Name => "x", 정적 메서드 static int Make() => 0을 선언한다
    When <S>를 범위로 A9를 검사한다
    Then 결과 키 집합은 정확히 ["<S>.IDefaults::F", "<S>.IDefaults::Make", "<S>.IDefaults::Name"]이다

  # 위치: Architecture.Tests
  @HAR-001/S-26 @unit @csharp
  Scenario: 추상 멤버·static abstract·const는 허용된다
    Given <S>의 인터페이스가 추상 메서드, 추상 속성, 이벤트, static abstract 메서드, const int를 선언한다
    When <S>를 범위로 A9를 검사한다
    Then 결과 키 집합은 비어 있다
```

### A10 `빈 본문 구현 금지`

사용자 인터페이스 멤버를 빈 본문으로 구현한 코드를 잡는지 확인합니다. 키 `<S>.IdleWorker::<S>.IWorker.Stop`은 클래스 `IdleWorker`가 구현한 `IWorker.Stop`을 뜻합니다.

```gherkin
Feature: 구현할 일이 없는 멤버는 인터페이스에서 뺀다

  # 위치: Architecture.Tests (Debug·Release 어느 쪽으로 빌드해도 같은 결과)
  @HAR-001/S-27 @unit @csharp
  Scenario: 사용자 인터페이스의 빈 구현을 잡는다
    Given <S>의 인터페이스 "IWorker"가 void Stop(), Task FlushAsync(), int Count()를 선언한다
    And 클래스 "IdleWorker"가 Stop을 빈 본문으로, FlushAsync를 "=> Task.CompletedTask"로, Count를 "throw new NotImplementedException("나중에")"로 구현한다
    And 클래스 "QuietWorker"가 IWorker.Stop을 명시적 구현의 빈 본문으로 구현하고 나머지는 실제 문장으로 구현한다
    When <S>를 범위로 A10을 검사한다
    Then 결과 키 집합은 정확히 ["<S>.IdleWorker::<S>.IWorker.Count", "<S>.IdleWorker::<S>.IWorker.FlushAsync", "<S>.IdleWorker::<S>.IWorker.Stop", "<S>.QuietWorker::<S>.IWorker.Stop"]이다

  # 위치: Architecture.Tests
  @HAR-001/S-28 @unit @csharp
  Scenario: 프레임워크 인터페이스와 실제 문장이 있는 구현은 허용된다
    Given <S>의 클래스가 IDisposable.Dispose를 빈 본문으로, 사용자 인터페이스 멤버를 필드에 값을 쓰는 본문으로 구현한다
    And 추상 클래스가 사용자 인터페이스를 빈 virtual 메서드로 구현한다
    When <S>를 범위로 A10을 검사한다
    Then 결과 키 집합은 비어 있다
```

### A11 `협력자 묶음 주입 금지`

협력자(일을 맡기는 다른 객체)를 잔뜩 든 묶음 클래스를 생성자로 받으면 잡는지 확인합니다. 키의 `<-`는 왼쪽 타입의 생성자가 오른쪽 타입을 받는다는 뜻입니다.

```gherkin
Feature: 생성자는 필요한 포트만 받고 협력자를 모두 든 묶음 객체를 받지 않는다

  # 위치: Architecture.Tests
  @HAR-001/S-29 @unit @csharp
  Scenario: 협력자 속성 4개 이상인 비 record 클래스를 받는 생성자를 잡는다
    Given <S>의 클래스 "Everything"이 공개 속성으로 <S>의 인터페이스 3개와 TimeProvider 1개를 가진다
    And 클래스 "Stage"의 생성자가 Everything을 받는다
    When <S>를 범위로 A11을 검사한다
    Then 결과는 키 "<S>.Stage <- <S>.Everything", 세부 "협력자 속성 4개" 하나뿐이다

  # 위치: Architecture.Tests
  @HAR-001/S-30 @unit @csharp
  Scenario Outline: 역할별 record와 작은 묶음은 허용된다
    Given 클래스 "Stage"의 생성자가 <매개변수>를 받는다
    When <S>를 범위로 A11을 검사한다
    Then 결과 키 집합은 비어 있다
    Examples:
      | 매개변수                                             |
      | 사용자 인터페이스 속성 6개를 가진 record "Ports"       |
      | 사용자 인터페이스 속성 3개를 가진 클래스 "Few"         |
      | string·int·TimeSpan 속성 10개를 가진 옵션 클래스 "Opts" |
      | IReadOnlyList<string> 속성 5개를 가진 클래스 "Lists"   |
```

### A12 `LDAP/RPC 쌍둥이 금지`

이름에서 Ldap·Rpc를 뺀 나머지가 같고 멤버가 많이 겹치는 두 타입을 잡는지 확인합니다. 키의 `~`는 두 타입이 짝이라는 뜻입니다. 유사도는 겹치는 멤버 수를 두 타입의 멤버를 합친 수로 나눈 값입니다. 예를 들어 `LdapEventCounter`와 `RpcEventCounter`는 4개가 겹치고 합쳐서 5개이므로 0.80입니다.

```gherkin
Feature: 이벤트 종류만 다른 LDAP/RPC 쌍둥이 타입을 두지 않는다

  # 위치: Architecture.Tests
  @HAR-001/S-31 @unit @csharp
  Scenario: 중립 이름이 같고 멤버가 많이 겹치는 짝을 잡는다
    Given <S>에 아래 타입이 있다
      | 타입             | 선언 멤버 이름                      |
      | LdapEventCounter | Add, Reset, Total, _count            |
      | RpcEventCounter  | Add, Reset, Total, _count, Peak      |
      | ILdapSink        | Write, Flush                         |
      | IRpcSink         | Write, Flush                         |
    When <S>를 범위로 A12를 검사한다
    Then 결과는 정확히 아래 두 개다
      | 키                                           | 세부        |
      | <S>.ILdapSink ~ <S>.IRpcSink                 | 유사도 1.00 |
      | <S>.LdapEventCounter ~ <S>.RpcEventCounter   | 유사도 0.80 |

  # 위치: Architecture.Tests
  @HAR-001/S-32 @unit @csharp
  Scenario Outline: 짝이 아니거나 겹침이 적거나 대상이 아닌 타입은 허용된다
    Given <S>에 <타입들>이 있다
    When <S>를 범위로 A12를 검사한다
    Then 결과 키 집합은 비어 있다
    Examples:
      | 타입들                                                                       |
      | 멤버가 같은 GrpcSender와 Sender                                              |
      | 선언 멤버 {A, B, C, D, E}의 LdapReader와 {A, B, X, Y, Z}의 RpcReader (유사도 0.25) |
      | 속성이 같은 record LdapAuditEntry와 record RpcAuditEntry                   |
      | 멤버가 같은 enum LdapOperation과 enum RpcOperation                           |
      | 멤버가 같은 중첩 타입 Outer+LdapPart와 Outer+RpcPart                         |
      | 선언 멤버가 없는 LdapMarker와 RpcMarker                                      |
```

## 4. 실제 어셈블리와 결함 주입 (AC-16 ~ AC-18)

실제 제품 어셈블리가 부채 없이 모든 규칙을 통과하는지, `KnownDebt.cs`의 항목 합계가 0인지 확인합니다. S-35는 Core에 일부러 결함을 넣어 게이트가 잡는지를 사람이 실행해 확인합니다. 블록의 "7절 후속 1"은 `spec.md` 7절의 하네스 후속 1번입니다.

```gherkin
Feature: Phase 0 에이전트는 부채 0으로 모든 설계 규칙을 지킨다

  # 위치: Architecture.Tests (제품 어셈블리, 규칙마다 테스트 하나 — 12개 모두 이 시나리오 ID)
  @HAR-001/S-33 @functional @csharp
  Scenario Outline: 실제 제품 어셈블리는 규칙에 새 위반도 해소된 부채도 없다
    Given 검사 대상이 Purplex.Agent.Core, Purplex.Agent.Infrastructure, purplex-agent다
    And KnownDebt의 <규칙> 목록은 비어 있다
    When <규칙>을 검사한다
    Then 통과한다
    Examples:
      | 규칙 |
      | A1   |
      | A2   |
      | A3   |
      | A4   |
      | A5   |
      | A6   |
      | A7   |
      | A8   |
      | A9   |
      | A10  |
      | A11  |
      | A12  |

  # 위치: Architecture.Tests
  @HAR-001/S-34 @unit @csharp
  Scenario: KnownDebt는 부채 0에서 시작하고 늘어날 수 없다
    Given KnownDebt.cs에 A1~A12 목록 12개가 있다
    When 모든 목록의 항목 수를 더한다
    Then 합계는 0이다
    And 합계가 0이 아니면 실패 메시지는 "[KnownDebt] 부채 항목 <N>건 — HAR-001은 부채 0에서 시작하며 항목을 더하려면 스펙 변경과 사람 승인이 필요합니다"다

  # 위치: docs/e2e-test-scenario.md (실행: 사람, tools/fault-injection.ps1 -Full)
  @HAR-001/S-35 @manual @powershell
  Scenario: 결함 주입이 Core에 넣은 설계 위반을 모두 잡는다
    Given 작업 트리에 HAR-001 구현과 7절 후속 1(Expect를 "[A4 " 같은 규칙 머리로 교체, A2·A5·A6·A10 사례 추가)이 반영되어 있다
    When "powershell -NoProfile -ExecutionPolicy Bypass -File tools/fault-injection.ps1 -Full"을 실행한다
    Then 아키텍처 사례(A2, A4, A5, A6, A8, A9, A10)가 모두 "[ OK ] 잡음"이고 종료 코드는 0이다
    And 사용자의 작업 트리에는 결함 파일이 남지 않는다
```
