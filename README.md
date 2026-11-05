# Purplex Agent

도메인 컨트롤러에서 LDAP·RPC를 보호하는 에이전트입니다. 요구사항은 [docs/purplex-agent-prd.md](docs/purplex-agent-prd.md).

- 에이전트 `purplex-agent`는 C#(.NET 8), 네이티브 `purplex-rules`·`purplex-hostkit`·`purplex-ldap`·`purplex-rpc`는 C++입니다.
- **Visual Studio IDE 없이 VS Code로 개발**합니다. C++는 CMake + MSVC(v145), C#은 .NET 8.
- 기존 제품을 거꾸로 분석해 **새로 구현**하며, 이름·구조가 기존 소스와 닮아서는 안 됩니다(clean-room, [AGENTS.md](AGENTS.md)).

## 빠른 시작

```bash
# 네이티브 (C++)
cmake --preset msvc-x64
cmake --build --preset release
ctest --preset release --output-on-failure

# 에이전트 (C#)
dotnet build purplex-agent/Purplex.Agent.sln
dotnet test purplex-agent/Purplex.Agent.sln

# 품질 게이트
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1
```

## 개발 규칙

- 작업 순서: 스펙(SDD) → 시나리오(BDD) → 테스트(TDD) → 구현 → 게이트 → 리뷰. 각 feature는 **테스트를 먼저** 만듭니다.
- 빌드·구조·경계 계약·clean-room 규칙: [AGENTS.md](AGENTS.md)
- 하네스 전체 설명: [docs/harness-guide.md](docs/harness-guide.md)
- 용어집: [docs/glossary.md](docs/glossary.md), 문서 작성 기준: [docs/dev/writing-guide.md](docs/dev/writing-guide.md)
- C# 규칙: [purplex-agent/AGENTS.md](purplex-agent/AGENTS.md), C++ 규칙: [docs/dev/native-rules.md](docs/dev/native-rules.md)

## 저장소 구성

| 폴더 | 내용 |
| --- | --- |
| `purplex-agent/` | C# 에이전트 서비스(`purplex-agent.exe`) |
| `purplex-rules/` | 규칙 JSON 해석·검증·정규화(`purplex-rules.dll`) |
| `purplex-hostkit/` | LDAP·RPC 공용 네이티브 코어 |
| `purplex-ldap/` | LSASS 안 LDAP 보호(`purplex-ldap.dll`) |
| `purplex-rpc/` | RPC 프로세스 안 RPC 보호(`purplex-rpc.dll`) |
| `install/` | WiX MSI 패키지 |
| `contracts/` | C#↔C++ 경계 형식 예시 |
| `tools/` | 품질 게이트와 검사 스크립트 |
| `docs/` | PRD, 하네스 가이드, 설계·운영 문서 |
