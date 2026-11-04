# 네이티브 C++ 규칙 (purplex-rules / purplex-hostkit / purplex-ldap / purplex-rpc)

루트 `AGENTS.md`의 빌드·clean-room 규칙에 더해 네이티브 모듈의 C++ 코드에 적용됩니다.
형식은 루트 `.clang-format`, 정적 분석·이름 규칙은 `.clang-tidy`를 따릅니다. 이 문서가 네이티브 규칙의 정본입니다.

## 가장 중요한 전제: 이 코드는 남의 프로세스 안에서 돈다

`purplex-ldap.dll`은 **LSASS**, `purplex-rpc.dll`은 `rpcrt4.dll`을 로드한 임의의 프로세스에 주입됩니다.
여기서 일어나는 크래시·교착·누수는 도메인 컨트롤러 전체 장애입니다. 그래서 스타일보다 아래 규칙이 우선입니다.

1. **hook/export 경계 밖으로 예외를 던지지 않는다.** 가로채는 함수, `extern "C"` export, 스레드 진입점은 본문 전체를 예외 울타리로 감쌉니다.
2. **실패 시 기본 동작을 명시한다.** 판정·전송 실패 시 허용(fail-open)인지 차단(fail-closed)인지 코드와 주석에 분명히 남깁니다. 바꿀 때는 스펙에 먼저 적고 최종 보고에 따로 표시합니다(`docs/harness-guide.md` 13.4절).
3. **hook 경로에서 블로킹하지 않는다.** 이벤트 전송은 백그라운드 스레드 + 상한 있는 재시도 큐로만 합니다. hook 함수 안에서 파일/네트워크 I/O, 무한 대기, 무거운 할당을 하지 않습니다.
4. **`DllMain`에서는 스레드 하나만 만들고 바로 반환한다**(loader lock). 초기화는 그 스레드에서 합니다.
5. **큐와 버퍼는 항상 상한을 둔다.** 이벤트 수에 비례해 자라면 상한과 넘침 정책(드롭 + 카운터)을 함께 둡니다.
6. **hook 본문은 `fault_barrier`로만 감싼다.** 가로채는 함수마다 수동 `try/catch`를 쓰지 않습니다(`purplex-hostkit/core/fault_barrier.h`, LDAP·RPC 공용).
   예외가 나면 이미 내린 판정은 그대로 두고, 판정 전이면 원래 함수를 부릅니다(fail-open). 로그·감사 이벤트의 예외가 차단을 허용으로 바꾸지 않습니다.
   원래 함수 자신이 던진 예외는 hook이 없을 때처럼 그대로 지나가며 다시 부르지 않습니다.
   `tools/check-native-design.ps1`(N1)이 `intercept_*` 정의마다 확인합니다(부채 0건).
   RPC 차단은 `RpcRaiseException`(SEH)으로 하므로 가드(C++ 예외만 잡음)를 지나갑니다. 감사 이벤트 예외는 판정 보고 안에서 끝냅니다.

## Clean-room 이름 규칙

- 타입 `PascalCase`, 함수·변수·네임스페이스 `snake_case`, 상수 `kName`, private 멤버 `name_`, 매크로 `PURPLEX_`. `.clang-tidy`의 `readability-identifier-naming`이 검사합니다.
- 기존 제품·오픈소스의 이름을 쓰지 않습니다(게이트 `cleanroom`). 같은 기능이라도 경계·책임을 다시 설계합니다.

## 응집도 · 중복

- **`purplex-ldap/`와 `purplex-rpc/` 사이에 파일을 복사하지 않는다.** 두 쪽에 필요한 코드는 `purplex-hostkit/core/` 하나에 둡니다(이벤트 전송·재시도 큐·공유 메모리 머리말·예외 울타리). 같은 이름에 85% 이상 같은 파일은 N2가 잡습니다.
- **공유하는 형식은 파서 하나.** 공유 메모리 머리말은 `purplex-hostkit/core/shared_rule_header.*`만 만들고 읽으며, LDAP·RPC host가 같은 파일을 컴파일합니다.
- 제품(MSI)에 들어가지 않는 실행 파일·코드는 저장소에 두지 않습니다.

## 자원 관리 (RAII)

- `HANDLE`, `HMODULE`, 매핑 뷰, 임계 구역 진입은 RAII 래퍼로 다룹니다. 새 코드에서 수동 `CloseHandle`/`LeaveCriticalSection` 경로를 만들지 않습니다.
- 소유권은 `std::unique_ptr`로 표현합니다. 새 코드에 원시 `new`/`delete`, `malloc`/`free`를 쓰지 않습니다.
- 전역 상태는 익명 namespace + 명시적 동기화(`std::atomic`, 임계 구역)로 제한합니다. 락 순서를 바꾸는 변경은 PR 설명에 적습니다.

## 설계

- 순수 로직(규칙 매칭, 설정 파싱, JSON 직렬화)은 `core/`에 Win32/Detours 의존 없이 두어 테스트 exe에서 직접 링크할 수 있게 합니다. `host/` hook 코드는 얇게 유지하고 `core/`를 부르기만 합니다.
- 판정 의미론을 바꾸면 `docs/dev/rule-semantics.md`와 해당 모듈 테스트를 같은 변경에서 갱신합니다.
- 공유 메모리·이벤트 NDJSON을 바꾸면 C# 쪽(`LdapEventEntry`/`RpcEventEntry`/리더)과 함께 바꿉니다(`cross-boundary-contracts` Skill).
- 새 코드는 C++20 표준 라이브러리를 우선 씁니다(`std::string_view`, `std::span`, `std::format`, `constexpr`).

## 판정 규칙 (LDAP·RPC 공통, PRD 5.3절)

- 맞은 allow가 있으면 허용(목록 순서 무관, block도 맞았으면 항상 감사), 없고 block이 맞으면 차단, 어느 규칙에도 맞지 않으면 허용 + 감사.
- 조건 없는 allow와 해석할 수 없는 값이 든 규칙은 규칙째 버립니다(조용히 넓어지지 않게). 에이전트도 push 단계에서 먼저 거부합니다.
- 판정은 hook 경로라 한 번에 힙 할당을 만들지 않습니다.

## 빌드

- CMake preset `msvc-x64`(VS 2026 Build Tools MSVC v145), `/utf-8 /W4 /permissive-`, 정적 CRT.
- vendored 코드(`third_party/`)는 수정하지 않습니다. include 경로는 CMake target으로 둡니다.
- 새 파일/새 함수는 `/W4` 경고가 없도록 작성합니다.

## 테스트

- 테스트는 `purplex-*/tests/`의 콘솔 exe이며 CMake에서 `<모듈>-tests` 타깃으로 빌드하고 ctest로 돌립니다(종료 코드 0 = 통과). 실패 케이스를 먼저 추가하고(Red) 구현합니다.
- 표기: 테스트는 `PURPLEX_TEST(이름)`, 단언은 `check_that(조건)`, 건너뜀은 `PURPLEX_SKIP(이름)`(테스트 무결성 검사가 이 수를 셉니다).
- 스펙 시나리오에서 온 테스트는 함수 바로 위에 `// Scenario: <ID>/S-NN <시나리오 설명>.`을 둡니다. 설명은 `scenarios.md`의 `Scenario:`/`Scenario Outline:` 문장을 그대로 옮깁니다. 시나리오가 둘이면 줄도 둘입니다.
- 테스트 코드의 주석은 모두 한국어로 씁니다. `Scenario:`·`Given`·`When`·`Then`·`And`는 표지어라 그대로 두고 뒤 문장을 한국어로 씁니다(`// Given 빈 LDAP 문서가 있다.`).
- `host/` hook 본체는 자동 테스트가 없습니다. 로직을 추가해야 하면 먼저 `core/`의 테스트 가능한 단위로 빼냅니다. hook 동작 자체는 `@manual` 시나리오입니다.

## 형식·인코딩

- `.clang-format` 기준(여는 괄호 같은 줄, namespace 안 들여쓰기 없음, 포인터는 타입 쪽). include 순서는 자동 정렬하지 않습니다(pch/Windows.h 순서 의존).
- CMake가 `/utf-8`로 컴파일하므로 한국어 주석이 안전하지만, N3(`check-native-encoding.ps1`)를 방어선으로 둡니다. 한국어로 끝나는 `//` 줄은 ASCII 문장부호로 끝냅니다.
- 주석은 "왜"만. 결과를 버리는 빈 `if (...) { }`를 두지 않습니다.
