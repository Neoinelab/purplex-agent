# install\build.ps1 테스트 (AGT-001 S-33~S-35). 실행: powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-InstallBuild.ps1
# build.ps1 이 지켜야 할 모양(스펙 BR-39~BR-44):
#   - 점(.)으로 불러오면 함수만 정의하고 아무것도 실행하지 않는다(다른 tools 스크립트와 같은 가드).
#   - Invoke-BuildSteps -Steps <단계 배열> : 종료 코드(int)를 돌려준다. 단계 = @{ Name; Action; Skip }.
#       Action 은 종료 코드를 돌려주는 스크립트 블록, Skip 이 참이면 Action 을 부르지 않고 건너뜀 경고를 쓴다.
#   - Test-StaticCrtImports -FileName <이름> -Imports <가져오는 DLL 이름 배열> : Passed(bool), Message(string)를 가진 개체.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$buildScript = Join-Path $repoRoot 'install\build.ps1'
. $buildScript

$script:Failed = 0
$script:Passed = 0

function Assert-True
{
	param([bool]$Condition, [string]$Name, [string]$Detail = '')
	if ($Condition) { $script:Passed++; return }
	$script:Failed++
	Write-Host "  FAIL: $Name $Detail" -ForegroundColor Red
}

function Assert-SameLines
{
	param([string[]]$Expected, [string[]]$Actual, [string]$Name)
	$e = @($Expected) -join "`n"
	$a = @($Actual) -join "`n"
	Assert-True ($e -ceq $a) $Name "`n    기대:`n$e`n    실제:`n$a"
}

# 단계 실행기를 부르고 (종료 코드, 출력 줄)을 돌려준다. 줄은 Write-Host/Write-Warning/Write-Output 어느 쪽이든 모은다.
function Invoke-Runner
{
	param([object[]]$Steps)
	$captured = @(Invoke-BuildSteps -Steps $Steps 6>&1 3>&1)
	$codes = @($captured | Where-Object { $_ -is [int] })
	@{
		ExitCode = if ($codes.Count -gt 0) { $codes[-1] } else { $null }
		Lines    = @($captured | Where-Object { $_ -isnot [int] } | ForEach-Object { "$_" })
	}
}

# ---- S-33 ----
function Get-PublishSnapshot
{
	$publish = Join-Path $repoRoot 'install\publish'
	if (-not (Test-Path -LiteralPath $publish)) { return '<absent>' }
	(Get-ChildItem -LiteralPath $publish -Recurse -Force | ForEach-Object { "$($_.FullName)|$($_.Length)|$($_.LastWriteTimeUtc.Ticks)" }) -join "`n"
}

# Scenario: AGT-001/S-33 DryRun은 8단계를 순서대로 알리고 건너뛸 단계를 표시한다
$expectedStepLines = @(
	'[1/8] purplex-rules 빌드',
	'[2/8] purplex-ldap 빌드',
	'[3/8] purplex-rpc 빌드',
	'[4/8] 에이전트 게시',
	'[5/8] 설치 파일 모으기',
	'[6/8] 코드 서명: 건너뜀 (Phase 8에서 구현)',
	'[7/8] MSI 생성: 건너뜀 (Phase 8에서 구현)',
	'[8/8] MSI 서명: 건너뜀 (Phase 8에서 구현)'
)
$powershellHost = (Get-Process -Id $PID).Path
$snapshotBefore = Get-PublishSnapshot
$childOutput = @(& $powershellHost -NoProfile -ExecutionPolicy Bypass -File $buildScript -DryRun 2>&1 | ForEach-Object { "$_" })
$childExitCode = $LASTEXITCODE
$stepLines = @($childOutput | ForEach-Object { if ($_ -match '\[\d/8\] .*$') { $Matches[0].TrimEnd() } })
Assert-True ($childExitCode -eq 0) 'S-33 DryRun 종료 코드 0' "실제 $childExitCode"
Assert-SameLines $expectedStepLines $stepLines 'S-33 DryRun 단계 줄이 8개, BR-39 순서와 문구 그대로'
Assert-True ((Get-PublishSnapshot) -ceq $snapshotBefore) 'S-33 DryRun 은 install/publish 를 만들거나 바꾸지 않음'

# Scenario: AGT-001/S-33 DryRun은 8단계를 순서대로 알리고 건너뛸 단계를 표시한다
$ran = New-Object System.Collections.ArrayList
$skipSteps = @(
	@{ Name = 'a 빌드'; Skip = $false; Action = { [void]$ran.Add('a'); 0 }.GetNewClosure() },
	@{ Name = 'b 서명'; Skip = $true; Action = { [void]$ran.Add('b'); 0 }.GetNewClosure() }
)
$result = Invoke-Runner $skipSteps
Assert-True ($result.ExitCode -eq 0) 'S-33 건너뛴 단계가 있어도 종료 코드 0' "실제 $($result.ExitCode)"
Assert-True (($ran -join ',') -ceq 'a') 'S-33 Skip 단계의 Action 은 부르지 않음' "실행됨: $($ran -join ',')"
Assert-True (@($result.Lines | Where-Object { $_ -match '\[2/2\] b 서명: 건너뜀 \(Phase 8에서 구현\)$' }).Count -eq 1) 'S-33 건너뜀 경고 줄' ($result.Lines -join ' | ')

# ---- S-34 ----
# Scenario: AGT-001/S-34 한 단계가 실패하면 뒤 단계를 실행하지 않는다
$ran = New-Object System.Collections.ArrayList
$names = 'purplex-rules 빌드', 'purplex-ldap 빌드', 'purplex-rpc 빌드', '에이전트 게시', '설치 파일 모으기', '코드 서명', 'MSI 생성', 'MSI 서명'
$failingSteps = for ($i = 0; $i -lt $names.Count; $i++)
{
	$index = $i
	@{ Name = $names[$i]; Skip = $false; Action = { [void]$ran.Add($index); if ($index -eq 2) { 5 } else { 0 } }.GetNewClosure() }
}
$result = Invoke-Runner @($failingSteps)
Assert-True ($result.ExitCode -eq 1) 'S-34 실패한 단계가 있으면 종료 코드 1' "실제 $($result.ExitCode)"
Assert-True ($result.Lines -contains '단계 실패: purplex-rpc 빌드 (종료 코드 5)') 'S-34 단계 실패 줄' ($result.Lines -join ' | ')
Assert-True (($ran -join ',') -ceq '0,1,2') 'S-34 4~8단계는 실행하지 않음' "실행된 단계: $($ran -join ',')"
Assert-True (@($result.Lines | Where-Object { $_ -match '\[[4-8]/8\]' }).Count -eq 0) 'S-34 4~8단계 시작 줄을 쓰지 않음' ($result.Lines -join ' | ')

# ---- S-35 ----
function Assert-CrtCheck
{
	param([string[]]$Imports, [bool]$ExpectedPass, [string]$ExpectedMessage = '')
	$check = Test-StaticCrtImports -FileName 'purplex-ldap.dll' -Imports $Imports
	$name = "S-35 [$($Imports -join ', ')]"
	Assert-True ($check.Passed -eq $ExpectedPass) "$name 판정" "Passed=$($check.Passed)"
	if (-not $ExpectedPass) { Assert-True ($check.Message -ceq $ExpectedMessage) "$name 메시지" "실제 '$($check.Message)'" }
}

function Crt-Failure { param([string]$Dll) "정적 CRT 검사 실패: purplex-ldap.dll이(가) ${Dll}을(를) 가져옵니다" }

# Scenario: AGT-001/S-35 정적 CRT 검사는 VC++ 런타임 DLL만 잡는다
Assert-CrtCheck @('KERNEL32.dll') $true
Assert-CrtCheck @('KERNEL32.dll', 'ADVAPI32.dll', 'ntdll.dll') $true
Assert-CrtCheck @('api-ms-win-core-synch-l1-2-0.dll', 'msvcrt.dll') $true
Assert-CrtCheck @('KERNEL32.dll', 'VCRUNTIME140.dll') $false (Crt-Failure 'VCRUNTIME140.dll')
Assert-CrtCheck @('vcruntime140_1.dll') $false (Crt-Failure 'vcruntime140_1.dll')
Assert-CrtCheck @('msvcp140.dll') $false (Crt-Failure 'msvcp140.dll')
Assert-CrtCheck @('MSVCP140_1.DLL') $false (Crt-Failure 'MSVCP140_1.DLL')
Assert-CrtCheck @('ucrtbased.dll') $false (Crt-Failure 'ucrtbased.dll')
Assert-CrtCheck @('api-ms-win-crt-runtime-l1-1-0.dll') $false (Crt-Failure 'api-ms-win-crt-runtime-l1-1-0.dll')

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
