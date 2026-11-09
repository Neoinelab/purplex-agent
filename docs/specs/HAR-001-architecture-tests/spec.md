# HAR-001 C# 아키텍처 테스트 A1~A12 정의

상태: implemented

**쉽게 말하면**: 이 스펙은 C# 코드의 구조 규칙 12개(A1~A12)를 기계가 검사하는 테스트를 정합니다. 규칙 이름만 여러 문서에 흩어져 있고 판정 방법은 어디에도 없어서, 판정 방법과 실패 메시지를 여기서 한 번에 정합니다. 이 스펙이 구현되면 에이전트 코드가 규칙을 새로 어길 때 게이트가 실패합니다. 제품이 실행될 때의 동작은 바뀌지 않습니다.

- 배경: AGT-001(Phase 0, approved) Q11에서 사용자가 "Phase 0에서 `Purplex.Agent.Architecture.Tests`를 만들되 A1~A12 정의는 같은 PR의 별도 HAR 스펙으로"를 승인했습니다. 지금 규칙 이름은 여러 문서에 흩어져 있습니다. `docs/harness-guide.md` 8.3절에는 목록만, `purplex-agent/AGENTS.md`에는 A8~A12만 있고, `.claude/agents/core-engineer.md`·`adapter-engineer.md`는 A2·A3·A4·A11을 언급합니다. 판정 방법, 예외, 부채 형식은 어디에도 없습니다. 부채는 지금은 규칙을 어기지만 일단 인정해 둔 항목입니다.
- 크기: **중**입니다. 바뀌는 경계는 하네스의 아키텍처 게이트 하나입니다. 하지만 판정 기준을 새로 세우고, `KnownDebt.cs`·`tools/fault-injection.ps1`과 지킬 형식 약속이 생깁니다. 제품이 실행될 때의 동작은 바뀌지 않습니다.
- 관련 기준 문서: 루트 `AGENTS.md`(설계 원칙 표, Tests 표), `purplex-agent/AGENTS.md`(의존 방향, 결합도·응집도, 네이티브 경계, DIP), `docs/harness-guide.md` 7.4·8.3·9.3·13.4·14.1절, `tools/gates/AffectedTargets.ps1`·`GateRunner.ps1`(architecture 게이트), `tools/gates/GateOwners.ps1`, `.claude/hooks/guard-rules.ps1`(`KnownDebt.cs` 편집 확인), `tools/fault-injection.ps1`(A4·A8·A9 사례), AGT-001 7절(C# 프로젝트 분할).
- clean-room: clean-room은 기존 제품을 참고하되 이름과 구조를 베끼지 않고 새로 설계하는 방식입니다. 기존 제품의 아키텍처 테스트는 **규칙의 의도만** 참고했습니다. 파일 구성, 타입·메서드 이름, 판정 코드 구조는 옮기지 않습니다. 이 스펙은 판정 방법을 여러 곳에서 새로 설계했습니다(대상 어셈블리를 폴더에서 찾음, 키와 세부 분리, A2 IL 검사, A4 정적 속성·가변 컬렉션, A6 모든 setter와 record struct, A12 단어 단위 짝 찾기, 부채 합계 0 고정). 어셈블리는 빌드해서 나온 .NET DLL이나 exe이고, IL은 .NET 컴파일러가 만드는 중간 명령어입니다. 테스트 메서드 이름과 결함 주입 사례의 관계는 BR-48·Q10을 보세요.

## 1. 목표 / 범위 밖

### 목표

1. A1~A12 각 규칙의 문장, 판정 방법, 위반 키와 메시지 형식, 허용 조건을 고정합니다(3.4~3.15절). 판정 방법에는 리플렉션(실행 중에 타입 정보를 읽는 기능)과 IL 중 무엇으로 어떤 어셈블리·타입·멤버를 보는지가 들어갑니다.
2. 검사 대상 어셈블리를 찾는 방법을 고정합니다. 아직 없는 프로젝트(Communication·Injection)는 생겼을 때부터 검사합니다(3.1절).
3. `KnownDebt.cs`의 형식과 비교 규칙을 고정합니다. 새 위반, 해소됐는데 목록에 남은 부채, 중복 항목은 모두 실패입니다. Phase 0은 부채 0에서 시작합니다(3.2·3.3절).
4. 검사기 자체를 테스트합니다. 규칙을 어긴 표본 타입을 테스트 어셈블리 안에 둡니다. 그리고 검사기가 그 표본을 정확한 키로 잡는지, 허용 표본은 잡지 않는지 확인합니다.
5. 실제 제품 어셈블리(Phase 0: Core, Infrastructure, Service)가 12개 규칙을 모두 통과하는지 확인합니다.
6. NuGet을 더하지 않고 .NET 8 기본 라이브러리(리플렉션, `System.Reflection.Metadata` 포함)만으로 구현할 수 있게 설계합니다.

### 범위 밖

| 항목 | 이유·처리 |
| --- | --- |
| 네이티브 규칙(N1~N3), 구조 제한(R1~R3), clean-room 이름 검사 | 각자의 스크립트 게이트가 맡습니다 |
| "Service 단계 클래스는 DI로 조립하고 `new`로 만들지 않는다" 기계 검사 | "단계 클래스"의 정의가 없습니다. 리뷰가 봅니다(Q8) |
| SafeHandle 사용, `CancellationToken` 전달, 로그 템플릿 | 분석기(CA2016·CA2254)와 리뷰가 봅니다 |
| gRPC·protobuf 생성 코드 중 `[GeneratedCode]`가 없는 타입 처리 | Communication 프로젝트를 만드는 Phase 5 스펙이 이 스펙을 고칩니다 |
| `tools/fault-injection.ps1`, `docs/harness-guide.md`, AGENTS 문서 수정 | 메인 세션이 같은 PR에서 처리합니다(7절 하네스 후속) |

## 2. 용어

- **제품 어셈블리**: `purplex-agent/src/` 아래 프로젝트가 만드는 어셈블리입니다. Phase 0에는 `Purplex.Agent.Core`, `Purplex.Agent.Infrastructure`, `purplex-agent` 세 개입니다(`purplex-agent`는 Service 프로젝트이며, AGT-001에서 `AssemblyName`을 이렇게 정했습니다).
- **프로젝트 역할**: 프로젝트 폴더 이름으로 정합니다. `Purplex.Agent.Core`는 안쪽, `Purplex.Agent.Infrastructure`·`Purplex.Agent.Communication`·`Purplex.Agent.Injection`은 어댑터, `Purplex.Agent.Service`는 조립(컴포지션 루트)입니다. 안쪽은 순수 로직을 담는 프로젝트이고, 어댑터는 Core 인터페이스를 실제로 구현하는 프로젝트이고, 조립은 객체를 만들어 서로 연결하는 프로젝트입니다.
- **검사 범위**: 규칙 하나가 보는 타입의 집합입니다. 실제 검사에서는 제품 어셈블리의 타입이고, 검사기 테스트에서는 테스트 어셈블리 안 표본 이름공간의 타입입니다.
- **소유 타입**: 검사 범위 어셈블리에 선언된 타입입니다. 실제 검사에서는 제품 어셈블리 5개(있는 것만)에 선언된 타입입니다.
- **사용자 타입**: 소유 타입 중 컴파일러 생성 타입과 도구 생성 타입을 뺀 것입니다(BR-8).
- **위반 키**: 위반 하나를 가리키는 안정된 문자열입니다. 줄 번호나 순번을 담지 않습니다. `KnownDebt.cs`와 서수 비교합니다. 서수 비교는 문자 코드를 그대로 견주는 방식이라 대소문자를 구분합니다.
- **세부**: 키 뒤에 괄호로 덧붙이는 설명(멤버 수, 유사도 등)입니다. 비교에 쓰지 않습니다.
- **형식 이름**: .NET 전체 이름입니다(`Namespace.Outer+Inner`, 제네릭 정의는 `` Name`1 ``).
- **표본**: 검사기 테스트용으로 테스트 어셈블리 안에 둔 타입입니다. 규칙을 어긴 위반 표본과 허용 조건에 맞는 허용 표본이 있습니다.

## 3. 동작 규칙

### 3.1 검사 대상 찾기

검사기가 어떤 어셈블리를 볼지 정합니다. 프로젝트가 새로 생겨도 빠뜨리지 않고, 대상을 못 찾았을 때 조용히 통과하지 않게 하려는 규칙입니다.

- BR-1: 검사기는 테스트 실행 폴더에서 위로 올라가며 `purplex-agent/src` 폴더를 찾습니다. 찾지 못하면 `purplex-agent/src 폴더를 찾지 못했습니다 (시작: <폴더>)`로 실패합니다.
- BR-2: `purplex-agent/src`의 직접 하위 폴더 중 `<폴더 이름>.csproj`가 있는 폴더마다 제품 어셈블리가 하나 있습니다. 어셈블리 이름은 그 csproj의 `<AssemblyName>` 값이고, 값이 없으면 폴더 이름입니다. csproj가 없는 폴더는 건너뜁니다.
- BR-3: 제품 어셈블리가 0개면 `검사 대상 어셈블리를 찾지 못했습니다 (purplex-agent/src 아래 csproj 0개)`로 실패합니다. 아무것도 검사하지 않고 통과하는 일은 없습니다.
- BR-4: 찾은 어셈블리를 이름으로 불러올 수 없으면 `검사 대상 어셈블리를 불러올 수 없습니다: <어셈블리 이름> (Purplex.Agent.Architecture.Tests에 ProjectReference를 추가하세요)`로 실패합니다. 그래서 Communication·Injection 프로젝트가 생기면 같은 변경에서 테스트 프로젝트 참조를 더해야 합니다. 참조를 빠뜨려도 조용히 넘어가지 않습니다.
- BR-5: 검사기는 csproj 파일과 테스트 출력 폴더의 어셈블리를 읽고, BR-15를 판정할 때만 .NET 런타임 폴더에 그 이름의 파일이 있는지 봅니다. git, 네트워크, 프로세스 실행, 소스 `.cs` 파싱은 하지 않습니다. 그래서 같은 빌드에는 언제나 같은 결과가 나옵니다.

### 3.2 부채 비교 (ratchet)

ratchet은 한쪽으로만 도는 톱니바퀴입니다. 부채 목록도 이처럼 줄어드는 쪽으로만 움직이게 합니다.

- BR-6: 규칙마다 "현재 위반 키 집합"과 `KnownDebt.cs`의 그 규칙 목록을 서수 비교합니다.
  - 목록에 없는 위반이 있으면 실패합니다(새 위반).
  - 목록에 있는데 지금은 위반이 아닌 항목이 있으면 실패합니다(해소된 부채, 목록에서 지워야 함).
  - 목록 안에 같은 항목이 두 번 이상 있으면 실패합니다(중복).
  - 셋 다 없으면 통과합니다.
- BR-7: 실패 메시지 형식은 아래와 같습니다. 블록은 새 위반, 해소된 부채, 중복 순서로 쓰고, 블록 안의 키는 서수 정렬합니다.

  ```text
  [<ID> <규칙 이름>] 새 위반 <N>건 — 코드를 고치세요(KnownDebt에 더하지 않습니다)
    <키>
    <키>  (<세부>)
  [<ID> <규칙 이름>] 해소된 부채 <N>건 — KnownDebt.cs의 <ID> 목록에서 지우세요
    <키>
  [<ID> <규칙 이름>] KnownDebt 중복 항목 <N>건
    <키>
  ```

  - 줄 앞 공백은 정확히 2칸입니다. 세부가 있으면 키 뒤에 공백 2칸과 `(<세부>)`를 붙입니다.
  - 한 블록에는 30건까지 씁니다. 30건을 넘으면 31번째 줄에 `  … 외 <M>건`을 씁니다. 게이트 보고가 출력 끝 60줄만 담기 때문입니다(`GateRunner.ps1`).
  - `<ID>`와 `<규칙 이름>`은 3.3절 표의 값입니다. 메시지의 이 첫 부분을 규칙 머리라고 부릅니다. `tools/fault-injection.ps1`은 이 머리 부분(`[A4 ` 등)으로 결함을 잡았는지 판정합니다(BR-48, 7절 후속 1).

### 3.3 `KnownDebt.cs`

- BR-8 (공통 제외): 아래 타입·멤버는 규칙 대상에서 뺍니다. 예외는 A2의 IL 검사(BR-16)와 A5(BR-23)입니다.
  - 컴파일러 생성: 이름에 `<`가 있거나 `CompilerGeneratedAttribute`가 붙은 타입·멤버입니다(람다 캐시, 상태 기계, 익명 타입, 속성 backing field, `<Module>`).
  - 도구 생성: `System.CodeDom.Compiler.GeneratedCodeAttribute`가 붙은 타입, 또는 그 특성이 붙은 멤버입니다(정규식·JSON·LibraryImport 소스 생성기).
- BR-9: 파일 위치는 `purplex-agent/tests/Purplex.Agent.Architecture.Tests/KnownDebt.cs` 하나입니다. 규칙마다 목록을 하나씩 두어 A1~A12 순서로 12개를 둡니다. 목록이 없는 규칙은 없습니다.
- BR-10: 항목 하나는 한 줄의 C# 문자열 리터럴이고, 값은 위반 키와 글자 그대로 같습니다. 항목 바로 위 `//` 한 줄에 사유와 해소할 스펙 ID를 적을 수 있습니다.
- BR-11: **Phase 0은 12개 목록이 모두 비어 있습니다.** 부채 0에서 시작했고 목록은 줄어들기만 하므로, 별도 테스트가 "모든 목록의 항목 수 합계 = 0"을 단언합니다. 합계가 0이 아니면 `[KnownDebt] 부채 항목 <N>건 — HAR-001은 부채 0에서 시작하며 항목을 더하려면 스펙 변경과 사람 승인이 필요합니다`로 실패합니다(Q6).
- BR-12: 사용자 위임(2026-11-04) 뒤로 guard는 `KnownDebt.cs` 편집을 묻지 않습니다. 대신 BR-11의 합계 테스트가 부채 추가를 막습니다. 항목을 더하려면 이 스펙을 먼저 고칩니다(`docs/harness-guide.md` 13.4절 결정 지점).

아래 표는 규칙 ID와 이름입니다. 이름은 실패 메시지의 `<규칙 이름>` 자리에 그대로 나옵니다.

| ID | 규칙 이름 | 검사 범위 | 판정 수단 |
| --- | --- | --- | --- |
| A1 | `의존 방향` | 제품 어셈블리 전부 | 어셈블리 참조 목록 |
| A2 | `Core I/O 금지` | Core만 | 어셈블리 참조 + IL 멤버 참조 + P/Invoke 표시 |
| A3 | `서비스 로케이터 금지` | 사용자 타입 전부 | 필드·속성·매개변수 형식 |
| A4 | `가변 static 금지` | 사용자 타입 전부 | 정적 필드·정적 속성 |
| A5 | `P/Invoke 위치` | 사용자 타입 전부 | 메서드 `PinvokeImpl` 표시 |
| A6 | `record 불변` | 사용자 타입 중 record | 속성 setter·인스턴스 필드 |
| A7 | `인터페이스 크기` | 사용자 타입 중 인터페이스 | 선언 멤버 수 |
| A8 | `가변 콜백 금지` | 사용자 타입 전부 | 대리자(delegate) 형식 속성·필드 |
| A9 | `인터페이스 default 구현 금지` | 사용자 타입 중 인터페이스 | 비추상 메서드·필드 |
| A10 | `빈 본문 구현 금지` | 사용자 타입 중 구체 클래스 | 인터페이스 맵 + 메서드 IL |
| A11 | `협력자 묶음 주입 금지` | 사용자 타입 전부 | 생성자 매개변수 형식의 속성 |
| A12 | `LDAP/RPC 쌍둥이 금지` | 사용자 타입 중 최상위 타입 | 이름 단어 + 선언 멤버 이름 |

### 3.4 A1 `의존 방향`

프로젝트끼리 참조해도 되는 방향을 제한합니다. Core는 바깥을 모르고, 어댑터는 Core만 알고, 조립만 모두를 압니다.

- BR-13: 제품 어셈블리가 참조하는 어셈블리 중 **에이전트 어셈블리**만 봅니다. 이름이 아래 셋 중 하나에 해당하면 에이전트 어셈블리입니다.
  - 제품 어셈블리 이름 중 하나입니다.
  - `Purplex.Agent.`로 시작합니다(대소문자 무관).
  - `purplex-agent`입니다.

  허용표는 아래와 같습니다.

  | 참조하는 쪽 역할 | 참조해도 되는 에이전트 어셈블리 |
  | --- | --- |
  | 안쪽(Core) | 없음 |
  | 어댑터(Infrastructure·Communication·Injection) | Core만 |
  | 조립(Service) | Core, 어댑터 셋 |

  표 밖의 참조는 위반입니다. 어댑터끼리의 참조, Service를 향한 참조, 테스트 어셈블리 `*.Tests`를 향한 참조, Core에서 나가는 에이전트 참조가 여기에 해당합니다.
  - 키: `<참조하는 어셈블리> -> <참조된 어셈블리>` (예 `Purplex.Agent.Infrastructure -> purplex-agent`).
- BR-14: 역할을 정할 수 없는 제품 어셈블리(2절 폴더 이름 밖, 예 `Purplex.Agent.Telemetry`)는 그 자체가 위반입니다. 키는 `<어셈블리 이름>: 의존 방향 표에 없음`입니다. 새 프로젝트는 이 스펙의 허용표를 먼저 고친 뒤 만듭니다.

### 3.5 A2 `Core I/O 금지`

Core는 포트(Core가 필요한 기능을 선언한 인터페이스)만 둡니다. I/O와 OS 조회는 직접 구현하지 않습니다(`purplex-agent/AGENTS.md` 의존 방향, AGT-001 5절 테스트 격리).

- BR-15 (참조): Core가 참조하는 어셈블리 중 에이전트 어셈블리(A1이 봄)를 뺀 나머지는 모두 **공유 프레임워크 어셈블리**여야 합니다. 공유 프레임워크 어셈블리란 테스트를 실행하는 .NET 런타임 폴더(`Microsoft.NETCore.App`)에 `<이름>.dll`이 있는 어셈블리입니다. 그 밖의 어셈블리(NuGet 패키지)는 위반입니다.
  - 키: `Purplex.Agent.Core -> <참조된 어셈블리>`.
- BR-16 (IL 멤버 참조): Core의 모든 메서드·생성자 본문을 봅니다. 람다·async 본문은 컴파일러 생성 타입에 들어가므로, **이 규칙은 BR-8의 컴파일러 생성 타입도 봅니다**. IL 명령의 피연산자가 메서드·필드·형식 토큰이면 검사기가 그 토큰을 해석합니다. 토큰은 IL 안에서 메서드·필드·형식을 가리키는 값입니다. 해석한 선언 형식이 아래 금지 목록에 있으면 위반입니다.

  | 금지 대상 | 허용 예외 |
  | --- | --- |
  | `System.IO.File`, `FileInfo`, `Directory`, `DirectoryInfo`, `FileSystemInfo`, `FileStream`, `FileSystemWatcher`, `DriveInfo`, `RandomAccess` | 없음 |
  | `System.IO.StreamReader`·`StreamWriter`의 생성자 중 첫 매개변수가 `System.String`인 것 | `Stream`을 받는 생성자 |
  | 이름공간 `System.IO.Pipes`, `System.IO.MemoryMappedFiles`, `System.Net.Http`, `System.Net.Sockets`, `System.Net.WebSockets`, `System.Net.NetworkInformation`, `System.Net.Security`, `System.Net.Quic`의 모든 형식 | 없음 |
  | `System.Net.Dns`, `System.Net.WebRequest`, `System.Net.WebClient` | `System.Net.IPAddress`·`IPNetwork`·`IPEndPoint` 같은 값 형식은 금지 목록에 없음 |
  | `System.Diagnostics.Process`, `ProcessStartInfo` | 없음 |
  | `Microsoft.Win32.Registry`, `RegistryKey` | 없음 |
  | `System.Console` | 없음 |
  | `System.Environment`의 모든 멤버 | `Environment.NewLine` |
  | `System.DateTime`의 `Now`·`UtcNow`·`Today`, `System.DateTimeOffset`의 `Now`·`UtcNow`, `System.TimeProvider`의 `System` | 그 밖의 `DateTime`·`TimeProvider` 멤버(주입받은 `TimeProvider` 사용) |
  | `System.Runtime.InteropServices.NativeLibrary` | 없음 |

  - 키: `<호출하는 사용자 타입> -> <금지 선언 형식>::<멤버 이름>` (예 `Purplex.Agent.Core.Settings.DefaultPaths -> System.Environment::GetFolderPath`). 생성자는 멤버 이름을 `.ctor`로 쓰고, 형식 토큰(`typeof`, `castclass` 등)은 멤버 이름을 `(type)`으로 씁니다.
  - 호출하는 쪽이 컴파일러 생성 타입이면, 그 타입을 감싼 가장 가까운 사용자 타입으로 바꿉니다. 그래야 람다·async 메서드가 키에 순번을 남기지 않습니다. 같은 키는 한 번만 셉니다(오버로드 구분 없음).
- BR-17 (P/Invoke): Core에 `PinvokeImpl` 표시가 있는 메서드(`DllImport`, `LibraryImport`가 만든 내부 선언)가 있으면 위반입니다. 이름이 `NativeMethods`로 끝나는 타입이어도 Core에서는 위반입니다. 키는 `<타입>::<메서드> -> P/Invoke`입니다. 컴파일러 생성 메서드면 BR-16처럼 감싼 사용자 타입·사용자 메서드 이름으로 바꿉니다.
- BR-18: 금지 목록을 바꾸는 것은 판정 기준을 바꾸는 스펙 변경입니다.

### 3.6 A3 `서비스 로케이터 금지`

서비스 로케이터는 필요한 객체를 `IServiceProvider`에서 그때그때 꺼내 쓰는 방식입니다. 이렇게 하면 시그니처만 보고는 의존을 알 수 없으므로 막습니다.

- BR-19: 사용자 타입의 아래 자리에 `System.IServiceProvider`에 할당 가능한 형식(그 자체, 또는 그것을 상속한 인터페이스·구현)이 있으면 위반입니다.
  - 선언 필드(인스턴스·정적)
  - 선언 속성
  - 생성자 매개변수
  - 선언 메서드 매개변수
  - 키: 필드·속성은 `<타입>::<이름>`, 생성자 매개변수는 `<타입>::.ctor/<매개변수 이름>`, 메서드 매개변수는 `<타입>::<메서드>/<매개변수 이름>`입니다.
- BR-20: 예외는 **조립 어셈블리(Service)** 안에서 이름공간이 `Purplex.Agent.Service.Bootstrap`이거나 `Purplex.Agent.Service.Bootstrap.`로 시작하는 타입뿐입니다. `Purplex.Agent.Service.BootstrapTools`처럼 이름만 비슷한 이름공간이나, 다른 어셈블리의 같은 이름공간은 예외가 아닙니다. 검사기 테스트에서는 이 이름공간을 표본 이름공간으로 바꿔 넣습니다.

### 3.7 A4 `가변 static 금지`

바뀔 수 있는 정적 상태는 프로그램 전체가 함께 쓰는 값이 됩니다. A4는 이런 상태를 막습니다.

- BR-21: 사용자 타입의 아래 멤버는 위반입니다.
  1. `readonly`도 `const`도 아닌 정적 필드입니다. `[ThreadStatic]`과 필드형 정적 이벤트의 숨은 필드를 포함합니다. 정적 이벤트는 이벤트 이름이 키입니다.
  2. init 전용이 아닌 setter가 있는 정적 속성입니다(접근 수준 무관, `private set`도 포함).
  3. 선언 형식이 **가변 컬렉션**인 `static readonly` 필드입니다(Q4). 가변 컬렉션은 모든 배열 형식, `System.Collections.Generic`의 `List<>`·`Dictionary<,>`·`HashSet<>`·`SortedSet<>`·`SortedDictionary<,>`·`SortedList<,>`·`Queue<>`·`Stack<>`·`LinkedList<>`, 이름공간 `System.Collections.Concurrent`의 모든 형식, `System.Collections.ArrayList`·`Hashtable`입니다.
  - 키: `<타입>::<필드 또는 속성 이름>`.
- BR-22: 아래는 허용합니다.
  - `const`
  - 만든 뒤 바뀌지 않는 형식의 `static readonly`(예 `string`, `TimeSpan`, 사용자 record)
  - 선언 형식이 `IReadOnlyList<>`·`IReadOnlyCollection<>`·`IReadOnlyDictionary<,>`·`IReadOnlySet<>`이거나 `System.Collections.Immutable`·`System.Collections.Frozen` 형식인 `static readonly`
  - setter 없는 정적 속성(`=> 식`, `{ get; }`)

### 3.8 A5 `P/Invoke 위치`

P/Invoke는 C#에서 네이티브 DLL 함수를 부르는 기능입니다. 이 선언을 정해진 이름의 타입에만 모아 둡니다.

- BR-23: `PinvokeImpl` 표시가 있는 메서드는, 그 메서드를 선언한 타입이나 그 타입을 감싼 바깥 타입 중 하나의 단순 이름이 `NativeMethods`로 끝날 때만 허용합니다(`NativeMethods`, `PurplexRulesNativeMethods`, `XNativeMethods+Inner`). `NativeMethodsHelper`처럼 이름 중간에 들어간 경우는 해당하지 않습니다. 이 규칙은 BR-8의 도구 생성 멤버도 봅니다. `LibraryImport`가 만든 내부 선언은 그 타입 안에 생기므로 그 타입 이름으로 판정합니다.
  - 키: `<선언 타입>::<메서드 이름>`. 컴파일러 생성 이름이면 BR-16처럼 감싼 사용자 메서드 이름으로 바꿉니다.
- BR-24: Core에는 이 규칙과 별개로 A2(BR-17)가 적용됩니다.

### 3.9 A6 `record 불변`

record는 만든 뒤 바뀌지 않아야 합니다. A6은 record에 값을 바꿀 길이 남아 있는지 봅니다.

- BR-25: record class는 컴파일러가 만든 인스턴스 메서드 `<Clone>$`가 있는 클래스입니다. record struct는 컴파일러가 만든 `PrintMembers(System.Text.StringBuilder)` 메서드가 있는 값 형식입니다.
- BR-26: record에 선언된 인스턴스 속성에 init 전용이 아닌 setter가 있으면 접근 수준과 관계없이 위반입니다. 위치 지정 record struct(`record struct P(int X)`)의 속성도 여기에 걸립니다. 사용자가 record에 직접 선언한 `readonly`가 아닌 인스턴스 필드도 위반입니다(backing field 제외).
  - 키: `<타입>::<속성 또는 필드 이름>`.
- BR-27: 위치 지정 record class, `{ get; init; }`, `{ get; }`, `readonly record struct`는 허용합니다. record가 아닌 클래스의 setter(설정 바인딩용 옵션 클래스 등)는 이 규칙의 대상이 아닙니다.

### 3.10 A7 `인터페이스 크기`

인터페이스는 쓰는 쪽이 필요한 만큼만 작게 둡니다. A7은 선언 멤버 수에 상한을 둡니다.

- BR-28: 사용자 인터페이스에 **선언된** 멤버 수는 일반 메서드(접근자 제외), 속성, 이벤트의 수를 더한 값입니다. 정적 추상 멤버는 세고 상속한 멤버는 세지 않습니다. 이 수가 **7을 넘으면** 위반입니다(Q1·Q2). 예를 들어 메서드 5개, 속성 2개, 이벤트 1개를 선언하면 8개라서 위반이고, 메서드 5개, 속성 2개면 7개라서 위반이 아닙니다.
  - 키: `<인터페이스>`, 세부: `멤버 <N>개`.

### 3.11 A8 `가변 콜백 금지`

콜백은 `event`나 생성자 주입으로 받습니다. 밖에서 바꿀 수 있는 속성이나 필드로 두지 않습니다.

- BR-29: 사용자 타입에서 아래 멤버는 위반입니다.
  1. 선언 인스턴스 속성 중 아래를 모두 만족하는 것입니다.
     - 형식이 `System.Delegate`에 할당 가능합니다(`Action`, `Func<>`, `EventHandler`, 사용자 대리자).
     - setter가 있습니다.
     - init 전용이 아닙니다.
     - setter가 `private`이 아닙니다(`public`·`internal`·`protected`).
  2. 형식이 대리자인 선언 인스턴스 필드 중 `readonly`가 아니고 `private`이 아닌 것입니다.
  - 키: `<타입>::<속성 또는 필드 이름>`.
- BR-30: 아래는 허용합니다. 정적 대리자 필드·속성은 A4가 봅니다.
  - `event`(숨은 필드는 `private`)
  - 만든 뒤 바뀌지 않는 record의 `init` 전용 대리자 속성(`purplex-agent/AGENTS.md`)
  - `private set`
  - `readonly` 대리자 필드
  - 생성자로 받은 대리자를 담은 `private readonly` 필드

### 3.12 A9 `인터페이스 default 구현 금지`

인터페이스는 계약만 두고 구현을 담지 않습니다.

- BR-31: 사용자 인터페이스에 선언된 메서드 중 추상이 아닌 것은 위반입니다. 인스턴스 default 메서드, default 속성·이벤트 접근자, 정적 비추상 메서드, 정적 생성자가 여기에 해당합니다. 선언 필드도 `const`를 빼면 위반입니다.
  - 키: `<인터페이스>::<멤버 이름>`. 접근자는 `get_`/`set_`/`add_`/`remove_`를 뗀 속성·이벤트 이름으로, 정적 생성자는 `.cctor`로 씁니다. 같은 키는 한 번만 셉니다.
- BR-32: 추상 인스턴스 멤버, `static abstract` 멤버, `const` 필드, 중첩 형식 선언은 허용합니다.

### 3.13 A10 `빈 본문 구현 금지`

구현할 일이 없는 멤버는 인터페이스에서 뺍니다. A10은 인터페이스 멤버를 빈 본문으로 구현한 코드를 잡습니다.

- BR-33: 추상이 아닌 사용자 클래스가 구현한 **사용자 인터페이스**(소유 타입인 인터페이스)마다 인터페이스 맵을 봅니다. 인터페이스 맵은 인터페이스 메서드와 그것을 구현한 메서드의 짝을 알려 주는 .NET 정보입니다. 대상 메서드를 그 클래스가 직접 선언했고(암시적·명시적 구현 모두) 본문이 아래 중 하나면 위반입니다.
  1. 아무 일도 하지 않음: `nop`과 마지막 `ret`만 있음.
  2. `System.Threading.Tasks.Task.CompletedTask`를 돌려주기만 함.
  3. `System.NotImplementedException`을 만들어 던지기만 함(메시지 문자열 인수 허용).
  - Debug 빌드가 넣는 `nop`은 무시합니다. 반환값을 지역 변수에 저장한 뒤 바로 다음 명령으로 분기해 다시 적재하는 순서도 무시합니다. Debug·Release 빌드에서 판정이 같아야 합니다.
  - 키: `<클래스>::<인터페이스 형식 이름>.<인터페이스 멤버 이름>` (예 `Purplex.Agent.Infrastructure.X::Purplex.Agent.Core.IY.Stop`).
- BR-34: 아래는 허용합니다.
  - 소유 타입이 아닌 프레임워크 인터페이스(`IDisposable.Dispose`, `IHostedService.StopAsync` 등)의 빈 구현
  - 실제 문장이 하나라도 있는 본문
  - 추상 클래스
  - 상수를 돌려주는 본문(리뷰가 봄, Q9)

### 3.14 A11 `협력자 묶음 주입 금지`

협력자는 어떤 타입이 일을 맡기는 다른 객체입니다. 생성자는 필요한 포트만 받습니다. 협력자를 잔뜩 든 묶음 객체를 받으면 시그니처만 보고 의존을 알 수 없습니다.

- BR-35: **협력자 형식**은 아래 넷입니다. 문자열·값 형식·배열·대리자·컬렉션 인터페이스는 협력자가 아닙니다.
  1. 소유 타입인 인터페이스
  2. 소유 타입인 클래스 중 record·정적 클래스가 아닌 것
  3. `System.TimeProvider`
  4. 이름공간이 `Microsoft.Extensions.`로 시작하는 인터페이스
- BR-36: **묶음 형식**은 소유 타입인 클래스 중 record가 아니고, 형식이 협력자 형식인 공개 인스턴스 속성(상속 포함)이 **4개 이상**인 것입니다(Q2).
- BR-37: 사용자 타입의 인스턴스 생성자(접근 수준 무관)가 묶음 형식 매개변수를 받으면 위반입니다. 묶음 형식이 존재하는 것만으로는 위반이 아닙니다.
  - 키: `<생성자를 가진 타입> <- <묶음 형식>`, 세부: `협력자 속성 <N>개`.
- BR-38: 아래는 허용합니다.
  - 역할별 record(record면 협력자 수와 관계없이 이 규칙의 대상이 아님, `purplex-agent/AGENTS.md`)
  - 협력자 속성이 3개 이하인 클래스
  - 값 속성만 가진 옵션 클래스

### 3.15 A12 `LDAP/RPC 쌍둥이 금지`

이벤트 종류만 다른 LDAP용·RPC용 타입을 복사해 두지 않습니다. A12는 이름과 멤버가 거의 같은 두 타입을 찾아냅니다.

- BR-39: 중첩되지 않은 사용자 타입 중 클래스·구조체·인터페이스를 봅니다. **record, enum, 대리자는 제외**합니다. 파이프별 이벤트 record는 제네릭의 `TEvent` 자리에 들어가는 형식이기 때문입니다(Q5).
- BR-40: 타입 이름은 아래처럼 단어로 나누어 봅니다.
  - **이름 단어**는 단순 이름에서 제네릭 arity(`` `N ``)를 떼고 정규식 `[A-Z]+(?![a-z])|[A-Z][a-z0-9]*|[a-z0-9]+`로 나눈 조각입니다.
  - **표시 단어**는 대소문자 구분 없이 `ldap`이나 `rpc`와 같은 단어입니다. `Grpc`는 한 단어라 표시 단어가 아닙니다.
  - **중립 이름**은 표시 단어를 뺀 나머지 단어를 이은 것입니다.
- BR-41: 짝 후보는 아래를 모두 만족하는 두 타입입니다(이름공간 무관). 예를 들어 `LdapEventSink`·`RpcEventSink`·`EventSink`는 서로 짝 후보이고, `ILdapSink`·`IRpcSink`도 짝 후보입니다.
  - 중립 이름이 같습니다.
  - 단순 이름이 다릅니다.
  - 적어도 하나가 표시 단어를 가집니다.
- BR-42: 짝 후보마다 선언 멤버 이름 집합으로 자카드 유사도(교집합 수 / 합집합 수)를 구합니다. 이 값이 **0.6 이상**이면 위반입니다(Q2). 어느 한쪽 집합이 비어 있으면 위반이 아닙니다.
  - 멤버 이름 집합에는 인스턴스·정적, 모든 접근 수준의 필드·속성·일반 메서드가 들어갑니다.
  - 생성자, 접근자, 컴파일러 생성 멤버, `System.Object` 메서드 재정의는 빠집니다.
  - 키: `<형식 이름 A> ~ <형식 이름 B>` (두 이름 서수 정렬), 세부: `유사도 <소수 둘째 자리>`.

### 3.16 테스트 구성

- BR-43: 실제 제품 어셈블리 검사는 규칙마다 xUnit 테스트 하나(12개)와 `KnownDebt` 합계 테스트 하나(BR-11)로 이뤄집니다. 각 테스트는 BR-7 메시지로만 실패합니다.
- BR-44: 검사기 테스트는 규칙마다 위반 표본과 허용 표본을 둡니다. 검사 범위를 그 규칙의 표본 이름공간으로 한정하고, 결과 키 집합이 기대 집합과 **정확히 같은지** 단언합니다(포함 여부만 보지 않음). 표본은 실제 검사 범위(제품 어셈블리)에 들어가지 않습니다.
- BR-45: A1, A2(참조), 대상 찾기는 표본 타입 대신 입력 자료로 검사기를 부릅니다. 입력 자료는 어셈블리 이름과 참조 이름 목록, 프레임워크 이름 집합, 임시 폴더의 csproj입니다.
- BR-46: 표본이 `TreatWarningsAsErrors` 빌드에서 분석기 경고를 내면, 표본 폴더 안 파일에 한해 해당 줄만 `#pragma warning disable <ID>`와 `restore`로 감싸고 사유 주석 한 줄을 씁니다. `.editorconfig`·`Directory.Build.props`는 바꾸지 않습니다(Q7, 승인 지점 4).
- BR-47: 테스트 프로젝트는 NuGet을 새로 더하지 않습니다. 이미 있는 테스트 패키지(`Microsoft.NET.Test.Sdk`, `xunit`, `xunit.runner.visualstudio`)와 .NET 8 기본 라이브러리만 씁니다. 다른 패키지가 필요해지면 승인 지점입니다.
- BR-48 (테스트 이름과 결함 주입): `tools/fault-injection.ps1`의 아키텍처 사례는 게이트 출력에서 **테스트 메서드 이름이 아니라 BR-7의 규칙 머리**(`\[A4 `, `\[A8 `, `\[A9 ` 등)를 찾아야 합니다.
  - 이 스펙은 테스트 메서드 이름을 정하지 않습니다. 새 이름은 `Method_Scenario_ExpectedResult` 규칙(`purplex-agent/AGENTS.md`)을 따르되 기존 제품의 테스트 이름과 겹치지 않게 짓습니다.
  - 이 스펙을 쓸 때 `tools/fault-injection.ps1`의 `Expect` 값 `NoMutableStaticFields`(A4), `NoSettableDelegateProperties`(A8), `Interfaces_HaveNoDefaultImplementations`(A9)는 기존 제품의 테스트 메서드 이름과 같았습니다. 그래서 이 스펙을 구현하는 변경에서 fault-injection 사례를 함께 고쳤고, 지금은 모두 규칙 머리를 찾습니다(7절 후속 1).
  - 규칙 머리를 찾지 않으면 `-Full` 실행에서 사례가 "놓침"이 됩니다(S-35).

## 4. 경계 계약

제품이 실행될 때의 경계(공유 메모리, 이벤트 NDJSON, `purplex-rules.dll` C 내보내기, `injection` 출력, 설정 키)는 **바꾸지 않습니다**. 하네스 안의 형식 약속만 생깁니다.

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| 부채 목록 형식(BR-9·BR-10) | `purplex-agent/tests/Purplex.Agent.Architecture.Tests/KnownDebt.cs`(메인 세션, 사람 승인) | 같은 프로젝트의 비교 단언(BR-6), 합계 테스트(BR-11) | 신설 |
| 실패 메시지 머리(BR-7, `[<ID> <규칙 이름>]`) | `Purplex.Agent.Architecture.Tests` | `tools/fault-injection.ps1`의 `Expect`(BR-48), `tools/gates/GateRunner.ps1`(`Invoke-CsTestGate`가 출력 끝 60줄을 보고에 담음), quality-gate Agent | 신설. 기존 `Expect` 3개(테스트 메서드 이름)를 규칙 머리로 교체 — 7절 후속 1 |
| 제품 어셈블리 목록(BR-2) | `purplex-agent/src/<폴더>/<폴더>.csproj`(`AssemblyName`) | `Purplex.Agent.Architecture.Tests` | 신설 |
| 테스트 프로젝트 참조 | `purplex-agent/tests/Purplex.Agent.Architecture.Tests/*.csproj`(ProjectReference: Core, Infrastructure, Service) | BR-4 | 신설 |
| 게이트 실행 | `tools/gates/AffectedTargets.ps1`·`GateRunner.ps1`(이미 있음: 프로젝트 폴더가 있으면 `dotnet test`) | — | 없음 |

## 5. 비기능·안전

- **판정 기준 약화 금지**: 이 스펙 이후 규칙을 완화하는 일(금지 목록 축소, 임계값 상향, 예외 추가)은 스펙 변경이며 사람이 승인합니다(`docs/harness-guide.md` 13.4절).
- **형식적으로 통과시키는 검사 방지**: 대상이 0개면 실패(BR-3)하고, 참조가 빠져도 실패(BR-4)합니다. 검사기 테스트는 위반 표본을 정확한 키로 잡아야 통과합니다(BR-44). `tools/fault-injection.ps1 -Full`은 실제 Core에 넣은 결함을 잡아야 합니다(S-35).
- **입력이 같으면 결과도 같음**: 검사기는 시간·환경 변수·네트워크·git에 의존하지 않습니다(BR-5). Debug와 Release의 판정이 같습니다(BR-33).
- **성능**: 실제 제품 어셈블리 검사 테스트 13개가 개발 PC에서 합계 10초 안에 끝납니다(빌드 제외).
- **AGT-001과의 충돌 위험**: Phase 0 구현에서 아래 경우가 규칙에 걸립니다.
  - Core가 `Environment.MachineName`·`Environment.GetFolderPath`를 직접 부르면 A2에 걸립니다.
  - Infrastructure가 DLL 해석기 등록 여부를 가변 정적 필드로 기억하면 A4에 걸립니다.
  - 허용값 목록을 `static readonly string[]`로 두면 A4(BR-21-3)에 걸립니다.

  이때는 제품 코드를 고칩니다(포트로 옮김, `DefaultDllImportSearchPaths` 같은 선언, `IReadOnlyList<>` 선언). 규칙을 완화하거나 `KnownDebt`에 넣지 않습니다. AGT-001 5절 "테스트 격리"와 같은 방향입니다.
- **비밀**: 검사기는 소스 문자열과 설정 값을 읽지 않습니다. 그래서 메시지에 비밀이 들어갈 수 없습니다.
- **fail 방향**: 이 스펙은 제품의 fail-open/closed 동작(문제가 생겼을 때 요청을 허용할지 차단할지)과 무관합니다.

## 6. 수락 기준

수락 기준(AC)은 이 일이 끝났다고 말할 수 있는 조건입니다. 각 줄 끝의 화살표 뒤에는 그 기준을 확인하는 시나리오 번호를 적습니다.

검사 대상과 부채 비교

- AC-1: `purplex-agent/src`의 csproj에서 제품 어셈블리 이름 목록(`AssemblyName` 우선)을 만듭니다. 폴더가 없거나, csproj가 0개거나, 불러올 수 없는 어셈블리가 있으면 BR-1·BR-3·BR-4의 메시지로 실패합니다 → S-01, S-02, S-03
- AC-2: 위반 집합과 부채 목록이 같으면 통과합니다. 새 위반·해소된 부채·중복은 BR-7 형식(머리 `[<ID> <규칙 이름>]`, 2칸 들여쓰기, 30건 상한 `… 외 <M>건`)으로 실패합니다 → S-04, S-05, S-06, S-07, S-08
- AC-3: 컴파일러 생성·도구 생성 타입과 멤버는 규칙 대상에서 빠집니다 → S-09

규칙별 (검사기 테스트, 표본)

- AC-4: A1이 허용표 밖 참조와 역할 없는 어셈블리를 BR-13·BR-14 키로 잡습니다. 허용표 안 참조와 에이전트가 아닌 참조는 잡지 않습니다 → S-10, S-11
- AC-5: A2가 Core의 비프레임워크 참조, 금지 API 사용(람다·async 안 포함, 감싼 사용자 타입 키), P/Invoke를 잡습니다. 허용 예외(`Path`, `Environment.NewLine`, `StreamReader(Stream)`, `IPAddress`)는 잡지 않습니다 → S-12, S-13, S-14
- AC-6: A3이 `IServiceProvider` 필드·속성·생성자·메서드 매개변수를 잡습니다. Service의 `Bootstrap` 이름공간과 그 아래만 예외로 둡니다 → S-15, S-16
- AC-7: A4가 쓰기 가능한 정적 필드, 정적 속성, 가변 컬렉션 `static readonly`를 잡습니다. `const`, 만든 뒤 바뀌지 않는 형식, 읽기 전용 컬렉션 인터페이스, 만든 뒤 바뀌지 않는 컬렉션은 잡지 않습니다 → S-17, S-18
- AC-8: A5가 이름이 `NativeMethods`로 끝나지 않는 타입의 P/Invoke 선언(`LibraryImport` 포함)만 잡습니다 → S-19
- AC-9: A6이 record class·record struct의 init 아닌 setter와 가변 인스턴스 필드를 잡습니다. init 전용, `readonly record struct`, 일반 클래스는 잡지 않습니다 → S-20, S-21
- AC-10: A7이 선언 멤버가 8개 이상인 인터페이스를 세부 `멤버 <N>개`와 함께 잡습니다. 7개 이하는 잡지 않으며 상속 멤버는 세지 않습니다 → S-22
- AC-11: A8이 `private`이 아닌 가변 대리자 속성·필드를 잡습니다. `event`, init 전용, `private set`, `readonly` 필드는 잡지 않습니다 → S-23, S-24
- AC-12: A9가 인터페이스의 default 메서드, 접근자, 정적 비추상 멤버를 잡습니다. 추상, `static abstract`, `const`는 잡지 않습니다 → S-25, S-26
- AC-13: A10이 사용자 인터페이스 멤버의 빈 구현, `Task.CompletedTask`만 반환하는 구현, `NotImplementedException`만 던지는 구현을 잡습니다. 프레임워크 인터페이스 구현과 실제 문장이 있는 구현은 잡지 않습니다 → S-27, S-28
- AC-14: A11이 협력자 속성 4개 이상인 비 record 클래스를 생성자로 받는 타입을 잡습니다. record, 3개 이하인 클래스, 값 속성만 가진 클래스는 잡지 않습니다 → S-29, S-30
- AC-15: A12가 중립 이름이 같고 멤버 유사도가 0.6 이상인 Ldap/Rpc 짝을 잡습니다. `Grpc` 이름, 유사도가 0.6 미만인 짝, record·enum, 중첩 타입은 잡지 않습니다 → S-31, S-32

실제 어셈블리와 결함 주입

- AC-16: Phase 0 제품 어셈블리(Core, Infrastructure, `purplex-agent`)가 빈 `KnownDebt`로 A1~A12를 모두 통과합니다 → S-33
- AC-17: `KnownDebt.cs`의 12개 목록 항목 합계가 0입니다. 0이 아니면 BR-11 메시지로 실패합니다 → S-34
- AC-18: BR-48대로 `Expect`를 규칙 머리로 바꾼 뒤 `tools/fault-injection.ps1 -Full`을 실행하면, Core에 넣은 아키텍처 결함(A2·A4·A5·A6·A8·A9·A10)을 모두 "잡음"으로 보고합니다 → S-35

## 7. 영향 경계와 담당

아래 표는 이 스펙이 건드리는 곳과, 그곳을 누가 고치고 어떤 테스트로 확인하는지 보여 줍니다.

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| `purplex-agent/tests/Purplex.Agent.Architecture.Tests/`(검사기, 표본, `KnownDebt.cs`, csproj) | **메인 세션(사람 승인)** — `tools/gates/GateOwners.ps1`·`docs/harness-guide.md` 9.3절. test-engineer 범위에서 빠져 있으므로(`.claude/agents/test-engineer.md`) red 테스트도 메인 세션이 씁니다 | `Purplex.Agent.Architecture.Tests` |
| `purplex-agent/Purplex.Agent.sln`에 테스트 프로젝트 추가 | 메인 세션 | `Purplex.Agent.Architecture.Tests` |
| 제품 코드가 규칙에 걸릴 때의 수정(Core) | core-engineer | `Purplex.Agent.Core.Tests` + Architecture |
| 제품 코드가 규칙에 걸릴 때의 수정(Infrastructure·Service) | adapter-engineer | `Purplex.Agent.Core.Tests`/`Purplex.Agent.Service.Tests` + Architecture |
| `tools/fault-injection.ps1`(후속 1, BR-48) | 메인 세션(사람 승인) | `tools/fault-injection.ps1 -Full` 실행 결과(S-35) |
| `docs/e2e-test-scenario.md`(S-35 항목) | 메인 세션 또는 test-engineer | `tools/check-spec-trace.ps1` |

하네스 후속 (이 스펙의 쓰기 범위 밖, 메인 세션이 같은 PR에서 처리):

1. **`tools/fault-injection.ps1`(필수, BR-48)**: 아키텍처 사례의 `Expect`를 규칙 머리로 바꿉니다. A4 `'NoMutableStaticFields'` → `'\[A4 '`, A8 `'NoSettableDelegateProperties'` → `'\[A8 '`, A9 `'Interfaces_HaveNoDefaultImplementations'` → `'\[A9 '`입니다. 사례도 더합니다: A2(Core에서 `File.ReadAllText`), A5(일반 클래스에 `DllImport`), A6(record에 `set`), A10(사용자 인터페이스의 빈 구현). 결함 표본은 `TreatWarningsAsErrors`에서 컴파일돼야 합니다. 지금 A4 표본 `public static int Counter;`는 분석기 경고(보이는 비상수 필드)로 빌드가 먼저 실패해 "놓침"이 될 수 있습니다. 그래서 `internal` 필드와 그 값을 쓰는 메서드를 함께 두는 식으로 바꿉니다.
2. `docs/harness-guide.md` 8.3절에 A1~A12 한 줄 표와 이 스펙 링크를 둡니다. `purplex-agent/AGENTS.md` 결합도 절 제목의 "A8~A12"는 "A1~A12(HAR-001)"로 바꿉니다. 스펙이 `implemented`가 되면 기준 문서는 harness-guide 8.3절입니다(Q11).
3. `docs/e2e-test-scenario.md`에 S-35 항목을 둡니다(스펙 승인 뒤, spec-trace가 요구).

## 8. 승인 지점

1. **스펙 승인**(이 문서와 `scenarios.md`). 승인 전에는 테스트·구현에 착수하지 않습니다.
2. **하네스 규칙 신설·변경**: 아키텍처 게이트의 판정 기준 12개를 새로 정합니다(3.4~3.15절, 특히 Q1~Q5의 선택). `tools/fault-injection.ps1`도 바꿉니다(BR-48, 후속 1). 승인 뒤 `tools/fault-injection.ps1 -Full`로 확인합니다.
3. **`KnownDebt.cs` 신설**: 빈 목록 12개로 만듭니다. guard는 편집을 묻지 않고, BR-11의 합계 테스트가 부채 추가를 막습니다(BR-12). 이 스펙을 바꾸지 않고 부채 항목을 더하는 것은 금지입니다(BR-11).
4. **분석기 국소 억제**(Q7을 권장안으로 할 때): 표본 폴더 파일에 한해 `#pragma warning disable`을 씁니다. 분석기 설정 파일은 바꾸지 않습니다.
5. **새 NuGet**: 없습니다. 구현 중 필요해지면 멈추고 승인을 받습니다(BR-47).
6. **AGT-001 구현과 충돌할 때**(5절): 제품 코드를 고칩니다. 규칙을 완화하거나 기대값을 바꾸려면 이 스펙을 먼저 고치고 사용자에게 확인합니다.
7. git commit / push / PR: 사용자가 요청할 때만 합니다.

## 9. 확인 필요 질문

각 질문에 권장 기본값을 적었습니다.

- **Q1. A7의 뜻** — 문서 어디에도 A7 정의가 없습니다(harness-guide 8.3절 목록에도 빠짐). 권장: "인터페이스 선언 멤버 수 상한(ISP)". ISP는 인터페이스를 쓰는 쪽에 필요한 만큼만 작게 두라는 원칙입니다. `purplex-agent/AGENTS.md`가 "인터페이스는 소비자가 필요한 만큼 작게"를 요구하는데, 이 요구에만 기계 검사가 없습니다. 대안: A7을 비워 두고 11개 규칙으로 갑니다(번호 재사용 금지).
- **Q2. 수치 임계값** — 권장: A7 멤버 **7개 초과**, A11 협력자 속성 **4개 이상**, A12 유사도 **0.6 이상**. A11의 4는 `purplex-agent/AGENTS.md`의 "4개 이상이면 역할별 record"와 R2(매개변수 3개)에 맞춘 값입니다. 대안: A7 5개, A11 3개(더 엄격).
- **Q3. A2를 IL까지 볼지** — 권장: 참조와 IL 멤버 참조를 함께 봅니다(BR-15·BR-16). 파일·환경 변수·시계 API는 `System.Private.CoreLib`에 있어 어셈블리 참조만으로는 보이지 않습니다. 또 `.claude/agents/core-engineer.md`가 "Core에서 HTTP·파일·gRPC·P/Invoke 사용(A2)"을 금지합니다. 대안: 참조만 봅니다(구현은 단순하지만 `File.ReadAllText`를 놓침).
- **Q4. A4에 가변 컬렉션 `static readonly`를 넣을지** — 권장: 넣습니다(BR-21-3). `static readonly List<>`나 배열도 함께 쓰는 바뀔 수 있는 상태입니다. 부채 0에서 시작하는 지금이 가장 적은 비용으로 막을 수 있는 때입니다. 대안: 필드 쓰기 가능성(`readonly` 여부)만 봅니다.
- **Q5. A12에서 record·enum을 뺄지** — 권장: 뺍니다(BR-39). LDAP/RPC 이벤트 record는 파이프별 NDJSON 형식이 달라 따로 두는 것이 맞고, 제네릭 `<TEvent>`의 형식 인수 자체입니다. 대안: record도 검사합니다(이벤트 record는 공통 필드가 많아 0.6을 넘을 수 있음).
- **Q6. "줄어들기만"을 무엇으로 강제할지** — 권장: 부채 합계를 0으로 고정하는 테스트입니다(BR-11). 0에서 시작해 줄어들기만 하므로 합계는 언제나 0이고, git 비교 없이 입력이 같으면 결과도 늘 같게 판정합니다. 부채를 받아야 할 일이 생기면 스펙 변경이 됩니다. 대안: `tools/check-test-integrity.ps1`을 확장해 기준 커밋보다 `KnownDebt.cs` 항목 수가 늘면 막습니다(도구 변경이 생기고, 승인된 부채를 받을 수 있음).
- **Q7. 표본이 분석기 경고를 낼 때** — 권장: 표본 폴더 파일에 한해 파일 단위 `#pragma warning disable <ID>`와 사유 한 줄을 씁니다. 구현은 이보다 좁게 해당 줄만 감쌌습니다(BR-46). 위반 표본은 일부러 나쁘게 쓴 코드라 경고가 날 수 있습니다(예: 보이는 비상수 정적 필드, 쓰이지 않는 내부 클래스). 대안: 경고가 나지 않는 표본만 씁니다(일부 위반 모양은 표본을 만들 수 없게 됨).
- **Q8. "Service 단계 클래스를 `new`로 만들지 않는다"를 A3에 넣을지** — `.claude/agents/adapter-engineer.md`가 이 규칙을 A3·A11과 묶어 적었습니다. 권장: 넣지 않습니다(리뷰가 봄). "단계 클래스"의 정의가 없어 값 객체·순수 계산기 예외를 기계로 가를 수 없습니다. 대안: Service 어셈블리의 `Bootstrap` 밖에서 `newobj` 대상이 소유 타입이고, 그 클래스가 생성자로 협력자 형식(BR-35)을 받으면 위반으로 봅니다(IL 검사, 위반이 아닌 코드를 잡을 수 있음).
- **Q9. A10 범위** — 권장: 빈 본문, `Task.CompletedTask`만 반환, `NotImplementedException`만 던짐을 봅니다(BR-33). 상수(`0`, `false`, `null`)를 돌려주는 본문은 정상 구현일 수 있어 리뷰가 봅니다. 대안: 빈 본문만 봅니다(가장 좁음).
- **Q10. 테스트 이름과 fault-injection `Expect`** — 권장: 테스트 메서드 이름은 새로 짓고, `tools/fault-injection.ps1`의 `Expect` 3개를 규칙 머리(`\[A4 ` 등)로 같은 변경에서 바꿉니다(BR-48, 후속 1). 지금 `Expect` 값은 기존 제품의 테스트 메서드 이름과 같아서, 그 이름에 맞추면 clean-room 원칙(기존 식별자를 쓰지 않음)을 어기게 됩니다. 메서드 이름 대신 규칙 머리를 쓰면 이름을 바꿔도 결함 주입이 깨지지 않습니다. 대안: 테스트 메서드 이름을 지금 `Expect`에 맞춥니다(fault-injection은 고칠 필요가 없지만 기존 이름을 들여오므로 권장하지 않음). code-reviewer는 어느 쪽이든 검사기 구성·이름이 기존 아키텍처 테스트와 닮지 않았는지 봅니다.
- **Q11. 기준 문서 위치** — 권장: 스펙이 `implemented`가 되면 `docs/harness-guide.md` 8.3절에 12줄 표(ID, 규칙 이름, 한 줄 문장)를 두고 상세는 이 스펙을 가리킵니다. 대안: 새 문서 `docs/dev/architecture-rules.md`.

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-04 | 초안 작성(draft) | AGT-001 Q11 승인("A1~A12 정의는 같은 PR의 별도 HAR 스펙으로") |
| 2026-11-04 | BR-48 추가(테스트 이름 대신 규칙 머리로 결함 주입 판정, fault-injection `Expect` 3개 동시 교체), AC-18·4절·7절 후속 1·Q10 보강 | 코디네이터 지적: fault-injection `-Full` 사례가 테스트 이름을 기대함 |
| 2026-11-04 | approved. Q1~Q11 모두 권장안, 승인 지점 2(판정 기준·fault-injection 수정)·3(KnownDebt 신설)·4(표본 한정 pragma) 승인 | 사용자 "권장안대로 승인" |
| 2026-11-04 | BR-12 갱신: guard가 `KnownDebt.cs` 편집을 묻지 않음, 부채 추가는 BR-11 합계 테스트와 스펙 변경으로 막음. 표본 분석기 억제는 BR-46의 파일 단위보다 좁게 해당 줄만 `#pragma warning disable/restore`(사유 한 줄)로 둠 | 사용자 승인 위임("삭제를 제외한 모든 파일생성 및 수정은 내 승인 없이"), 구현 판단(더 엄격한 방향) |
| 2026-11-04 | implemented. Architecture.Tests 81/81, 게이트 24/24 PASS, 결함 주입 A2·A4·A5·A6·A8·A9·A10 모두 잡음, code-reviewer 재확인 3회차 통과. HAR-001/S-35 전체 실행은 게이트 기록으로 확인 | 사용자 승인 위임으로 메인 세션이 결정 |
| 2026-11-05 | 문장만 쉽게 고침(동작·값·시나리오 변경 없음). "쉽게 말하면" 문단 추가, "정본"을 "기준 문서"로 통일 | 사용자 지시: 초보 개발자도 이해할 수 있게 풀어서 설명 |
| 2026-11-05 | 문장만 고침(동작·테스트 변경 없음): BR-5에 BR-15의 런타임 폴더 확인을 넣음, BR-46·Q7을 실제 구현(해당 줄만 억제)과 맞춤, BR-48의 낡은 `Expect` 설명, 4장 guard 설명을 BR-12와 맞춤, 시나리오 머리의 검사 범위 설명 | 문서 대조에서 찾은 낡은 값 |
| 2026-11-05 | 태그 이름만 바꿈: `@functional`을 `@feature`로 바꿨습니다(3줄). 시나리오 문장, 테스트, 동작은 그대로입니다 | HAR-002 BR-56: `@functional`이 새 등급 이름이 되어 지금 태그의 이름을 바꿈 |
