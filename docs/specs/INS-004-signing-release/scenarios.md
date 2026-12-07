# INS-004 시나리오

이 문서는 `spec.md`의 동작을 Given(준비), When(행동), Then(결과) 형식의 예로 적습니다. 테스트는 이 시나리오를 코드로 옮긴 것입니다.

표기 약속은 다음과 같습니다(`docs/harness-guide.md` 6장, `.claude/skills/tdd/references/`).

- 시나리오마다 첫 줄에 태그를 답니다. 태그는 ID 하나, 검증 수준 하나(`@unit` / `@manual`), 언어(`@powershell`)입니다.
- When은 하나만 씁니다. Then에는 확인할 수 있는 결과만 씁니다.
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳이고, 괄호 안은 준비 방법입니다.
- PowerShell 테스트에는 `# Scenario: INS-004/S-NN <시나리오 설명>`을 붙입니다.
- `@unit`은 진짜 signtool, 진짜 인증서, 네트워크, cmake·dotnet·WiX 빌드, 실제 git 태그를 쓰지 않습니다. `install/build.ps1`을 점(.)으로 불러와 함수를 대체하거나(spec.md 4.4절), 임시 폴더의 가짜 signtool과 `-DryRun`을 씁니다. 개발 PC에 인증서를 만들거나 넣지 않습니다.
- `@manual`은 사람이 시험합니다. 승인과 같은 변경에서 `docs/e2e-test-scenario.md`에 같은 ID 행을 둡니다. S-27~S-29는 개발 PC(설치·인증서 없음), S-30·S-32는 서명 PC(사람이 준비한 인증서), S-33~S-36은 테스트 VM(도메인 컨트롤러, 설치 전 스냅샷)에서 실행합니다.
- `Scenario Outline`은 `Examples` 표의 행마다 한 번씩 실행하는 시나리오입니다. `<이름>`처럼 꺾쇠로 쓴 말은 표의 같은 이름 칸 값으로 바뀝니다.

| 수준 | 수 | 시나리오 | 위치 |
| --- | --- | --- | --- |
| `@unit @powershell` | 28 | S-01~S-26, S-37, S-38 | `tools/tests/Test-InstallBuild.ps1` |
| `@unit @powershell` | 1 | S-31 | `tools/tests/Test-RunGates.ps1` |
| `@manual @powershell`(개발 PC, 설치·인증서 없음) | 3 | S-27~S-29 | `docs/e2e-test-scenario.md` |
| `@manual @powershell`(서명 PC) | 2 | S-30, S-32 | `docs/e2e-test-scenario.md` |
| `@manual @powershell`(테스트 VM) | 4 | S-33~S-36 | `docs/e2e-test-scenario.md` |
| 합계 | 38 | | |

## 공통 준비

- **지문 T**: `0123456789abcdef0123456789abcdef01234567`(소문자 40자). signtool에 넘어갈 때는 `0123456789ABCDEF0123456789ABCDEF01234567`입니다.
- **주소 U**: `http://timestamp.example.com`. 실제로 접속하지 않습니다.
- **비밀번호 P**: `pw-INS004-secret`. 출력 검사는 이 글자가 어디에도 없는지 봅니다.
- **임시 PFX**: 테스트 임시 폴더의 빈 파일 `sign.pfx`입니다. 진짜 인증서가 아니며 서명 설정 판정은 파일이 있는지만 봅니다.
- **가짜 signtool**: 임시 폴더의 `signtool.cmd`입니다. 받은 인수를 한 줄에 하나씩 기록 파일에 덧붙이고, 받은 인수를 모두 한 줄로 화면에 출력한 뒤, 시나리오가 정한 종료 코드로 끝납니다.
- **가짜 경로**: `Get-BuildPaths`를 대체해 `RepoRoot`, `Publish`, `Msi`를 임시 폴더로 바꿉니다. `Publish`에는 `purplex-agent.exe`, `purplex-ldap.dll`, `purplex-rpc.dll`, `purplex-rules.dll`, `symsrv.dll`, `dbghelp.dll`, `appsettings.json`을 아무 내용으로 둡니다. `Msi`의 파일 이름은 INS-001 시험과 같은 `PurplexAgent-9.8.7.msi`입니다.
- **호출 기록**: `Invoke-Tool`을 대체한 경우, 호출마다 (FilePath, Arguments)를 순서대로 기록하고 시나리오가 정한 종료 코드를 돌려줍니다.
- **git 대체**: git 실행 함수는 시나리오가 따로 정하지 않으면 "태그 없음, HEAD는 커밋 B"를 돌려주고 호출 수를 셉니다.
- **진입 함수 호출**: "build.ps1을 같은 프로세스에서 인수와 함께 부른다"는, 점(.)으로 불러온 `build.ps1`의 진입 함수(지금의 `Invoke-Build`)를 명령줄과 같은 인수로 부른다는 뜻입니다. 자식 프로세스가 아니므로 git·버전 읽기 대체가 적용됩니다.
- **환경 변수 정리**: 각 시나리오는 끝날 때 `PURPLEX_SIGN_PFX_PASSWORD`를 원래 상태로 돌립니다.

## 1. 서명 인수 판정

이 절은 서명 설정 판정 함수가 인수 조합과 값의 형식을 검사하는지 확인합니다. 근거는 BR-5~BR-8입니다.

```gherkin
Feature: 출시 담당은 잘못 준 서명 인수를 빌드가 시작하기 전에 알게 된다

  # 위치: tools/tests/Test-InstallBuild.ps1 (판정 함수 직접 호출, 임시 PFX)
  @INS-004/S-01 @unit @powershell
  Scenario Outline: 인수 조합으로 서명 설정이 정해진다
    Given 지문 "<thumb>", PFX "<pfx>", 주소 "<url>", signtool 경로 "<tool>"
    When 서명 설정을 판정한다
    Then 결과는 "<result>"다
    Examples:
      | thumb | pfx      | url | tool      | result                                                                    |
      |       |          |     |           | 서명 안 함                                                                |
      | T     |          | U   |           | 지문으로 서명(지문 0123456789ABCDEF0123456789ABCDEF01234567, 주소 U)      |
      | T     |          | U   | 가짜 경로 | 지문으로 서명(signtool 경로는 가짜 경로)                                  |
      |       | 임시 PFX | U   |           | PFX로 서명(PFX는 임시 PFX의 전체 경로, 주소 U)                            |
      | T     | 임시 PFX | U   |           | 오류 "서명 인수 오류: -SignThumbprint와 -SignPfx는 함께 쓸 수 없습니다"   |
      |       |          | U   |           | 오류 "서명 인수 오류: 인증서가 없습니다 (-SignThumbprint 또는 -SignPfx)"  |
      |       |          |     | 가짜 경로 | 오류 "서명 인수 오류: 인증서가 없습니다 (-SignThumbprint 또는 -SignPfx)"  |
      | T     |          |     |           | 오류 "서명 인수 오류: 타임스탬프 주소가 없습니다 (-TimestampUrl)"         |
      |       | 임시 PFX |     |           | 오류 "서명 인수 오류: 타임스탬프 주소가 없습니다 (-TimestampUrl)"         |

  # 위치: tools/tests/Test-InstallBuild.ps1 (판정 함수 직접 호출)
  @INS-004/S-02 @unit @powershell
  Scenario Outline: 인증서 지문은 16진수 40자만 받는다
    Given 주소 U와 지문 "<thumb>"
    When 서명 설정을 판정한다
    Then 결과는 "<result>"다
    And 오류 문구에 지문 글자가 들어 있지 않다
    Examples:
      | thumb                                                       | result                                                                          |
      | 0123456789abcdef0123456789abcdef01234567                    | 지문으로 서명, 지문 0123456789ABCDEF0123456789ABCDEF01234567                     |
      | 0123456789ABCDEF0123456789ABCDEF01234567                    | 지문으로 서명, 지문 0123456789ABCDEF0123456789ABCDEF01234567                     |
      | 0123456789abcdef0123456789abcdef0123456                     | 오류 "서명 인수 오류: 인증서 지문은 16진수 40자여야 합니다 (받은 글자 수 39)"    |
      | 0123456789abcdef0123456789abcdef012345678                   | 오류 "서명 인수 오류: 인증서 지문은 16진수 40자여야 합니다 (받은 글자 수 41)"    |
      | U+200E 한 글자 + 0123456789abcdef0123456789abcdef01234567   | 오류 "서명 인수 오류: 인증서 지문은 16진수 40자여야 합니다 (받은 글자 수 41)"    |
      | 01 23 45 67 89 ab cd ef 01 23 45 67 89 ab cd ef 01 23 45 67 | 오류 "서명 인수 오류: 인증서 지문은 16진수 40자여야 합니다 (받은 글자 수 59)"    |
      | G123456789abcdef0123456789abcdef01234567                    | 오류 "서명 인수 오류: 인증서 지문은 16진수 40자여야 합니다 (받은 글자 수 40)"    |

  # 위치: tools/tests/Test-InstallBuild.ps1 (판정 함수 직접 호출)
  @INS-004/S-03 @unit @powershell
  Scenario Outline: 타임스탬프 주소는 http 또는 https 절대 주소만 받는다
    Given 지문 T와 주소 "<url>"
    When 서명 설정을 판정한다
    Then 결과는 "<result>"다
    Examples:
      | url                                   | result                                                                                                                      |
      | http://timestamp.example.com          | 지문으로 서명, 주소 http://timestamp.example.com                                                                             |
      | https://timestamp.example.com/rfc3161 | 지문으로 서명, 주소 https://timestamp.example.com/rfc3161                                                                    |
      | ftp://timestamp.example.com           | 오류 "서명 인수 오류: 타임스탬프 주소는 http:// 또는 https://로 시작하는 절대 주소여야 합니다: ftp://timestamp.example.com" |
      | timestamp.example.com                 | 오류 "서명 인수 오류: 타임스탬프 주소는 http:// 또는 https://로 시작하는 절대 주소여야 합니다: timestamp.example.com"       |
      | https://                              | 오류 "서명 인수 오류: 타임스탬프 주소는 http:// 또는 https://로 시작하는 절대 주소여야 합니다: https://"                    |

  # 위치: tools/tests/Test-InstallBuild.ps1 (판정 함수 직접 호출, 임시 폴더를 현재 폴더로)
  @INS-004/S-04 @unit @powershell
  Scenario Outline: PFX 파일이 없으면 오류이고 상대 경로는 전체 경로로 바뀐다
    Given 임시 폴더를 현재 폴더로 두고, 주소 U, 임시 폴더에 sign.pfx가 있다
    When PFX "<pfx>"로 서명 설정을 판정한다
    Then 결과는 "<result>"다
    Examples:
      | pfx         | result                                                                  |
      | missing.pfx | 오류 "서명 인수 오류: PFX 파일이 없습니다: <임시 폴더>\missing.pfx"     |
      | sign.pfx    | PFX로 서명, PFX 경로 "<임시 폴더>\sign.pfx"                             |

  # 위치: tools/tests/Test-InstallBuild.ps1 (자식 PowerShell로 build.ps1 실행, 실제 빌드 없음)
  @INS-004/S-05 @unit @powershell
  Scenario: 서명 인수 오류면 어떤 단계도 시작하지 않고 종료 코드 2로 끝난다
    Given install\publish의 파일 목록과 시각을 기록했다
    When 자식 프로세스로 build.ps1 -SignThumbprint T -SignPfx <임시 PFX> -TimestampUrl U를 실행한다
    Then 종료 코드는 2다
    And 출력에 "서명 인수 오류: -SignThumbprint와 -SignPfx는 함께 쓸 수 없습니다" 줄이 하나 있다
    And 출력에 "[1/8]"이 없다
    And install\publish의 파일 목록과 시각이 그대로다

  # 위치: tools/tests/Test-InstallBuild.ps1 (빌드 준비 함수 직접 호출)
  @INS-004/S-37 @unit @powershell
  Scenario Outline: signtool에 넘길 수 없는 PFX 비밀번호는 빌드 전에 거부한다
    Given 서명 설정 "PFX로 서명(임시 PFX, 주소 U)"과 이 프로세스의 PURPLEX_SIGN_PFX_PASSWORD "<password>"
    When 빌드 준비를 한다
    Then 결과는 "<result>"다
    And 오류 문구에 비밀번호 글자가 들어 있지 않다
    And 이 프로세스의 PURPLEX_SIGN_PFX_PASSWORD는 없다
    Examples:
      | password    | result                  |
      | q"uote      | 서명 인수 오류(BR-47)   |
      | pass word\  | 서명 인수 오류(BR-47)   |
      | pass word   | 준비 성공               |
      | password\   | 준비 성공               |
```

## 2. signtool 찾기

이 절은 signtool을 정해진 순서로 찾는지 확인합니다. 근거는 BR-12~BR-14입니다.

```gherkin
Feature: 빌드는 서명 PC에 설치된 signtool을 스스로 찾는다

  # 위치: tools/tests/Test-InstallBuild.ps1 (후보 고르기 함수 직접 호출, 임시 폴더의 가짜 Windows Kits)
  @INS-004/S-06 @unit @powershell
  Scenario Outline: signtool은 지정 경로, PATH, 가장 높은 Windows Kits 순서로 찾는다
    Given 지정 경로 "<given>", PATH의 signtool "<onPath>", Windows Kits bin 폴더 아래의 파일 "<kits>"
    When signtool을 찾는다
    Then 결과는 "<result>"다
    Examples:
      | given          | onPath | kits                                                        | result                                                              |
      | 있는 가짜 파일 | 있음   | 10.0.26100.0\x64\signtool.exe                               | 지정한 가짜 파일                                                    |
      | 없는 파일 X    | 있음   | 10.0.26100.0\x64\signtool.exe                               | 오류 "signtool을 찾을 수 없습니다: X"                               |
      |                | 있음   | 10.0.26100.0\x64\signtool.exe                               | PATH의 signtool                                                     |
      |                | 없음   | 10.0.9600.0\x64\signtool.exe, 10.0.26100.0\x64\signtool.exe | 10.0.26100.0\x64\signtool.exe                                       |
      |                | 없음   | 10.0.9600.0\x64\signtool.exe, 10.0.26100.0\x86\signtool.exe | 10.0.9600.0\x64\signtool.exe                                        |
      |                | 없음   | 10.0.26100.0\x86\signtool.exe, tools\x64\signtool.exe       | 오류 "signtool을 찾을 수 없습니다 (PATH와 Windows Kits 모두 실패)" |
      |                | 없음   | (폴더 없음)                                                 | 오류 "signtool을 찾을 수 없습니다 (PATH와 Windows Kits 모두 실패)" |
```

## 3. signtool 명령

이 절은 서명과 확인 명령의 인수 배열이 spec.md 4.2절 그대로인지 확인합니다. 근거는 BR-7, BR-9, BR-10, 4.2절입니다.

```gherkin
Feature: signtool에는 PRD가 정한 모양의 명령만 넘어간다

  # 위치: tools/tests/Test-InstallBuild.ps1 (명령 만들기 함수 직접 호출)
  @INS-004/S-07 @unit @powershell
  Scenario: 지문으로 서명하는 명령과 확인 명령
    Given 서명 설정 "지문으로 서명(지문 T, 주소 U)"과 대상 C:\x\purplex-ldap.dll
    When 서명 명령과 확인 명령을 만든다
    Then 서명 명령 배열은 sign, /fd, SHA256, /tr, http://timestamp.example.com, /td, SHA256, /sha1, 0123456789ABCDEF0123456789ABCDEF01234567, C:\x\purplex-ldap.dll이다
    And 확인 명령 배열은 verify, /pa, C:\x\purplex-ldap.dll이다
    And 서명 명령 배열에 /f, /p가 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (명령 만들기 함수 직접 호출)
  @INS-004/S-08 @unit @powershell
  Scenario Outline: PFX로 서명하는 명령은 비밀번호가 있을 때만 /p를 넣는다
    Given 서명 설정 "PFX로 서명(PFX C:\k\sign.pfx, 주소 U)"과 비밀번호 "<password>", 대상 C:\x\purplex-rpc.dll
    When 서명 명령을 만든다
    Then 배열은 "<arguments>"다
    Examples:
      | password         | arguments                                                                                             |
      | pw-INS004-secret | sign, /fd, SHA256, /tr, U, /td, SHA256, /f, C:\k\sign.pfx, /p, pw-INS004-secret, C:\x\purplex-rpc.dll |
      | (빈 값)          | sign, /fd, SHA256, /tr, U, /td, SHA256, /f, C:\k\sign.pfx, C:\x\purplex-rpc.dll                       |
```

## 4. 비밀번호 지키기

이 절은 비밀번호가 인수로 들어오지 않고, 자식 프로세스에 물려지지 않으며, 출력에서 가려지는지 확인합니다. 근거는 BR-2, BR-9~BR-11, 4.2절입니다.

```gherkin
Feature: PFX 비밀번호는 signtool 말고는 어디에도 보이지 않는다

  # 위치: tools/tests/Test-InstallBuild.ps1 (가리기 함수 직접 호출)
  @INS-004/S-09 @unit @powershell
  Scenario Outline: 출력 줄의 비밀번호 글자는 모두 ***로 바뀐다
    Given 비밀번호 "<secret>"
    When 줄 "<line>"을 가린다
    Then 결과는 "<masked>"다
    Examples:
      | secret           | line                                      | masked                                    |
      | pw-INS004-secret | /p pw-INS004-secret x pw-INS004-secret    | /p *** x ***                              |
      | pw-INS004-secret | Successfully signed: C:\x\purplex-rpc.dll | Successfully signed: C:\x\purplex-rpc.dll |
      | (빈 값)          | /p pw-INS004-secret                       | /p pw-INS004-secret                       |
      | a.b              | a.b axb                                   | *** axb                                   |

  # 위치: tools/tests/Test-InstallBuild.ps1 (build.ps1 매개변수 목록 읽기, 빌드 준비 함수 호출)
  @INS-004/S-10 @unit @powershell
  Scenario Outline: 비밀번호는 인수로 받지 않고 빌드 전에 프로세스 환경에서 지운다
    Given 이 프로세스의 PURPLEX_SIGN_PFX_PASSWORD가 P다
    When 서명 설정 "<mode>"로 빌드 준비를 한다
    Then build.ps1의 매개변수는 DryRun, SignThumbprint, SignPfx, TimestampUrl, SignToolPath 다섯뿐이고 이름에 Password가 든 것이 없다
    And 준비가 끝난 뒤 이 프로세스의 PURPLEX_SIGN_PFX_PASSWORD는 없다
    And 준비 결과가 들고 있는 비밀번호는 "<held>"다
    Examples:
      | mode          | held             |
      | PFX로 서명    | pw-INS004-secret |
      | 지문으로 서명 | (빈 값)          |
      | 서명 안 함    | (빈 값)          |

  # 위치: tools/tests/Test-InstallBuild.ps1 (진짜 Invoke-Tool + 가짜 signtool, 가짜 경로)
  @INS-004/S-11 @unit @powershell
  Scenario: signtool 출력에 비밀번호가 나와도 화면에는 ***로 보인다
    Given 받은 인수를 그대로 출력하고 0으로 끝나는 가짜 signtool과 서명 설정 "PFX로 서명(임시 PFX, 주소 U)", 비밀번호 P
    When 6단계를 실행하고 호스트 출력과 경고를 모두 모은다
    Then 모은 출력 어디에도 "pw-INS004-secret"가 없다
    And 모은 출력에 "/p ***"가 4번 있다
    And 가짜 signtool의 기록 파일에는 /p 다음 인수가 pw-INS004-secret인 sign 호출이 4번 있다

  # 위치: tools/tests/Test-InstallBuild.ps1 (자식 PowerShell 또는 빌드 함수 호출, 가짜 단계)
  @INS-004/S-38 @unit @powershell
  Scenario Outline: 예외와 단계 실패 문구의 비밀번호도 ***로 보인다
    Given 서명 설정 "PFX로 서명(임시 PFX, 주소 U)", 비밀번호 P, 글자 "pw-INS004-secret"가 든 예외를 던지는 "<where>"
    When 빌드를 실행하고 호스트 출력, 경고, 오류를 모두 모은다
    Then 모은 출력 어디에도 "pw-INS004-secret"가 없다
    And 모은 출력에 "***"가 있다
    And 빌드의 종료 코드는 1이다
    Examples:
      | where         |
      | 빌드 단계     |
      | MSI 서명 단계 |
```

## 5. 6단계 코드 서명

이 절은 6단계가 우리 파일 4개만 정해진 순서로 서명·확인하고, 실패하면 멈추는지 확인합니다. 근거는 BR-15~BR-21입니다.

```gherkin
Feature: 출시 담당은 우리가 만든 파일 4개만 서명되고 하나라도 실패하면 MSI가 나오지 않는다는 것을 믿을 수 있다

  # 위치: tools/tests/Test-InstallBuild.ps1 (Invoke-Tool 대체, 가짜 경로)
  @INS-004/S-12 @unit @powershell
  Scenario: 지문으로 서명하면 파일 4개를 서명하고 바로 확인한다
    Given 서명 설정 "지문으로 서명(지문 T, 주소 U)"과 signtool 경로 S, 모든 호출이 0을 돌려준다
    When 6단계를 실행한다
    Then 단계 종료 코드는 0이다
    And 호출은 8번이고 FilePath는 모두 S다
    And 호출의 (첫 인수, 마지막 인수)는 차례로 (sign, purplex-agent.exe), (verify, purplex-agent.exe), (sign, purplex-ldap.dll), (verify, purplex-ldap.dll), (sign, purplex-rpc.dll), (verify, purplex-rpc.dll), (sign, purplex-rules.dll), (verify, purplex-rules.dll)의 Publish 전체 경로다
    And 어떤 호출의 인수에도 symsrv.dll, dbghelp.dll, appsettings.json이 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (Invoke-Tool 대체, 진입 함수 호출, 1~5·7단계 대체)
  @INS-004/S-13 @unit @powershell
  Scenario: 두 번째 파일 서명이 실패하면 남은 파일과 MSI 단계를 하지 않는다
    Given 서명 설정 "지문으로 서명"이고, purplex-ldap.dll의 sign 호출만 1을 돌려준다
    When build.ps1을 같은 프로세스에서 -SignThumbprint T -TimestampUrl U -SignToolPath <가짜 signtool>로 부른다
    Then 종료 코드는 1이다
    And 출력에 "코드 서명 실패: purplex-ldap.dll (종료 코드 1)"과 "단계 실패: 코드 서명 (종료 코드 1)"이 있다
    And signtool 호출은 3번(sign purplex-agent.exe, verify purplex-agent.exe, sign purplex-ldap.dll)이다
    And 7단계(MSI 생성)는 불리지 않았고 출력에 "[7/8]", "[8/8]", "빌드 완료"가 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (Invoke-Tool 대체, 가짜 경로)
  @INS-004/S-14 @unit @powershell
  Scenario: 서명은 됐는데 확인이 실패하면 단계가 실패한다
    Given 서명 설정 "지문으로 서명"이고, purplex-agent.exe의 verify 호출만 5를 돌려준다
    When 6단계를 실행한다
    Then 단계 종료 코드는 1이다
    And 출력에 "서명 확인 실패: purplex-agent.exe (종료 코드 5)"가 있다
    And signtool 호출은 2번이다

  # 위치: tools/tests/Test-InstallBuild.ps1 (Invoke-Tool 대체, 가짜 경로에서 purplex-rpc.dll을 두지 않음)
  @INS-004/S-15 @unit @powershell
  Scenario: 서명할 파일이 하나라도 없으면 signtool을 부르지 않는다
    Given 서명 설정 "지문으로 서명"이고 Publish에 purplex-rpc.dll이 없다
    When 6단계를 실행한다
    Then 단계 종료 코드는 1이다
    And 출력에 "서명할 파일을 찾을 수 없습니다: <Publish>\purplex-rpc.dll"이 있다
    And signtool 호출은 0번이다
```

## 6. 8단계 MSI 서명과 끝 줄

이 절은 MSI 서명과, 실패했을 때 서명 없는 MSI를 남기지 않는지, 서명 여부에 따른 건너뜀 줄과 끝 줄을 확인합니다. 근거는 BR-22~BR-28입니다.

```gherkin
Feature: 서명을 요청한 빌드는 서명된 MSI만 남긴다

  # 위치: tools/tests/Test-InstallBuild.ps1 (Invoke-Tool 대체, 진입 함수 호출, 1~5단계 대체, 가짜 WiX가 MSI를 씀)
  @INS-004/S-16 @unit @powershell
  Scenario: 서명하는 빌드가 성공하면 MSI도 서명·확인하고 건너뛴 단계가 없다
    Given 모든 signtool 호출이 0을 돌려주고, 7단계가 Msi 경로에 파일을 쓴다
    When build.ps1을 같은 프로세스에서 -SignThumbprint T -TimestampUrl U -SignToolPath <가짜 signtool>로 부른다
    Then 종료 코드는 0이다
    And signtool 호출은 10번이고 마지막 두 호출은 (sign, Msi 전체 경로), (verify, Msi 전체 경로)다
    And 출력에 "건너뜀"과 "서명하지 않은 MSI입니다. 테스트 VM에서만 쓰세요"가 없다
    And 마지막 줄은 "빌드 완료: install/bin/Release/PurplexAgent-9.8.7.msi (건너뛴 단계 0개)"다

  # 위치: tools/tests/Test-InstallBuild.ps1 (Invoke-Tool 대체, 진입 함수 호출, 가짜 WiX가 MSI를 씀)
  @INS-004/S-17 @unit @powershell
  Scenario Outline: MSI 서명이나 확인이 실패하면 MSI를 지우고 실패한다
    Given Msi 경로에 대한 <call> 호출만 3을 돌려주고, 7단계가 Msi 경로에 파일을 쓴다
    When build.ps1을 같은 프로세스에서 -SignThumbprint T -TimestampUrl U -SignToolPath <가짜 signtool>로 부른다
    Then 종료 코드는 1이다
    And 출력에 "<message>", "서명하지 못한 MSI를 지웠습니다: <Msi 전체 경로>", "단계 실패: MSI 서명 (종료 코드 1)"이 이 순서로 있다
    And Msi 경로에 파일이 없다
    And 출력에 "빌드 완료"가 없다
    Examples:
      | call   | message                                                  |
      | sign   | MSI 서명 실패: PurplexAgent-9.8.7.msi (종료 코드 3)      |
      | verify | MSI 서명 확인 실패: PurplexAgent-9.8.7.msi (종료 코드 3) |

  # 위치: tools/tests/Test-InstallBuild.ps1 (Invoke-Tool 대체, 진입 함수 호출, 1~5·7단계 대체)
  @INS-004/S-18 @unit @powershell
  Scenario: 서명 인수가 없으면 두 서명 단계를 건너뛰고 경고를 남긴다
    Given 서명 인수가 하나도 없다
    When build.ps1을 같은 프로세스에서 인수 없이 부른다
    Then 종료 코드는 0이다
    And 출력에 "[6/8] 코드 서명: 건너뜀 (서명 인수 없음)"과 "[8/8] MSI 서명: 건너뜀 (서명 인수 없음)"이 있다
    And signtool 호출과 git 호출은 0번이다
    And 끝에서 둘째 줄은 "서명하지 않은 MSI입니다. 테스트 VM에서만 쓰세요"이고 마지막 줄은 "빌드 완료: install/bin/Release/PurplexAgent-9.8.7.msi (건너뛴 단계 2개)"다

  # 위치: tools/tests/Test-InstallBuild.ps1 (진입 함수 호출, git 대체, 환경 변수 P, 임시 PFX, 가짜 signtool)
  @INS-004/S-19 @unit @powershell
  Scenario: 서명 인수를 준 DryRun은 검사만 하고 서명하지 않으며 비밀번호를 쓰지 않는다
    Given 이 프로세스의 PURPLEX_SIGN_PFX_PASSWORD가 P이고, install\publish의 파일 목록과 시각을 기록했다
    When build.ps1을 같은 프로세스에서 -DryRun -SignPfx <임시 PFX> -TimestampUrl U -SignToolPath <가짜 signtool>로 부르고 모든 출력을 모은다
    Then 종료 코드는 0이다
    And 단계 줄은 차례로 "[1/8] purplex-rules 빌드", "[2/8] purplex-ldap 빌드", "[3/8] purplex-rpc 빌드", "[4/8] 에이전트 게시", "[5/8] 설치 파일 모으기", "[6/8] 코드 서명", "[7/8] MSI 생성", "[8/8] MSI 서명"이다
    And 모은 출력 어디에도 "pw-INS004-secret"가 없다
    And git 호출은 1번이고 가짜 signtool의 기록 파일은 생기지 않았다
    And install\publish의 파일 목록과 시각이 그대로다

  # 위치: tools/tests/Test-InstallBuild.ps1 (자식 PowerShell로 build.ps1 -DryRun)
  @INS-004/S-20 @unit @powershell
  Scenario: 서명 인수 없는 DryRun은 두 서명 단계를 새 사유로 건너뛴다고 알린다
    Given 서명 인수가 하나도 없다
    When 자식 프로세스로 build.ps1 -DryRun을 실행한다
    Then 종료 코드는 0이다
    And 단계 줄의 6번째는 "[6/8] 코드 서명: 건너뜀 (서명 인수 없음)", 8번째는 "[8/8] MSI 서명: 건너뜀 (서명 인수 없음)"이다
    And 출력에 "Phase 8에서 구현"과 "빌드 완료"가 없다
```

## 7. 출시 버전 확인

이 절은 서명하는 빌드가 이미 출시한 버전을 다시 쓰지 않았는지 git 태그로 확인하는지 봅니다. 근거는 BR-29~BR-33입니다. 실패 문구의 조사(는·가·로)는 spec.md BR-30의 글자 그대로입니다.

```gherkin
Feature: 출시 담당은 버전을 올리지 않고 출시본을 만들 수 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (판정 함수 직접 호출)
  @INS-004/S-21 @unit @powershell
  Scenario Outline: 태그 목록과 HEAD로 출시 버전을 판정한다
    Given version.props 값 "<version>", HEAD 커밋 B, 태그 목록 "<tags>"
    When 출시 버전을 판정한다
    Then 결과는 "<result>"다
    Examples:
      | version | tags                                     | result                                                                                                  |
      | 2.0.0   | (없음)                                   | 통과                                                                                                    |
      | 2.0.1   | v2.0.0→A                                 | 통과                                                                                                    |
      | 2.0.0   | v2.0.0→B                                 | 통과                                                                                                    |
      | 2.0.0   | v2.0.0→A                                 | 실패 "출시 버전 확인 실패: 2.0.0는 이미 다른 커밋에서 v2.0.0로 출시했습니다. version.props를 올리세요" |
      | 2.0.9   | v2.0.10→A                                | 실패 "출시 버전 확인 실패: 2.0.9가 이미 출시한 v2.0.10보다 낮습니다"                                    |
      | 2.0.0   | v1.9.0→A, v2.1.0→A, v2.0.5→A             | 실패 "출시 버전 확인 실패: 2.0.0가 이미 출시한 v2.1.0보다 낮습니다"                                     |
      | 2.0.0   | v2.0.0→A, v3.0.0→A                       | 실패 "출시 버전 확인 실패: 2.0.0는 이미 다른 커밋에서 v2.0.0로 출시했습니다. version.props를 올리세요" |
      | 2.0.0   | v2.0→A, release-1→A, v2.0.0-rc1→A, v9→A  | 통과                                                                                                    |

  # 위치: tools/tests/Test-InstallBuild.ps1 (git 실행 함수 대체, 진입 함수 호출, 1~8단계 대체)
  @INS-004/S-22 @unit @powershell
  Scenario Outline: git은 서명하는 빌드에서만 부르고 읽지 못하면 멈춘다
    Given version.props 값이 9.8.7이고, git 실행 함수가 "<git>"을 돌려준다
    When build.ps1을 같은 프로세스에서 "<arguments>"로 부른다
    Then 종료 코드는 <code>이다
    And git 실행 함수 호출은 <calls>번이다
    And 출력에 "<line>"이 있고, "[1/8]" 줄은 "<step1>"
    Examples:
      | arguments                                       | git                               | code | calls | line                                                                                                    | step1 |
      | (인수 없음)                                     | (부르면 실패)                     | 0    | 0     | 빌드 완료                                                                                               | 있다  |
      | -SignThumbprint T -TimestampUrl U -SignToolPath 가짜 | 태그 없음, HEAD B            | 0    | 1     | 빌드 완료                                                                                               | 있다  |
      | -SignThumbprint T -TimestampUrl U -SignToolPath 가짜 | 실패, 이유 "not a git repository" | 1 | 1  | 출시 버전 확인 실패: git 태그를 읽을 수 없습니다 (not a git repository)                                 | 없다  |
      | -SignThumbprint T -TimestampUrl U -SignToolPath 가짜 | v9.8.7→A, HEAD B             | 1    | 1     | 출시 버전 확인 실패: 9.8.7는 이미 다른 커밋에서 v9.8.7로 출시했습니다. version.props를 올리세요         | 없다  |
```

## 8. 버전 값과 버전 검사

이 절은 버전 값의 범위, 5단계의 파일 버전 검사, 빌드 정의에 버전 숫자가 없는지를 확인합니다. 근거는 BR-35~BR-45입니다.

```gherkin
Feature: 설치되는 우리 파일 4개는 모두 version.props의 버전을 단다

  # 위치: tools/tests/Test-InstallBuild.ps1 (Get-ProductVersion, 임시 version 파일)
  @INS-004/S-23 @unit @powershell
  Scenario Outline: 버전 값은 Windows Installer 범위 안이어야 한다
    Given PurplexVersion이 "<value>"인 임시 version 파일
    When Get-ProductVersion으로 읽는다
    Then 결과는 "<result>"다
    Examples:
      | value         | result                                                 |
      | 255.255.65535 | 255.255.65535                                          |
      | 0.0.0         | 0.0.0                                                  |
      | 256.0.0       | 예외 "버전 값이 올바르지 않습니다: 256.0.0"으로 시작   |
      | 1.256.0       | 예외 "버전 값이 올바르지 않습니다: 1.256.0"으로 시작   |
      | 1.0.65536     | 예외 "버전 값이 올바르지 않습니다: 1.0.65536"으로 시작 |

  # 위치: tools/tests/Test-InstallBuild.ps1 (버전 판정 함수 직접 호출, 기대 버전 2.0.0)
  @INS-004/S-24 @unit @powershell
  Scenario Outline: 파일 하나의 버전이 기대 버전과 맞는지 판정한다
    Given 파일 이름 "purplex-rpc.dll", 숫자 파일 버전 "<numbers>", 제품 버전 "<product>"
    When 기대 버전 2.0.0으로 판정한다
    Then 결과는 "<result>"다
    Examples:
      | numbers | product       | result                                                                                                  |
      | 2.0.0.0 | 2.0.0         | 통과                                                                                                    |
      | 2.0.0.0 | 2.0.0.0       | 통과                                                                                                    |
      | 2.0.0.0 | 2.0.0+abf8cd0 | 통과                                                                                                    |
      | 0.0.0.0 | (빈 값)       | 실패 "버전 검사 실패: purplex-rpc.dll의 버전은 0.0.0.0/이고 기대 값은 2.0.0.0/2.0.0입니다"              |
      | 2.0.1.0 | 2.0.1         | 실패 "버전 검사 실패: purplex-rpc.dll의 버전은 2.0.1.0/2.0.1이고 기대 값은 2.0.0.0/2.0.0입니다"         |
      | 2.0.0.1 | 2.0.0         | 실패 "버전 검사 실패: purplex-rpc.dll의 버전은 2.0.0.1/2.0.0이고 기대 값은 2.0.0.0/2.0.0입니다"         |
      | 2.0.0.0 | 2.0.00        | 실패 "버전 검사 실패: purplex-rpc.dll의 버전은 2.0.0.0/2.0.00이고 기대 값은 2.0.0.0/2.0.0입니다"        |
      | 2.0.0.0 | 2.0.0-beta    | 실패 "버전 검사 실패: purplex-rpc.dll의 버전은 2.0.0.0/2.0.0-beta이고 기대 값은 2.0.0.0/2.0.0입니다"    |

  # 위치: tools/tests/Test-InstallBuild.ps1 (5단계 원본 실행, New-CollectLayout 가짜 저장소, 버전 읽기 함수 대체)
  @INS-004/S-25 @unit @powershell
  Scenario Outline: 5단계는 우리 파일 4개의 버전을 차례로 검사하고 처음 틀린 파일에서 실패한다
    Given 가짜 저장소와 기대 버전 9.8.7, 버전 읽기 함수가 "<wrong>"에만 0.0.0.0과 빈 제품 버전을, 나머지에는 9.8.7.0과 9.8.7을 돌려준다
    When 5단계를 실행한다
    Then 단계 종료 코드는 <code>이다
    And 버전 읽기 함수가 읽은 파일 이름은 차례로 "<read>"다
    And 출력의 버전 검사 실패 줄은 "<line>"이다
    Examples:
      | wrong            | code | read                                                                    | line                                                                                 |
      | (없음)           | 0    | purplex-agent.exe, purplex-ldap.dll, purplex-rpc.dll, purplex-rules.dll | (없음)                                                                               |
      | purplex-ldap.dll | 1    | purplex-agent.exe, purplex-ldap.dll                                     | 버전 검사 실패: purplex-ldap.dll의 버전은 0.0.0.0/이고 기대 값은 9.8.7.0/9.8.7입니다 |
      | symsrv.dll       | 0    | purplex-agent.exe, purplex-ldap.dll, purplex-rpc.dll, purplex-rules.dll | (없음)                                                                               |

  # 위치: tools/tests/Test-InstallBuild.ps1 (파일 읽기만, 빌드 없음)
  @INS-004/S-26 @unit @powershell
  Scenario: 네이티브 빌드 정의는 version.props를 읽고 버전 숫자를 적지 않는다
    Given 최상위 CMakeLists.txt와 purplex-rules·purplex-ldap·purplex-rpc의 CMakeLists.txt
    When 파일 내용과 저장소의 파일 목록을 읽는다
    Then 최상위 CMakeLists.txt에 "version.props"와 "CMAKE_CONFIGURE_DEPENDS"가 있다
    And 네 파일 어디에도 숫자.숫자.숫자 모양의 글자가 없다
    And 세 모듈 CMakeLists.txt는 각각 자기 DLL 대상(purplex-rules, purplex-ldap, purplex-rpc)에 버전 리소스 함수를 한 번 부르고, 설명 글자는 "Purplex rule engine", "Purplex LDAP protection", "Purplex RPC protection"이다
    And purplex-agent·purplex-rules·purplex-hostkit·purplex-ldap·purplex-rpc·install 아래(build·bin·obj·publish 제외)에 .rc 파일이 없다
```

## 9. 게이트 매핑

이 절은 `version.props`가 바뀌면 게이트가 네이티브 DLL을 다시 빌드하는지 확인합니다. 근거는 spec.md 7장입니다.

```gherkin
Feature: version.props만 바꿔도 게이트가 버전 리소스가 든 DLL 빌드를 확인한다

  # 위치: tools/tests/Test-RunGates.ps1 (AffectedTargets 함수 직접 호출)
  @INS-004/S-31 @unit @powershell
  Scenario: version.props 변경은 설치 빌드 시험, clean-room, 두 hook DLL 빌드를 고른다
    Given 바뀐 파일 목록 "version.props"
    When 영향 대상을 고른다
    Then ScriptChecks에 tools/tests/Test-InstallBuild.ps1이 있다
    And CleanroomFiles에 version.props가 있다
    And NativeBuilds는 purplex-ldap과 purplex-rpc다
    And NativeTests와 CsTests는 비어 있다
```

## 10. 실제 빌드 (개발 PC, 설치·인증서 없음)

이 절은 개발 PC에서 실제 CMake·WiX로 빌드해, 만들어진 파일의 버전을 PowerShell로 읽어 확인합니다. 인증서를 쓰지 않으므로 서명은 건너뜁니다.

```gherkin
Feature: 실제로 만든 파일에 version.props의 버전이 들어간다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 설치 없음)
  @INS-004/S-27 @manual @powershell
  Scenario: 서명 인수 없이 만든 MSI의 우리 파일 4개는 같은 버전을 단다
    Given 구현이 반영된 작업 트리와 version.props 값 V
    When 저장소 밖 폴더에서 전체 경로로 build-msi.cmd를 실행한다
    Then 종료 코드는 0이고 마지막 줄은 "빌드 완료: install/bin/Release/PurplexAgent-V.msi (건너뛴 단계 2개)", 그 앞 줄은 "서명하지 않은 MSI입니다. 테스트 VM에서만 쓰세요"다
    And install\publish의 purplex-rules.dll·purplex-ldap.dll·purplex-rpc.dll에서 (Get-Item <파일>).VersionInfo를 읽으면 FileVersion이 V.0, ProductVersion이 V, CompanyName이 Purplex, ProductName이 Purplex Agent, OriginalFilename이 파일 이름, FileDescription이 spec.md 4.3절 값이다
    And purplex-agent.exe의 VersionInfo 숫자 네 자리가 V의 세 자리와 0이다
    And Get-AuthenticodeSignature로 본 purplex-ldap.dll의 Status는 NotSigned이고 symsrv.dll·dbghelp.dll의 SignerCertificate 주체에 "Microsoft Corporation"이 있다

  # 위치: docs/e2e-test-scenario.md (개발 PC, version.props는 임시로 바꾸고 되돌림, 커밋하지 않음)
  @INS-004/S-28 @manual @powershell
  Scenario: version.props만 바꾸고 다시 빌드해도 DLL 버전이 바뀐다
    Given S-27 뒤의 빌드 폴더(build/msvc-x64)를 그대로 두었다
    When version.props의 값을 V보다 높은 값 V2로 바꾸고 cmake --build --preset release --target purplex-ldap만 실행한다
    Then build\msvc-x64\bin\Release\purplex-ldap.dll과 purplex-rules.dll의 FileVersion이 V2.0이다
    And 시험 뒤 version.props를 원래 값으로 되돌리고 git status에 version.props가 없다

  # 위치: docs/e2e-test-scenario.md (개발 PC, version.props는 임시로 바꾸고 되돌림)
  @INS-004/S-29 @manual @powershell
  Scenario Outline: version.props 값이 틀리면 CMake 구성이 멈춘다
    Given version.props의 PurplexVersion을 "<value>"로 임시로 바꿨다
    When cmake --preset msvc-x64를 실행한다
    Then 종료 코드가 0이 아니고 출력에 "version.props의 PurplexVersion을 읽을 수 없습니다: "가 있다
    And 시험 뒤 version.props를 원래 값으로 되돌린다
    Examples:
      | value   |
      | 2.0     |
      | 256.0.0 |
      | v2.0.0  |
```

## 11. 실제 서명 (서명 PC)

이 절은 출시 담당이 준비한 인증서로 실제 서명 빌드를 하고 결과를 확인합니다. 개발 PC에서는 하지 않습니다.

```gherkin
Feature: 출시 담당은 명령 하나로 서명된 MSI를 얻고 비밀번호는 어디에도 남지 않는다

  # 위치: docs/e2e-test-scenario.md (서명 PC, 사람이 준비한 인증서와 타임스탬프 주소)
  @INS-004/S-30 @manual @powershell
  Scenario Outline: 서명 빌드의 파일 5개는 유효한 서명과 타임스탬프를 가진다
    Given 서명 PC에 <prepare>가 있고, 콘솔 출력을 build-console.txt로 저장하도록 준비했다
    When 저장소 최상위에서 build-msi.cmd <arguments>를 실행한다
    Then 종료 코드는 0이고 마지막 줄은 "빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 0개)"다
    And install\publish의 purplex-agent.exe·purplex-ldap.dll·purplex-rpc.dll·purplex-rules.dll과 install\bin\Release\PurplexAgent-<버전>.msi에서 signtool verify /pa /v가 0으로 끝나고 타임스탬프가 있다고 나온다
    And 같은 5개 파일의 Get-AuthenticodeSignature는 Status Valid이고 TimeStamperCertificate가 비어 있지 않다
    And install\publish의 symsrv.dll·dbghelp.dll의 SHA256 해시가 Windows Kits Debuggers\x64 원본과 같다
    And build-console.txt와 install\publish, install\bin, build, artifacts 아래 모든 파일에서 비밀번호 글자를 찾으면 0건이다
    Examples:
      | prepare                                           | arguments                                         |
      | 현재 사용자 저장소의 코드 서명 인증서(지문 X)      | -SignThumbprint X -TimestampUrl <타임스탬프 주소>  |
      | 비밀번호가 걸린 PFX 파일 K와 환경 변수의 비밀번호  | -SignPfx K -TimestampUrl <타임스탬프 주소>         |

  # 위치: docs/e2e-test-scenario.md (서명 PC, 응답하지 않는 주소)
  @INS-004/S-32 @manual @powershell
  Scenario: 타임스탬프 서버에 닿지 않으면 첫 파일에서 멈추고 MSI가 없다
    Given S-30 첫 행과 같은 인증서가 있고 install\bin\Release에 MSI가 없다
    When build-msi.cmd -SignThumbprint X -TimestampUrl http://127.0.0.1:9/을 실행한다
    Then 종료 코드는 1이다
    And 출력에 "코드 서명 실패: purplex-agent.exe (종료 코드 "로 시작하는 줄과 "단계 실패: 코드 서명 (종료 코드 1)"이 있다
    And install\bin\Release에 PurplexAgent-<버전>.msi가 없다
```

## 12. 테스트 VM 시험

이 절은 사람이 서명된 MSI를 테스트 VM(도메인 컨트롤러, 설치 전 스냅샷)에 설치해 확인합니다. 재부팅 5회 시험은 FR-INSTALL-12의 수용 기준입니다.

```gherkin
Feature: 운영자는 서명된 MSI를 DC에 설치해도 서명이 유효하고 재부팅에도 DC가 안정적이다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, S-30으로 만든 MSI)
  @INS-004/S-33 @manual @powershell
  Scenario: 서명된 MSI로 설치하면 설치된 파일의 서명이 DC에서도 유효하다
    Given S-30으로 만든 서명된 PurplexAgent-<버전>.msi와 INS-002 시험과 같은 설치 속성
    When 관리자 권한으로 msiexec /i PurplexAgent-<버전>.msi /qn /l*v install.log <속성>을 실행한다
    Then 종료 코드는 0 또는 3010이고 VM이 재부팅되지 않는다
    And C:\Program Files\PurpleXAgent의 purplex-agent.exe·purplex-ldap.dll·purplex-rpc.dll·purplex-rules.dll의 Get-AuthenticodeSignature가 Status Valid이고 서명자가 S-30의 인증서다
    And 같은 폴더의 symsrv.dll·dbghelp.dll 서명자는 Microsoft Corporation이다
    And 서비스 PurplexAgent가 RUNNING이고 lsass.exe의 모듈 목록에 C:\Program Files\PurpleXAgent\purplex-ldap.dll이 있다

  # 위치: docs/e2e-test-scenario.md (WDAC를 켠 테스트 VM, 정책은 사람이 준비)
  @INS-004/S-34 @manual @powershell
  Scenario: WDAC가 서명자 규칙으로 허용하면 우리 DLL이 막히지 않는다
    Given S-30 인증서를 서명자 규칙으로 허용하는 WDAC 정책을 강제 모드로 적용하고 재부팅한 테스트 VM
    When S-33과 같이 PROTECTION_MODE=Both로 설치한다
    Then 서비스가 RUNNING이 된 뒤 lsass.exe에 purplex-ldap.dll이, RPC 대상 프로세스 하나 이상에 purplex-rpc.dll이 있다
    And Microsoft-Windows-CodeIntegrity/Operational 로그에 설치 뒤 C:\Program Files\PurpleXAgent 아래 파일에 대한 이벤트 3033·3077이 없다
    And purplex-agent.exe status의 종료 코드가 0이다

  # 위치: docs/e2e-test-scenario.md (OS마다 설치 전 스냅샷에서 시작한 테스트 VM)
  @INS-004/S-35 @manual @powershell
  Scenario Outline: 설치 뒤 재부팅 5회 동안 LSASS 크래시와 자동 재부팅이 없다
    Given <os> 도메인 컨트롤러에 S-33과 같이 서명된 MSI를 PROTECTION_MODE=Both로 설치하고 시작 시각 T0를 기록했다
    When 관리자가 shutdown /r /t 0으로 재부팅하고, 로그인해 서비스가 RUNNING이 된 뒤 다음 재부팅을 하기를 5번 되풀이한다
    Then 매 부팅 뒤 lsass.exe에 purplex-ldap.dll이 있고 purplex-agent.exe status의 종료 코드가 0이다
    And T0 뒤 Application 로그의 이벤트 1000(응용 프로그램 오류) 가운데 lsass.exe의 것이 없다
    And T0 뒤 System 로그의 이벤트 1074(요청한 재부팅)가 정확히 5개이고, 이벤트 41·6008(예상하지 못한 종료)이 없다
    Examples:
      | os                  |
      | Windows Server 2016 |
      | Windows Server 2019 |
      | Windows Server 2022 |

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 버전만 올린 두 서명 MSI)
  @INS-004/S-36 @manual @powershell
  Scenario: 버전을 올린 서명 MSI로 업그레이드하면 재부팅 뒤 모든 우리 파일이 새 버전이다
    Given S-33과 같이 버전 V로 설치된 VM과, version.props만 V2로 올려 S-30처럼 서명해 만든 MSI(작업 트리에서 임시로 만들고 커밋하지 않음)
    When msiexec /i PurplexAgent-V2.msi /qn을 속성 없이 실행하고, 종료 코드가 3010이면 재부팅한다
    Then 프로그램 목록의 Purplex Agent 버전이 V2이고 항목이 하나다
    And C:\Program Files\PurpleXAgent의 우리 파일 4개의 FileVersion이 V2.0이고 서명이 Status Valid다
    And lsass.exe가 불러온 purplex-ldap.dll 파일의 FileVersion이 V2.0이다
```

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-05 | 초안 작성(36개: unit PowerShell 27, manual 개발 PC 3, manual 서명 PC 2, manual 테스트 VM 4) | spec.md 초안과 같음 |
| 2026-12-07 | S-37(넘길 수 없는 PFX 비밀번호 거부)·S-38(예외·단계 실패 문구 가리기) 추가, 합계 38개 | 코드 리뷰 Major 1·2 |
