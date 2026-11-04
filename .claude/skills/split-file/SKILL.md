---
name: split-file
description: baseline(tools/metrics-baseline.json)에 동결된 위반 파일(300줄 초과) 또는 파라미터 4개 이상 함수를 동작 변경 없이 분할·정리합니다. C# 클래스 추출, 네이티브 C++ 파일 분리, 파라미터 객체 도입 절차를 따릅니다. 기존 위반 리팩터링을 시작할 때 사용하세요.
---

# 동작 보존 분할 (purplex-agent)

인자: 분할할 파일 경로, 또는 `함수명@파일` (파라미터 정리). 인자가 없으면 baseline에서 고릅니다 (아래 0단계).
**순수 리팩터링**입니다: 기능 추가·버그 수정·테스트 기대값 변경을 섞지 않습니다. 기대값을 바꿔야 한다면 멈추고 사용자에게 확인합니다.
한 번 실행 = 파일 하나(또는 관련 함수 묶음 하나). 여러 파일을 한 번에 건드리지 않습니다.

## 0. 대상 고르기 (인자가 없을 때)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-code-metrics.ps1
```

`tools\metrics-baseline.json`의 `r1`(파일 줄 수) / `r2`(파라미터 수)에서 아래 순서로 고릅니다.
1. **자동 테스트가 있는 영역** (루트 `AGENTS.md`의 Tests 표). 테스트 없는 hook 본체(`purplex-ldap/host/**`, `purplex-rpc/host/**`)는 마지막에, 빌드 + 코드 리뷰만으로 검증된다고 사용자에게 알린 뒤 진행합니다.
2. 줄 수가 큰 순서, 단 변경 빈도가 높은 파일을 우선.

## 1. 안전망 확보

- 대상 영역 테스트를 먼저 실행해 **녹색 기준선**을 기록합니다. 이미 실패 중이면 중단하고 보고합니다.
- 테스트가 해당 코드를 거의 다루지 않으면(커버리지 부족) 분할 전에 특성화 테스트를 `/tdd` 방식으로 먼저 추가할지 사용자에게 묻습니다. 임의로 건너뛰지 않습니다.

## 2. 책임 분석 → 분할 계획

- 파일의 멤버를 훑어 **함께 바뀌는 묶음**(같은 필드를 쓰는 메서드, 같은 외부 의존)을 찾습니다. 줄 수만 맞추려고 임의로 자르지 않습니다.
- 계획을 표로 정리합니다: `새 파일/타입 이름 | 옮길 멤버 | 이유(책임)`. 새 이름은 도메인 용어로 짓고 `Manager/Helper/Util`을 피합니다.
- 계획이 파일 5개 이상으로 퍼지거나 공개 API가 바뀌면 실행 전에 사용자에게 보여 주고 확인받습니다.

### C# 분할 우선순위

1. **중첩/보조 타입과 정적 순수 함수**를 각자의 파일로 (위험 최저). `partial`이 아니라 독립 타입으로.
2. **응집된 협력 객체 추출**: 자기 상태가 있는 묶음을 새 클래스로 만들고 원래 클래스가 생성자 주입으로 사용 (DIP). 인터페이스는 테스트 경계이거나 구현이 둘 이상일 때만.
3. **`partial class` 분할**은 마지막 수단: 공유 상태가 얽혀 있어 1~2가 어려울 때만, 관심사별 파일(`Xxx.Queue.cs`)로. 결합도는 줄지 않으므로 보고서에 "임시 단계"로 표시합니다.
4. 각 새 파일 ≤300줄, 함수·생성자 파라미터 ≤3개. 생성자 의존성이 4개 이상이면 책임이 더 있다는 신호이니 더 쪼갭니다.
5. 새 타입의 DI 등록은 `Bootstrap/AdapterWiring.cs`(어댑터)·`Bootstrap/StageWiring.cs`(단계)에만. 의존 방향(Core ← 어댑터 ← Service)을 지킵니다.
6. **묶음으로 파라미터를 줄일 때**: 한 역할의 포트만 담은 record(예: `CollectorLinks`)는 허용, 협력자를 전부 든 클래스(컨텍스트 백, 예: `AgentContextBag`)는 금지입니다(아키텍처 테스트 A11).
   "이 묶음의 속성을 모두 쓰는 소비자가 있는가"로 판단하고, 각 소비자가 일부만 꺼내 쓴다면 포트를 직접 받게 나눕니다.
7. 분리하면서 LDAP/RPC 쌍둥이를 새로 만들지 않습니다(A12). 이벤트 타입만 다르면 제네릭 `<TEvent>` + 프로파일 record로.

### 파라미터 4개 이상 함수

- 함께 다니는 인자를 **불변 파라미터 객체**(`record` 또는 `readonly record struct`, C++은 `struct` + designated initializer)로 묶습니다. 이름은 개념을 드러내게 (`SendRequest`, `FactContext`). 튜플·`object`·`params`로 우회 금지.
- 호출부가 많으면 먼저 파라미터 객체를 받는 새 오버로드를 만들고 호출부를 옮긴 뒤 옛 시그니처를 지웁니다.
- OS 시그니처가 강제되는 함수(Detours 대상, 콜백)는 시그니처를 유지하고 본문 첫 줄에서 파라미터 객체로 묶어 내부 함수에 넘깁니다. 시그니처 위에 `// metrics:allow-params <사유>`.

### 네이티브 C++ 분할

- 같은 모듈 안에서 `.cpp/.h` 쌍으로 분리하고 **그 모듈의 `CMakeLists.txt` 소스 목록에 추가**합니다 (빠뜨리면 링크 오류).
- 순수 로직(매칭, 파싱, 직렬화)은 Win32/Detours 비의존 파일로 빼서 테스트 exe에서 링크 가능하게 합니다 (`tools\check-native-deps.ps1`).
- hook/export 경계는 얇게 유지하고 예외 경계(`try/catch`, `noexcept`)·fail-open/closed 동작을 그대로 보존합니다. hook 경로에 블로킹을 새로 만들지 않습니다.
- 헤더 include 순서(`pch.h`/`stdafx.h` → `Windows.h`)와 전역 상태의 초기화 순서를 바꾸지 않습니다. 한국어 `//` 주석을 옮길 때 CP949 줄 삼킴 문제(다음 줄이 주석 처리)에 주의하고 빌드로 확인합니다.
- 옮기는 코드는 한 글자도 바꾸지 않는 이동을 먼저 하고, 정리는 별도 단계로 합니다.

## 3. 실행 (작은 단계 + 매 단계 검증)

한 묶음을 옮길 때마다:
1. 빌드 (C#: `dotnet build` / 네이티브: `cmake --build --preset release`).
2. 영역 테스트 재실행 — 결과가 1단계 기준선과 **동일**해야 합니다.
3. 막히면 되돌리고(`git checkout -- <파일>`로 해당 단계만) 계획을 조정합니다. 테스트를 고쳐서 통과시키지 않습니다.

## 4. 마무리 검증

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-code-metrics.ps1 -Files <변경한 모든 파일>
dotnet test purplex-agent\tests\Purplex.Agent.Architecture.Tests      # C# 변경 시
powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-native-deps.ps1   # 네이티브 변경 시
```

- 신규/악화 위반 없음, 새 파일 모두 규칙 충족을 확인합니다.
- 위반이 줄었다면 baseline을 갱신합니다 (직접 편집 금지, 증가는 거부됨):
  `powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-code-metrics.ps1 -Mode Update`
- 문서에 파일 위치를 적어 둔 곳이 있으면 갱신합니다 (`docs\dev\build.md`, `docs\operations.md`, AGENTS.md의 Source Layout).

## 5. 보고 (한국어, 짧게)

```text
대상: <파일> (이전 N줄 → 이후 N줄, 새 파일 K개)
분할 기준: <책임 단위 요약>
검증: 빌드 OK / 테스트 <전 → 후 동일> / 구조 제한 OK / baseline R1 -a, R2 -b
임시 단계·남은 일: <partial 사용, 아직 큰 파일, 자동 테스트 없는 부분>
```
