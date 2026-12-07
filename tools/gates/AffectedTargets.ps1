# 변경 파일 → 실행할 게이트 대상 매핑(루트 AGENTS.md 의 Tests 표). tools\run-gates.ps1 과 Stop hook 이 함께 씁니다.
# 네이티브 대상은 CMake/ctest 이름입니다: 테스트 실행 타깃 <모듈>-tests, 빌드만 하는 라이브러리 타깃 <모듈>.

$script:CsTestNames = @('Communication', 'Core', 'Injection', 'Service')
$script:NativeModules = @('purplex-rules', 'purplex-hostkit', 'purplex-ldap', 'purplex-rpc')
$script:NativeScriptChecks = @('tools/check-native-deps.ps1', 'tools/check-native-design.ps1', 'tools/check-native-encoding.ps1')
$script:TestSources = '^(purplex-agent|purplex-rules|purplex-hostkit|purplex-ldap|purplex-rpc|tools)/tests/'
# 등급 프로젝트(HAR-002)는 게이트가 실행하지 않고 컴파일만 확인합니다. 실행은 tools/run-integration-tests.ps1 이 합니다.
$script:TierCsProjects = @('purplex-agent/tests/Purplex.Agent.Integration.Tests', 'purplex-agent/tests/Purplex.Agent.Functional.Tests')

# 네이티브 모듈 → 그 모듈 코드가 바뀌면 다시 돌려야 하는 ctest 대상. purplex-rules·purplex-hostkit 은 두 hook DLL 이 링크합니다.
$script:NativeTestTargets = @{
	'purplex-rules'   = @('purplex-rules-tests', 'purplex-ldap-tests', 'purplex-rpc-tests')
	'purplex-hostkit' = @('purplex-hostkit-tests', 'purplex-rules-tests', 'purplex-ldap-tests', 'purplex-rpc-tests')
	'purplex-ldap'    = @('purplex-ldap-tests')
	'purplex-rpc'     = @('purplex-rpc-tests')
}
# hook DLL(host/ 껍데기를 담은 CMake 대상). 자동 테스트가 없으므로(@manual) 게이트 build 가 컴파일만 확인합니다.
$script:HookDlls = @('purplex-ldap', 'purplex-rpc')
# 모듈 → 그 모듈 코드를 링크하는 hook DLL. ctest 는 host/ 를 컴파일하지 않으므로 core 만 바뀌어도 DLL 이 깨질 수 있습니다
# (RPC-001 에서 core 헤더를 바꾼 뒤 host 의 호출이 모호해져 DLL 만 빌드에 실패한 일이 있음).
$script:HookDllTargets = @{
	'purplex-rules'   = $script:HookDlls
	'purplex-hostkit' = $script:HookDlls
	'purplex-ldap'    = @('purplex-ldap')
	'purplex-rpc'     = @('purplex-rpc')
}
# purplex-rules.dll 을 P/Invoke 로 부르는 C# 테스트. 규칙 코어가 바뀌면 함께 돌리고, 돌리기 전에 DLL 을 빌드합니다(csproj 가 빌드 출력에서 복사).
$script:RulesConsumerCsTests = @('purplex-agent/tests/Purplex.Agent.Core.Tests', 'purplex-agent/tests/Purplex.Agent.Service.Tests')

# 경계 계약 fixture(contracts/<종류>/) → 네이티브 ctest 대상. 모르는 종류는 네이티브 전부. C# 은 항상 Core.Tests.
$script:ContractRules = @{
	'rules'              = @('purplex-rules-tests', 'purplex-ldap-tests', 'purplex-rpc-tests')
	'ldap-event'         = @('purplex-ldap-tests')
	'rpc-event'          = @('purplex-rpc-tests')
	'rpc-injection'      = @()  # injection 출력은 C#(Core)만 쓰고 네이티브는 읽지 않음(RPC-002 4절)
	'shared-rule-memory' = @('purplex-hostkit-tests', 'purplex-ldap-tests', 'purplex-rpc-tests')
	'hook-config'        = @('purplex-rules-tests', 'purplex-ldap-tests')
	'test-report'        = @('purplex-hostkit-tests')
	'portal-ws'          = @()  # 포털 메시지 예시는 C#만 읽고 씀. 포털 쪽 코드는 저장소 밖(PORTAL-001 4.2절)
	'portal-rest'        = @()  # 포털 REST 응답 예시. 읽는 쪽은 C#(PORTAL-003 4.3절)
	'collector-grpc'     = @()  # Collector gRPC 규격과 예시. 쓰는 쪽은 C#(Communication), 읽는 쪽 Collector는 저장소 밖(COLL-001 4.2절)
	'event-wal'          = @()  # WAL 디스크 형식 예시. 쓰는 쪽·읽는 쪽 모두 에이전트(C#)이고 네이티브는 읽지 않음(PIPE-001 4.9절)
	'agent-health'       = @()  # 상태 파일·status·offsets 출력·지표 텍스트 예시. 쓰는 쪽·읽는 쪽 모두 에이전트(C#)(HEALTH-001 4.8절)
}
# Core.Tests 말고 fixture 를 읽는 C# 테스트가 더 있는 계약 종류. 포털 메시지는 Core(형식)와 Service(조립), Communication(REST) 테스트가 함께 읽습니다.
$script:ContractExtraCsTests = @{
	'portal-ws'   = @('purplex-agent/tests/Purplex.Agent.Service.Tests', 'purplex-agent/tests/Purplex.Agent.Communication.Tests')
	'portal-rest' = @('purplex-agent/tests/Purplex.Agent.Service.Tests', 'purplex-agent/tests/Purplex.Agent.Communication.Tests')
	'collector-grpc' = @('purplex-agent/tests/Purplex.Agent.Service.Tests', 'purplex-agent/tests/Purplex.Agent.Communication.Tests')
	'event-wal'   = @('purplex-agent/tests/Purplex.Agent.Service.Tests')
	'agent-health' = @('purplex-agent/tests/Purplex.Agent.Service.Tests')
}
# fixture 가 바뀌면 컴파일까지 확인할 등급 프로젝트. Collector 루프백 시험(integration)이 proto 에서 만든 코드를 씁니다(COLL-001 BR-80).
$script:ContractCsBuilds = @{
	'collector-grpc' = @('purplex-agent/tests/Purplex.Agent.Integration.Tests')
}
$script:IgnoredPath = '(^|/)(bin|obj|build|TestResults|third_party|packages)/'
$script:NativeSource = '^purplex-(rules|hostkit|ldap|rpc)/.+\.(cpp|cc|cxx|c|h|hpp|inl)$'
$script:SpecTraceInputs = '^docs/specs/|^(purplex-agent|purplex-rules|purplex-hostkit|purplex-ldap|purplex-rpc|tools)/tests/|^docs/e2e-test-scenario\.md$|^tools/check-spec-trace\.ps1$'
$script:DocWordingCheck = 'tools/check-doc-wording.ps1'
$script:DocWordingInputs = '^docs/.+\.md$|^tools/docs/|^tools/check-doc-wording\.ps1$'

# 하네스 도구 → 그 도구의 자체 테스트. Strip.ps1 은 메트릭·네이티브 설계·무결성 검사가 함께 씁니다.
$script:ToolTestRules = @(
	@('^tools/(check-code-metrics|metrics/|tests/Test-CheckCodeMetrics)', 'tools/tests/Test-CheckCodeMetrics.ps1'),
	@('^tools/(check-native-deps|tests/Test-CheckNativeDeps)', 'tools/tests/Test-CheckNativeDeps.ps1'),
	@('^tools/(check-native-design|metrics/Strip\.ps1|tests/Test-CheckNativeDesign)', 'tools/tests/Test-CheckNativeDesign.ps1'),
	@('^tools/(check-native-encoding|tests/Test-CheckNativeEncoding)', 'tools/tests/Test-CheckNativeEncoding.ps1'),
	@('^tools/(check-test-integrity|metrics/Strip\.ps1|tests/Test-CheckTestIntegrity)', 'tools/tests/Test-CheckTestIntegrity.ps1'),
	@('^tools/(check-spec-trace|tests/Test-CheckSpecTrace)', 'tools/tests/Test-CheckSpecTrace.ps1'),
	@('^tools/(check-cleanroom|cleanroom/|tests/Test-CheckCleanroom)', 'tools/tests/Test-CheckCleanroom.ps1'),
	@('^tools/(check-doc-wording|docs/|tests/Test-CheckDocWording)', 'tools/tests/Test-CheckDocWording.ps1'),
	@('^tools/(run-gates|gates/|tests/Test-RunGates)', 'tools/tests/Test-RunGates.ps1'),
	@('^(\.claude/hooks/guard|tools/tests/Test-GuardRules)', 'tools/tests/Test-GuardRules.ps1'),
	@('^(install/[^/]+\.ps1$|install/(?!publish/).+\.(wxs|wxl|wxi|wixproj)$|build-msi\.cmd$|version\.props$|contracts/rules/appendix-b/|tools/tests/Test-InstallBuild)', 'tools/tests/Test-InstallBuild.ps1'),
	@('^(tools/run-integration-tests\.ps1$|tools/integration/|contracts/test-report/|tools/tests/Test-RunIntegrationTests)', 'tools/tests/Test-RunIntegrationTests.ps1'),
	@('^(CMakePresets\.json$|\.gitignore$|purplex-agent/[^/]+\.(sln|slnx)$|purplex-agent/tests/Purplex\.Agent\.(Integration\.Tests|Functional\.Tests|TestEnvironment)/|tools/integration/|tools/tests/Test-TestTiers)', 'tools/tests/Test-TestTiers.ps1')
)

function New-TargetSets
{
	$sets = @{}
	foreach ($name in 'CsTests', 'CsBuilds', 'NativeTests', 'NativeBuilds', 'MetricFiles', 'ScriptChecks', 'CleanroomFiles')
	{
		$sets[$name] = New-Object 'System.Collections.Generic.SortedSet[string]'
	}
	$sets.Architecture = $false
	$sets.SpecTrace = $false
	$sets.TestIntegrity = $false
	$sets.MetricsFull = $false
	$sets
}

function Add-CsTargets
{
	param([hashtable]$Sets, [string]$File)
	$all = $script:CsTestNames | ForEach-Object { "purplex-agent/tests/Purplex.Agent.$_.Tests" }
	$tierBuilds = { $script:TierCsProjects | ForEach-Object { [void]$Sets.CsBuilds.Add($_) } }
	if ($File -match '^purplex-agent/[^/]+\.(props|sln|slnx)$' -or $File -eq '.editorconfig')
	{
		$all | ForEach-Object { [void]$Sets.CsTests.Add($_) }
		$Sets.Architecture = $true
		& $tierBuilds
	}
	elseif ($File -match '^purplex-agent/src/Purplex\.Agent\.([^/]+)/')
	{
		$Sets.Architecture = $true
		& $tierBuilds
		switch ($Matches[1])
		{
			'Core' { $all | ForEach-Object { [void]$Sets.CsTests.Add($_) } }
			'Infrastructure' { [void]$Sets.CsTests.Add('purplex-agent/tests/Purplex.Agent.Core.Tests') }
			default { [void]$Sets.CsTests.Add("purplex-agent/tests/Purplex.Agent.$($Matches[1]).Tests") }
		}
	}
	elseif ($File -match '^purplex-agent/tests/Purplex\.Agent\.Architecture\.Tests/') { $Sets.Architecture = $true }
	elseif ($File -match '^(purplex-agent/tests/Purplex\.Agent\.(Integration|Functional)\.Tests)/') { [void]$Sets.CsBuilds.Add($Matches[1]) }
	elseif ($File -match '^purplex-agent/tests/Purplex\.Agent\.TestEnvironment/')
	{
		[void]$Sets.CsTests.Add('purplex-agent/tests/Purplex.Agent.Core.Tests')
		& $tierBuilds
	}
	elseif ($File -match '^(purplex-agent/tests/Purplex\.Agent\.[^/]+\.Tests)/') { [void]$Sets.CsTests.Add($Matches[1]) }
	elseif ($File -match '^purplex-agent/proto/') { [void]$Sets.CsTests.Add('purplex-agent/tests/Purplex.Agent.Communication.Tests') }
}

function Add-NativeTargets
{
	param([hashtable]$Sets, [string]$File)
	$addHookDlls = { param($module) $script:HookDllTargets[$module] | ForEach-Object { [void]$Sets.NativeBuilds.Add($_) } }
	if ($File -in 'CMakeLists.txt', 'CMakePresets.json')
	{
		$script:NativeModules | ForEach-Object { [void]$Sets.NativeTests.Add("$_-tests") }
		$script:HookDlls | ForEach-Object { [void]$Sets.NativeBuilds.Add($_) }
		return
	}
	# version.props 는 CMake 가 네이티브 DLL 버전 리소스를 만드는 입력이라, 값이 틀리면 구성부터 실패합니다(INS-004).
	if ($File -eq 'version.props')
	{
		$script:HookDlls | ForEach-Object { [void]$Sets.NativeBuilds.Add($_) }
		return
	}
	if ($File -match '^(purplex-(rules|hostkit|ldap|rpc))/tests/integration/')
	{
		[void]$Sets.NativeBuilds.Add("$($Matches[1])-integration-tests")
		return
	}
	if ($File -match '^(purplex-(rules|hostkit|ldap|rpc))/(core|host|tests)/')
	{
		$module = $Matches[1]
		$sub = $Matches[3]
		# host/ 는 자동 테스트가 없어 DLL 빌드만, core/ 는 테스트와 그 core 를 링크하는 DLL 빌드, tests/ 는 테스트만 합니다.
		# purplex-hostkit/host 는 두 hook DLL 이 함께 링크하는 Win32 부품이라 두 DLL 을 빌드합니다(RPC-003 BR-1).
		if ($sub -ne 'host')
		{
			$script:NativeTestTargets[$module] | ForEach-Object { [void]$Sets.NativeTests.Add($_) }
		}
		if ($sub -ne 'tests') { & $addHookDlls $module }
		if ($module -eq 'purplex-rules' -and $sub -eq 'core') { $script:RulesConsumerCsTests | ForEach-Object { [void]$Sets.CsTests.Add($_) } }
		return
	}
	if ($File -match '^(purplex-(rules|hostkit|ldap|rpc))/(CMakeLists\.txt|[^/]+\.cmake)$')
	{
		$module = $Matches[1]
		$script:NativeTestTargets[$module] | ForEach-Object { [void]$Sets.NativeTests.Add($_) }
		& $addHookDlls $module
		if ($module -eq 'purplex-rules') { $script:RulesConsumerCsTests | ForEach-Object { [void]$Sets.CsTests.Add($_) } }
		return
	}
	if ($File -match '^contracts/([^/]+)/')
	{
		$tests = if ($script:ContractRules.ContainsKey($Matches[1])) { $script:ContractRules[$Matches[1]] } else { $script:NativeModules | ForEach-Object { "$_-tests" } }
		$tests | ForEach-Object { [void]$Sets.NativeTests.Add($_) }
		[void]$Sets.CsTests.Add('purplex-agent/tests/Purplex.Agent.Core.Tests')
		if ($script:ContractExtraCsTests.ContainsKey($Matches[1])) { $script:ContractExtraCsTests[$Matches[1]] | ForEach-Object { [void]$Sets.CsTests.Add($_) } }
		if ($script:ContractCsBuilds.ContainsKey($Matches[1])) { $script:ContractCsBuilds[$Matches[1]] | ForEach-Object { [void]$Sets.CsBuilds.Add($_) } }
	}
}

function Add-OtherTargets
{
	param([hashtable]$Sets, [string]$File)
	if ($File -match '\.(cs|cpp|cc|cxx|c|h|hpp)$' -and $File -match '^(purplex-agent|purplex-rules|purplex-hostkit|purplex-ldap|purplex-rpc|install)/' -and $File -notmatch '(^|/)tests?/|\.Tests/')
	{
		[void]$Sets.MetricFiles.Add($File)
	}
	# check-cleanroom 은 대상 폴더의 모든 파일 경로(테스트 포함)와 코드·WiX·CMake 내용을 보므로 확장자·tests 로 거르지 않습니다.
	if (($File -match '^(purplex-agent|purplex-rules|purplex-hostkit|purplex-ldap|purplex-rpc|install|contracts)/' -or $File -match '^(CMakeLists\.txt|CMakePresets\.json|build-msi\.cmd|version\.props)$') -and $File -notmatch $script:IgnoredPath -and $File -notmatch '^install/publish/')
	{
		[void]$Sets.CleanroomFiles.Add($File)
	}
	if ($File -match $script:NativeSource) { $script:NativeScriptChecks | ForEach-Object { [void]$Sets.ScriptChecks.Add($_) } }
	foreach ($rule in $script:ToolTestRules) { if ($File -match $rule[0]) { [void]$Sets.ScriptChecks.Add($rule[1]) } }
	if ($File -match $script:SpecTraceInputs) { $Sets.SpecTrace = $true }
	if ($File -match $script:DocWordingInputs) { [void]$Sets.ScriptChecks.Add($script:DocWordingCheck) }
	if ($File -match $script:TestSources) { $Sets.TestIntegrity = $true }
}

function Add-AllTargets
{
	param([hashtable]$Sets)
	$script:CsTestNames | ForEach-Object { [void]$Sets.CsTests.Add("purplex-agent/tests/Purplex.Agent.$_.Tests") }
	$script:NativeModules | ForEach-Object { [void]$Sets.NativeTests.Add("$_-tests") }
	$script:HookDlls | ForEach-Object { [void]$Sets.NativeBuilds.Add($_) }
	$script:TierCsProjects | ForEach-Object { [void]$Sets.CsBuilds.Add($_) }
	$script:NativeModules | ForEach-Object { [void]$Sets.NativeBuilds.Add("$_-integration-tests") }
	$script:NativeScriptChecks | ForEach-Object { [void]$Sets.ScriptChecks.Add($_) }
	$script:ToolTestRules | ForEach-Object { [void]$Sets.ScriptChecks.Add($_[1]) }
	[void]$Sets.ScriptChecks.Add($script:DocWordingCheck)
	$Sets.Architecture = $true
	$Sets.SpecTrace = $true
	$Sets.TestIntegrity = $true
	$Sets.MetricsFull = $true
	$Sets.CleanroomFull = $true
}

# Request: Root, Files(저장소 기준 상대 경로), All
function Get-AffectedTargets
{
	param([hashtable]$Request)
	$sets = New-TargetSets
	$sets.CleanroomFull = $false
	if ($Request.All) { Add-AllTargets $sets }
	foreach ($raw in @($Request.Files))
	{
		if (-not $raw) { continue }
		$file = $raw -replace '\\', '/'
		if ($file -match $script:IgnoredPath) { continue }
		Add-CsTargets $sets $file
		Add-NativeTargets $sets $file
		Add-OtherTargets $sets $file
	}
	$prerequisites = @(if (@($sets.CsTests | Where-Object { $script:RulesConsumerCsTests -contains $_ }).Count -gt 0) { 'purplex-rules' })
	@{
		CsTests        = @($sets.CsTests)
		CsBuilds       = @($sets.CsBuilds)
		NativePrerequisites = $prerequisites
		Architecture   = $sets.Architecture
		NativeTests    = @($sets.NativeTests)
		NativeBuilds   = @($sets.NativeBuilds)
		MetricFiles    = @($sets.MetricFiles)
		MetricsFull    = $sets.MetricsFull
		ScriptChecks   = @($sets.ScriptChecks)
		SpecTrace      = $sets.SpecTrace
		TestIntegrity  = $sets.TestIntegrity
		CleanroomFiles = @($sets.CleanroomFiles)
		CleanroomFull  = $sets.CleanroomFull
	}
}

function Test-NoTargets
{
	param([hashtable]$Targets)
	-not ($Targets.CsTests.Count -or $Targets.CsBuilds.Count -or $Targets.Architecture -or $Targets.NativeTests.Count -or $Targets.NativeBuilds.Count -or
		$Targets.MetricFiles.Count -or $Targets.MetricsFull -or $Targets.ScriptChecks.Count -or $Targets.SpecTrace -or
		$Targets.TestIntegrity -or $Targets.CleanroomFiles.Count -or $Targets.CleanroomFull)
}
