# 네이티브 C++ 테스트의 BDD 표기 (콘솔 테스트 exe)

테스트는 `purplex-ldap/tests/*`, `purplex-rpc/tests/*`의 독립 콘솔 exe입니다(종료 코드 0 = 통과). 정본: `docs/harness-guide.md` 7장, `docs/dev/native-rules.md`의 테스트 절.

## 1. 단위 테스트 (`@unit`)

- 동작을 서술하는 함수명(`ConditionlessAllowIsSkippedButConditionlessBlockIsKept`), `main`에서 호출, `Expect(조건, "이름")`.
- 시나리오에서 왔으면 함수 **바로 위 줄**에 `// Scenario: <ID>/S-NN`. `Expect` 이름에도 ID를 앞에 붙이면 실패 출력에서 바로 찾을 수 있습니다.

```cpp
// Scenario: RPC-014/S-03
void ConditionlessAllowIsSkippedButConditionlessBlockIsKept()
{
    // Given
    const char* conf = "fw:action:allow audit:true\n"
                       "fw:action:block audit:true\n";
    // When
    auto parsed = purplex-rpc/core::parseRules(conf);
    // Then
    Expect(parsed.Rules.size() == 1, "RPC-014/S-03 only the block rule is kept");
}
```

## 2. 기능 테스트 (`@functional`)

순수 코어 전 구간을 통과합니다: conf 텍스트 → 해석 → 찾아보기표 → 판정, 이벤트 → JSON 줄, 공유 메모리 헤더 쓰기 → 읽기.
Win32·Detours·EasyHook이 필요한 코드는 링크하지 않습니다(`tools/check-native-deps.ps1`). 요청자 토큰처럼 OS가 필요한 값은 콜백 주입으로 가짜를 씁니다.

- 위치: 테스트 프로젝트의 `<feature>_scenarios.cpp`(CMakeLists 에 추가), `main`에서 호출.
- 본문: `// Given` / `// When`(하나) / `// Then`.

## 3. 계약 (`@contract`)

C#이 읽는 형식(이벤트 JSON 한 줄, `/injection` 출력)은 네이티브 테스트가 만든 **문자열 전체**를 `contracts/`의 fixture와 비교합니다:
`#include "../../../purplex-hostkit/core/contract_samples.h"` → `Expect(json == contract_samples::read_text("rpc-event/allow-full.jsonl"), "...")`.
같은 파일을 C# 테스트가 파싱합니다(`bdd-csharp.md` 3절). 필드 이름·순서를 바꾸면 양쪽 테스트가 같이 실패합니다.

## 4. 인코딩 주의 (중요)

네이티브 프로젝트는 `/utf-8` 없이 컴파일되어 BOM 없는 UTF-8을 CP949로 읽습니다. 한국어로 끝나는 `//` 줄이 **다음 줄을 삼켜** 코드가 조용히 사라질 수 있습니다.

- `// Scenario:`, `// Given` / `// When` / `// Then` 줄은 영어·ID만 씁니다. 시나리오 설명은 `scenarios.md`에 둡니다.
- 한국어 주석을 쓰거나 고쳤다면 줄 끝을 ASCII 문장부호(`.`, `)`)로 끝내고, 반드시 빌드 + 테스트 exe를 실행합니다.

## 5. hook 본체

`purplex-ldap/host`·`purplex-rpc/host`의 entry·hook 글루는 자동 테스트가 없습니다. 판정·해석이 필요하면 먼저 순수 단위로 빼서 위 방식으로 테스트하고, hook은 호출만 합니다. hook 동작 자체는 `@manual` 시나리오입니다.
