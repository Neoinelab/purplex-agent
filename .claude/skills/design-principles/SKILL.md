---
name: design-principles
description: 새 타입·파일의 배치, 포트(인터페이스) 정의, 책임 분리, 패턴 선택을 결정하거나 리뷰할 때 이 저장소의 4원칙(높은 응집도, 낮은 결합도, SRP, 가독성)으로 판단하는 기준을 줍니다. 기계 검사(R·A·N 규칙)는 tools/run-gates.ps1이 하므로 여기서는 판단이 필요한 부분만 다룹니다.
---

# 설계 4원칙 판단 기준 (purplex-agent)

정본: 루트 `AGENTS.md` Design Principles 표, `purplex-agent/AGENTS.md`, `docs/dev/native-rules.md`, `docs/harness-guide.md` 8장(8.5 패턴 표).
숫자 규칙(300줄, 파라미터 3개, 주석 70%)과 A1~A12·N1~N2는 게이트가 판정합니다. 여기에 숫자를 복사하지 않습니다.

## 배치 결정 (새 코드를 어디에 둘까)

| 새 코드가 하는 일 | 위치 |
| --- | --- |
| 판정·정규화·검증·매핑·형식 파싱 (C#) | `Purplex.Agent.Core` (Validators/, 정규화기, 순수 계산기). I/O 없음 |
| 외부 I/O가 필요한 기능 (C#) | Core에 포트(작은 인터페이스) → Infrastructure/Communication/Injection에 구현 → `Service/Bootstrap/`에서 등록 |
| 판정·해석·형식 (C++) | Win32·Detours 없는 순수 단위(`purplex-rules/core`, `purplex-*/core`, `rpcConfHeader` 류). 테스트 exe가 직접 링크 |
| hook·DLL 수명·IPC (C++) | 껍데기(host/: entry·hook 글루): 순수 단위를 부르기만. 본문은 `fault_barrier` |
| LDAP·RPC 양쪽에 필요한 네이티브 코드 | `purplex-hostkit/core/` (복사 금지) |
| C#↔C++ 형식 변환 | 각 측 한 곳(`ldapEvent`/`rpcEvent` ↔ `*EventData`/`RpcEventLineReader`, `RpcRulePublisher`) |

## 위반 신호와 판정 예

- **응집도**: 변경 이유가 둘 이상인가? 이름에 And/Manager/Helper/Util이 필요하면 책임이 흐린 것입니다.
  - 통과: `InjectionScanReader`(형식 해석 하나), `InjectionGapTracker`(연속 누락 판정 하나).
  - 탈락: `RpcHealthEvaluator`가 프로세스 실행·출력 해석·헬스 판정·로그를 모두 함.
- **결합도**: 시그니처만 보고 의존을 알 수 있는가? 협력자 묶음 객체, 가변 `Action`/`Func` 속성, 설정 순서에 기대는 숨은 프로토콜은 탈락.
  - 통과: 필요한 포트만 생성자로, 4개 이상이면 **역할별** record.
- **SRP**: 판정 로직이 I/O와 한 메서드에 있으면 테스트할 수 없습니다. 순수 함수를 빼고 I/O 쪽은 부르기만 합니다.
  - 탈락: hook 본문 안에서 규칙 문자열을 해석, 프로세스 실행 메서드 안에서 출력 줄을 분류.
- **가독성**: 주석은 "왜"만. 언어 설명·폐기된 설계 서술은 탈락. 이름만 읽어도 의도가 보여야 합니다.

## 쓰지 않을 것

서비스 로케이터, 가변 전역 싱글턴, 테스트 경계가 아닌 곳의 인터페이스 남발, 추상 팩토리 계층, 리포지토리 계층, Aggregate/Domain Event, "Manager/Helper/Util" 더미.

## 애매할 때

판단이 갈리면 선택지를 둘로 줄이고 추천 하나와 이유를 사용자에게 제시합니다. 기존 큰 파일 분할은 요청이 있을 때만(`/split-file`).
