# check-test-integrity 테스트(테스트 약화 감지). 실행:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-CheckTestIntegrity.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'check-test-integrity.ps1')

$script:Failed = 0
$script:Passed = 0

function Assert-True
{
	param([bool]$Condition, [string]$Name, [string]$Detail = '')
	if ($Condition) { $script:Passed++; return }
	$script:Failed++
	Write-Host "  FAIL: $Name $Detail" -ForegroundColor Red
}

function Invoke-Compare { param([hashtable]$Old, [hashtable]$New, [string[]]$Approved = @()) @(Compare-TestChanges @{ Old = $Old; New = $New; Approved = $Approved }) }

$csPath = 'purplex-agent/tests/Purplex.Agent.Core.Tests/ATests.cs'
$csOther = 'purplex-agent/tests/Purplex.Agent.Core.Tests/BTests.cs'
$twoTests = "public class A`n{`n    [Fact]`n    public void One() { Assert.True(x); Assert.Equal(1, y); }`n`n    [Theory]`n    [InlineData(1)]`n    [InlineData(2)]`n    public void Two(int v) { Assert.True(v > 0); }`n}`n"
$oneTest = "public class A`n{`n    [Fact]`n    public void One() { Assert.True(x); Assert.Equal(1, y); }`n}`n"

# ---- 측정 ----
$m = Measure-TestText $csPath $twoTests
Assert-True ($m.Tests -eq 2 -and $m.Cases -eq 2 -and $m.Asserts -eq 3 -and $m.Skips -eq 0) 'C# 테스트·케이스·단언 수' "$($m.Tests)/$($m.Cases)/$($m.Asserts)/$($m.Skips)"
$m = Measure-TestText $csPath "// [Fact]`n// public void Old() { Assert.True(x); }`n[Fact(Skip = `"flaky`")]`npublic void B() { }"
Assert-True ($m.Tests -eq 1 -and $m.Asserts -eq 0 -and $m.Skips -eq 1) '주석 처리된 테스트는 세지 않고 Skip은 셈' "$($m.Tests)/$($m.Asserts)/$($m.Skips)"
$m = Measure-TestText 'purplex-rpc/tests/main.cpp' "PURPLEX_TEST(a_allows)`n{`n    check_that(x);`n    // check_that(y);`n    check_that (z);`n}`nPURPLEX_SKIP(b_later)`n{`n}`n"
Assert-True ($m.Tests -eq 1 -and $m.Asserts -eq 2 -and $m.Skips -eq 1) '네이티브는 PURPLEX_TEST·check_that·PURPLEX_SKIP 수(주석 제외)' "$($m.Tests)/$($m.Asserts)/$($m.Skips)"
$m = Measure-TestText 'tools/tests/Test-X.ps1' "Assert-True `$a 'x'`n# Assert-True `$b 'y'`nAssert-Set @() @() 'z'`n"
Assert-True ($m.Asserts -eq 2) 'PowerShell은 Assert- 호출 수(주석 제외)' "$($m.Asserts)"

# ---- 프로젝트 단위 비교 ----
Assert-True ((Invoke-Compare @{ $csPath = $twoTests } @{ $csPath = $twoTests }).Count -eq 0) '같으면 통과'
$p = Invoke-Compare @{ $csPath = $twoTests } @{ $csPath = $oneTest }
Assert-True (@($p).Count -ge 1 -and ($p -join '|') -match 'ATests\.cs' -and ($p -join '|') -match '테스트 수 2 → 1') '테스트를 지우면 실패(파일과 수 보고)' ($p -join '|')
$fewerAsserts = $twoTests.Replace(' Assert.Equal(1, y);', '')
$p = Invoke-Compare @{ $csPath = $twoTests } @{ $csPath = $fewerAsserts }
Assert-True (@($p).Count -eq 1 -and @($p)[0] -match '단언') '단언을 지우면 실패' ($p -join '|')
$p = Invoke-Compare @{ $csPath = $twoTests } @{ $csPath = $twoTests.Replace('[Fact]', '[Fact(Skip = "later")]') }
Assert-True (@($p).Count -eq 1 -and @($p)[0] -match 'Skip') 'Skip을 더하면 실패' ($p -join '|')
$p = Invoke-Compare @{ $csPath = $twoTests } @{ $csPath = $twoTests.Replace("    [InlineData(2)]`n", '') }
Assert-True (@($p).Count -eq 1 -and @($p)[0] -match '케이스') '케이스를 지우면 실패' ($p -join '|')
$secondHalf = "public class B`n{`n    [Theory]`n    [InlineData(1)]`n    [InlineData(2)]`n    public void Two(int v) { Assert.True(v > 0); }`n}`n"
Assert-True ((Invoke-Compare @{ $csPath = $twoTests } @{ $csPath = $oneTest; $csOther = $secondHalf }).Count -ge 1) '파일 사이에서 옮겨도 원래 파일의 감소는 실패(승인 필요)'
Assert-True ((Invoke-Compare @{ $csPath = $twoTests; $csOther = '' } @{ $csPath = $fewerAsserts; $csOther = $secondHalf }).Count -eq 1) '다른 파일에 테스트를 더해도 한 파일의 약화는 가려지지 않음'
Assert-True ((Invoke-Compare @{ $csPath = $twoTests } @{ $csPath = $oneTest; $csOther = $secondHalf } @($csPath)).Count -eq 0) '승인한 파일의 이동은 통과'
Assert-True ((Invoke-Compare @{ $csPath = $twoTests; $csOther = '' } @{ $csPath = $oneTest; 'purplex-agent/tests/Purplex.Agent.Service.Tests/B.cs' = $secondHalf }).Count -ge 1) '다른 프로젝트로 옮기면 원래 프로젝트는 감소'
Assert-True ((Invoke-Compare @{ $csPath = $twoTests } @{ $csPath = '' }).Count -ge 1) '파일 삭제는 감소'
Assert-True ((Invoke-Compare @{ $csOther = '' } @{ $csOther = $secondHalf }).Count -eq 0) '새 파일 추가는 통과'
Assert-True ((Invoke-Compare @{ 'purplex-agent/src/Purplex.Agent.Core/X.cs' = 'Assert.True(x);' } @{ 'purplex-agent/src/Purplex.Agent.Core/X.cs' = '' }).Count -eq 0) '테스트 경로가 아니면 무시'

# ---- 사용자 승인 ----
Assert-True ((Invoke-Compare @{ $csPath = $twoTests } @{ $csPath = $oneTest } @('purplex-agent/tests/Purplex.Agent.Core.Tests')).Count -eq 0) '승인된 프로젝트는 통과'
Assert-True ((Invoke-Compare @{ $csPath = $twoTests } @{ $csPath = $oneTest } @($csPath)).Count -eq 0) '승인된 파일이 든 프로젝트는 통과'
Assert-True ((Invoke-Compare @{ $csPath = $twoTests } @{ $csPath = $oneTest } @('purplex-agent/tests/Purplex.Agent.Service.Tests')).Count -ge 1) '다른 프로젝트 승인은 소용없음'

# ---- 프로젝트 판정 ----
Assert-True ((Get-TestProject 'purplex-agent/tests/Purplex.Agent.Core.Tests/Features/AFeature.cs') -eq 'purplex-agent/tests/Purplex.Agent.Core.Tests') 'C# 테스트 프로젝트'
Assert-True ((Get-TestProject 'purplex-rpc/tests/main.cpp') -eq 'purplex-rpc/tests') '네이티브 테스트 프로젝트'
Assert-True ((Get-TestProject 'tools/tests/Test-RunGates.ps1') -eq 'tools/tests') '하네스 도구 테스트'
Assert-True ($null -eq (Get-TestProject 'purplex-agent/tests/Purplex.Agent.Core.Tests/bin/Release/x.cs')) '빌드 산출물 제외'
Assert-True ($null -eq (Get-TestProject 'purplex-agent/tests/Purplex.Agent.Core.Tests/Purplex.Agent.Core.Tests.csproj')) '테스트 소스가 아니면 제외'

# ---- HAR-002 등급 프로젝트 ----
# Scenario: HAR-002/S-39 빈 뼈대는 통과하고 등급 프로젝트의 테스트 감소는 잡는다
$functionalNew = 'purplex-agent/tests/Purplex.Agent.Functional.Tests/UseCases/EmptyUseCase.cs'
$integrationOld = 'purplex-agent/tests/Purplex.Agent.Integration.Tests/Collector/SendTests.cs'
$tierEmpty = "public class Empty`n{`n}`n"
$tierWith = "public class Send`n{`n    [Fact]`n    public void Sends() { Assert.True(x); }`n}`n"
$tierWithout = "public class Send`n{`n    public void Sends() { Assert.True(x); }`n}`n"
$p = @(Invoke-Compare @{ $functionalNew = ''; $integrationOld = $tierWith } @{ $functionalNew = $tierEmpty; $integrationOld = $tierWithout })
Assert-True (@($p | Where-Object { $_ -match 'Functional' }).Count -eq 0) 'S-39 새 뼈대 파일에 대한 위반은 없음' ($p -join '|')
Assert-True (@($p | Where-Object { $_ -match 'Integration\.Tests' -and $_ -match '테스트 수 1 → 0' }).Count -eq 1) 'S-39 사라진 [Fact]는 테스트 수 위반' ($p -join '|')

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
