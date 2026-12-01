<#
.SYNOPSIS
  결함 주입 회귀 검사 — 게이트가 일부러 넣은 결함을 실제로 잡는지 확인합니다 (설계: docs/harness-guide.md 14.1절).
.DESCRIPTION
  임시 git worktree(HEAD + 현재 작업 트리 변경)를 만들고, 사례마다 결함 하나를 넣어 해당 게이트를
  tools\run-gates.ps1 -Root <worktree> -Only <gate> 로 돌린 뒤 되돌립니다. 사용자의 작업 트리는 건드리지 않습니다.
  기본은 스크립트 게이트만(수십 초), -Full 은 dotnet·MSBuild 가 필요한 사례까지(수 분). 하네스 규칙을 바꿨을 때 실행합니다.
  종료 코드: 0 모든 결함을 잡음, 1 놓친 결함이 있음
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\fault-injection.ps1
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\fault-injection.ps1 -Full
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\fault-injection.ps1 -Case N1,N3
#>
param([switch]$Full, [string[]]$Case = @())
$ErrorActionPreference = 'Continue'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
$Case = @($Case | ForEach-Object { $_ -split '[,;]' } | Where-Object { $_ })

function Lines { param([int]$Count, [scriptblock]$Make) (1..$Count | ForEach-Object { & $Make $_ }) -join "`n" }

# 사례: Name, Gate(run-gates -Only), Expect(출력 정규식), Full(빌드 필요), Create(경로 → 내용) 또는 Edit(경로 → 변환).
# Edit 사례는 그 파일이 저장소에 이미 있어야 돌아갑니다. 아직 없으면 "건너뜀"으로 보고합니다(greenfield).
$Cases = @(
	@{ Name = 'R1'; Gate = 'metrics'; Expect = 'R1'; Create = @{ 'purplex-agent/src/Purplex.Agent.Core/FaultLong.cs' = "namespace Purplex.Agent.Core;`n`ninternal static class FaultLong`n{`n" + (Lines 300 { param($n) "    internal static int F$n() => $n;" }) + "`n}`n" } },
	@{ Name = 'R2'; Gate = 'metrics'; Expect = 'R2'; Create = @{ 'purplex-agent/src/Purplex.Agent.Core/FaultParams.cs' = "namespace Purplex.Agent.Core;`n`ninternal static class FaultParams`n{`n    internal static int Add(int a, int b, int c, int d) => a + b + c + d;`n}`n" } },
	@{ Name = 'R3'; Gate = 'metrics'; Expect = 'R3'; Create = @{ 'purplex-agent/src/Purplex.Agent.Core/FaultComments.cs' = (Lines 35 { param($n) "// comment $n" }) + "`nnamespace Purplex.Agent.Core;`n`ninternal static class FaultComments`n{`n    internal static int F() => 1;`n}`n" } },
	@{ Name = 'cleanroom'; Gate = 'cleanroom'; Expect = 'cleanroom'; Create = @{ 'purplex-ldap/core/fault_name.cpp' = "int firewall_mode = 1;`n" } },
	# 내용은 깨끗하고 파일 이름에만 기존 이름이 있는 경우(RULE-001 리뷰 Major: 테스트 파일 이름으로 금지어가 다시 들어옴).
	@{ Name = 'cleanroom-path'; Gate = 'cleanroom'; Expect = 'fault_rpcfw_tests'; Create = @{ 'purplex-rules/tests/fault_rpcfw_tests.cpp' = "int fault_ok = 1;`n" } },
	# 패키지 정의와 실행기는 내용을 읽어야 잡습니다. 파일 경로는 깨끗해서 Expect 의 줄 번호가 내용 검사임을 보여 줍니다(INS-001 BR-32).
	@{ Name = 'cleanroom-wxs'; Gate = 'cleanroom'; Expect = 'install/fault_package\.wxs:1'; Create = @{ 'install/fault_package.wxs' = "<!-- rpcfw -->`n" } },
	@{ Name = 'cleanroom-cmd'; Gate = 'cleanroom'; Expect = 'build-msi\.cmd:\d+'; NeedsFile = $true; Edit = @{ 'build-msi.cmd' = { param($t) $t + "rem ldapfw`r`n" } } },
	# 기존 gRPC 통신 이름이 Collector 전송 코드에 남는 경우(COLL-001 7.1절, Q28).
	@{ Name = 'cleanroom-grpc'; Gate = 'cleanroom'; Expect = 'FaultCollectorSend\.cs:\d+'; Create = @{ 'purplex-agent/src/Purplex.Agent.Communication/FaultCollectorSend.cs' = "namespace Purplex.Agent.Communication;`n`ninternal sealed class GrpcChannelFactory`n{`n}`n" } },
	@{ Name = 'cleanroom-wal'; Gate = 'cleanroom'; Expect = 'FaultEventStore\.cs:\d+'; Create = @{ 'purplex-agent/src/Purplex.Agent.Infrastructure/FaultEventStore.cs' = "namespace Purplex.Agent.Infrastructure;`n`ninternal sealed class HybridQueueEngine`n{`n}`n" } },
	@{ Name = 'cleanroom-health'; Gate = 'cleanroom'; Expect = 'FaultHealthProbe\.cs:\d+'; Create = @{ 'purplex-agent/src/Purplex.Agent.Infrastructure/FaultHealthProbe.cs' = "namespace Purplex.Agent.Infrastructure;`n`ninternal sealed class SystemProbes`n{`n}`n" } },
	@{ Name = 'cleanroom-version'; Gate = 'cleanroom'; Expect = 'version\.props:\d+'; NeedsFile = $true; Edit = @{ 'version.props' = { param($t) $t + "<!-- ldapfw -->`n" } } },
	@{ Name = 'N1'; Gate = 'native-design'; Expect = 'N1'; Create = @{ 'purplex-rpc/host/fault_hook.cpp' = "int intercept_fault(void* a)`n{`n    return real_fault(a);`n}`n" } },
	@{ Name = 'N2'; Gate = 'native-design'; Expect = 'N2'; Create = @{ 'purplex-ldap/core/fault_twin.cpp' = (Lines 25 { param($n) "int twin$n = $n;" }); 'purplex-rpc/core/fault_twin.cpp' = (Lines 25 { param($n) "int twin$n = $n;" }) } },
	@{ Name = 'native-deps'; Gate = 'native-deps'; Expect = 'fault_deps'; Create = @{ 'purplex-rules/core/fault_deps.cpp' = "#include <windows.h>`nint fault_deps() { return 0; }`n" } },
	@{ Name = 'N3'; Gate = 'native-encoding'; Expect = 'N3'; Create = @{ 'purplex-rpc/core/fault_encoding.cpp' = "int a;`n// 설명 다`nint b;`n" } },
	@{ Name = 'spec-trace'; Gate = 'spec-trace'; Expect = 'HAR-900/S-01'; Create = @{ 'docs/specs/HAR-900-fault/spec.md' = "# HAR-900 fault`n`n상태: approved`n"; 'docs/specs/HAR-900-fault/scenarios.md' = "  @HAR-900/S-01 @unit`n  Scenario: x`n" } },
	# 스펙 이름을 맨 뒤로 정렬되게 지었습니다. 게이트 보고서는 끝의 30줄만 보여 주므로 다른 스펙의 위반에 밀리지 않습니다(HAR-002 BR-58).
	@{ Name = 'tier-placement'; Gate = 'spec-trace'; Expect = 'TIER-900/S-01 @integration 시나리오의 테스트가 등급 폴더 밖에 있음'; Create = @{ 'docs/specs/TIER-900-fault/spec.md' = "# TIER-900 fault`n`n상태: approved`n"; 'docs/specs/TIER-900-fault/scenarios.md' = "  @TIER-900/S-01 @integration @csharp`n  Scenario: x`n"; 'purplex-agent/tests/Purplex.Agent.Core.Tests/FaultTierTests.cs' = "public class FaultTierTests`n{`n    [Fact]`n    [Trait(`"Scenario`", `"TIER-900/S-01`")]`n    public void A() { }`n}`n" } },
	@{ Name = 'doc-wording'; Gate = 'doc-wording'; Expect = 'docs/fault_wording\.md:1'; Create = @{ 'docs/fault_wording.md' = "이 문서가 정본입니다.`n" } },
	# test-integrity 는 HEAD 와 비교하므로 대상은 HEAD 에 있고 작업 트리에서 바뀌지 않은 테스트 파일이어야 합니다(새 파일은 기준선이 없음).
	@{ Name = 'test-integrity'; Gate = 'test-integrity'; Expect = 'TI '; NeedsFile = $true; Edit = @{ 'tools/tests/Test-CheckNativeDeps.ps1' = { param($t) [regex]::new('(?m)^[ \t]*Assert-\w+[^\n]*\n').Replace($t, '', 1) } } },
	# 아키텍처 사례는 테스트 메서드 이름이 아니라 실패 메시지의 규칙 머리("[A4 " 등)로 판정합니다(HAR-001 BR-7·BR-48).
	# 결함 표본은 TreatWarningsAsErrors 빌드에서 분석기 경고 없이 컴파일돼야 합니다(빌드가 먼저 실패하면 규칙 머리가 나오지 않아 "놓침").
	@{ Name = 'A2'; Gate = 'architecture'; Expect = '\[A2 '; Full = $true; Create = @{ 'purplex-agent/src/Purplex.Agent.Core/FaultFileRead.cs' = "namespace Purplex.Agent.Core;`n`ninternal static class FaultFileRead`n{`n    internal static string Read(string path) => System.IO.File.ReadAllText(path);`n}`n" } },
	@{ Name = 'A4'; Gate = 'architecture'; Expect = '\[A4 '; Full = $true; Create = @{ 'purplex-agent/src/Purplex.Agent.Core/FaultStatic.cs' = "namespace Purplex.Agent.Core;`n`ninternal static class FaultStatic`n{`n    private static int _counter;`n`n    internal static int Next() => ++_counter;`n}`n" } },
	@{ Name = 'A5'; Gate = 'architecture'; Expect = '\[A5 '; Full = $true; Create = @{ 'purplex-agent/src/Purplex.Agent.Core/FaultInterop.cs' = "using System.Runtime.InteropServices;`n`nnamespace Purplex.Agent.Core;`n`ninternal static class FaultInterop`n{`n    [DllImport(`"purplex-fault.dll`")]`n    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]`n    internal static extern int Ping();`n}`n" } },
	@{ Name = 'A6'; Gate = 'architecture'; Expect = '\[A6 '; Full = $true; Create = @{ 'purplex-agent/src/Purplex.Agent.Core/FaultRecord.cs' = "namespace Purplex.Agent.Core;`n`ninternal sealed record FaultRecord`n{`n    internal int Value { get; set; }`n}`n" } },
	@{ Name = 'A8'; Gate = 'architecture'; Expect = '\[A8 '; Full = $true; Create = @{ 'purplex-agent/src/Purplex.Agent.Core/FaultCallback.cs' = "namespace Purplex.Agent.Core;`n`npublic sealed class FaultCallback`n{`n    public System.Action? OnChanged { get; set; }`n}`n" } },
	@{ Name = 'A9'; Gate = 'architecture'; Expect = '\[A9 '; Full = $true; Create = @{ 'purplex-agent/src/Purplex.Agent.Core/IFaultDefault.cs' = "namespace Purplex.Agent.Core;`n`npublic interface IFaultDefault`n{`n    int F() => 1;`n}`n" } },
	@{ Name = 'A10'; Gate = 'architecture'; Expect = '\[A10 '; Full = $true; Create = @{ 'purplex-agent/src/Purplex.Agent.Core/FaultStopper.cs' = "namespace Purplex.Agent.Core;`n`ninternal interface IFaultStop`n{`n    void Stop();`n}`n`ninternal sealed class FaultStopper : IFaultStop`n{`n    public void Stop()`n    {`n    }`n}`n" } },
	# 등급 프로젝트는 게이트가 실행하지 않으므로 컴파일 오류는 build 게이트가 잡아야 합니다(HAR-002 BR-17).
	@{ Name = 'tier-build'; Gate = 'build'; Expect = 'dotnet 빌드 실패'; Full = $true; Create = @{ 'purplex-agent/tests/Purplex.Agent.Integration.Tests/FaultBroken.cs' = "namespace Purplex.Agent.Integration.Tests;`n`ninternal static class FaultBroken`n{`n    internal static int F() => MissingName;`n}`n" } },
	# core 헤더만 바꿨는데 hook DLL(host/)의 호출이 모호해져 DLL 빌드만 깨지는 경우입니다(RPC-001 에서 실제로 있었던 C2668).
	# 모호한 호출은 CMake 가 공유 라이브러리 purplex-ldap 을 컴파일할 때만 정의하는 purplex_ldap_EXPORTS 로 감쌉니다(테스트 exe 도 windows.h 를
	# 포함하므로 _WINDOWS_ 로는 나눌 수 없음). 그래서 ctest 는 통과하고 게이트 build 만 실패해야 합니다.
	# Expect 는 "build 실패 + tests 통과 + C2668" 세 가지를 함께 확인합니다.
	@{ Name = 'hook-build'; Gate = 'tests,build'; Expect = '(?s)실패: build purplex-ldap → .+통과: tests purplex-ldap-tests .+C2668'; Full = $true; NeedsFile = $true; Edit = @{ 'purplex-ldap/core/event_line.h' = { param($t) $t + "`n#ifdef purplex_ldap_EXPORTS`nnamespace purplex_ldap {`ninline int fault_pick(long) { return 0; }`ninline int fault_pick(unsigned long) { return 1; }`ninline int fault_ambiguous() { return fault_pick(0); }`n}  // namespace purplex_ldap`n#endif`n" } } },
	# 공용 예시를 한쪽에 맞춰 바꾸면 C#·C++ 양쪽 계약 테스트가 함께 실패해야 합니다(AGT-001/S-02).
	@{ Name = 'contract'; Gate = 'tests'; Expect = 'EmptyRuleFixtureContractTests|ldap_empty_rule_fixture_is_accepted'; Full = $true; NeedsFile = $true; Edit = @{ 'contracts/rules/ldap-empty.json' = { param($t) $t.Replace('"LdapRuleSet"', '"LdapRuleSetChanged"') } } }
)

function New-FaultWorktree
{
	$wt = Join-Path ([IO.Path]::GetTempPath()) ('fault-injection-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
	& git -C $root worktree add --detach --quiet $wt HEAD 2>&1 | Out-Null
	# 커밋하지 않은 변경도 검사 대상이 되도록 작업 트리를 그대로 옮깁니다.
	$patch = Join-Path $wt '.fault-injection.patch'
	& git -C $root diff HEAD --binary "--output=$patch"
	if ((Test-Path -LiteralPath $patch) -and (Get-Item -LiteralPath $patch).Length -gt 0) { & git -C $wt apply --whitespace=nowarn $patch 2>&1 | Out-Null }
	Remove-Item -LiteralPath $patch -ErrorAction SilentlyContinue
	foreach ($rel in (& git -C $root -c core.quotepath=false ls-files --others --exclude-standard))
	{
		$target = Join-Path $wt $rel
		New-Item -ItemType Directory -Force (Split-Path -Parent $target) | Out-Null
		Copy-Item -LiteralPath (Join-Path $root $rel) -Destination $target -Force
	}
	$wt
}

# 결함을 넣고, 되돌릴 때 쓸 원래 내용(새 파일이면 $null)을 돌려줍니다.
function Add-Fault
{
	param([string]$Worktree, [hashtable]$Fault)
	$saved = @{}
	foreach ($rel in @(if ($Fault.Create) { $Fault.Create.Keys }))
	{
		$full = Join-Path $Worktree $rel
		New-Item -ItemType Directory -Force (Split-Path -Parent $full) | Out-Null
		$saved[$rel] = $null
		[IO.File]::WriteAllText($full, $Fault.Create[$rel], (New-Object Text.UTF8Encoding $false))
	}
	foreach ($rel in @(if ($Fault.Edit) { $Fault.Edit.Keys }))
	{
		$full = Join-Path $Worktree $rel
		$saved[$rel] = [IO.File]::ReadAllBytes($full)
		$text = [IO.File]::ReadAllText($full)
		[IO.File]::WriteAllText($full, (& $Fault.Edit[$rel] $text), (New-Object Text.UTF8Encoding $false))
	}
	$saved
}

function Remove-Fault
{
	param([string]$Worktree, [hashtable]$Saved)
	foreach ($rel in $Saved.Keys)
	{
		$full = Join-Path $Worktree $rel
		if ($null -eq $Saved[$rel]) { Remove-Item -LiteralPath $full -Force } else { [IO.File]::WriteAllBytes($full, $Saved[$rel]) }
	}
}

function Invoke-Fault
{
	param([string]$Worktree, [hashtable]$Fault)
	$saved = Add-Fault $Worktree $Fault
	try
	{
		$files = @($saved.Keys) -join ','
		$out = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'run-gates.ps1') -Root $Worktree -Files $files -Only $Fault.Gate 2>&1 | ForEach-Object { "$_" }
		$caught = $LASTEXITCODE -ne 0 -and (($out -join "`n") -match $Fault.Expect)
		@{ Name = $Fault.Name; Gate = $Fault.Gate; Caught = $caught; Output = ($out | Select-Object -Last 12) -join "`n" }
	}
	finally { Remove-Fault $Worktree $saved }
}

$selected = @($Cases | Where-Object { ($Full -or -not $_.Full) -and ($Case.Count -eq 0 -or $Case -contains $_.Name) })
$wt = New-FaultWorktree
try
{
	# Edit 사례의 대상 파일이 아직 없으면(greenfield) 결함을 넣을 수 없으므로 건너뜁니다.
	$runnable = @()
	$notReady = @()
	foreach ($fault in $selected)
	{
		$missing = @(if ($fault.Edit) { $fault.Edit.Keys | Where-Object { -not (Test-Path -LiteralPath (Join-Path $wt $_)) } })
		if ($missing.Count -gt 0) { $notReady += $fault } else { $runnable += $fault }
	}
	$results = @(foreach ($fault in $runnable) { Invoke-Fault $wt $fault })
}
finally
{
	& git -C $root worktree remove --force $wt 2>&1 | Out-Null
}

foreach ($r in $results)
{
	$mark = if ($r.Caught) { '[ OK ] 잡음  ' } else { '[MISS] 놓침  ' }
	Write-Host "$mark $($r.Name) → $($r.Gate)"
	if (-not $r.Caught) { Write-Host ($r.Output -replace '(?m)^', '        ') }
}
foreach ($f in $notReady) { Write-Host "[SKIP] 대상 파일 없음  $($f.Name) → $($f.Gate) (제품 코드가 생기면 실행됨)" }
$missed = @($results | Where-Object { -not $_.Caught }).Count
$skipped = @($Cases | Where-Object { $_.Full -and -not $Full -and ($Case.Count -eq 0 -or $Case -contains $_.Name) }).Count
Write-Host "결함 $($results.Count)개 중 $($results.Count - $missed)개를 잡음$(if ($notReady.Count -gt 0) { ", 대상 파일이 없어 건너뜀 $($notReady.Count)개" })$(if ($skipped -gt 0) { ", 빌드가 필요한 $skipped 개는 -Full 에서 실행" })"
exit ([int]($missed -gt 0))
