# check-spec-trace 테스트. 실행: powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-CheckSpecTrace.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'check-spec-trace.ps1')

$script:Failed = 0
$script:Passed = 0

function Assert-True
{
	param([bool]$Condition, [string]$Name, [string]$Detail = '')
	if ($Condition) { $script:Passed++; return }
	$script:Failed++
	Write-Host "  FAIL: $Name $Detail" -ForegroundColor Red
}

function New-Fixture
{
	param([hashtable]$Files)
	$root = Join-Path ([IO.Path]::GetTempPath()) ('spec-trace-' + [guid]::NewGuid().ToString('N'))
	New-Item -ItemType Directory -Force $root | Out-Null
	foreach ($rel in $Files.Keys)
	{
		$full = Join-Path $root $rel
		New-Item -ItemType Directory -Force (Split-Path -Parent $full) | Out-Null
		[IO.File]::WriteAllText($full, $Files[$rel])
	}
	$root
}

function Invoke-Trace
{
	param([hashtable]$Files)
	$root = New-Fixture $Files
	try { @(Test-SpecTrace $root) } finally { Remove-Item -Recurse -Force $root -ErrorAction SilentlyContinue }
}

function Spec { param([string]$Id, [string]$Status) "# $Id 제목`n`n상태: $Status`n" }
function Scenario { param([string]$Tags) "``````gherkin`nFeature: 기능`n`n  $Tags`n  Scenario: 시나리오`n    Given a`n    When b`n    Then c`n``````n" }
function CsTest { param([string]$Id) "public class T`n{`n    [Fact]`n    [Trait(`"Scenario`", `"$Id`")]`n    public void A() { }`n}`n" }
function CppTest { param([string]$Id) "// Scenario: $Id`nvoid A()`n{`n}`n" }

$dir = 'docs/specs/RPC-014-sample'
$cs = 'purplex-agent/tests/Purplex.Agent.Core.Tests/SampleTests.cs'
$cpp = 'purplex-rpc/tests/main.cpp'
$e2e = 'docs/e2e-test-scenario.md'
function SpecFiles
{
	param([string]$Status, [string]$Tags)
	@{ "$dir/spec.md" = (Spec 'RPC-014' $Status); "$dir/scenarios.md" = (Scenario $Tags) }
}
function Merge { param([hashtable[]]$Parts) $all = @{}; foreach ($p in $Parts) { foreach ($k in $p.Keys) { $all[$k] = $p[$k] } }; $all }

# ---- 기본 ----
Assert-True ((Invoke-Trace @{ 'README.md' = 'x' }).Count -eq 0) '스펙이 없으면 통과'
Assert-True ((Invoke-Trace (Merge (SpecFiles 'approved' '@RPC-014/S-01 @unit @csharp'), @{ $cs = (CsTest 'RPC-014/S-01') })).Count -eq 0) 'approved 시나리오에 C# 테스트가 있으면 통과'
$p = @(Invoke-Trace (SpecFiles 'approved' '@RPC-014/S-01 @unit @csharp'))
Assert-True ($p.Count -eq 1 -and $p[0] -match 'RPC-014/S-01' -and $p[0] -match '테스트') 'approved 시나리오에 테스트가 없으면 실패' ($p -join '|')
Assert-True ((Invoke-Trace (SpecFiles 'implemented' '@RPC-014/S-01 @unit')).Count -eq 1) 'implemented 시나리오도 테스트가 필요'
Assert-True ((Invoke-Trace (SpecFiles 'draft' '@RPC-014/S-01 @unit')).Count -eq 0) 'draft 시나리오는 테스트가 없어도 통과'
Assert-True ((Invoke-Trace @{ 'docs/specs/_template/spec.md' = (Spec 'XXX-000' 'draft'); 'docs/specs/_template/scenarios.md' = (Scenario '@XXX-000/S-01 @unit') }).Count -eq 0) '_template 폴더는 무시'

# ---- 테스트 쪽 참조 ----
$p = @(Invoke-Trace (Merge (SpecFiles 'draft' '@RPC-014/S-01 @unit'), @{ $cs = (CsTest 'RPC-014/S-01') }))
Assert-True ($p.Count -eq 1 -and $p[0] -match 'draft') 'draft 스펙을 참조하는 테스트는 실패' ($p -join '|')
$p = @(Invoke-Trace (Merge (SpecFiles 'superseded' '@RPC-014/S-01 @unit'), @{ $cs = (CsTest 'RPC-014/S-01') }))
Assert-True ($p.Count -eq 1 -and $p[0] -match 'superseded') 'superseded 스펙을 참조하는 테스트는 실패' ($p -join '|')
$p = @(Invoke-Trace @{ $cs = (CsTest 'RPC-099/S-01') })
Assert-True ($p.Count -eq 1 -and $p[0] -match 'RPC-099/S-01') '없는 시나리오를 참조하는 테스트는 실패' ($p -join '|')
Assert-True ((Invoke-Trace @{ 'agent/tests/X.Tests/bin/Release/T.cs' = (CsTest 'RPC-099/S-01') }).Count -eq 0) 'bin/obj 아래 파일은 무시'
$spaced = "[Trait( `"Scenario`" , `"RPC-014/S-01`" )]`n[Trait(`"Scenario`", `"RPC-014/S-02`")]`npublic void A() { }"
Assert-True ((Invoke-Trace (Merge @{ "$dir/spec.md" = (Spec 'RPC-014' 'approved'); "$dir/scenarios.md" = ((Scenario '@RPC-014/S-01 @unit') + (Scenario '@RPC-014/S-02 @unit')) }, @{ $cs = $spaced })).Count -eq 0) 'Trait 공백 변형과 한 테스트의 여러 시나리오를 인식'

# ---- 언어·수준 태그 ----
Assert-True ((Invoke-Trace (Merge (SpecFiles 'approved' '@RPC-014/S-01 @feature @native'), @{ $cpp = (CppTest 'RPC-014/S-01') })).Count -eq 0) '네이티브 // Scenario: 주석을 인식'
$p = @(Invoke-Trace (Merge (SpecFiles 'approved' '@RPC-014/S-01 @unit @csharp'), @{ $cpp = (CppTest 'RPC-014/S-01') }))
Assert-True ($p.Count -eq 1 -and $p[0] -match 'C#') '@csharp인데 네이티브 테스트만 있으면 실패' ($p -join '|')
$p = @(Invoke-Trace (Merge (SpecFiles 'approved' '@RPC-014/S-01 @contract'), @{ $cs = (CsTest 'RPC-014/S-01') }))
Assert-True ($p.Count -eq 1 -and $p[0] -match '네이티브') '@contract는 C#만 있으면 실패' ($p -join '|')
Assert-True ((Invoke-Trace (Merge (SpecFiles 'approved' '@RPC-014/S-01 @contract'), @{ $cs = (CsTest 'RPC-014/S-01'); $cpp = (CppTest 'RPC-014/S-01') })).Count -eq 0) '@contract는 양쪽 테스트가 있으면 통과'
Assert-True ((Invoke-Trace (Merge (SpecFiles 'approved' '@RPC-014/S-01 @manual @native'), @{ $e2e = '| RPC-014/S-01 | ... |' })).Count -eq 0) '@manual은 E2E 문서에 ID가 있으면 통과'
$p = @(Invoke-Trace (SpecFiles 'approved' '@RPC-014/S-01 @manual'))
Assert-True ($p.Count -eq 1 -and $p[0] -match 'e2e') '@manual이 E2E 문서에 없으면 실패' ($p -join '|')
$p = @(Invoke-Trace (SpecFiles 'draft' '@RPC-014/S-01 @csharp'))
Assert-True ($p.Count -eq 1 -and $p[0] -match '수준') '수준 태그가 없으면 실패(draft도)' ($p -join '|')
Assert-True ((Invoke-Trace (SpecFiles 'draft' '@RPC-014/S-01 @unit @functional')).Count -eq 1) '수준 태그가 둘이면 실패'

# ---- 스펙 형식 ----
$p = @(Invoke-Trace @{ "$dir/spec.md" = (Spec 'RPC-014' 'draft'); "$dir/scenarios.md" = ((Scenario '@RPC-014/S-01 @unit') + (Scenario '@RPC-014/S-01 @unit')) })
Assert-True ($p.Count -eq 1 -and $p[0] -match '중복') '시나리오 ID 중복은 실패' ($p -join '|')
$p = @(Invoke-Trace (SpecFiles 'draft' '@RPC-015/S-01 @unit'))
Assert-True ($p.Count -eq 1 -and $p[0] -match 'RPC-015/S-01') '스펙 ID와 다른 접두의 시나리오는 실패' ($p -join '|')
$p = @(Invoke-Trace (SpecFiles 'done' '@RPC-014/S-01 @unit'))
Assert-True ($p.Count -eq 1 -and $p[0] -match '상태') '알 수 없는 상태 값은 실패' ($p -join '|')
$p = @(Invoke-Trace @{ "$dir/spec.md" = (Spec 'RPC-013' 'draft'); "$dir/scenarios.md" = (Scenario '@RPC-013/S-01 @unit') })
Assert-True ($p.Count -ge 1 -and $p[0] -match 'RPC-013') '폴더 이름과 제목의 ID가 다르면 실패' ($p -join '|')
$p = @(Invoke-Trace @{ "$dir/spec.md" = (Spec 'RPC-014' 'approved') })
Assert-True ($p.Count -eq 1 -and $p[0] -match 'scenarios\.md') 'scenarios.md가 없으면 실패' ($p -join '|')

# ---- HAR-002 수준 태그와 등급 위치 ----
$integrationCs = 'purplex-agent/tests/Purplex.Agent.Integration.Tests/A.cs'
$integrationCpp = 'purplex-ldap/tests/integration/a_tests.cpp'
$functionalCs = 'purplex-agent/tests/Purplex.Agent.Functional.Tests/A.cs'
$featureCs = 'purplex-agent/tests/Purplex.Agent.Core.Tests/Features/A.cs'

# Scenario: HAR-002/S-41 새 수준 태그를 인정한다
foreach ($row in @(@('@RPC-014/S-01 @feature @native', 0), @('@RPC-014/S-01 @integration @csharp', 0), @('@RPC-014/S-01 @functional @csharp', 0), @('@RPC-014/S-01 @feature @integration', 1)))
{
	$p = @(Invoke-Trace (SpecFiles 'draft' $row[0]))
	Assert-True ($p.Count -eq $row[1]) "S-41 [$($row[0])] 위반 수" ($p -join '|')
}

# Scenario: HAR-002/S-42 수준과 테스트 위치가 어긋나면 실패한다
$placement = @(
	@('integration', '@csharp', $integrationCs, 'cs', ''),
	@('integration', '@native', $integrationCpp, 'cpp', ''),
	@('integration', '@csharp', $cs, 'cs', '@integration 시나리오의 테스트가 등급 폴더 밖에 있음'),
	@('functional', '@csharp', $functionalCs, 'cs', ''),
	@('functional', '@csharp', $integrationCs, 'cs', '@functional 시나리오의 테스트가 등급 폴더 밖에 있음'),
	@('unit', '@csharp', $integrationCs, 'cs', '@unit 시나리오의 테스트가 등급 폴더 안에 있음'),
	@('feature', '@csharp', $functionalCs, 'cs', '@feature 시나리오의 테스트가 등급 폴더 안에 있음'),
	@('feature', '@csharp', $featureCs, 'cs', '')
)
foreach ($row in $placement)
{
	$body = if ($row[3] -eq 'cs') { CsTest 'RPC-014/S-01' } else { CppTest 'RPC-014/S-01' }
	$p = @(Invoke-Trace (Merge (SpecFiles 'approved' "@RPC-014/S-01 @$($row[0]) $($row[1])"), @{ $row[2] = $body }))
	if ($row[4]) { Assert-True ($p.Count -eq 1 -and $p[0] -ceq "[FAIL] RPC-014/S-01 $($row[4]): $($row[2])") "S-42 [$($row[0]) @ $($row[2])] 위치 위반 문구" ($p -join '|') }
	else { Assert-True ($p.Count -eq 0) "S-42 [$($row[0]) @ $($row[2])] 통과" ($p -join '|') }
}

# Scenario: HAR-002/S-43 사람이 돌리는 등급도 테스트가 없으면 실패한다
foreach ($level in 'integration', 'functional')
{
	$p = @(Invoke-Trace (SpecFiles 'approved' "@RPC-014/S-01 @$level @csharp"))
	Assert-True ($p.Count -eq 1 -and $p[0] -ceq "[FAIL] RPC-014/S-01 테스트 없음 (@$level)") "S-43 [$level] 테스트 없음 위반" ($p -join '|')
}

# 시나리오 번호가 S-99를 넘으면 세 자리(S-100)로 이어 간다. 한 자리·네 자리는 형식 오류다.
Assert-True ((Invoke-Trace (Merge (SpecFiles 'approved' '@RPC-014/S-100 @unit @csharp'), @{ $cs = (CsTest 'RPC-014/S-100') })).Count -eq 0) '세 자리 시나리오 번호와 그 테스트를 인식'
$p = @(Invoke-Trace (SpecFiles 'approved' '@RPC-014/S-100 @unit @csharp'))
Assert-True ($p.Count -eq 1 -and $p[0] -ceq '[FAIL] RPC-014/S-100 테스트 없음 (@unit)') '세 자리 번호 시나리오도 테스트가 없으면 실패' ($p -join '|')
foreach ($bad in @('S-1', 'S-1000'))
{
	$p = @(Invoke-Trace (SpecFiles 'draft' "@RPC-014/$bad @unit"))
	Assert-True ($p.Count -eq 1 -and $p[0] -match '찾은 수 0') "$bad 형식은 시나리오 ID로 인정하지 않음" ($p -join '|')
}

# 스펙 ID의 글자 부분은 2~6자까지 인정한다(PORTAL-001). 7자 이상과 한 글자는 형식 오류다.
$longDir = 'docs/specs/PORTAL-001-sample'
$longFiles = @{ "$longDir/spec.md" = (Spec 'PORTAL-001' 'approved'); "$longDir/scenarios.md" = (Scenario '@PORTAL-001/S-01 @unit @csharp') }
Assert-True ((Invoke-Trace (Merge @($longFiles, @{ $cs = (CsTest 'PORTAL-001/S-01') }))).Count -eq 0) '여섯 글자 스펙 ID와 그 테스트를 인식'
$p = @(Invoke-Trace $longFiles)
Assert-True ($p.Count -eq 1 -and $p[0] -ceq '[FAIL] PORTAL-001/S-01 테스트 없음 (@unit)') '여섯 글자 스펙 ID도 테스트가 없으면 실패' ($p -join '|')
$p = @(Invoke-Trace @{ "$longDir/spec.md" = (Spec 'PORTALX-001' 'draft'); "$longDir/scenarios.md" = (Scenario '@PORTALX-001/S-01 @unit') })
Assert-True ($p.Count -ge 1) '일곱 글자 스펙 ID는 형식 오류로 잡음' ($p -join '|')

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
