# .claude\hooks\guard-rules.ps1 테스트(PreToolUse 가드 판정). 실행:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-GuardRules.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) '.claude\hooks\guard-rules.ps1')

$script:Failed = 0
$script:Passed = 0

function Assert-Decision
{
	param([string]$Tool, [hashtable]$ToolInput, [string]$Expected, [string]$Name)
	$d = Get-GuardDecision @{ ToolName = $Tool; ToolInput = $ToolInput }
	$actual = if ($d) { $d.Decision } else { 'allow' }
	if ($actual -eq $Expected -and ($Expected -eq 'allow' -or $d.Reason -match '^\[harness\]')) { $script:Passed++; return }
	$script:Failed++
	Write-Host "  FAIL: $Name (기대 $Expected, 실제 $actual)" -ForegroundColor Red
}

function Cmd { param([string]$Tool, [string]$Command, [string]$Expected, [string]$Name) Assert-Decision $Tool @{ command = $Command } $Expected $Name }

# ---- 포털 토큰 파일 ----
Cmd 'Bash' 'cat C:/ProgramData/PurpleXAgent/.portal-token' 'deny' 'Bash로 토큰 파일 출력'
Cmd 'PowerShell' 'Get-Content (Join-Path $env:ProgramData ''PurpleXAgent\.portal-token'')' 'deny' 'PowerShell로 토큰 파일 출력'
Assert-Decision 'Read' @{ file_path = 'C:\ProgramData\PurpleXAgent\.portal-token' } 'deny' 'Read 도구로 토큰 파일'
Assert-Decision 'Grep' @{ pattern = '.'; path = 'C:\ProgramData\PurpleXAgent\.portal-token' } 'deny' 'Grep 도구로 토큰 파일'
Cmd 'Bash' 'grep -rn "portal-token" purplex-agent/src' 'allow' '소스에서 파일 이름 검색은 허용'
Assert-Decision 'Read' @{ file_path = 'C:\workspace\x\purplex-agent\src\Purplex.Agent.Infrastructure\TokenVault.cs' } 'allow' '토큰 저장 코드 읽기는 허용'

# ---- 되돌리기 어려운 git ----
Cmd 'Bash' 'git push --force origin release' 'deny' 'git push --force'
Cmd 'Bash' 'git push -f' 'deny' 'git push -f'
Cmd 'PowerShell' 'git -C C:\repo push --force-with-lease' 'deny' 'git -C ... push --force-with-lease'
Cmd 'Bash' 'git push origin release' 'allow' '일반 push는 가드 대상 아님'
Cmd 'Bash' 'git status && git reset --hard HEAD~1' 'deny' '이어진 명령 속 reset --hard'
Cmd 'Bash' 'git reset --soft HEAD~1' 'allow' 'reset --soft'
Cmd 'Bash' 'git clean -fdx' 'deny' 'git clean -f'
Cmd 'Bash' 'git clean -n' 'allow' 'git clean 미리보기'
Cmd 'Bash' "git commit -F - <<'EOF'`nfix: git push --force 금지 문구`nEOF" 'allow' 'heredoc 본문 속 문구는 명령이 아님'
Cmd 'PowerShell' "git commit -m @'`ngit reset --hard 를 쓰지 않는다`n'@" 'allow' 'here-string 본문 속 문구는 명령이 아님'

# ---- 재귀 삭제 ----
Cmd 'Bash' 'rm -rf .' 'deny' 'rm -rf .'
Cmd 'Bash' 'rm -rf /' 'deny' 'rm -rf /'
Cmd 'Bash' 'rm -r -f *' 'deny' 'rm -r -f *'
Cmd 'Bash' 'rm -rf purplex-agent' 'deny' 'rm -rf 최상위 소스 폴더'
Cmd 'Bash' 'rm -rf ./purplex-ldap/' 'deny' 'rm -rf ./purplex-ldap/'
Cmd 'Bash' 'rm -rf contracts' 'deny' 'rm -rf contracts'
Cmd 'Bash' 'rm -rf purplex-agent/tests/Purplex.Agent.Core.Tests/bin' 'allow' '하위 산출물 폴더 삭제는 허용'
Cmd 'Bash' 'rm -rf build/msvc-x64' 'allow' 'CMake 빌드 트리 삭제는 허용'
Cmd 'PowerShell' 'Remove-Item -Recurse -Force .\purplex-rpc' 'deny' 'Remove-Item -Recurse 최상위 폴더'
Cmd 'PowerShell' 'Remove-Item -Recurse -Force $tmp' 'allow' '임시 폴더 Remove-Item'

# ---- 일반 삭제 (확인). 빌드 산출물·임시 폴더만 확인 없이 지웁니다 ----
Cmd 'Bash' 'rm purplex-agent' 'ask' '재귀가 아닌 소스 삭제'
Cmd 'Bash' 'rm -f docs/specs/README.md' 'ask' 'rm 으로 문서 삭제'
Cmd 'PowerShell' 'Remove-Item purplex-agent\src\Purplex.Agent.Core\X.cs' 'ask' 'Remove-Item 으로 소스 삭제'
Cmd 'PowerShell' 'Remove-Item -Path tools\tests\Test-X.ps1 -Force' 'ask' 'Remove-Item -Path 로 삭제'
Cmd 'PowerShell' 'del tools\x.ps1' 'ask' 'del 로 삭제'
Cmd 'Bash' 'git rm docs/x.md' 'ask' 'git rm'
Cmd 'Bash' 'git status && rm contracts/rules/README.md' 'ask' '이어진 명령 속 삭제'
Cmd 'PowerShell' 'Remove-Item -Recurse -Force purplex-agent\src\Purplex.Agent.Core\obj' 'allow' 'obj 산출물 삭제는 허용'
Cmd 'Bash' 'rm -f "C:/Users/x/AppData/Local/Temp/claude/scratchpad/a.txt"' 'allow' '임시 폴더 파일 삭제는 허용'
Cmd 'PowerShell' 'Remove-Item $env:TEMP\x.log' 'allow' 'TEMP 변수 경로 삭제는 허용'
Cmd 'Bash' 'git rm --cached build/x.txt' 'allow' '산출물 추적 해제는 허용'
Cmd 'Bash' 'grep -rn "Remove-Item" tools' 'allow' '삭제 명령 이름 검색은 허용'

# ---- 삭제 우회 형태 (리뷰 지적: 경로 정규화·감싼 명령) ----
Cmd 'Bash' 'rm -rf build/..' 'deny' '산출물 폴더 뒤 .. 로 루트 재귀 삭제'
Cmd 'Bash' 'rm -rf bin/../docs' 'deny' '.. 로 최상위 폴더 재귀 삭제'
Cmd 'Bash' 'rm -rf "$TMP/../.."' 'deny' '임시 변수 뒤 .. 재귀 삭제'
Cmd 'PowerShell' 'Remove-Item -Recurse -Force obj\..\..\purplex-rpc' 'deny' 'Remove-Item 경로의 .. 재귀 삭제'
Cmd 'Bash' 'rm bin/../docs/x.md' 'ask' '.. 로 산출물 밖 파일 삭제'
Cmd 'Bash' '/usr/bin/rm docs/x.md' 'ask' '경로를 붙인 rm'
Cmd 'PowerShell' 'rm.exe docs\x.md' 'ask' 'rm.exe'
Cmd 'PowerShell' 'cmd /c del docs\x.md' 'ask' 'cmd /c del'
Cmd 'PowerShell' 'powershell -NoProfile -Command "Remove-Item docs\x.md"' 'ask' 'powershell -Command 안의 Remove-Item'
Cmd 'Bash' 'git ls-files docs | xargs rm' 'ask' 'xargs rm'
Cmd 'Bash' 'find docs -name "*.md" -delete' 'ask' 'find -delete'
Cmd 'Bash' 'find docs -name "*.md" -exec rm {} \;' 'ask' 'find -exec rm'
Cmd 'Bash' 'find build -name "*.obj"' 'allow' 'find 조회는 허용'

# ---- 산출물 예외의 범위 (리뷰 2회차: 경로 중간의 temp·build 는 산출물이 아님) ----
Cmd 'Bash' 'rm docs/temp/rule-upgrade.md' 'ask' 'docs/temp 아래 문서 삭제'
Cmd 'PowerShell' 'Remove-Item docs\build\notes.md' 'ask' 'docs/build 아래 문서 삭제'
Cmd 'Bash' 'rm -rf ./build/msvc-x64' 'allow' './build 산출물 삭제는 허용'
Cmd 'PowerShell' 'Remove-Item C:\Users\x\AppData\Local\Temp\purplex-tests-1\a.txt' 'allow' '사용자 임시 폴더 파일 삭제는 허용'
Cmd 'Bash' 'rm /tmp/purplex-x.log' 'allow' '/tmp 파일 삭제는 허용'
Cmd 'PowerShell' '[IO.File]::Delete(''docs\x.md'')' 'ask' '.NET File.Delete'
Cmd 'PowerShell' '[System.IO.Directory]::Delete(''docs'', $true)' 'ask' '.NET Directory.Delete'
Cmd 'Bash' 'python -c "import shutil; shutil.rmtree(''docs'')"' 'ask' 'shutil.rmtree'
Cmd 'Bash' "rm -rf $((Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) -replace '\\', '/')" 'deny' '절대 경로로 쓴 저장소 루트 재귀 삭제'
Cmd 'PowerShell' "Remove-Item -Recurse -Force '$(Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'docs')'" 'deny' '절대 경로로 쓴 최상위 폴더 재귀 삭제'

# ---- Git Bash 표기와 프로젝트 변수 (리뷰 재확인 2회차) ----
$gitBashRoot = [regex]::Replace(((Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) -replace '\\', '/'), '^([A-Za-z]):', { param($m) '/' + $m.Groups[1].Value.ToLower() })
Cmd 'Bash' "rm -rf $gitBashRoot" 'deny' 'Git Bash 표기 저장소 루트 재귀 삭제'
Cmd 'Bash' "rm -rf $gitBashRoot/docs" 'deny' 'Git Bash 표기 최상위 폴더 재귀 삭제'
Cmd 'Bash' 'rm -rf $CLAUDE_PROJECT_DIR/docs' 'deny' '프로젝트 변수 아래 최상위 폴더 재귀 삭제'
Cmd 'Bash' 'rm -rf "$CLAUDE_PROJECT_DIR/tools/"' 'deny' '따옴표 친 프로젝트 변수 아래 최상위 폴더 재귀 삭제'
Cmd 'Bash' 'rm -rf $CLAUDE_PROJECT_DIR/build' 'allow' '프로젝트 변수 아래 build 산출물 삭제는 허용'
Cmd 'Bash' "rm -rf $gitBashRoot/docs/specs" 'ask' 'Git Bash 표기 하위 폴더 재귀 삭제는 확인'

# ---- 설치·서비스·주입 (확인) ----
Cmd 'PowerShell' 'msiexec /i install\bin\Release\PurplexAgent.msi /qn' 'ask' 'msiexec 설치'
Cmd 'Bash' 'sc.exe delete PurplexAgent' 'ask' 'sc delete'
Cmd 'Bash' 'sc query PurplexAgent' 'allow' 'sc query'
Cmd 'PowerShell' 'Restart-Service PurplexAgent' 'ask' 'Restart-Service'
Cmd 'PowerShell' 'Get-Service PurplexAgent' 'allow' 'Get-Service'
Cmd 'PowerShell' '& "C:\Program Files\PurpleXAgent\purplex-agent.exe"' 'ask' 'purplex-agent.exe 를 하위 명령 없이 실행'
Cmd 'Bash' 'purplex-agent/src/Purplex.Agent.Service/bin/Release/purplex-agent.exe --console' 'ask' 'purplex-agent.exe 콘솔 모드'
Cmd 'Bash' 'purplex-agent.exe injection' 'allow' 'injection 하위 명령은 조회'
Cmd 'PowerShell' '.\purplex-agent.exe validate rules\ldap-rules.json' 'allow' 'validate 하위 명령은 조회'
Cmd 'Bash' 'dotnet run --project purplex-agent/src/Purplex.Agent.Service' 'ask' 'dotnet run 으로 에이전트 실행'
Cmd 'Bash' 'dotnet test purplex-agent/tests/Purplex.Agent.Core.Tests' 'allow' 'dotnet test 는 허용'

# ---- 파일 생성·수정은 확인 없이 진행 (사용자 위임 2026-11-04) ----
Assert-Decision 'Edit' @{ file_path = 'C:\repo\purplex-agent\tests\Purplex.Agent.Architecture.Tests\KnownDebt.cs' } 'allow' 'KnownDebt 편집'
Assert-Decision 'Write' @{ file_path = 'C:\repo\purplex-agent\Directory.Build.props' } 'allow' 'Directory.Build.props 편집'
Assert-Decision 'Edit' @{ file_path = 'C:\repo\purplex-agent\Directory.Packages.props' } 'allow' '패키지 버전 편집'
Assert-Decision 'Edit' @{ file_path = 'C:\repo\.editorconfig' } 'allow' '.editorconfig 편집'
Assert-Decision 'MultiEdit' @{ file_path = 'C:\repo\.clang-tidy' } 'allow' '.clang-tidy 편집'
Assert-Decision 'Edit' @{ file_path = 'C:\repo\tools\cleanroom\allowed-identifiers.txt' } 'allow' 'clean-room 허용 목록 편집'
Assert-Decision 'Write' @{ file_path = 'C:\repo\tools\cleanroom\legacy-identifiers.txt' } 'allow' 'clean-room 기존 이름 목록 편집'
Assert-Decision 'Edit' @{ file_path = 'C:\repo\purplex-agent\src\Purplex.Agent.Core\X.cs' } 'allow' '일반 소스 편집'
Assert-Decision 'Write' @{ file_path = 'C:\repo\artifacts\test-integrity-approved.txt' } 'allow' '무결성 승인 파일 쓰기'
Cmd 'Bash' 'echo purplex-agent/tests/Purplex.Agent.Core.Tests >> artifacts/test-integrity-approved.txt' 'allow' 'Bash로 승인 파일에 추가'
Cmd 'PowerShell' 'Add-Content artifacts\test-integrity-approved.txt ''tools/tests''' 'allow' 'PowerShell로 승인 파일에 추가'
Assert-Decision 'Read' @{ file_path = 'C:\repo\artifacts\test-integrity-approved.txt' } 'allow' '승인 파일 읽기는 허용'

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
