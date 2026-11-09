---
name: native-hook-safety
description: LSASS·RPC 호스트에 주입되는 네이티브 코드(purplex-ldap.dll, purplex-rpc.dll의 host/ hook·export·DllMain·이벤트 전송·공유 메모리 폴링, purplex-rules.dll의 JSON 해석)를 만들거나 리뷰할 때 크래시·교착·차단 우회를 막는 규칙과 판정 예를 줍니다.
---

# 네이티브 hook 안전 (purplex-agent)

기준: `docs/dev/native-rules.md`(규칙 1~6, RPC 차이점 포함). 이 Skill은 판단할 때 쓰는 체크리스트와 예입니다.
N1(fault_barrier)·N2(쌍둥이 파일)·순수 단위 의존·인코딩은 `tools\run-gates.ps1`이 판정합니다.

## 체크리스트

| # | 질문 | 통과 예 | 탈락 예 |
| --- | --- | --- | --- |
| 1 | 가로채기 본문이 `fault_barrier`로만 감싸졌는가 | `return fault_barrier(kHook, real, [&](auto& call) { ... });` | 가로채기마다 수동 `try { } catch (...) { }` |
| 2 | 실패 시 허용/차단이 코드와 주석에 분명한가 | 판정 전 예외 → 원래 함수(fail-open), 판정 후 예외 → 판정 유지 | 예외 시 무조건 차단 / 감사 실패가 차단을 허용으로 바꿈 |
| 3 | hook 경로에서 블로킹하지 않는가 | 이벤트는 `PipeSender` 백그라운드 스레드 + `BoundedRetryQueue` | hook 안에서 `WriteFile`, 파일 로그, `WaitForSingleObject(INFINITE)` |
| 4 | 판정 한 번에 무거운 할당이 없는가 | 규칙 256개까지 `RuleSet` 비트를 객체 안에 둠 | 호출마다 `std::vector`·`std::wstring` 여러 개 생성 |
| 5 | `DllMain`은 스레드 하나만 만들고 반환하는가 | 초기화는 `mainStart` 스레드 | `DllMain`에서 `LoadLibrary`, 파이프 연결, 락 획득 |
| 6 | 큐·버퍼에 상한과 넘침 정책(드롭 + 카운터)이 있는가 | `BoundedRetryQueue(capacity)` | 이벤트 수에 비례해 자라는 `std::deque` |
| 7 | 자원이 RAII인가 | `unique_ptr` + deleter, 핸들 래퍼 | 새 코드의 수동 `CloseHandle`, 원시 `new`/`delete` |
| 8 | 판정·해석이 순수 단위에 있는가 | hook은 `purplex-rpc/core::evaluate(...)`만 부름 | hook 본문에서 규칙 문자열 해석 |
| 9 | 전역 상태가 익명 namespace + 명시적 동기화인가, 락 순서를 바꾸지 않았는가 | `std::atomic`, 임계 구역 RAII | 동기화 없는 전역 캐시 |
| 10 | 한국어 주석 줄이 다음 코드 줄을 삼키지 않는가 | 줄 끝 ASCII 문장부호, 빌드 + 테스트 exe 실행 | 한글로 끝나는 `//` 줄 바로 다음에 코드 |

## RPC 쪽 차이

- `purplex-rpc.dll`은 `rpcrt4.dll`을 로드한 **임의의 프로세스**에 들어갑니다. 위 규칙을 더 엄격히 적용합니다.
- RPC 차단은 `RpcRaiseException`(SEH)으로 하므로 `fault_barrier`(C++ 예외와 정해진 하드웨어 오류 코드만 잡음)를 지나갑니다. 감사 이벤트 예외는 판정 보고 안에서 끝냅니다.
- 조건 없는 allow 줄, 해석할 수 없는 값이 든 줄은 규칙째 버립니다(조용히 넓어지지 않게).

## 바꾸기 전에 사람에게 묻는 것

- fail-open/closed 기본 동작, 차단 방식, 주입·언로드 시점, 락 순서. 스펙의 "5. 비기능·안전"과 "8. 승인 지점"에 적습니다.

## 검증

- 순수 단위: 테스트 exe(`tdd` Skill, `references/bdd-native.md`).
- hook 본체: 자동 테스트 없음 → 빌드(게이트 `build`) + code-reviewer(opus) + `@manual` 시나리오(`docs/e2e-test-scenario.md`). 보고에 "자동 테스트 없음"을 적습니다.
