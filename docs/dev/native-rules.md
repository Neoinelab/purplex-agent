# 네이티브 C++ 규칙 (purplex-rules / purplex-hostkit / purplex-ldap / purplex-rpc)

이 문서는 네이티브 모듈의 C++ 코드를 쓸 때 지킬 규칙의 기준 문서입니다. 이 규칙은 루트 `AGENTS.md`의 빌드·clean-room 규칙에 더해 적용됩니다.
코드 형식은 루트 `.clang-format`을, 정적 분석과 이름 규칙은 `.clang-tidy`를 따릅니다.

처음 읽는다면 바로 아래 "가장 중요한 전제"부터 봅니다.

## 가장 중요한 전제: 이 코드는 남의 프로세스 안에서 돈다

`purplex-ldap.dll`은 **LSASS**(도메인 컨트롤러에서 로그인과 계정 데이터베이스를 처리하는 프로세스)에 주입됩니다. `purplex-rpc.dll`은 `rpcrt4.dll`을 로드한 임의의 프로세스에 주입됩니다. 주입은 이미 실행 중인 프로세스에 우리 DLL을 불러들이는 일입니다.
그래서 여기서 일어나는 크래시·교착(서로 기다리다 멈춤)·누수는 도메인 컨트롤러 전체의 장애가 됩니다. 코드 스타일보다 아래 규칙이 우선합니다.

아래에서 hook은 원래 함수 대신 우리 함수가 먼저 실행되게 가로채는 기술이고, hook 경로는 요청이 들어올 때마다 hook 안에서 실행되는 코드입니다.

1. **hook/export 경계 밖으로 예외를 던지지 않습니다.** 가로채는 함수, `extern "C"` export, 스레드 진입점은 본문 전체를 예외 울타리로 감쌉니다. 예외 울타리는 C++ 예외와 메모리 접근 오류 같은 하드웨어 오류가 함수 밖으로 나가지 못하게 감싸는 코드입니다.
2. **실패 시 기본 동작을 명시합니다.** 판정이나 전송이 실패했을 때 요청을 허용(fail-open)하는지 차단(fail-closed)하는지 코드와 주석에 분명히 남깁니다. 이 동작을 바꿀 때는 스펙에 먼저 적고 최종 보고에 따로 표시합니다(`docs/harness-guide.md` 13.4절).
3. **hook 경로에서 블로킹하지 않습니다.** 이벤트 전송은 백그라운드 스레드와 상한 있는 재시도 큐로만 합니다. hook 함수 안에서는 파일/네트워크 I/O, 무한 대기, 무거운 할당을 하지 않습니다.
   LDAP-003에서 승인한 LDAP 요청 경로는 상한 있는 문자열·이벤트 할당과 그에 따른 힙 내부 잠금만 허용합니다. 애플리케이션 잠금과 계정 이름의 외부 조회는 허용하지 않습니다. LDAP 후킹은 Release의 정적 CRT 빌드만 지원합니다. Debug DLL은 후킹하지 않고 `protection_removed`로 사유를 알립니다.
4. **`DllMain`에서는 스레드 하나만 만들고 바로 반환합니다**(loader lock). loader lock은 Windows가 DLL을 불러오는 동안 잡고 있는 잠금입니다. 초기화는 `DllMain`이 아니라 그 스레드에서 합니다.
5. **큐와 버퍼에는 항상 상한을 둡니다.** 이벤트 수에 비례해 자라는 큐나 버퍼에는 상한과 넘침 정책(드롭 + 카운터)을 함께 둡니다. 드롭은 넘친 이벤트를 버리는 것이고, 카운터는 버린 수를 세는 것입니다.
6. **hook 본문은 `fault_barrier`로만 감쌉니다.** 가로채는 함수마다 수동 `try/catch`를 쓰지 않습니다(`purplex-hostkit/core/fault_barrier.h`, LDAP·RPC 공용).
   예외가 나면, 이미 내린 판정은 그대로 둡니다. 판정 전이면 원래 함수를 부릅니다(fail-open). 로그·감사 이벤트에서 난 예외가 차단을 허용으로 바꾸지 않습니다.
   원래 함수 자신이 던진 예외는 hook이 없을 때처럼 그대로 지나갑니다. 이때 원래 함수를 다시 부르지 않습니다.
   `tools/check-native-design.ps1`(N1)이 `intercept_*` 정의마다 이 규칙을 확인합니다(부채 0건).
   프로젝트는 `/EHsc`로 빌드합니다. 그래서 하드웨어 오류가 나면 본문의 소멸자가 불리지 않을 수 있습니다. 본문은 잠금을 쥔 채로 오류가 날 수 있는 코드를 부르지 않습니다.
   LDAP 요청의 외부 메모리 읽기·검색 조건 쓰기는 `checked_request_access`로 감쌉니다. 이 경계는 복사만 하고, 오류를 C++ 예외로 바꿔 호출자의 문자열·벡터를 정리합니다. 원래 함수 호출에는 이 변환을 적용하지 않습니다. 요청이 소유한 자원은 `with_request_cleanup`의 `__finally`에서 정리한 뒤 원래 예외를 그대로 전달합니다.
   RPC 차단은 `RpcRaiseException`(SEH, Windows의 구조적 예외)으로 합니다. 가드는 C++ 예외와 정해진 하드웨어 오류 코드만 잡으므로 이 차단은 가드를 지나갑니다(FR-LDAP-15, LDAP-001 BR-42). 감사 이벤트의 예외는 판정 보고 안에서 끝냅니다.

## Clean-room 이름 규칙

clean-room은 기존 제품을 참고하되 이름과 소스 구조를 베끼지 않고 새로 설계하는 개발 방식입니다.

- 이름은 타입 `PascalCase`, 함수·변수·네임스페이스 `snake_case`, 상수 `kName`, private 멤버 `name_`, 매크로 `PURPLEX_`로 짓습니다. `.clang-tidy`의 `readability-identifier-naming`이 이 규칙을 검사합니다.
- 기존 제품과 오픈소스의 이름을 쓰지 않습니다(게이트 `cleanroom`). 같은 기능이라도 경계와 책임을 다시 설계합니다.

## 응집도 · 중복

같은 코드와 같은 형식 해석이 여러 곳에 생기지 않게 하는 규칙입니다.

- **`purplex-ldap/`와 `purplex-rpc/` 사이에 파일을 복사하지 않습니다.** 두 쪽에 필요한 코드는 Windows가 필요 없으면 `purplex-hostkit/core/`(재시도 큐, 공유 메모리 머리말, 예외 울타리, 정책 교체), Win32·Detours가 필요하면 `purplex-hostkit/host/`(이벤트 전송, Detours 트랜잭션, 객체 열기) 하나에 둡니다. 이름이 같고 내용이 85% 이상 같은 파일은 N2가 잡습니다.
- **공유하는 형식의 파서는 하나만 둡니다.** 공유 메모리 머리말은 `purplex-hostkit/core/shared_rule_header.*`만 만들고 읽습니다. LDAP·RPC host는 이 같은 파일을 컴파일합니다.
- 제품(MSI)에 들어가지 않는 실행 파일과 코드는 저장소에 두지 않습니다.

## 자원 관리 (RAII)

RAII는 객체가 만들어질 때 자원을 잡고 없어질 때 자동으로 놓는 C++ 방식입니다. 예외가 나도 자원이 새지 않게 하려고 씁니다.

- `HANDLE`, `HMODULE`, 매핑 뷰, 임계 구역 진입은 RAII 래퍼로 다룹니다. 새 코드에서 수동 `CloseHandle`/`LeaveCriticalSection` 경로를 만들지 않습니다.
- 소유권은 `std::unique_ptr`로 표현합니다. 새 코드에 원시 `new`/`delete`, `malloc`/`free`를 쓰지 않습니다.
- 전역 상태는 익명 namespace와 명시적 동기화(`std::atomic`, 임계 구역)로 제한합니다. 락 순서를 바꾸는 변경은 PR 설명에 적습니다.

## 설계

- 순수 로직(규칙 매칭, 설정 파싱, JSON 직렬화)은 `core/`에 Win32/Detours 의존 없이 둡니다. 그래야 테스트 exe에서 직접 링크할 수 있습니다. `host/` hook 코드는 얇게 유지하고 `core/`를 부르기만 합니다.
- 판정 동작 규칙을 바꾸면 `docs/dev/rule-semantics.md`와 해당 모듈 테스트를 같은 변경에서 갱신합니다.
- 공유 메모리나 이벤트 NDJSON(JSON 한 줄이 데이터 하나인 형식)을 바꾸면 C# 쪽(`LdapEventEntry`/`RpcEventEntry`/리더)도 함께 바꿉니다(`cross-boundary-contracts` Skill).
- 새 코드는 C++20 표준 라이브러리를 우선 씁니다(`std::string_view`, `std::span`, `std::format`, `constexpr`).
- `core/` 헤더는 `host/`가 `Windows.h` 뒤에 포함해도 컴파일되어야 합니다. 그래서 헤더에 `std::min`, `std::max`, `numeric_limits<...>::max()`를 쓰지 않습니다. 이 이름은 `Windows.h`의 매크로와 부딪힙니다.

## 판정 규칙 (LDAP·RPC 공통, PRD 5.3절)

판정은 요청 하나를 규칙들과 비교해 허용할지 차단할지 정하는 일입니다. 여기서 규칙이 "맞았다"는 말은 요청이 그 규칙의 `match` 조건을 모두 만족하고 `except`로 면제되지도 않았다는 뜻입니다. 이런 규칙을 유효 규칙이라고 합니다(`docs/dev/rule-semantics.md` 3절).

- 판정은 아래 순서로 정해집니다.
  - 맞은 allow가 있으면 허용합니다. 목록 순서와는 무관합니다. 이때 block도 맞았으면 항상 감사(이벤트로 기록)합니다.
  - 맞은 allow가 없고 block이 맞으면 차단합니다.
  - 어느 규칙에도 맞지 않으면 허용하고 감사합니다.
- 조건 없는 allow나 해석할 수 없는 값이 든 규칙이 하나라도 있으면 에이전트가 push 단계에서 문서 전체를 거부합니다. 그래도 이런 문서가 DLL까지 오면 DLL은 문서 전체를 적용하지 않고 이전 규칙을 유지하며, `config_rejected`로 에이전트에 알립니다(FR-RULE-28·32). 규칙이 일부만 적용되어 적용 범위가 조용히 바뀌지 않게 하려는 것입니다.
- 판정은 hook 경로에서 돌기 때문에 판정 한 번에 힙 할당을 만들지 않습니다.

## 빌드

- CMake preset `msvc-x64`(VS 2026 Build Tools MSVC v145)로 빌드합니다. 컴파일 옵션은 `/utf-8 /W4 /permissive-`이고, 정적 CRT(C++ 런타임을 DLL 안에 넣는 방식)를 씁니다.
- vendored 코드(`third_party/`, 외부 코드를 저장소에 그대로 복사해 둔 것)는 수정하지 않습니다. include 경로는 CMake target으로 둡니다.
- 새 파일과 새 함수는 `/W4` 경고가 없도록 작성합니다.

## 테스트

- 테스트는 `purplex-*/tests/`의 콘솔 exe입니다. CMake에서 `<모듈>-tests` 타깃으로 빌드하고 ctest로 돌립니다(종료 코드 0 = 통과). 실패 케이스를 먼저 추가하고(Red) 그다음 구현합니다.
- 표기는 이렇습니다. 테스트는 `PURPLEX_TEST(이름)`, 단언은 `check_that(조건)`, 건너뜀은 `PURPLEX_SKIP(이름)`으로 씁니다(테스트 무결성 검사가 이 수를 셉니다).
- 스펙 시나리오에서 온 테스트는 함수 바로 위에 `// Scenario: <ID>/S-NN <시나리오 설명>.`을 둡니다. 설명은 `scenarios.md`의 `Scenario:`/`Scenario Outline:` 문장을 그대로 옮깁니다. 한 테스트가 시나리오 둘을 가리키면 이 줄도 둘입니다.
- 테스트 코드의 주석은 모두 한국어로 씁니다. `Scenario:`·`Given`·`When`·`Then`·`And`는 표시에 쓰는 낱말이라 그대로 두고, 뒤 문장을 한국어로 씁니다(`// Given 빈 LDAP 문서가 있다.`).
- `host/` hook 본체는 자동 테스트가 없습니다. 로직을 추가해야 하면 먼저 `core/`의 테스트 가능한 단위로 빼냅니다. hook 동작 자체는 `@manual` 시나리오(사람이 실행하는 시나리오)입니다.

## 형식·인코딩

- `.clang-format` 기준을 따릅니다. 여는 괄호는 같은 줄에 두고, namespace 안은 들여쓰지 않고, 포인터는 타입 쪽에 붙입니다. include 순서는 자동 정렬하지 않습니다. pch/Windows.h 순서에 의존하기 때문입니다.
- CMake가 `/utf-8`로 컴파일하므로 한국어 주석은 안전합니다. 그래도 N3(`check-native-encoding.ps1`)를 방어선으로 둡니다. 한국어로 끝나는 `//` 줄은 ASCII 문장부호로 끝냅니다.
- 주석에는 "왜"만 씁니다. 결과를 버리는 빈 `if (...) { }`를 두지 않습니다.
