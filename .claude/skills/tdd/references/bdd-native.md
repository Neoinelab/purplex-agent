# 네이티브 C++ 테스트의 BDD 표기 (콘솔 테스트 exe)

테스트는 `purplex-ldap/tests/*`, `purplex-rpc/tests/*`의 독립 콘솔 exe입니다(종료 코드 0 = 통과). 기준: `docs/harness-guide.md` 7장, `docs/dev/native-rules.md`의 테스트 절.

## 1. 단위 테스트 (`@unit`)

- 동작을 서술하는 함수명(`ConditionlessAllowIsSkippedButConditionlessBlockIsKept`), `main`에서 호출, `Expect(조건, "이름")`.
- 시나리오에서 왔으면 함수 **바로 위 줄**에 `// Scenario: <ID>/S-NN <시나리오 설명>.`. 설명은 `scenarios.md`의 `Scenario:`/`Scenario Outline:` 문장 그대로이고, 시나리오가 둘이면 줄도 둘입니다. 단언 이름에도 ID를 앞에 붙이면 실패 출력에서 바로 찾을 수 있습니다.
- 주석은 모두 한국어로 씁니다. `Scenario:`·`Given`·`When`·`Then`·`And`는 표지어로 두고 뒤 문장을 한국어로 씁니다.

```cpp
// Scenario: RPC-014/S-03 조건 없는 allow 규칙은 건너뛰고 조건 없는 block 규칙은 남긴다.
PURPLEX_TEST(conditionless_allow_is_skipped_but_conditionless_block_is_kept)
{
    // Given 조건 없는 allow 규칙과 block 규칙이 하나씩 있다.
    const auto document = rpc_rules({"allow", "block"});
    // When 정책으로 컴파일한다.
    const auto policy = compile(document);
    // Then block 규칙 하나만 남는다.
    check_that(policy.rule_count() == 1);
}
```

## 2. feature 테스트 (`@feature`)

순수 코어 전 구간을 통과합니다: conf 텍스트 → 해석 → 찾아보기표 → 판정, 이벤트 → JSON 줄, 공유 메모리 헤더 쓰기 → 읽기.
Win32·Detours·EasyHook이 필요한 코드는 링크하지 않습니다(`tools/check-native-deps.ps1`). 요청자 토큰처럼 OS가 필요한 값은 콜백 주입으로 가짜를 씁니다.

- 위치: 테스트 프로젝트의 `<feature>_scenarios.cpp`(CMakeLists 에 추가), `main`에서 호출.
- 본문: `// Given` / `// When`(하나) / `// Then`.

## 3. 계약 (`@contract`)

C#이 읽는 형식(이벤트 JSON 한 줄, `/injection` 출력)은 네이티브 테스트가 만든 **문자열 전체**를 `contracts/`의 fixture와 비교합니다:
`#include "../../../purplex-hostkit/core/contract_samples.h"` → `Expect(json == contract_samples::read_text("rpc-event/allow-full.jsonl"), "...")`.
같은 파일을 C# 테스트가 파싱합니다(`bdd-csharp.md` 3절). 필드 이름·순서를 바꾸면 양쪽 테스트가 같이 실패합니다.

## 4. 등급 테스트 (`@integration`)

외부 시스템을 쓰는 네이티브 테스트입니다. 기본 ctest preset과 게이트가 돌리지 않으므로 `tools/run-integration-tests.ps1`로 돌립니다(`docs/harness-guide.md` 7.2절).

- 위치: `purplex-<모듈>/tests/integration/`. 실행 파일과 ctest 이름은 둘 다 `purplex-<모듈>-integration-tests`이고, ctest 라벨은 `integration`입니다.
- 실행 위치는 기존 테스트처럼 `PURPLEX_REPO_ROOT`입니다.
- 설정 값은 환경 변수 `PURPLEX_IT_*`로 읽습니다. 값이 없으면 `[integration-skip] `로 시작하는 메시지의 `std::exception`을 던집니다. 앞에 다른 글자를 붙이지 않습니다.
- 실행 파일은 테스트를 하나 이상 등록해야 합니다. `run_all()`은 등록된 테스트가 없으면 실패합니다.
- 케이스별 결과는 `native_test.h`가 `PURPLEX_TEST_REPORT` 파일에 씁니다. 형식은 `contracts/test-report/cases.jsonl`을 봅니다.

## 5. 인코딩 주의 (중요)

CMake가 `/utf-8`로 컴파일하지만, 옵션이 빠진 대상이나 외부 도구는 BOM 없는 UTF-8을 CP949로 읽습니다. 그때 한국어로 끝나는 `//` 줄이 **다음 줄을 삼켜** 코드가 조용히 사라질 수 있습니다(N3 `check-native-encoding.ps1`가 잡습니다).

- 한국어 주석 줄은 모두 ASCII 문장부호(`.`, `)`)로 끝냅니다. `// Scenario:` 줄도 설명 끝에 `.`을 붙입니다.
- 주석을 쓰거나 고쳤다면 반드시 빌드 + 테스트 exe를 실행합니다.

## 6. hook 본체

`purplex-ldap/host`·`purplex-rpc/host`의 entry·hook 글루는 자동 테스트가 없습니다. 판정·해석이 필요하면 먼저 순수 단위로 빼서 위 방식으로 테스트하고, hook은 호출만 합니다. hook 동작 자체는 `@manual` 시나리오입니다.
