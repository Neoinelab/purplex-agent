# 게이트 실행(I/O). 대상은 AffectedTargets.ps1, 담당은 GateOwners.ps1, 보고는 GateReport.ps1 이 정합니다.
# 검사 도구는 이 하네스(HarnessRoot)의 것을, 검사 대상은 Request.Root 를 씁니다(결함 주입은 임시 worktree 를 대상으로 함).
# 네이티브는 CMake preset(msvc-x64)으로 구성·빌드하고 ctest 로 실행합니다(vcvars 불필요).
$script:HarnessRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$script:ConfigurePreset = 'msvc-x64'
$script:BuildConfig = 'Release'

function Get-Tail
{
	param([string[]]$Lines, [int]$Count)
	if (-not $Lines) { return '' }
	($Lines | Select-Object -Last $Count) -join "`n"
}

function New-GateResult
{
	param([hashtable]$Values)
	@{ Gate = $Values.Gate; Target = $Values.Target; Status = $Values.Status; Summary = $Values.Summary; Owner = $Values.Owner; Detail = $Values.Detail }
}

function Find-CMake
{
	$cmd = Get-Command cmake -ErrorAction SilentlyContinue
	if ($cmd) { return $cmd.Source }
	$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
	if (-not (Test-Path $vswhere)) { return $null }
	$vs = & $vswhere -latest -prerelease -products * -property installationPath | Select-Object -First 1
	$candidate = Join-Path "$vs" 'Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe'
	if (Test-Path $candidate) { $candidate } else { $null }
}

function Invoke-CsTestGate
{
	param([string]$Root, [string]$Project, [string]$Gate)
	$owner = if ($Gate -eq 'architecture') { '위반 타입의 소유자(core-engineer / adapter-engineer)' } else { Get-TestProjectOwner $Project }
	$dir = Join-Path $Root $Project
	if (-not (Test-Path -LiteralPath $dir)) { return }  # 아직 프로젝트가 없으면 건너뜁니다(greenfield).
	$out = & dotnet test $dir --nologo 2>&1 | ForEach-Object { "$_" }
	if ($LASTEXITCODE -eq 0)
	{
		$summary = ($out | Select-String -Pattern 'Passed!' | Select-Object -Last 1) -replace '^\s*', ''
		return New-GateResult @{ Gate = $Gate; Target = $Project; Status = 'pass'; Summary = $summary; Owner = $owner }
	}
	$relevant = $out | Where-Object {
		$_ -match '\S' -and $_ -notmatch '^\s*at (System|Microsoft|Xunit)\.' -and
		$_ -notmatch '(Determining projects|up-to-date for restore|NETSDK1057| -> |\[xUnit\.net [^\]]+\]\s+(Discover|Start|Finish))'
	}
	$failedLine = ($out | Select-String -Pattern '(Failed!|error [A-Z]+\d+)' | Select-Object -First 1)
	New-GateResult @{ Gate = $Gate; Target = $Project; Status = 'fail'; Summary = "$failedLine".Trim(); Owner = $owner; Detail = (Get-Tail $relevant 60) }
}

# 등급 프로젝트는 컴파일만 확인합니다. dotnet test 를 부르면 IsTestProject=false 라 빌드도 안 하고 성공합니다(HAR-002 BR-17·BR-19).
function Invoke-CsBuildGate
{
	param([string]$Root, [string]$Project)
	$dir = Join-Path $Root $Project
	if (-not (Test-Path -LiteralPath $dir)) { return }
	$out = & dotnet build $dir --nologo 2>&1 | ForEach-Object { "$_" }
	if ($LASTEXITCODE -eq 0) { return New-GateResult @{ Gate = 'build'; Target = $Project; Status = 'pass'; Summary = '빌드만 (등급 테스트는 tools/run-integration-tests.ps1)'; Owner = 'test-engineer' } }
	New-GateResult @{ Gate = 'build'; Target = $Project; Status = 'fail'; Summary = 'dotnet 빌드 실패'; Owner = 'test-engineer'; Detail = (Get-Tail ($out | Where-Object { $_ -match 'error' }) 30) }
}

function Initialize-CMake
{
	param([string]$CMake, [string]$Root)
	if (-not (Test-Path -LiteralPath (Join-Path $Root 'CMakeLists.txt'))) { return 'no-project' }
	$buildDir = Join-Path $Root "build\$script:ConfigurePreset"
	if (-not (Test-Path -LiteralPath (Join-Path $buildDir 'CMakeCache.txt')))
	{
		& $CMake --preset $script:ConfigurePreset -S $Root 2>&1 | Out-Null
		if ($LASTEXITCODE -ne 0) { return 'configure-failed' }
	}
	'ok'
}

# 아직 정의되지 않은 CMake 타깃(greenfield, 모듈 미구현)은 빌드가 "does not exist"/MSB1009 로 실패합니다. 그건 결함이 아니라 미존재이므로 건너뜁니다.
function Test-TargetMissing { param([string[]]$Output) ($Output -join "`n") -match 'MSB1009|does not exist|No rule to make target|target .* not found' }

# 구성된 빌드 트리에 등록된 ctest 이름 목록(없으면 빈 배열).
function Get-CTestNames
{
	param([string]$CTest, [string]$BuildDir)
	if (-not $CTest) { return @() }
	$out = & $CTest --test-dir $BuildDir -C $script:BuildConfig -N 2>&1 | ForEach-Object { "$_" }
	@($out | ForEach-Object { if ($_ -match '^\s*Test\s+#\d+:\s+(\S+)') { $Matches[1] } })
}

function Invoke-NativeGates
{
	param([string]$Root, [hashtable]$Targets)
	if ($Targets.NativeTests.Count -eq 0 -and $Targets.NativeBuilds.Count -eq 0) { return }
	$cmake = Find-CMake
	if (-not $cmake)
	{
		return New-GateResult @{ Gate = 'tests'; Target = 'native'; Status = 'blocked'; Summary = 'cmake.exe 를 찾지 못함(VS CMake 구성요소) — 네이티브 변경 미검증'; Owner = '사람' }
	}
	$state = Initialize-CMake $cmake $Root
	if ($state -eq 'no-project') { return }  # 네이티브 모듈이 아직 없으면 건너뜁니다.
	if ($state -eq 'configure-failed')
	{
		return New-GateResult @{ Gate = 'tests'; Target = 'native'; Status = 'fail'; Summary = 'CMake 구성 실패'; Owner = 'native-engineer' }
	}
	$buildDir = Join-Path $Root "build\$script:ConfigurePreset"
	$ctest = if ($cmake) { Join-Path (Split-Path -Parent $cmake) 'ctest.exe' }
	if (-not (Test-Path $ctest)) { $ctest = (Get-Command ctest -ErrorAction SilentlyContinue).Source }
	$knownTests = Get-CTestNames $ctest $buildDir
	foreach ($test in $Targets.NativeTests)
	{
		if ($knownTests -notcontains $test) { continue }  # 아직 구현되지 않은 테스트 타깃은 건너뜁니다.
		$build = & $cmake --build $buildDir --config $script:BuildConfig --target $test 2>&1 | ForEach-Object { "$_" }
		if ($LASTEXITCODE -ne 0)
		{
			if (Test-TargetMissing $build) { continue }
			New-GateResult @{ Gate = 'tests'; Target = $test; Status = 'fail'; Summary = 'CMake 빌드 실패'; Owner = (Get-TestProjectOwner $test); Detail = (Get-Tail ($build | Where-Object { $_ -match 'error|Error' }) 30) }
			continue
		}
		$run = & $ctest --test-dir $buildDir -C $script:BuildConfig -R "^$([regex]::Escape($test))`$" --output-on-failure 2>&1 | ForEach-Object { "$_" }
		if ($LASTEXITCODE -eq 0) { New-GateResult @{ Gate = 'tests'; Target = $test; Status = 'pass'; Summary = 'ctest 통과'; Owner = (Get-TestProjectOwner $test) } }
		else { New-GateResult @{ Gate = 'tests'; Target = $test; Status = 'fail'; Summary = 'ctest 실패'; Owner = (Get-TestProjectOwner $test); Detail = (Get-Tail $run 40) } }
	}
	foreach ($lib in $Targets.NativeBuilds)
	{
		$build = & $cmake --build $buildDir --config $script:BuildConfig --target $lib 2>&1 | ForEach-Object { "$_" }
		if ($LASTEXITCODE -eq 0) { New-GateResult @{ Gate = 'build'; Target = $lib; Status = 'pass'; Summary = '빌드만 (자동 테스트 없음)'; Owner = 'native-engineer' }; continue }
		if (Test-TargetMissing $build) { continue }  # 아직 없는 라이브러리 타깃은 건너뜁니다.
		New-GateResult @{ Gate = 'build'; Target = $lib; Status = 'fail'; Summary = 'CMake 빌드 실패'; Owner = 'native-engineer'; Detail = (Get-Tail ($build | Where-Object { $_ -match 'error|Error' }) 30) }
	}
}

# C# 테스트가 P/Invoke 로 부를 네이티브 DLL 을 먼저 빌드합니다. 깨끗한 트리에서 래퍼 테스트가 DLL 없음으로 실패하지 않게 합니다.
function Invoke-NativePrerequisites
{
	param([string]$Root, [string[]]$Libraries)
	if (@($Libraries).Count -eq 0) { return }
	$cmake = Find-CMake
	if (-not $cmake) { return New-GateResult @{ Gate = 'build'; Target = 'native-prerequisite'; Status = 'blocked'; Summary = 'cmake.exe 를 찾지 못해 C# 테스트가 쓸 네이티브 DLL 을 빌드하지 못함'; Owner = '사람' } }
	$state = Initialize-CMake $cmake $Root
	if ($state -eq 'no-project') { return }
	if ($state -eq 'configure-failed') { return New-GateResult @{ Gate = 'build'; Target = 'native-prerequisite'; Status = 'fail'; Summary = 'CMake 구성 실패'; Owner = 'native-engineer' } }
	$buildDir = Join-Path $Root "build\$script:ConfigurePreset"
	foreach ($lib in $Libraries)
	{
		$build = & $cmake --build $buildDir --config $script:BuildConfig --target $lib 2>&1 | ForEach-Object { "$_" }
		if ($LASTEXITCODE -eq 0 -or (Test-TargetMissing $build)) { continue }
		New-GateResult @{ Gate = 'build'; Target = $lib; Status = 'fail'; Summary = 'C# 테스트 선행 빌드 실패'; Owner = 'native-engineer'; Detail = (Get-Tail ($build | Where-Object { $_ -match 'error|Error' }) 30) }
	}
}

function Invoke-MetricsGate
{
	param([string]$Root, [hashtable]$Targets)
	$files = @($Targets.MetricFiles | Where-Object { Test-Path -LiteralPath (Join-Path $Root $_) })
	if (-not $Targets.MetricsFull -and $files.Count -eq 0) { return }
	. (Join-Path $script:HarnessRoot 'tools\metrics\Invoke-MetricsCheck.ps1')
	$check = Invoke-MetricsCheck @{ Root = $Root; Mode = 'Check'; Files = $(if ($Targets.MetricsFull) { @() } else { $files }); BaselinePath = (Join-Path $Root 'tools\metrics-baseline.json') }
	$target = if ($Targets.MetricsFull) { '전체' } else { "$($files.Count) files" }
	$text = $check.Lines -join "`n"
	if ($check.ExitCode -eq 0) { return New-GateResult @{ Gate = 'metrics'; Target = $target; Status = 'pass'; Summary = 'R1~R3'; Owner = '-' } }
	$owners = (Get-OwnersFromText $text) -join ', '
	New-GateResult @{ Gate = 'metrics'; Target = $target; Status = 'fail'; Summary = '구조 제한 위반 — 새 파일/타입 분리, 파라미터 객체. baseline 편집 금지'; Owner = $owners; Detail = $text }
}

function Invoke-CleanroomGate
{
	param([string]$Root, [hashtable]$Targets)
	$files = @($Targets.CleanroomFiles | Where-Object { Test-Path -LiteralPath (Join-Path $Root $_) })
	if (-not $Targets.CleanroomFull -and $files.Count -eq 0) { return }
	$script = Join-Path $script:HarnessRoot 'tools\check-cleanroom.ps1'
	if (-not (Test-Path $script)) { return }
	$fileArgs = if ($Targets.CleanroomFull) { @() } else { @('-Files', ($files -join ',')) }
	$out = & powershell -NoProfile -ExecutionPolicy Bypass -File $script @('-Root', $Root) @fileArgs 2>&1 | ForEach-Object { "$_" }
	if ($LASTEXITCODE -eq 0) { return New-GateResult @{ Gate = 'cleanroom'; Target = $(if ($Targets.CleanroomFull) { '전체' } else { "$($files.Count) files" }); Status = 'pass'; Summary = (Get-Tail $out 1); Owner = '-' } }
	$owners = (Get-OwnersFromText ($out -join "`n")) -join ', '
	New-GateResult @{ Gate = 'cleanroom'; Target = "$($files.Count) files"; Status = 'fail'; Summary = '기존 제품과 닮은 식별자 — 새 이름으로 바꾸세요(허용은 tools/cleanroom/allowed-identifiers.txt)'; Owner = $owners; Detail = (Get-Tail $out 30) }
}

$script:ScriptGateNames = @{
	'tools/check-native-deps.ps1'     = @('native-deps', 'native-engineer')
	'tools/check-native-design.ps1'   = @('native-design', 'native-engineer')
	'tools/check-spec-trace.ps1'      = @('spec-trace', 'test-engineer / spec-writer')
	'tools/check-native-encoding.ps1' = @('native-encoding', 'native-engineer')
	'tools/check-test-integrity.ps1'  = @('test-integrity', 'test-engineer (승인된 동작 변경이면 사람)')
	'tools/check-doc-wording.ps1'     = @('doc-wording', 'spec-writer / 메인 세션')
}

function Invoke-ScriptGate
{
	param([string]$Root, [string]$Script, [string[]]$Arguments = @())
	$isChecker = $script:ScriptGateNames.ContainsKey($Script)
	$names = if ($isChecker) { $script:ScriptGateNames[$Script] } else { @('tools', '메인 세션(사람 승인)') }
	$all = if ($isChecker) { @('-Root', $Root) + $Arguments } else { $Arguments }
	$out = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $script:HarnessRoot $Script) @all 2>&1 | ForEach-Object { "$_" }
	if ($LASTEXITCODE -eq 0) { return New-GateResult @{ Gate = $names[0]; Target = $Script; Status = 'pass'; Summary = (Get-Tail $out 1); Owner = $names[1] } }
	New-GateResult @{ Gate = $names[0]; Target = $Script; Status = 'fail'; Summary = "exit $LASTEXITCODE"; Owner = $names[1]; Detail = (Get-Tail $out 30) }
}

# Request: Root, Targets(Get-AffectedTargets 결과), Only(게이트 이름 목록, 비우면 전부), Base(테스트 무결성 비교 기준, 기본 HEAD)
function Invoke-Gates
{
	param([hashtable]$Request)
	$root = $Request.Root
	$t = $Request.Targets
	$only = @($Request.Only | Where-Object { $_ })
	$want = { param($gate) $only.Count -eq 0 -or $only -contains $gate }
	$scripts = @($t.ScriptChecks)
	if ($t.SpecTrace) { $scripts += 'tools/check-spec-trace.ps1' }
	Push-Location $root
	try
	{
		if (& $want 'metrics') { Invoke-MetricsGate $root $t }
		if (& $want 'cleanroom') { Invoke-CleanroomGate $root $t }
		foreach ($path in $scripts)
		{
			$gate = if ($script:ScriptGateNames.ContainsKey($path)) { $script:ScriptGateNames[$path][0] } else { 'tools' }
			if (& $want $gate) { Invoke-ScriptGate $root $path }
		}
		if ($t.TestIntegrity -and (& $want 'test-integrity'))
		{
			$base = if ($Request.Base) { $Request.Base } else { 'HEAD' }
			Invoke-ScriptGate $root 'tools/check-test-integrity.ps1' @('-Base', $base)
		}
		if (& $want 'tests') { Invoke-NativePrerequisites $root @($t.NativePrerequisites) }
		if ((& $want 'architecture') -and $t.Architecture) { Invoke-CsTestGate $root 'purplex-agent/tests/Purplex.Agent.Architecture.Tests' 'architecture' }
		if (& $want 'tests') { foreach ($p in $t.CsTests) { Invoke-CsTestGate $root $p 'tests' } }
		if (& $want 'build') { foreach ($p in $t.CsBuilds) { Invoke-CsBuildGate $root $p } }
		# -Only build 면 hook DLL 빌드만, -Only tests 면 ctest 만 돌려 결함 주입이 게이트 하나를 따로 확인할 수 있게 합니다.
		$native = $t.Clone()
		if (-not (& $want 'tests')) { $native.NativeTests = @() }
		if (-not (& $want 'build')) { $native.NativeBuilds = @() }
		Invoke-NativeGates $root $native
	}
	finally { Pop-Location }
}
