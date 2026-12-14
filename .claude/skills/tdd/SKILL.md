---
name: tdd
description: Red→Green→Refactor 절차로 기능 추가·버그 수정·판정 규칙 변경을 진행합니다. 승인된 스펙의 BDD 시나리오(또는 소 변경의 수락 기준)를 C# xUnit / 네이티브 테스트 exe의 실패하는 테스트로 먼저 고정합니다. 동작을 바꾸는 코드 변경을 시작할 때 사용하세요.
---

# TDD 절차 (purplex-agent)

흐름 전체는 `docs/harness-guide.md` 4·7장입니다. 각 단계의 결과를 사용자에게 짧게 보고합니다.

## 0. 입력 확인

- **중·대 변경**: `docs/specs/<ID>/spec.md`가 `상태: approved`여야 합니다. draft면 멈추고 `spec-writing`으로 돌아갑니다.
- **작은 수정**(운영 코드 클래스 5개 이하): 이 Skill의 Red 먼저 순서를 따르지 않아도 됩니다. 코드 → 테스트 → PRD 순서로 하고 스펙·시나리오는 고치지 않습니다(`docs/harness-guide.md` 4.2절).
- 대상 테스트 프로젝트는 루트 `AGENTS.md`의 Tests 표로 정합니다. C#·C++ 경계를 넘으면 양쪽 테스트를 모두 계획합니다.

## 1. Red: 시나리오 → 실패하는 테스트

unit 테스트는 메서드 하나를 대상으로 하고 이어진 클래스는 가짜로 바꿉니다. 여러 클래스가 함께 낸 결과를 보는 시험은 functional입니다(`docs/harness-guide.md` 7.2절).

unit 테스트는 반드시 씁니다. 새 functional 테스트는 use case 전체를 시험할 필요가 있을 때만 만들고, 기존 functional 테스트는 동작이 바뀌면 함께 고칩니다.

시나리오 태그로 테스트 종류와 위치를 정합니다.

| 태그 | 테스트 | 상세 |
| --- | --- | --- |
| `@unit` | C# 단위 / 네이티브 단위 | `references/bdd-csharp.md`, `references/bdd-native.md` |
| `@feature` | C# `Features/<Feature>Feature.cs` / 네이티브 `<feature>Scenarios.cpp` | 같은 문서의 "feature 테스트" 절 |
| `@contract` | 양쪽 테스트가 `contracts/`의 같은 fixture를 쓰고 읽음 | 두 문서의 "계약" 절, `cross-boundary-contracts` Skill |
| `@integration` | C# `Purplex.Agent.Integration.Tests/<시스템>/` / 네이티브 `purplex-<모듈>/tests/integration/` | 두 문서의 "등급 테스트" 절 |
| `@functional` | C# `Purplex.Agent.Functional.Tests/UseCases/` | `references/bdd-csharp.md`의 "등급 테스트" 절 |
| `@manual` | `docs/e2e-test-scenario.md`에 같은 ID의 항목(절차·기대 결과) 초안. 실행은 사람 | — |

- 모든 테스트에 시나리오 ID를 붙입니다: C# `[Trait("Scenario", "RPC-014/S-01")]`, C++ 함수 바로 위 `// Scenario: RPC-014/S-01`.
- 테스트를 **실행해서** 실패를 확인합니다. 올바른 red: 단언 실패, 또는 "새 멤버가 없다"는 컴파일 오류뿐. 준비 코드 결함으로 인한 실패는 테스트를 먼저 고칩니다. 처음부터 통과하면 테스트가 약한 것입니다.

```powershell
dotnet test purplex-agent\tests\<Project> --filter "FullyQualifiedName~<TestClassOrName>"
dotnet test purplex-agent\tests\<Project> --filter "Scenario=LDAP-014/S-01"
```

```powershell
# 네이티브: CMake 로 구성·빌드하고 ctest 로 실행합니다(vcvars 불필요).
cmake --preset msvc-x64
cmake --build --preset release --target <모듈>-tests
ctest --preset release -R <모듈>-tests --output-on-failure
```

## 2. Green: 통과시키는 최소 구현

- 테스트를 통과시키는 가장 단순한 코드. 이 단계에서 일반화하지 않습니다.
- **테스트 파일을 고치지 않습니다.** 기대값이 틀렸다고 판단되면 멈추고 사용자에게 확인합니다(= 스펙 변경).
- 대상 테스트 프로젝트 전체를 실행해 다른 테스트가 깨지지 않았는지 봅니다.

## 3. Refactor

- 4원칙으로 정리합니다(`design-principles` Skill). 판정·정규화는 I/O에서 분리, 새 로직은 새 파일/타입.
- 네이티브 hook 경로라면 예외 경계(`fault_barrier`), 논블로킹, 상한 있는 큐를 다시 봅니다.
- 테스트 기대값은 바뀌지 않아야 합니다. 정리 후 테스트를 다시 실행합니다.

## 4. 게이트와 마무리

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-gates.ps1
```

- 구조 제한·아키텍처·네이티브 설계·스펙 추적·영향 테스트가 한 번에 돕니다. 실패는 담당과 함께 나옵니다.
- 설정 키, 파이프 필드, 판정 규칙이 바뀌었다면 기준 문서와 반대편 언어 코드를 같은 변경에서 갱신했는지 확인합니다.
- 보고: 시나리오 ID별 테스트 이름, red→green 증거, 변경 파일, 게이트 결과, 남은 `@manual` 항목과 자동 테스트가 없는 hook 변경.
- 응답을 마치면 Stop hook이 같은 게이트(영향 영역)를 한 번 더 실행합니다.

## 하지 않는 것

`Skip` 추가, 단언 삭제·완화, 테스트 삭제, 기대값을 구현에 맞추기, baseline·`KnownDebt` 늘리기, 스펙에 없는 동시성 테스트 만들기.
