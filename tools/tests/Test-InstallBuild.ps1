# install\build.ps1 테스트 (AGT-001 S-33~S-35, INS-001 S-01~S-22·S-36~S-41, INS-002 S-27~S-36, INS-003 S-35~S-40, INS-004 S-01~S-26·S-37·S-38, INS-005 S-01~S-09·S-21). 실행: powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-InstallBuild.ps1
# INS-001 사례는 실제 WiX·dotnet·빌드·msiexec를 실행하지 않는다. 7단계는 점(.)으로 불러온 함수를 같은 이름으로 다시 정의해 대체하고,
# build-msi.cmd 사례만 임시 폴더의 가짜 저장소(또는 -DryRun)로 자식 프로세스를 돌린다. 없는 파일 때문에 중간에 죽지 않고 실패만 센다.
# build.ps1 이 지켜야 할 모양(스펙 BR-39~BR-44):
#   - 점(.)으로 불러오면 함수만 정의하고 아무것도 실행하지 않는다(다른 tools 스크립트와 같은 가드).
#   - Invoke-BuildSteps -Steps <단계 배열> : 종료 코드(int)를 돌려준다. 단계 = @{ Name; Action; Skip }.
#       Action 은 종료 코드를 돌려주는 스크립트 블록, Skip 이 참이면 Action 을 부르지 않고 SkipReason 을 넣은 건너뜀 경고를 쓴다(INS-004 BR-25).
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
	'[6/8] 코드 서명: 건너뜀 (서명 인수 없음)',
	'[7/8] MSI 생성',
	'[8/8] MSI 서명: 건너뜀 (서명 인수 없음)'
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
	@{ Name = 'b 서명'; Skip = $true; SkipReason = '시험 사유'; Action = { [void]$ran.Add('b'); 0 }.GetNewClosure() }
)
$result = Invoke-Runner $skipSteps
Assert-True ($result.ExitCode -eq 0) 'S-33 건너뛴 단계가 있어도 종료 코드 0' "실제 $($result.ExitCode)"
Assert-True (($ran -join ',') -ceq 'a') 'S-33 Skip 단계의 Action 은 부르지 않음' "실행됨: $($ran -join ',')"
Assert-True (@($result.Lines | Where-Object { $_ -match '\[2/2\] b 서명: 건너뜀 \(시험 사유\)$' }).Count -eq 1) 'S-33 건너뜀 경고 줄' ($result.Lines -join ' | ')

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

# ======================================================================
# INS-001: build-msi.cmd, 7단계 MSI 생성, 패키지 정의
# ======================================================================
$tmpRoot = Join-Path ([IO.Path]::GetTempPath()) ('ins001-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmpRoot | Out-Null
$launcherSource = Join-Path $repoRoot 'build-msi.cmd'
$wixprojPath = Join-Path $repoRoot 'install\PurplexAgent.wixproj'
$wxsPath = Join-Path $repoRoot 'install\PurplexAgent.wxs'
$screensPath = Join-Path $repoRoot 'install\PurplexAgentScreens.wxs'
$wixNamespace = 'http://wixtoolset.org/schemas/v4/wxs'
$wixUiNamespace = 'http://wixtoolset.org/schemas/v4/wxs/ui'
$versionPropsPath = Join-Path $repoRoot 'version.props'
$agentPropsPath = Join-Path $repoRoot 'purplex-agent\Directory.Build.props'
$originalPassword = [Environment]::GetEnvironmentVariable('PURPLEX_SIGN_PFX_PASSWORD')

# 실행기를 cmd.exe로 직접 불러 인수 문자열을 있는 그대로 넘기고 (종료 코드, 출력 줄)을 돌려준다.
function Invoke-Launcher
{
	param([string]$CmdPath, [string]$ArgLine, [string]$WorkDir, [hashtable]$ChildEnv = @{})
	$psi = New-Object Diagnostics.ProcessStartInfo
	$psi.FileName = $env:ComSpec
	$psi.Arguments = "/c `"`"$CmdPath`" $ArgLine`""
	$psi.WorkingDirectory = $WorkDir
	foreach ($key in $ChildEnv.Keys) { $psi.EnvironmentVariables[$key] = [string]$ChildEnv[$key] }
	$psi.UseShellExecute = $false
	$psi.CreateNoWindow = $true
	$psi.RedirectStandardOutput = $true
	$psi.RedirectStandardError = $true
	$psi.StandardOutputEncoding = [Text.Encoding]::UTF8
	$psi.StandardErrorEncoding = [Text.Encoding]::UTF8
	$process = [Diagnostics.Process]::Start($psi)
	$errorTask = $process.StandardError.ReadToEndAsync()
	$text = $process.StandardOutput.ReadToEnd()
	$process.WaitForExit()
	$text += $errorTask.Result
	@{
		ExitCode = $process.ExitCode
		Lines    = @($text -split "\r?\n" | Where-Object { $_ -ne '' })
	}
}

# 공백이 든 폴더에 실제 실행기를 복사하고 install\build.ps1 자리에 가짜 스크립트를 둔다. 가짜는 받은 인수를 줄마다 기록한다.
function New-FakeRepo
{
	param([int]$ExitCode, [bool]$WithScript = $true, [bool]$WithMsi = $true)
	$root = Join-Path $tmpRoot ('repo with space ' + [guid]::NewGuid().ToString('N'))
	New-Item -ItemType Directory -Path (Join-Path $root 'install') -Force | Out-Null
	if (Test-Path -LiteralPath $launcherSource) { Copy-Item -LiteralPath $launcherSource -Destination $root }
	$argsLog = Join-Path $root 'args.log'
	[IO.File]::WriteAllText((Join-Path $root 'version.props'), "<Project>`r`n  <PropertyGroup>`r`n    <PurplexVersion>9.8.7</PurplexVersion>`r`n  </PropertyGroup>`r`n</Project>`r`n")
	$msi = Join-Path $root 'install\bin\Release\PurplexAgent-9.8.7.msi'
	$runsLog = Join-Path $root 'runs.log'
	if ($WithScript)
	{
		$fake = "[IO.File]::WriteAllLines('$argsLog', [string[]]@(`$args))`r`n" +
			"[IO.File]::AppendAllText('$runsLog', 'x' + [Environment]::NewLine)`r`n" +
			"Write-Output 'fake-build-ran'`r`n" +
			$(if ($WithMsi) { "[void](New-Item -ItemType File -Force -Path '$msi')`r`n" }) +
			"exit $ExitCode`r`n"
		[IO.File]::WriteAllText((Join-Path $root 'install\build.ps1'), $fake)
	}
	@{ Root = $root; Launcher = (Join-Path $root 'build-msi.cmd'); ArgsLog = $argsLog; RunsLog = $runsLog; Msi = $msi }
}

function New-OtherFolder
{
	$other = Join-Path $tmpRoot ('other ' + [guid]::NewGuid().ToString('N'))
	New-Item -ItemType Directory -Path $other | Out-Null
	$other
}

function Read-LogLines
{
	param([string]$Path)
	if (-not (Test-Path -LiteralPath $Path)) { return @('<기록 없음>') }
	@([IO.File]::ReadAllLines($Path))
}

function Read-PackageXml
{
	param([string]$Path)
	if (-not (Test-Path -LiteralPath $Path)) { return $null }
	try { $doc = New-Object Xml.XmlDocument; $doc.Load($Path); return $doc } catch { return $null }
}

# 이름공간을 빼고 이름으로 요소를 찾는다.
function Get-Nodes
{
	param([Xml.XmlDocument]$Doc, [string]$Name)
	if ($null -eq $Doc) { return @() }
	@($Doc.SelectNodes("//*[local-name()='$Name']"))
}

# 패키지 파일과 화면 파일을 합쳐서 이름으로 요소를 찾는다(INS-005: 허용 목록과 개수는 두 파일을 합쳐 본다).
function Get-DefNodes
{
	param([string]$Name)
	@(Get-Nodes $pkg $Name) + @(Get-Nodes $screens $Name)
}

# WiX 기본 이름공간과 ui 이름공간(INS-005 4.4절) 밖의 선언을 모든 요소에서 찾는다. 읽지 못한 파일은 선언 하나로 센다.
function Get-ForeignNamespaces
{
	param([Xml.XmlDocument]$Doc)
	if ($null -eq $Doc) { return @('<읽기 실패>') }
	foreach ($element in @($Doc.SelectNodes('//*')))
	{
		foreach ($attribute in $element.Attributes)
		{
			if ($attribute.Name -cne 'xmlns' -and -not $attribute.Name.StartsWith('xmlns:')) { continue }
			$isDefault = $attribute.Name -ceq 'xmlns' -and $attribute.Value -ceq $wixNamespace
			$isUi = $attribute.Name -ceq 'xmlns:ui' -and $attribute.Value -ceq $wixUiNamespace
			if (-not $isDefault -and -not $isUi) { "$($attribute.Name)=$($attribute.Value)" }
		}
	}
}

try
{
	# ---- 1. 실행기 build-msi.cmd ----
	# Scenario: INS-001/S-01 공백이 있는 경로의 실행기를 다른 폴더에서 부른다
	$repo = New-FakeRepo -ExitCode 0
	$run = Invoke-Launcher $repo.Launcher '' (New-OtherFolder)
	Assert-True (Test-Path -LiteralPath $launcherSource) 'S-01 저장소 최상위에 build-msi.cmd가 있음'
	Assert-True (@(Read-LogLines $repo.RunsLog).Count -eq 1 -and (Test-Path -LiteralPath $repo.RunsLog)) 'S-01 가짜 build.ps1이 한 번 실행됨' ($run.Lines -join ' | ')
	Assert-True ($run.ExitCode -eq 0) 'S-01 종료 코드 0' "실제 $($run.ExitCode)"
	Assert-True ($run.Lines -contains 'fake-build-ran') 'S-01 출력에 fake-build-ran이 있음' ($run.Lines -join ' | ')

	# Scenario: INS-001/S-02 인수를 순서와 따옴표 묶음 그대로 넘긴다
	$argCases = @(
		@{ Line = ''; Expected = @() },
		@{ Line = '-DryRun'; Expected = @('-DryRun') },
		@{ Line = '-Label "a b" -X'; Expected = @('-Label', 'a b', '-X') }
	)
	foreach ($case in $argCases)
	{
		$repo = New-FakeRepo -ExitCode 0
		[void](Invoke-Launcher $repo.Launcher $case.Line (New-OtherFolder))
		$received = @(if (Test-Path -LiteralPath $repo.ArgsLog) { @(Read-LogLines $repo.ArgsLog) } else { @('<기록 없음>') })
		Assert-SameLines $case.Expected $received "S-02 인수 [$($case.Line)]"
	}

	# Scenario: INS-001/S-03 빌드 스크립트의 종료 코드를 그대로 돌려준다
	foreach ($code in 0, 1, 7)
	{
		$repo = New-FakeRepo -ExitCode $code
		$run = Invoke-Launcher $repo.Launcher '' (New-OtherFolder)
		Assert-True ($run.ExitCode -eq $code -and ($run.Lines -contains 'fake-build-ran')) "S-03 종료 코드 $code 를 그대로 돌려줌" "실제 $($run.ExitCode): $($run.Lines -join ' | ')"
	}

	# Scenario: INS-001/S-04 빌드 스크립트가 없으면 실패로 끝난다
	$repo = New-FakeRepo -ExitCode 0 -WithScript $false
	$run = Invoke-Launcher $repo.Launcher '' (New-OtherFolder)
	Assert-True ((Test-Path -LiteralPath $repo.Launcher) -and $run.ExitCode -ne 0) 'S-04 build.ps1이 없으면 종료 코드가 0이 아님' "실행기 있음=$(Test-Path -LiteralPath $repo.Launcher), 실제 $($run.ExitCode)"

	# Scenario: INS-001/S-05 실행기 파일은 ASCII·CRLF이고 빌드 스크립트를 실행한다
	$bytes = if (Test-Path -LiteralPath $launcherSource) { [IO.File]::ReadAllBytes($launcherSource) } else { $null }
	$text = if ($bytes) { [Text.Encoding]::ASCII.GetString($bytes) } else { '' }
	$noHigh = ($null -ne $bytes) -and (@($bytes | Where-Object { $_ -gt 0x7F }).Count -eq 0)
	$crlfOk = $null -ne $bytes
	for ($i = 0; $crlfOk -and $i -lt $bytes.Length; $i++)
	{
		if ($bytes[$i] -eq 10 -and ($i -eq 0 -or $bytes[$i - 1] -ne 13)) { $crlfOk = $false }
		if ($bytes[$i] -eq 13 -and ($i + 1 -ge $bytes.Length -or $bytes[$i + 1] -ne 10)) { $crlfOk = $false }
	}
	Assert-True $noHigh 'S-05 0x7F보다 큰 바이트가 없음'
	Assert-True $crlfOk 'S-05 모든 줄 끝이 CRLF'
	Assert-True ($text.Contains('powershell -NoProfile -ExecutionPolicy Bypass -File') -and $text.Contains('install\build.ps1')) 'S-05 build.ps1 실행 명령이 있음'

	# Scenario: INS-001/S-06 실행기로 부른 DryRun이 실제 스크립트까지 닿는다
	$run = Invoke-Launcher $launcherSource '-DryRun' (New-OtherFolder)
	$stepsSeen = @($run.Lines | ForEach-Object { if ($_ -match '\[\d/8\] .*$') { $Matches[0].TrimEnd() } })
	Assert-True ($run.ExitCode -eq 0) 'S-06 실행기 DryRun 종료 코드 0' "실제 $($run.ExitCode): $($run.Lines -join ' | ')"
	Assert-SameLines $expectedStepLines $stepsSeen 'S-06 실행기 DryRun 단계 줄 8개'

	# Scenario: INS-001/S-07 모르는 인수는 빌드 없이 실패한다
	$run = Invoke-Launcher $launcherSource '-NoSuchOption' (New-OtherFolder)
	Assert-True ((Test-Path -LiteralPath $launcherSource) -and $run.ExitCode -ne 0) 'S-07 모르는 인수는 종료 코드가 0이 아님' "실제 $($run.ExitCode)"
	Assert-True (@($run.Lines | Where-Object { $_ -match '\[1/8\]' }).Count -eq 0) 'S-07 출력에 [1/8]이 없음' ($run.Lines -join ' | ')

	# Scenario: INS-001/S-39 환경 변수 ERRORLEVEL이 있어도 실제 종료 코드를 돌려준다
	# 자식 프로세스의 환경에만 ERRORLEVEL=0을 넣으므로 이 프로세스의 환경은 바뀌지 않는다.
	$repo = New-FakeRepo -ExitCode 7
	$run = Invoke-Launcher $repo.Launcher '' (New-OtherFolder) @{ ERRORLEVEL = '0' }
	Assert-True ($run.ExitCode -eq 7 -and ($run.Lines -contains 'fake-build-ran')) 'S-39 ERRORLEVEL=0 환경에서도 종료 코드 7' "실제 $($run.ExitCode): $($run.Lines -join ' | ')"

	# Scenario: INS-001/S-43 성공하면 시작 안내와 MSI 경로를 알린다
	$repo = New-FakeRepo -ExitCode 0
	$run = Invoke-Launcher $repo.Launcher '' (New-OtherFolder)
	$shownLines = @($run.Lines | ForEach-Object { $_.Trim() })
	Assert-SameLines @('=== Building Purplex Agent MSI ===', 'fake-build-ran', '[SUCCESS] MSI created:', $repo.Msi) $shownLines 'S-43 시작 안내, 빌드 출력, 성공 문구, MSI 경로'

	# Scenario: INS-001/S-44 성공했는데 MSI가 없으면 실패한다
	$repo = New-FakeRepo -ExitCode 0 -WithMsi $false
	$run = Invoke-Launcher $repo.Launcher '' (New-OtherFolder)
	Assert-True ($run.ExitCode -eq 1) 'S-44 종료 코드 1' "실제 $($run.ExitCode)"
	Assert-True ($run.Lines -contains '[ERROR] Build completed, but the expected MSI was not found:') 'S-44 MSI가 없다고 알림' ($run.Lines -join ' | ')

	# Scenario: INS-001/S-45 DryRun은 MSI를 확인하지 않는다
	$repo = New-FakeRepo -ExitCode 0 -WithMsi $false
	$run = Invoke-Launcher $repo.Launcher '-DryRun' (New-OtherFolder)
	Assert-True ($run.ExitCode -eq 0) 'S-45 종료 코드 0' "실제 $($run.ExitCode)"
	Assert-True (@($run.Lines | Where-Object { $_.Contains('[SUCCESS]') }).Count -eq 0) 'S-45 성공 문구 없음' ($run.Lines -join ' | ')

	# ---- 2. 단계 구성 (실제 Get-BuildSteps) ----
	# Scenario: INS-001/S-08 8단계 구조를 유지하고 6·8단계만 건너뛴다
	$realSteps = @(Get-BuildSteps)
	Assert-SameLines @('purplex-rules 빌드', 'purplex-ldap 빌드', 'purplex-rpc 빌드', '에이전트 게시', '설치 파일 모으기', '코드 서명', 'MSI 생성', 'MSI 서명') @($realSteps | ForEach-Object { $_.Name }) 'S-08 단계 이름과 순서'
	Assert-SameLines @('코드 서명', 'MSI 서명') @($realSteps | Where-Object { $_.Skip } | ForEach-Object { $_.Name }) 'S-08 건너뛰는 단계는 코드 서명과 MSI 서명뿐'

	# ---- 3. 패키지 정의 (파일 읽기) ----
	$proj = Read-PackageXml $wixprojPath
	$pkg = Read-PackageXml $wxsPath
	$screens = Read-PackageXml $screensPath
	$paths = Get-BuildPaths
	$versionDoc = Read-PackageXml $versionPropsPath
	$sourceVersion = @(Get-Nodes $versionDoc 'PurplexVersion' | ForEach-Object { $_.InnerText }) -join ','

	# Scenario: INS-001/S-17 WiX 프로젝트는 SDK 판과 플랫폼을 고정한다
	Assert-True ($null -ne $proj -and $proj.DocumentElement.GetAttribute('Sdk') -ceq 'WixToolset.Sdk/5.0.2') 'S-17 Sdk는 WixToolset.Sdk/5.0.2'
	Assert-True (@(Get-Nodes $proj 'InstallerPlatform' | Where-Object { $_.InnerText.Trim() -ceq 'x64' }).Count -eq 1) 'S-17 InstallerPlatform은 x64'
	# 기대값 변경(INS-005 승인): PackageReference는 없음이 아니라 WiX UI 확장 5.0.2 하나다.
	Assert-True (($null -ne $proj) -and (@('HarvestDirectory', 'SuppressValidation' | ForEach-Object { Get-Nodes $proj $_ }).Count -eq 0)) 'S-17 HarvestDirectory·SuppressValidation이 없음'
	$packageReferences = @(Get-Nodes $proj 'PackageReference' | ForEach-Object { "$($_.GetAttribute('Include'))/$($_.GetAttribute('Version'))" })
	Assert-SameLines @('WixToolset.UI.wixext/5.0.2') $packageReferences 'S-17 PackageReference는 WixToolset.UI.wixext 5.0.2 하나'
	Assert-True (($paths.Msi -is [string]) -and $paths.Msi -ceq (Join-Path $paths.RepoRoot "install\bin\Release\PurplexAgent-$sourceVersion.msi")) 'S-17 Get-BuildPaths.Msi 경로는 version.props의 값을 쓴다' "실제 '$($paths.Msi)'"
	Assert-True (($paths.WixProject -is [string]) -and $paths.WixProject.EndsWith('install\PurplexAgent.wixproj') -and $paths.WixProject.StartsWith($paths.RepoRoot)) 'S-17 Get-BuildPaths.WixProject 경로' "실제 '$($paths.WixProject)'"

	# Scenario: INS-001/S-18 Package 요소의 값이 정해진 값과 같다
	$package = @(Get-Nodes $pkg 'Package') | Select-Object -First 1
	$packageValues = [ordered]@{
		Name = 'Purplex Agent'; Manufacturer = 'Purplex'; Version = '$(var.ProductVersion)'
		UpgradeCode = '176BF79E-2964-4F88-B701-31F5E140411D'; Scope = 'perMachine'; Language = '1033'; Codepage = '1252'
	}
	foreach ($attribute in $packageValues.Keys)
	{
		$actual = if ($package) { $package.GetAttribute($attribute) } else { '<Package 없음>' }
		Assert-True ($actual -ceq $packageValues[$attribute]) "S-18 Package/@$attribute" "실제 '$actual'"
	}

	# Scenario: INS-001/S-19 설치 폴더, 미디어, 업그레이드, 재부팅 억제가 정의되어 있다
	$standard = @(Get-Nodes $pkg 'StandardDirectory' | Where-Object { $_.GetAttribute('Id') -ceq 'ProgramFiles64Folder' }) | Select-Object -First 1
	$installDir = if ($standard) { $standard.SelectSingleNode("*[local-name()='Directory'][@Id='INSTALLFOLDER'][@Name='PurpleXAgent']") } else { $null }
	Assert-True ($null -ne $installDir) 'S-19 ProgramFiles64Folder 아래 INSTALLFOLDER(PurpleXAgent)'
	$media = @(Get-Nodes $pkg 'MediaTemplate') | Select-Object -First 1
	Assert-True ($media -and $media.GetAttribute('EmbedCab') -ceq 'yes') 'S-19 MediaTemplate EmbedCab=yes'
	$upgrade = @(Get-Nodes $pkg 'MajorUpgrade') | Select-Object -First 1
	$downgradeMessage = if ($upgrade) { $upgrade.GetAttribute('DowngradeErrorMessage') } else { '' }
	Assert-True ($upgrade -and $upgrade.GetAttribute('AllowSameVersionUpgrades') -ceq 'yes' -and $downgradeMessage -ceq 'A newer version of Purplex Agent is already installed.') 'S-19 MajorUpgrade 속성' "메시지 '$downgradeMessage'"
	Assert-True ($upgrade -and -not $upgrade.HasAttribute('Schedule')) 'S-19 MajorUpgrade에 Schedule 없음(이전 제품을 설치 시작 전에 제거)' "실제 '$($upgrade.GetAttribute('Schedule'))'"
	Assert-True (@(Get-Nodes $pkg 'Property' | Where-Object { $_.GetAttribute('Id') -ceq 'REBOOT' -and $_.GetAttribute('Value') -ceq 'ReallySuppress' }).Count -eq 1) 'S-19 REBOOT=ReallySuppress'
	$shown = if ($package) { "$($package.GetAttribute('Name'))$($package.GetAttribute('Manufacturer'))$downgradeMessage" } else { '' }
	Assert-True ($shown.Length -gt 0 -and $downgradeMessage.Length -gt 0 -and @($shown.ToCharArray() | Where-Object { [int]$_ -gt 0x7F }).Count -eq 0) 'S-19 MSI에 들어가는 문자열은 ASCII'

	# Scenario: INS-001/S-20 설치 파일은 명시 목록이다
	# 기대값 변경(INS-002 승인): 설치 폴더 11개에 예시 규칙 19개(publish\samples\<이름>)를 더한 30개다.
	# 기대값 변경(인증서 설치 요청): 인증서 3개(publish\certs\<이름>)를 더한 33개다.
	$installSources = @('publish\purplex-agent.exe', 'publish\appsettings.json', 'publish\appsettings.Local.json', 'publish\appsettings.Dev.json', 'publish\appsettings.Production.json', 'publish\purplex-rules.dll', 'publish\purplex-ldap.dll', 'publish\purplex-rpc.dll', 'publish\symsrv.dll', 'publish\dbghelp.dll', 'publish\THIRD-PARTY-NOTICES.txt', 'publish\certs\client.crt', 'publish\certs\client.key', 'publish\certs\collector-ca.crt')
	$sampleNames = @((1..9 | ForEach-Object { "b1-$_.json" }) + (1..9 | ForEach-Object { "b2-$_.json" }) + 'b3.json')
	$expectedSources = $installSources + @($sampleNames | ForEach-Object { "publish\samples\$_" })
	$sources = @(Get-Nodes $pkg 'File' | ForEach-Object { $_.GetAttribute('Source') })
	Assert-SameLines ($expectedSources | Sort-Object) ($sources | Sort-Object) 'S-20 File Source 33개(설치 폴더 11 + 인증서 3 + 예시 규칙 19)'
	Assert-True ($sources.Count -gt 0 -and @($sources | Where-Object { $_ -match '[*?]' }).Count -eq 0) 'S-20 Source에 * ? 가 없음'
	Assert-True ($null -ne $pkg -and @(Get-Nodes $pkg 'Files').Count -eq 0) 'S-20 Files 요소가 없음'

	# Scenario: INS-001/S-22 패키지에 금지 요소와 UI 밖의 확장 이름공간이 없다 (INS-005 승인으로 설치 화면 금지를 뺌)
	# 기대값 변경(INS-005 승인): UI·UIRef는 금지에서 빠지고, 두 정의 파일 모두를 보며, ui 이름공간 하나를 허용한다.
	$forbidden = 'Binary', 'RegistryKey', 'RegistryValue', 'ScheduleReboot', 'ForceReboot', 'Environment'
	Assert-True ($null -ne $pkg -and $null -ne $screens) 'S-22 두 정의 파일을 XML로 읽을 수 있음'
	Assert-SameLines @() @($forbidden | Where-Object { @(Get-DefNodes $_).Count -gt 0 }) 'S-22 금지된 요소가 없음'
	$foreignNamespaces = @(@(Get-ForeignNamespaces $pkg) + @(Get-ForeignNamespaces $screens))
	Assert-SameLines @() $foreignNamespaces 'S-22 WiX 기본과 ui 밖의 이름공간 선언이 없음'

	# 허용 목록(INS-001 4.5절 + INS-002 4.4절 + INS-003 4.4절 + INS-005 4.4절): 요소 이름 -> 쓸 수 있는 속성 이름 집합. 목록에 없는 요소나 속성이 들어오면 실패한다.
	$allowedAttributes = [ordered]@{
		Wix               = @()
		Package           = @('Name', 'Manufacturer', 'Version', 'UpgradeCode', 'Scope', 'Language', 'Codepage')
		MajorUpgrade      = @('AllowSameVersionUpgrades', 'DowngradeErrorMessage')
		MediaTemplate     = @('EmbedCab')
		Property          = @('Id', 'Value', 'Secure', 'Hidden')
		StandardDirectory = @('Id')
		Directory         = @('Id', 'Name')
		ComponentGroup    = @('Id', 'Directory')
		Component         = @()
		File              = @('Id', 'Source')
		Feature           = @('Id', 'Level')
		ComponentGroupRef = @('Id')
		ServiceInstall    = @('Name', 'DisplayName', 'Type', 'Start', 'ErrorControl', 'Account', 'Vital')
		ServiceControl    = @('Id', 'Name', 'Start', 'Stop', 'Remove', 'Wait')
		RemoveFile        = @('Id', 'Name', 'On')
		CustomAction      = @('Id', 'FileRef', 'Execute', 'Impersonate', 'Return', 'HideTarget', 'ExeCommand', 'Directory')
		InstallExecuteSequence = @()
		Custom            = @('Action', 'After', 'Before', 'Condition')
		RegistrySearch    = @('Root', 'Key', 'Name', 'Type', 'Bitness')
		Launch            = @('Condition', 'Message')
		WixUI             = @('Id', 'InstallDirectory')
		UIRef             = @('Id')
		Fragment          = @()
		UI                = @('Id')
		Dialog            = @('Id', 'Width', 'Height', 'Title')
		Control           = @('Id', 'Type', 'X', 'Y', 'Width', 'Height', 'Text', 'Property', 'Password', 'CheckBoxValue', 'ComboList', 'Default', 'Cancel', 'Transparent', 'NoPrefix', 'DisableCondition', 'ShowCondition', 'HideCondition')
		ComboBox          = @('Property')
		ListItem          = @('Text', 'Value')
		Publish           = @('Dialog', 'Control', 'Event', 'Value', 'Property', 'Order', 'Condition')
		SetProperty       = @('Id', 'Action', 'Value', 'Sequence', 'After', 'Before', 'Condition')
	}

	# Scenario: INS-001/S-36 패키지 정의의 요소와 속성은 허용 목록 그대로다
	$allElements = @(@($pkg, $screens) | Where-Object { $null -ne $_ } | ForEach-Object { @($_.SelectNodes('//*')) })
	Assert-True ($null -ne $pkg -and $null -ne $screens) 'S-36 두 정의 파일을 XML로 읽을 수 있음'
	$outsideAllowed = New-Object System.Collections.ArrayList
	foreach ($element in $allElements)
	{
		$elementName = $element.LocalName
		if (-not $allowedAttributes.Contains($elementName)) { [void]$outsideAllowed.Add("요소 $elementName"); continue }
		foreach ($attribute in $element.Attributes)
		{
			if ($attribute.Name -ceq 'xmlns' -or $attribute.Name.StartsWith('xmlns:')) { continue }
			if ($allowedAttributes[$elementName] -cnotcontains $attribute.LocalName) { [void]$outsideAllowed.Add("$elementName/@$($attribute.LocalName)") }
		}
	}
	Assert-SameLines @() @($outsideAllowed) 'S-36 허용 목록 밖의 요소·속성이 없음'
	# 기대값 변경(INS-005 승인): Property 12개 -> 18개, StandardDirectory 2개 -> 3개.
	Assert-True (@(Get-DefNodes 'Property').Count -eq 20 -and @(Get-DefNodes 'StandardDirectory').Count -eq 3 -and @(Get-DefNodes 'Directory').Count -eq 5) 'S-36 Property 20개, StandardDirectory 3개, Directory 5개(INS-005 4.4절, certs 폴더 포함)'
	Assert-SameLines @('CommonAppDataFolder', 'ProgramFiles64Folder', 'System64Folder') @(Get-DefNodes 'StandardDirectory' | ForEach-Object { $_.GetAttribute('Id') } | Sort-Object) 'S-36 StandardDirectory Id 셋'
	Assert-True (@(Get-Nodes $pkg 'StandardDirectory' | Where-Object { $_.GetAttribute('Id') -ceq 'ProgramFiles64Folder' }).Count -eq 1) 'S-36 StandardDirectory의 Id는 ProgramFiles64Folder'
	$features = @(Get-Nodes $pkg 'Feature')
	Assert-True ($features.Count -ge 1 -and @($features | Where-Object { $_.GetAttribute('Level') -cne '1' }).Count -eq 0) 'S-36 Feature의 Level은 1'
	$groups = @(Get-Nodes $pkg 'ComponentGroup')
	$groupDirectories = @($groups | ForEach-Object { "$($_.GetAttribute('Id'))/$($_.GetAttribute('Directory'))" } | Sort-Object)
	Assert-SameLines @('AgentFiles/INSTALLFOLDER', 'RuleSamples/SAMPLESFOLDER', 'TlsCerts/CERTSFOLDER') $groupDirectories 'S-36 ComponentGroup는 AgentFiles/INSTALLFOLDER, RuleSamples/SAMPLESFOLDER, TlsCerts/CERTSFOLDER'
	$components = @(Get-DefNodes 'Component')
	Assert-True ($components.Count -eq 33 -and @($components | Where-Object { $_.Attributes.Count -gt 0 }).Count -eq 0) 'S-36 Component는 33개이고 속성이 없음' "개수 $($components.Count)"

	# Scenario: INS-001/S-37 WiX 프로젝트의 속성은 정해진 셋뿐이다
	$projChildren = @(if ($proj) { @($proj.DocumentElement.ChildNodes | Where-Object { $_.NodeType -eq [Xml.XmlNodeType]::Element } | ForEach-Object { $_.LocalName }) } else { @('<읽기 실패>') })
	# 기대값 변경(INS-005 승인): UI 확장을 담는 ItemGroup 하나가 더해진다.
	Assert-SameLines @('Import', 'PropertyGroup', 'ItemGroup') $projChildren 'S-37 Project의 자식은 Import, PropertyGroup, ItemGroup 하나씩'
	$projImport = @(Get-Nodes $proj 'Import') | Select-Object -First 1
	Assert-True ($projImport -and $projImport.GetAttribute('Project') -ceq '..\version.props') 'S-37 Import는 ..\version.props'
	$propertyGroups = @(Get-Nodes $proj 'PropertyGroup')
	Assert-True ($propertyGroups.Count -eq 1) 'S-37 PropertyGroup은 하나' "개수 $($propertyGroups.Count)"
	$propertyNames = @(if ($propertyGroups.Count -ge 1) { @($propertyGroups[0].ChildNodes | Where-Object { $_.NodeType -eq [Xml.XmlNodeType]::Element } | ForEach-Object { $_.LocalName } | Sort-Object) } else { @('<없음>') })
	Assert-SameLines @('Cultures', 'DefineConstants', 'InstallerPlatform', 'OutputName') $propertyNames 'S-37 PropertyGroup의 자식은 InstallerPlatform, OutputName, DefineConstants, Cultures 넷뿐'
	Assert-True (@(Get-Nodes $proj 'OutputName' | Where-Object { $_.InnerText -ceq 'PurplexAgent-$(PurplexVersion)' }).Count -eq 1) 'S-37 OutputName은 PurplexAgent-$(PurplexVersion)'
	Assert-True (@(Get-Nodes $proj 'DefineConstants' | Where-Object { $_.InnerText -ceq 'ProductVersion=$(PurplexVersion)' }).Count -eq 1) 'S-37 DefineConstants는 ProductVersion=$(PurplexVersion)'

	# Scenario: INS-001/S-38 WiX가 자동으로 넣는 정의 파일은 PurplexAgent.wxs와 PurplexAgentScreens.wxs 둘뿐이다
	$installDirPath = Join-Path $repoRoot 'install'
	$definitionFiles = @(Get-ChildItem -LiteralPath $installDirPath -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object {
		$relative = $_.FullName.Substring($installDirPath.Length).TrimStart('\')
		$segments = $relative -split '\\'
		$underOutput = @($segments | Select-Object -SkipLast 1 | Where-Object { $_ -in 'publish', 'bin', 'obj' }).Count -gt 0
		if (-not $underOutput -and $_.Extension -in '.wxs', '.wxl', '.wxi') { $relative }
	})
	# 기대값 변경(INS-005): 화면 정의와 설치·제거 공통 재부팅 안내 문구를 함께 확인한다.
	Assert-SameLines @('PurplexAgent.wxl', 'PurplexAgent.wxs', 'PurplexAgentScreens.wxs') @($definitionFiles | Sort-Object) 'S-38 install 아래 정의 파일(.wxs .wxl .wxi)은 셋'

	# Scenario: INS-001/S-40 제품 버전의 원본은 version.props 하나다
	$versionGroups = @(Get-Nodes $versionDoc 'PropertyGroup')
	$versionNames = @($versionGroups | ForEach-Object { $_.ChildNodes } | Where-Object { $_.NodeType -eq [Xml.XmlNodeType]::Element } | ForEach-Object { $_.LocalName })
	Assert-SameLines @('PurplexVersion') $versionNames 'S-40 version.props의 속성은 PurplexVersion 하나'
	Assert-True ($sourceVersion -cmatch '^[0-9]+\.[0-9]+\.[0-9]+\z') 'S-40 값은 숫자 세 자리 형식' "실제 '$sourceVersion'"
	$agentProps = Read-PackageXml $agentPropsPath
	Assert-True (@(Get-Nodes $agentProps 'Import' | Where-Object { $_.GetAttribute('Project') -ceq '$(MSBuildThisFileDirectory)..\version.props' }).Count -eq 1) 'S-40 Directory.Build.props가 version.props를 Import'
	Assert-True (@(Get-Nodes $agentProps 'Version' | Where-Object { $_.InnerText -ceq '$(PurplexVersion)' }).Count -eq 1) 'S-40 Directory.Build.props의 Version은 $(PurplexVersion)'
	# wixproj의 Sdk 속성은 WiX 판이지 제품 버전이 아니므로 PropertyGroup 안만 본다.
	$versionPattern = '[0-9]+\.[0-9]+\.[0-9]+'
	# 기본 포털 주소(INS-005 BR-29)의 IP 주소(네 자리)는 제품 버전이 아니므로 빼고 본다.
	Assert-True (([IO.File]::ReadAllText($wxsPath) -creplace '(?<![0-9.])[0-9]{1,3}(\.[0-9]{1,3}){3}(?![0-9.])', '') -cnotmatch $versionPattern) 'S-40 .wxs에 제품 버전 숫자가 없음'
	Assert-True ($propertyGroups.Count -ge 1 -and $propertyGroups[0].InnerXml -cnotmatch $versionPattern) 'S-40 .wixproj에 제품 버전 숫자가 없음'

	# Scenario: INS-001/S-41 버전 값을 읽고 형식이 틀리면 멈춘다
	function Read-VersionCase
	{
		param([string]$Path)
		try { @{ Value = (Get-ProductVersion -Path $Path); Message = '' } }
		catch { @{ Value = $null; Message = $_.Exception.Message } }
	}
	function Write-VersionFile
	{
		param([string]$Value)
		$file = Join-Path $tmpRoot 'version-case.props'
		[IO.File]::WriteAllText($file, "<Project><PropertyGroup><PurplexVersion>$Value</PurplexVersion></PropertyGroup></Project>")
		$file
	}
	foreach ($good in '2.0.0', '10.3.25', '255.255.65535')
	{
		$read = Read-VersionCase (Write-VersionFile $good)
		Assert-True ($read.Value -ceq $good) "S-41 $good 은 그대로 읽음" "실제 '$($read.Value)' 오류 '$($read.Message)'"
	}
	foreach ($bad in '2.0', '2.0.0.1', 'v2.0.0', '', "2.0.0`n", '256.0.0', '1.256.0', '1.0.65536')
	{
		$read = Read-VersionCase (Write-VersionFile $bad)
		Assert-True ($null -eq $read.Value -and $read.Message.StartsWith("버전 값이 올바르지 않습니다: $bad")) "S-41 '$bad' 는 멈춤" "실제 '$($read.Value)' 오류 '$($read.Message)'"
	}
	$missingFile = Join-Path $tmpRoot 'no-version.props'
	$read = Read-VersionCase $missingFile
	Assert-True ($null -eq $read.Value -and $read.Message -ceq "버전 값이 올바르지 않습니다: $missingFile") 'S-41 파일이 없으면 멈춤' "오류 '$($read.Message)'"
	$brokenFile = Join-Path $tmpRoot 'broken-version.props'
	[IO.File]::WriteAllText($brokenFile, '<Project>')
	$read = Read-VersionCase $brokenFile
	Assert-True ($null -eq $read.Value -and $read.Message -ceq "버전 값이 올바르지 않습니다: $brokenFile") 'S-41 XML로 읽을 수 없으면 멈춤' "오류 '$($read.Message)'"

	# Get-BuildPaths가 버전을 저장소 최상위 파일에서 읽어 Msi 이름에 쓰는지 본다.
	$realProductVersion = ${function:Get-ProductVersion}
	function Get-ProductVersion { param([string]$Path) $script:VersionPathRead = $Path; '9.8.7' }
	$linkedPaths = Get-BuildPaths
	${function:Get-ProductVersion} = $realProductVersion
	Assert-True ($linkedPaths.Msi -ceq (Join-Path $linkedPaths.RepoRoot 'install\bin\Release\PurplexAgent-9.8.7.msi')) 'S-41 Msi 이름은 Get-ProductVersion의 값' "실제 '$($linkedPaths.Msi)'"
	Assert-True ($script:VersionPathRead -ceq (Join-Path $linkedPaths.RepoRoot 'version.props')) 'S-41 읽는 파일은 저장소 최상위 version.props' "실제 '$($script:VersionPathRead)'"

	# ---- 4. 7단계 (가짜 함수로 대체) ----
	# 점(.)으로 불러온 함수를 같은 이름으로 다시 정의한다. 실제 WiX·dotnet을 실행하지 않는다.
	$realPublishCollect = ${function:Invoke-PublishCollect}
	$script:FakePaths = @{}
	$script:WixCalls = New-Object System.Collections.ArrayList
	$script:WixBehavior = { 0 }
	function Get-BuildPaths { $script:FakePaths }
	function Invoke-NativeTargetBuild { param([string]$Target) 0 }
	function Invoke-AgentPublish { 0 }
	function Invoke-PublishCollect { 0 }
	function Invoke-Tool
	{
		param([string]$FilePath, [string[]]$Arguments)
		$existed = Test-Path -LiteralPath $script:FakePaths.Msi
		[void]$script:WixCalls.Add(@{ FilePath = $FilePath; Arguments = @($Arguments); MsiExisted = $existed })
		& $script:WixBehavior
	}

	# 가짜 WiX 빌드 동작: MSI를 쓰고 0, 아무것도 안 쓰고 종료 코드 N, MSI를 쓰고 종료 코드 N.
	$writeNew = { New-Item -ItemType Directory -Force (Split-Path -Parent $script:FakePaths.Msi) | Out-Null; [IO.File]::WriteAllText($script:FakePaths.Msi, 'NEW'); 0 }
	$writeNothing = { 0 }
	$failNothing = { 3 }
	$failWithFile = { New-Item -ItemType Directory -Force (Split-Path -Parent $script:FakePaths.Msi) | Out-Null; [IO.File]::WriteAllText($script:FakePaths.Msi, 'NEW'); 3 }

	# Options: Wix(스크립트 블록), Old(이전 MSI 내용), NoDir, DryRun, Lock(이전 MSI를 공유 없이 열어 둠)
	function Invoke-BuildCase
	{
		param([hashtable]$Options)
		$dir = Join-Path $tmpRoot ('build ' + [guid]::NewGuid().ToString('N'))
		$msi = Join-Path $dir 'install\bin\Release\PurplexAgent-9.8.7.msi'
		New-Item -ItemType Directory -Path $dir | Out-Null
		if (-not $Options.NoDir) { New-Item -ItemType Directory -Path (Split-Path -Parent $msi) -Force | Out-Null }
		if ($Options.Old) { [IO.File]::WriteAllText($msi, $Options.Old) }
		$script:FakePaths = @{ RepoRoot = $dir; Msi = $msi; WixProject = (Join-Path $dir 'install\PurplexAgent.wixproj') }
		$script:WixCalls = New-Object System.Collections.ArrayList
		$script:WixBehavior = if ($Options.Wix) { $Options.Wix } else { { 0 } }
		$handle = $null
		$lines = @()
		$code = $null
		try
		{
			if ($Options.Lock) { $handle = [IO.File]::Open($msi, 'Open', 'ReadWrite', 'None') }
			$captured = @(Invoke-Build -DryRun:([bool]$Options.DryRun) 6>&1 3>&1 2>&1)
			$ints = @($captured | Where-Object { $_ -is [int] })
			if ($ints.Count -gt 0) { $code = $ints[-1] }
			$lines = @($captured | Where-Object { $_ -isnot [int] } | ForEach-Object { "$_" })
		}
		catch { $lines = @("예외: $($_.Exception.Message)") }
		finally { if ($handle) { $handle.Dispose() } }
		@{ ExitCode = $code; Lines = $lines; Msi = $msi; WixProject = $script:FakePaths.WixProject; Calls = @($script:WixCalls) }
	}

	function Read-Msi { param([string]$Path) if (Test-Path -LiteralPath $Path) { [IO.File]::ReadAllText($Path) } else { '<파일 없음>' } }
	function Has-Line { param([hashtable]$Case, [string]$Prefix) @($Case.Lines | Where-Object { $_.StartsWith($Prefix, [StringComparison]::Ordinal) }).Count -gt 0 }

	# Scenario: INS-001/S-09 이전 MSI를 지운 뒤 WiX 빌드를 하고 새 MSI를 확인한다
	$case = Invoke-BuildCase @{ Old = 'OLD'; Wix = $writeNew }
	Assert-True ($case.ExitCode -eq 0) 'S-09 종료 코드 0' "실제 $($case.ExitCode): $($case.Lines -join ' | ')"
	Assert-True ($case.Calls.Count -eq 1 -and -not $case.Calls[0].MsiExisted) 'S-09 WiX 빌드 시점에 이전 MSI가 없었음' "호출 $($case.Calls.Count)회"
	Assert-True ((Read-Msi $case.Msi) -ceq 'NEW') 'S-09 Msi 경로의 내용은 NEW' (Read-Msi $case.Msi)

	# Scenario: INS-001/S-10 첫 빌드에는 지울 MSI가 없어도 통과한다
	$case = Invoke-BuildCase @{ NoDir = $true; Wix = $writeNew }
	Assert-True ($case.ExitCode -eq 0) 'S-10 종료 코드 0' "실제 $($case.ExitCode): $($case.Lines -join ' | ')"
	Assert-True (-not (Has-Line $case '이전 MSI를 지울 수 없습니다')) 'S-10 지울 수 없다는 줄이 없음'
	Assert-True ($case.Calls.Count -eq 1 -and (Test-Path -LiteralPath $case.Msi)) 'S-10 WiX 빌드가 호출되어 MSI가 생김'

	# Scenario: INS-001/S-11 WiX 빌드는 증분 없이 정해진 명령으로 한 번 실행한다
	$case = Invoke-BuildCase @{ Wix = $writeNew }
	Assert-True ($case.Calls.Count -eq 1) 'S-11 WiX 빌드는 한 번 호출됨' "호출 $($case.Calls.Count)회"
	$call = if ($case.Calls.Count -gt 0) { $case.Calls[0] } else { @{ FilePath = '<호출 없음>'; Arguments = @() } }
	Assert-True ($call.FilePath -ceq 'dotnet') 'S-11 FilePath는 dotnet' "실제 '$($call.FilePath)'"
	Assert-SameLines @('build', $case.WixProject, '-c', 'Release', '--no-incremental') @($call.Arguments) 'S-11 Arguments'

	# Scenario: INS-001/S-12 WiX 빌드가 성공을 말해도 새 MSI가 없으면 실패한다
	$case = Invoke-BuildCase @{ Old = 'OLD'; Wix = $writeNothing }
	Assert-True ($case.ExitCode -eq 1) 'S-12 종료 코드 1' "실제 $($case.ExitCode)"
	Assert-True ($case.Lines -ccontains "MSI가 만들어지지 않았습니다: $($case.Msi)") 'S-12 MSI가 만들어지지 않았습니다 줄' ($case.Lines -join ' | ')
	Assert-True ($case.Lines -ccontains '단계 실패: MSI 생성 (종료 코드 1)') 'S-12 단계 실패 줄' ($case.Lines -join ' | ')
	Assert-True (-not (Has-Line $case '빌드 완료')) 'S-12 빌드 완료 줄이 없음'
	Assert-True (-not (Test-Path -LiteralPath $case.Msi)) 'S-12 Msi 경로에 파일이 없음(이전 MSI도 지워짐)'

	# Scenario: INS-001/S-13 WiX 빌드가 실패하면 파일이 있어도 실패한다
	foreach ($variant in @(@{ Label = '파일 없음'; Wix = $failNothing }, @{ Label = '파일 있음'; Wix = $failWithFile }))
	{
		$case = Invoke-BuildCase @{ Old = 'OLD'; Wix = $variant.Wix }
		$tag = "S-13 [$($variant.Label)]"
		Assert-True ($case.ExitCode -eq 1) "$tag 종료 코드 1" "실제 $($case.ExitCode)"
		Assert-True ($case.Lines -ccontains '단계 실패: MSI 생성 (종료 코드 3)') "$tag 단계 실패 줄" ($case.Lines -join ' | ')
		Assert-True ($case.Calls.Count -eq 1 -and -not (Has-Line $case '[8/8]') -and -not (Has-Line $case '빌드 완료')) "$tag 8단계와 빌드 완료 줄이 없음"
		Assert-True (-not (Has-Line $case 'MSI가 만들어지지 않았습니다')) "$tag 만들어지지 않았다는 줄이 없음"
	}

	# Scenario: INS-001/S-14 이전 MSI를 지울 수 없으면 WiX 빌드를 하지 않는다
	$case = Invoke-BuildCase @{ Old = 'OLD'; Lock = $true; Wix = $writeNew }
	Assert-True ($case.ExitCode -eq 1) 'S-14 종료 코드 1' "실제 $($case.ExitCode): $($case.Lines -join ' | ')"
	Assert-True (Has-Line $case "이전 MSI를 지울 수 없습니다: $($case.Msi) (") 'S-14 지울 수 없다는 줄' ($case.Lines -join ' | ')
	Assert-True ($case.Lines -ccontains '단계 실패: MSI 생성 (종료 코드 1)') 'S-14 단계 실패 줄' ($case.Lines -join ' | ')
	Assert-True ($case.Calls.Count -eq 0) 'S-14 WiX 빌드는 호출되지 않음' "호출 $($case.Calls.Count)회"

	# Scenario: INS-001/S-15 DryRun은 이전 MSI를 건드리지 않는다
	$case = Invoke-BuildCase @{ Old = 'OLD'; DryRun = $true; Wix = $writeNew }
	Assert-True ($case.ExitCode -eq 0) 'S-15 종료 코드 0' "실제 $($case.ExitCode)"
	Assert-True ($case.Lines -ccontains '[7/8] MSI 생성') 'S-15 7단계는 건너뜀 문구 없이 알림' ($case.Lines -join ' | ')
	Assert-True ((Read-Msi $case.Msi) -ceq 'OLD') 'S-15 이전 MSI 내용이 그대로 OLD' (Read-Msi $case.Msi)
	Assert-True ($case.Calls.Count -eq 0) 'S-15 WiX 빌드는 호출되지 않음'
	Assert-True (-not (Has-Line $case '빌드 완료')) 'S-15 빌드 완료 줄이 없음'

	# Scenario: INS-001/S-16 성공하면 끝 줄에 MSI 경로와 건너뛴 단계 수를 쓴다
	$case = Invoke-BuildCase @{ Wix = $writeNew }
	Assert-True ($case.ExitCode -eq 0) 'S-16 종료 코드 0' "실제 $($case.ExitCode)"
	$lastLine = if ($case.Lines.Count -gt 0) { $case.Lines[-1] } else { '<출력 없음>' }
	Assert-True ($lastLine -ceq '빌드 완료: install/bin/Release/PurplexAgent-9.8.7.msi (건너뛴 단계 2개)') 'S-16 마지막 줄' "실제 '$lastLine'"

	# Scenario: LDAP-003/S-11 설치에는 x64 디버그 도구만 선택한다
	$debuggerCase = Join-Path $tmpRoot 'debugger-selection'
	New-Item -ItemType Directory -Path $debuggerCase | Out-Null
	$debuggerPath = Join-Path $debuggerCase 'symsrv.dll'
	$peBytes = New-Object byte[] 128
	$peBytes[0] = 0x4D; $peBytes[1] = 0x5A; $peBytes[0x3C] = 64
	$peBytes[64] = 0x50; $peBytes[65] = 0x45
	$peBytes[68] = 0x64; $peBytes[69] = 0x86
	[IO.File]::WriteAllBytes($debuggerPath, $peBytes)
	Assert-True ((Get-DebuggerBinary 'symsrv.dll' $debuggerCase) -ceq $debuggerPath) 'S-11 x64 PE 파일 선택'
	foreach ($badCase in 'x86', 'broken', 'missing')
	{
		if ($badCase -eq 'x86') { $peBytes[68] = 0x4C; $peBytes[69] = 0x01 }
		if ($badCase -eq 'broken') { $peBytes[0] = 0 }
		[IO.File]::WriteAllBytes($debuggerPath, $peBytes)
		$name = if ($badCase -eq 'missing') { 'missing.dll' } else { 'symsrv.dll' }
		$rejected = $false
		try { $null = Get-DebuggerBinary $name $debuggerCase } catch { $rejected = $true }
		Assert-True $rejected "S-11 $badCase 거부"
	}

	# 5단계 대체: 가짜 저장소 하나에 5단계 원본을 만들고 Get-BuildPaths가 그곳을 돌려주게 한다.
	# 부록 B 원본에는 넣으면 안 되는 시험 파일(b1-10, b4-*, canonical·hash 같은 곁파일)도 섞어 둔다.
	function Get-PeImportNames { param([string]$Path) ,@() }
	function Get-DebuggerBinary { param([string]$Name, [string]$Directory) Join-Path $script:FakePaths.NativeBin $Name }
	# 가짜 DLL에는 버전 리소스가 없으므로 버전 읽기 함수도 대체한다(INS-004 10장). WrongBinary 이름의 파일만 버전이 없는 것처럼 답한다.
	$script:VersionReads = New-Object System.Collections.ArrayList
	$script:WrongBinary = ''
	function Get-BinaryVersion
	{
		param([string]$Path)
		[void]$script:VersionReads.Add($Path)
		if ((Split-Path -Leaf $Path) -ceq $script:WrongBinary) { return @{ Numbers = [int[]]@(0, 0, 0, 0); ProductVersion = '' } }
		@{ Numbers = [int[]]@(9, 8, 7, 0); ProductVersion = '9.8.7' }
	}
	function Write-RootVersion
	{
		param([string]$Root)
		[IO.File]::WriteAllText((Join-Path $Root 'version.props'), '<Project><PropertyGroup><PurplexVersion>9.8.7</PurplexVersion></PropertyGroup></Project>')
	}
	function New-CollectLayout
	{
		param([string]$CaseName, [string]$MissingSample = '')
		$root = Join-Path $tmpRoot $CaseName
		$layout = @{
			RepoRoot = $root; NativeBin = (Join-Path $root 'native'); AgentStage = (Join-Path $root 'stage')
			Publish = (Join-Path $root 'publish'); SettingsDir = (Join-Path $root 'settings')
			Notices = (Join-Path $root 'THIRD-PARTY-NOTICES.txt'); RuleSamples = (Join-Path $root 'contracts\rules\appendix-b'); CertSource = (Join-Path $root 'install\resources\certs')
		}
		foreach ($dirPath in $layout.NativeBin, $layout.AgentStage, $layout.SettingsDir, $layout.RuleSamples, $layout.CertSource) { New-Item -ItemType Directory -Path $dirPath -Force | Out-Null }
		'purplex-rules.dll', 'purplex-ldap.dll', 'purplex-rpc.dll', 'symsrv.dll', 'dbghelp.dll' | ForEach-Object { [IO.File]::WriteAllText((Join-Path $layout.NativeBin $_), 'x') }
		[IO.File]::WriteAllText($layout.Notices, 'license')
		'client.crt', 'client.key', 'collector-ca.crt' | ForEach-Object { [IO.File]::WriteAllText((Join-Path $layout.CertSource $_), 'x') }
		Write-RootVersion $root
		$script:VersionReads = New-Object System.Collections.ArrayList
		$script:WrongBinary = ''
		[IO.File]::WriteAllText((Join-Path $layout.AgentStage 'purplex-agent.exe'), 'x')
		'appsettings.json', 'appsettings.Local.json', 'appsettings.Dev.json', 'appsettings.Production.json' | ForEach-Object { [IO.File]::WriteAllText((Join-Path $layout.SettingsDir $_), '{}') }
		$appendix = @($sampleNames) + @('b1-10.json', 'b4-1.json', 'b4-2.json', 'b1-1.canonical.json', 'b1-1.hash', 'b2-4.summary.txt')
		foreach ($fileName in $appendix) { if ($fileName -cne $MissingSample) { [IO.File]::WriteAllText((Join-Path $layout.RuleSamples $fileName), '{}') } }
		$script:FakePaths = $layout
		$layout
	}
	function Invoke-RealCollect
	{
		$output = try { @(& $realPublishCollect 6>&1) } catch { @("예외: $($_.Exception.Message)") }
		@{ Codes = @($output | Where-Object { $_ -is [int] }); Lines = @($output | Where-Object { $_ -isnot [int] } | ForEach-Object { "$_" }) }
	}

	# Scenario: INS-001/S-21 5단계가 모으는 파일과 패키지의 파일 목록이 같다
	# 기대값 변경(INS-002 승인): 설치 폴더 11개 + certs\<이름> 3개 + samples\<이름> 19개의 경로 집합이 패키지 File Source 경로 집합과 같다.
	$layout = New-CollectLayout 's21'
	$collect = Invoke-RealCollect
	Assert-True ($collect.Codes.Count -gt 0 -and $collect.Codes[-1] -eq 0) 'S-21 설치 파일 모으기 종료 코드 0' "출력: $($collect.Lines -join ' | ')"
	$publishRoot = $layout.Publish
	$collectedPaths = @(Get-ChildItem -LiteralPath $publishRoot -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName.Substring($publishRoot.Length + 1) })
	$packagePaths = @($sources | ForEach-Object { ($_ -replace '/', '\') -replace '^publish\\', '' })
	Assert-SameLines ($packagePaths | Sort-Object) ($collectedPaths | Sort-Object) 'S-21 모은 파일 경로(설치 폴더 11 + certs 3 + samples 19)와 패키지 File Source 경로가 같음'
	Assert-True (@($collectedPaths | Where-Object { $_ -like 'samples\*' }).Count -eq 19 -and $collectedPaths.Count -eq 33 -and @($collectedPaths | Where-Object { $_ -like 'certs\*' }).Count -eq 3) 'S-21 모은 파일은 설치 폴더 11 + certs 3 + samples 19의 33개' "개수 $($collectedPaths.Count)"

	# ======================================================================
	# INS-002: 설치 속성, setup Custom Action, 서비스 등록, 예시 규칙 (패키지 정의 읽기 + 5단계 대체)
	# ======================================================================
	$installNames = @('SERVER_PORTAL_URL', 'PROTECTION_MODE', 'AGENT_PROFILE', 'AGENT_ID', 'USE_TLS', 'GRPC_TLS', 'TLS_CERT_DIR', 'RUN_OFFSET_EXTRACTION', 'PORTAL_TOKEN')

	function Get-Attr
	{
		param($Node, [string]$Name)
		if ($null -eq $Node) { return '<요소 없음>' }
		if (-not $Node.HasAttribute($Name)) { return '<속성 없음>' }
		$Node.GetAttribute($Name)
	}

	# 요소가 File Id=AgentExe가 든 Component 안에 있는지 본다(BR-54).
	function Test-InAgentExeComponent
	{
		param($Node)
		if ($null -eq $Node) { return $false }
		$component = $Node.ParentNode
		while ($null -ne $component -and $component.LocalName -ne 'Component') { $component = $component.ParentNode }
		if ($null -eq $component) { return $false }
		@($component.SelectNodes("*[local-name()='File'][@Id='AgentExe']")).Count -eq 1
	}

	# Scenario: INS-002/S-27 설치 속성 9개와 재부팅 관련 속성이 정해진 값이다
	# 기대값 변경(INS-005 승인): 지난번 값을 읽는 PX_LAST_* 6개가 더해져 18개다.
	$lastValueNames = @('PX_LAST_PORTAL_URL', 'PX_LAST_PROFILE', 'PX_LAST_AGENT_ID', 'PX_LAST_PORTAL_TLS', 'PX_LAST_GRPC_TLS', 'PX_LAST_CERT_DIR')
	$allPropertyNames = @($installNames + 'KEEP_DATA', 'TOKEN_ONLY', 'CLEAN_INSTALL', 'REBOOT', 'MSIRESTARTMANAGERCONTROL' + $lastValueNames)
	$properties = @(Get-DefNodes 'Property')
	$propertyIds = @($properties | ForEach-Object { $_.GetAttribute('Id') })
	Assert-True ($properties.Count -eq 20) 'S-27 Property는 20개' "개수 $($properties.Count)"
	Assert-SameLines ($allPropertyNames | Sort-Object) ($propertyIds | Sort-Object) 'S-27 Property Id는 속성 9개와 KEEP_DATA, REBOOT, MSIRESTARTMANAGERCONTROL, PX_LAST_* 6개'
	$secureNames = $installNames + 'KEEP_DATA', 'TOKEN_ONLY'
	$notSecure = @($secureNames | Where-Object { $name = $_; @($properties | Where-Object { $_.GetAttribute('Id') -ceq $name -and $_.GetAttribute('Secure') -ceq 'yes' }).Count -ne 1 })
	Assert-True ($notSecure.Count -eq 0) 'S-27 속성 9개와 KEEP_DATA는 모두 Secure="yes"' "아닌 것: $($notSecure -join ',')"
	$withValue = @($properties | Where-Object { $_.HasAttribute('Value') } | ForEach-Object { "$($_.GetAttribute('Id'))=$($_.GetAttribute('Value'))" } | Sort-Object)
	Assert-SameLines @('MSIRESTARTMANAGERCONTROL=Disable', 'REBOOT=ReallySuppress', 'RUN_OFFSET_EXTRACTION=0') $withValue 'S-27 Value가 있는 것은 세 개뿐'
	$hidden = @($properties | Where-Object { $_.HasAttribute('Hidden') } | ForEach-Object { "$($_.GetAttribute('Id'))=$($_.GetAttribute('Hidden'))" })
	Assert-SameLines @('PORTAL_TOKEN=yes') $hidden 'S-27 Hidden="yes"는 PORTAL_TOKEN 하나뿐'

	# Scenario: INS-002/S-28 setup Custom Action은 정해진 속성과 명령줄로 서비스 등록 뒤에 제거가 아닐 때만 돈다
	function Get-ById
	{
		param([string]$Element, [string]$Attribute, [string]$Value)
		@(Get-Nodes $pkg $Element | Where-Object { $_.GetAttribute($Attribute) -ceq $Value })
	}
	$setupActions = @(Get-ById 'CustomAction' 'Id' 'RunAgentSetup')
	$action = $setupActions | Select-Object -First 1
	# 기대값 변경(INS-005 승인): 화면 파일의 PxStartOldRemoval이 더해져 5개다.
	Assert-True (@(Get-DefNodes 'CustomAction').Count -eq 9 -and $setupActions.Count -eq 1) 'S-28 CustomAction은 9개이고 RunAgentSetup은 하나' "개수 $(@(Get-DefNodes 'CustomAction').Count)"
	$actionValues = [ordered]@{ Id = 'RunAgentSetup'; FileRef = 'AgentExe'; Execute = 'deferred'; Impersonate = 'no'; Return = 'check'; HideTarget = 'yes' }
	foreach ($attribute in $actionValues.Keys) { Assert-True ((Get-Attr $action $attribute) -ceq $actionValues[$attribute]) "S-28 CustomAction/@$attribute" "실제 '$(Get-Attr $action $attribute)'" }
	$expectedCommand = 'setup "SERVER_PORTAL_URL=[SERVER_PORTAL_URL]" "PROTECTION_MODE=[PROTECTION_MODE]" "AGENT_PROFILE=[AGENT_PROFILE]" "AGENT_ID=[AGENT_ID]" "USE_TLS=[USE_TLS]" "GRPC_TLS=[GRPC_TLS]" "TLS_CERT_DIR=[TLS_CERT_DIR]" "RUN_OFFSET_EXTRACTION=[RUN_OFFSET_EXTRACTION]" "PORTAL_TOKEN=[PORTAL_TOKEN]"'
	Assert-True ((Get-Attr $action 'ExeCommand') -ceq $expectedCommand) 'S-28 ExeCommand는 spec 4.3절의 글자' "실제 '$(Get-Attr $action 'ExeCommand')'"
	$setupCustoms = @(Get-ById 'Custom' 'Action' 'RunAgentSetup')
	$custom = $setupCustoms | Select-Object -First 1
	Assert-True ($setupCustoms.Count -eq 1 -and @(Get-Nodes $pkg 'InstallExecuteSequence').Count -eq 1) 'S-28 RunAgentSetup의 Custom은 하나이고 InstallExecuteSequence 안에 있음'
	Assert-True ((Get-Attr $custom 'Action') -ceq 'RunAgentSetup' -and (Get-Attr $custom 'After') -ceq 'InstallServices') 'S-28 Custom은 InstallServices 뒤의 RunAgentSetup' "실제 '$(Get-Attr $custom 'Action')' '$(Get-Attr $custom 'After')'"
	Assert-True ((Get-Attr $custom 'Condition') -ceq 'NOT REMOVE~="ALL" AND NOT TOKEN_ONLY="1"') 'S-28 Custom 조건은 제거와 토큰만 바꾸기를 뺀다' "실제 '$(Get-Attr $custom 'Condition')'"
	$agentExe = @(Get-Nodes $pkg 'File' | Where-Object { $_.GetAttribute('Id') -ceq 'AgentExe' }) | Select-Object -First 1
	Assert-True ((Get-Attr $agentExe 'Source') -ceq 'publish\purplex-agent.exe') 'S-28 File AgentExe의 Source는 publish\purplex-agent.exe' "실제 '$(Get-Attr $agentExe 'Source')'"

	# Scenario: INS-002/S-29 서비스는 정해진 이름·계정·시작 방식으로 등록된다
	$services = @(Get-Nodes $pkg 'ServiceInstall')
	$service = $services | Select-Object -First 1
	Assert-True ($services.Count -eq 1 -and (Test-InAgentExeComponent $service)) 'S-29 ServiceInstall은 하나이고 AgentExe와 같은 Component 안에 있음'
	$serviceValues = [ordered]@{ Name = 'PurplexAgent'; DisplayName = 'Purplex Agent'; Type = 'ownProcess'; Start = 'auto'; ErrorControl = 'normal'; Account = 'LocalSystem'; Vital = 'yes' }
	foreach ($attribute in $serviceValues.Keys) { Assert-True ((Get-Attr $service $attribute) -ceq $serviceValues[$attribute]) "S-29 ServiceInstall/@$attribute" "실제 '$(Get-Attr $service $attribute)'" }
	Assert-True ($null -ne $service -and -not $service.HasAttribute('Arguments') -and -not $service.HasAttribute('Password')) 'S-29 Arguments와 Password 속성이 없음'

	# Scenario: INS-002/S-30 서비스는 지연 시작하고 세 번 모두 5초 뒤 재시작하며 하루 뒤 실패 횟수를 지운다
	Assert-True (@(Get-DefNodes 'ServiceConfig').Count -eq 0 -and @(Get-DefNodes 'ServiceConfigFailureActions').Count -eq 0) 'S-30 내장 서비스 설정 요소가 없음(설치 오류 1939)'
	$sc = [ordered]@{
		SetAgentDelayedStart = '"[System64Folder]sc.exe" config PurplexAgent start= delayed-auto'
		SetAgentRecovery     = '"[System64Folder]sc.exe" failure PurplexAgent reset= 86400 actions= restart/5000/restart/5000/restart/5000'
	}
	foreach ($name in $sc.Keys) {
		$node = @(Get-ById 'CustomAction' 'Id' $name) | Select-Object -First 1
		Assert-True ((Get-Attr $node 'ExeCommand') -ceq $sc[$name] -and (Get-Attr $node 'Directory') -ceq 'System64Folder' -and (Get-Attr $node 'Execute') -ceq 'deferred' -and (Get-Attr $node 'Impersonate') -ceq 'no' -and (Get-Attr $node 'Return') -ceq 'check') "S-30 $name"
		$step = @(Get-ById 'Custom' 'Action' $name) | Select-Object -First 1
		Assert-True ((Get-Attr $step 'Condition') -ceq 'NOT REMOVE~="ALL"') "S-30 $name 의 조건"
	}

	# Scenario: INS-002/S-31 서비스는 설치 때 기다리지 않고 시작하고, 설치·제거 때 멈추기를 기다리며, 제거 때 지워진다
	$controls = @(Get-Nodes $pkg 'ServiceControl')
	Assert-True ($controls.Count -eq 2 -and @($controls | Where-Object { Test-InAgentExeComponent $_ }).Count -eq 2) 'S-31 ServiceControl은 2개이고 둘 다 AgentExe와 같은 Component 안에 있음' "개수 $($controls.Count)"
	$startControl = @(Get-ById 'ServiceControl' 'Id' 'AgentServiceStart') | Select-Object -First 1
	$startValues = [ordered]@{ Name = 'PurplexAgent'; Start = 'install'; Wait = 'no'; Stop = '<속성 없음>'; Remove = '<속성 없음>' }
	foreach ($attribute in $startValues.Keys) { Assert-True ((Get-Attr $startControl $attribute) -ceq $startValues[$attribute]) "S-31 AgentServiceStart/@$attribute" "실제 '$(Get-Attr $startControl $attribute)'" }
	$stopControl = @(Get-ById 'ServiceControl' 'Id' 'AgentServiceStop') | Select-Object -First 1
	$stopValues = [ordered]@{ Name = 'PurplexAgent'; Stop = 'both'; Remove = 'uninstall'; Wait = 'yes'; Start = '<속성 없음>' }
	foreach ($attribute in $stopValues.Keys) { Assert-True ((Get-Attr $stopControl $attribute) -ceq $stopValues[$attribute]) "S-31 AgentServiceStop/@$attribute" "실제 '$(Get-Attr $stopControl $attribute)'" }

	# Scenario: INS-002/S-32 패키지는 서비스 환경 값과 환경 변수를 만들지 않는다
	Assert-True ($null -ne $pkg -and @(Get-Nodes $pkg 'RegistryValue').Count -eq 0) 'S-32 RegistryValue 요소가 없음(서비스 환경 값은 setup이 씀, INS-003 BR-45)'
	Assert-True ($null -ne $pkg -and @(Get-Nodes $pkg 'Environment').Count -eq 0) 'S-32 Environment 요소가 없음(시스템 환경 변수를 만들지 않음)'

	# Scenario: INS-002/S-33 제거하면 설정 덮어쓰기 파일을 지운다
	$removeFiles = @(Get-Nodes $pkg 'RemoveFile')
	$removeFile = $removeFiles | Select-Object -First 1
	Assert-True ($removeFiles.Count -eq 1 -and (Test-InAgentExeComponent $removeFile)) 'S-33 RemoveFile은 하나이고 AgentExe와 같은 Component 안에 있음'
	$removeExpected = [ordered]@{ Id = 'RemoveOverrideFile'; Name = 'appsettings.override.json'; On = 'uninstall' }
	foreach ($attribute in $removeExpected.Keys) { Assert-True ((Get-Attr $removeFile $attribute) -ceq $removeExpected[$attribute]) "S-33 RemoveFile/@$attribute" "실제 '$(Get-Attr $removeFile $attribute)'" }

	# Scenario: INS-002/S-34 예시 규칙 19개는 패키지와 빌드 5단계의 목록이 같다
	$layout = New-CollectLayout 's34'
	$collect = Invoke-RealCollect
	Assert-True ($collect.Codes.Count -gt 0 -and $collect.Codes[-1] -eq 0) 'S-34 설치 파일 모으기 종료 코드 0' "출력: $($collect.Lines -join ' | ')"
	$collectedSamples = @(Get-ChildItem -LiteralPath (Join-Path $layout.Publish 'samples') -File -ErrorAction SilentlyContinue | ForEach-Object { $_.Name })
	$sampleGroup = @(Get-Nodes $pkg 'ComponentGroup' | Where-Object { $_.GetAttribute('Id') -ceq 'RuleSamples' }) | Select-Object -First 1
	$groupFiles = @(if ($sampleGroup) { @($sampleGroup.SelectNodes('.//*[local-name()=''File'']')) } else { @() })
	$packageSamples = @($groupFiles | ForEach-Object { ($_.GetAttribute('Source') -replace '/', '\') -replace '^.*\\', '' })
	Assert-SameLines ($sampleNames | Sort-Object) ($packageSamples | Sort-Object) 'S-34 패키지 RuleSamples 파일 이름은 b1-1~9, b2-1~9, b3의 19개'
	Assert-SameLines ($sampleNames | Sort-Object) ($collectedSamples | Sort-Object) 'S-34 5단계가 publish\samples에 복사한 파일 이름은 같은 19개'
	Assert-True ((Get-Attr $sampleGroup 'Directory') -ceq 'SAMPLESFOLDER') 'S-34 RuleSamples의 Directory는 SAMPLESFOLDER' "실제 '$(Get-Attr $sampleGroup 'Directory')'"
	$chain = @()
	$cursor = @(Get-Nodes $pkg 'Directory' | Where-Object { $_.GetAttribute('Id') -ceq 'SAMPLESFOLDER' }) | Select-Object -First 1
	while ($null -ne $cursor -and $cursor.LocalName -in 'Directory', 'StandardDirectory')
	{
		$chain += "$($cursor.LocalName):$($cursor.GetAttribute('Id')):$($cursor.GetAttribute('Name'))"
		$cursor = $cursor.ParentNode
	}
	Assert-SameLines @('Directory:SAMPLESFOLDER:samples', 'Directory:RULESFOLDER:rules', 'Directory:DATAFOLDER:PurpleXAgent', 'StandardDirectory:CommonAppDataFolder:') $chain 'S-34 samples → rules → PurpleXAgent → CommonAppDataFolder 순서'
	Assert-True ($groupFiles.Count -eq 19 -and @($groupFiles | Where-Object { ($_.GetAttribute('Source') -replace '/', '\') -cnotmatch '^publish\\samples\\[^\\]+$' }).Count -eq 0) 'S-34 각 File Source는 publish\samples\<이름>' "개수 $($groupFiles.Count)"

	# Scenario: INS-002/S-35 패키지 정의는 새 허용 목록 그대로이고 재부팅 요소가 없으며 예시 원본이 저장소에 있다
	# 기대값 변경(INS-005 승인): 개수와 금지 요소는 INS-005 4.4절을 따르고 두 정의 파일을 합쳐 본다.
	Assert-SameLines @() @($outsideAllowed) 'S-35 허용 목록(INS-001 4.5절 + INS-002 4.4절, INS-003·INS-005 4.4절의 변경 반영) 밖의 요소·속성이 없음'
	Assert-True (@(Get-DefNodes 'Property').Count -eq 20 -and @(Get-DefNodes 'StandardDirectory').Count -eq 3 -and @(Get-DefNodes 'Directory').Count -eq 5 -and @(Get-DefNodes 'Component').Count -eq 33 -and @(Get-DefNodes 'CustomAction').Count -eq 9) 'S-35 Property 20, StandardDirectory 3, Directory 5, Component 33, CustomAction 9'
	$stillForbidden = @($forbidden | Where-Object { @(Get-DefNodes $_).Count -gt 0 })
	Assert-SameLines @() $stillForbidden 'S-35 Binary·RegistryKey·RegistryValue·ScheduleReboot·ForceReboot·Environment 요소가 없음'
	$foreign = @(@(Get-ForeignNamespaces $pkg) + @(Get-ForeignNamespaces $screens))
	Assert-SameLines @() $foreign 'S-35 WiX 기본과 ui 밖의 이름공간 선언이 없음'
	$appendixDir = Join-Path $repoRoot 'contracts\rules\appendix-b'
	$missingInRepo = @($packageSamples | Where-Object { -not (Test-Path -LiteralPath (Join-Path $appendixDir $_) -PathType Leaf) })
	Assert-True ($packageSamples.Count -eq 19 -and $missingInRepo.Count -eq 0) 'S-35 RuleSamples의 19개 이름이 저장소 contracts/rules/appendix-b에 있음' "없는 것: $($missingInRepo -join ',')"
	Assert-True (@($packageSamples | Where-Object { $_ -ceq 'b1-10.json' -or $_.StartsWith('b4') }).Count -eq 0) 'S-35 b1-10.json과 b4로 시작하는 이름이 없음'

	# Scenario: INS-002/S-36 예시 파일 하나가 없으면 5단계가 실패한다
	$null = New-CollectLayout 's36' 'b2-4.json'
	$collect = Invoke-RealCollect
	Assert-True ($collect.Codes.Count -gt 0 -and $collect.Codes[-1] -eq 1) 'S-36 단계 종료 코드는 1' "코드 $($collect.Codes -join ',')"
	$missingLines = @($collect.Lines | Where-Object { $_.StartsWith('설치 파일을 찾을 수 없습니다: ') -and $_.EndsWith('b2-4.json') })
	Assert-True ($missingLines.Count -ge 1) 'S-36 "설치 파일을 찾을 수 없습니다: "로 시작하고 b2-4.json으로 끝나는 줄이 있음' "출력: $($collect.Lines -join ' | ')"

	# ======================================================================
	# INS-003: 제거 Custom Action, 업그레이드 구분, 서비스 제어 둘 (패키지 정의 읽기)
	# ======================================================================
	$removalActions = @('MarkAgentRemoval', 'UnmarkAgentRemoval', 'RunAgentCleanup')
	$removalCondition = 'REMOVE~="ALL" AND NOT UPGRADINGPRODUCTCODE'

	# Scenario: INS-003/S-35 속성은 19개이고 AGENT_PROFILE에 값이 없으며 KEEP_DATA가 Secure다
	# 기대값 변경(INS-005 승인): Property Id 12개 -> 18개.
	Assert-SameLines ($allPropertyNames | Sort-Object) ($propertyIds | Sort-Object) 'INS-003 S-35 Property Id 20개'
	foreach ($name in 'AGENT_PROFILE', 'KEEP_DATA')
	{
		$node = @(Get-ById 'Property' 'Id' $name) | Select-Object -First 1
		Assert-True ((Get-Attr $node 'Value') -ceq '<속성 없음>' -and (Get-Attr $node 'Secure') -ceq 'yes') "INS-003 S-35 $name 은 Value가 없고 Secure=yes" "Value '$(Get-Attr $node 'Value')', Secure '$(Get-Attr $node 'Secure')'"
	}
	$offsetProperty = @(Get-ById 'Property' 'Id' 'RUN_OFFSET_EXTRACTION') | Select-Object -First 1
	$tokenProperty = @(Get-ById 'Property' 'Id' 'PORTAL_TOKEN') | Select-Object -First 1
	Assert-True ((Get-Attr $offsetProperty 'Value') -ceq '0') 'INS-003 S-35 RUN_OFFSET_EXTRACTION은 Value=0'
	Assert-True ((Get-Attr $tokenProperty 'Hidden') -ceq 'yes') 'INS-003 S-35 PORTAL_TOKEN은 Hidden=yes'

	# Scenario: INS-003/S-36 제거 Custom Action 셋은 SYSTEM으로 돌고 결과를 무시한다
	# 기대값 변경(INS-005 승인): CustomAction 4개 -> 5개.
	Assert-True (@(Get-DefNodes 'CustomAction').Count -eq 9) 'INS-003 S-36 CustomAction은 9개' "개수 $(@(Get-DefNodes 'CustomAction').Count)"
	foreach ($attribute in $actionValues.Keys) { Assert-True ((Get-Attr $action $attribute) -ceq $actionValues[$attribute]) "INS-003 S-36 RunAgentSetup/@$attribute 는 INS-002 값 그대로" "실제 '$(Get-Attr $action $attribute)'" }
	Assert-True ((Get-Attr $action 'ExeCommand') -ceq $expectedCommand) 'INS-003 S-36 RunAgentSetup의 ExeCommand는 INS-002 값 그대로'
	$removalExpected = [ordered]@{
		MarkAgentRemoval   = @{ Execute = 'deferred'; ExeCommand = 'uninstall prepare' }
		UnmarkAgentRemoval = @{ Execute = 'rollback'; ExeCommand = 'uninstall cancel' }
		RunAgentCleanup    = @{ Execute = 'deferred'; ExeCommand = 'uninstall cleanup "KEEP_DATA=[KEEP_DATA]"' }
	}
	foreach ($name in $removalExpected.Keys)
	{
		$node = @(Get-ById 'CustomAction' 'Id' $name) | Select-Object -First 1
		$wanted = [ordered]@{ FileRef = 'AgentExe'; Execute = $removalExpected[$name].Execute; Impersonate = 'no'; Return = 'ignore'; ExeCommand = $removalExpected[$name].ExeCommand; HideTarget = '<속성 없음>' }
		foreach ($attribute in $wanted.Keys) { Assert-True ((Get-Attr $node $attribute) -ceq $wanted[$attribute]) "INS-003 S-36 $name/@$attribute" "실제 '$(Get-Attr $node $attribute)'" }
	}

	# Scenario: INS-003/S-37 제거 Custom Action은 업그레이드가 아닌 제거에서만 정해진 자리에 돈다
	$removalBefore = [ordered]@{ UnmarkAgentRemoval = 'MarkAgentRemoval'; MarkAgentRemoval = 'StopServices'; RunAgentCleanup = 'RemoveFiles' }
	foreach ($name in $removalActions)
	{
		$nodes = @(Get-ById 'Custom' 'Action' $name)
		$node = $nodes | Select-Object -First 1
		Assert-True ($nodes.Count -eq 1 -and $node.ParentNode.LocalName -ceq 'InstallExecuteSequence') "INS-003 S-37 $name 의 Custom은 InstallExecuteSequence에 하나" "개수 $($nodes.Count)"
		Assert-True ((Get-Attr $node 'Before') -ceq $removalBefore[$name]) "INS-003 S-37 $name 은 $($removalBefore[$name]) 앞" "실제 '$(Get-Attr $node 'Before')'"
		Assert-True ((Get-Attr $node 'Condition') -ceq $removalCondition) "INS-003 S-37 $name 의 조건" "실제 '$(Get-Attr $node 'Condition')'"
	}

	# Scenario: INS-003/S-38 setup은 서비스 등록 뒤에 돌고 MSI는 서비스 환경 값을 쓰지 않는다
	Assert-True ((Get-Attr $custom 'After') -ceq 'InstallServices') 'INS-003 S-38 RunAgentSetup은 After=InstallServices' "실제 '$(Get-Attr $custom 'After')'"
	Assert-True ((Get-Attr $custom 'Condition') -ceq 'NOT REMOVE~="ALL" AND NOT TOKEN_ONLY="1"') 'INS-003 S-38 RunAgentSetup의 조건' "실제 '$(Get-Attr $custom 'Condition')'"
	Assert-True ($null -ne $pkg -and @(Get-Nodes $pkg 'RegistryValue').Count -eq 0) 'INS-003 S-38 RegistryValue 요소가 없음'

	# Scenario: INS-003/S-39 서비스 제어는 기다리지 않는 시작과 기다리는 멈춤 둘이다
	Assert-True ($controls.Count -eq 2) 'INS-003 S-39 ServiceControl은 2개' "개수 $($controls.Count)"
	foreach ($attribute in $startValues.Keys) { Assert-True ((Get-Attr $startControl $attribute) -ceq $startValues[$attribute]) "INS-003 S-39 AgentServiceStart/@$attribute" "실제 '$(Get-Attr $startControl $attribute)'" }
	foreach ($attribute in $stopValues.Keys) { Assert-True ((Get-Attr $stopControl $attribute) -ceq $stopValues[$attribute]) "INS-003 S-39 AgentServiceStop/@$attribute" "실제 '$(Get-Attr $stopControl $attribute)'" }
	Assert-True ((Test-InAgentExeComponent $startControl) -and (Test-InAgentExeComponent $stopControl)) 'INS-003 S-39 둘 다 File AgentExe가 든 Component 안에 있음'

	# Scenario: INS-003/S-40 패키지는 새 허용 목록 그대로이고 금지 요소가 없으며 새 패키지는 UI 확장 하나다
	Assert-SameLines @() @($outsideAllowed) 'INS-003 S-40 허용 목록 밖의 요소·속성이 없음'
	# 기대값 변경(INS-005 승인): 화면과 UI 확장 하나는 허용된다. 금지 요소와 이름공간은 INS-005 4.4절이다.
	$forbiddenNow = @($forbidden | Where-Object { @(Get-DefNodes $_).Count -gt 0 })
	Assert-SameLines @() $forbiddenNow 'INS-003 S-40 금지 요소가 없음'
	Assert-SameLines @() $foreign 'INS-003 S-40 WiX 기본과 ui 밖의 이름공간이 없음'
	Assert-SameLines @('WixToolset.UI.wixext/5.0.2') $packageReferences 'INS-003 S-40 wixproj의 PackageReference는 UI 확장 하나'

	# ======================================================================
	# INS-004: 코드 서명, signtool 찾기, 비밀번호, 출시 버전 확인, 버전 검사, 버전 리소스 정의
	# 진짜 signtool·인증서·git·빌드를 쓰지 않는다. 함수를 같은 이름으로 다시 정의하거나 임시 폴더의 가짜 파일, -DryRun만 쓴다.
	# ======================================================================
	$thumbLower = '0123456789abcdef0123456789abcdef01234567'
	$thumbUpper = '0123456789ABCDEF0123456789ABCDEF01234567'
	$stampUrl = 'http://timestamp.example.com'
	$fakeSecret = 'pw-INS004-secret'
	$passwordName = 'PURPLEX_SIGN_PFX_PASSWORD'
	$untrustedWarning = '서명하지 않은 MSI입니다. 테스트 VM에서만 쓰세요'
	$signTargets = @('purplex-agent.exe', 'purplex-ldap.dll', 'purplex-rpc.dll', 'purplex-rules.dll')

	$signRoot = Join-Path $tmpRoot 'ins004'
	New-Item -ItemType Directory -Path $signRoot | Out-Null
	$tempPfx = Join-Path $signRoot 'sign.pfx'
	[IO.File]::WriteAllText($tempPfx, '')
	# 존재만 확인하는 가짜 signtool 파일이다. 이 파일을 쓰는 사례는 Invoke-Tool을 대체하거나 -DryRun이라 실행하지 않는다.
	$stubTool = Join-Path $signRoot 'stub\signtool.cmd'
	New-Item -ItemType Directory -Path (Split-Path -Parent $stubTool) | Out-Null
	[IO.File]::WriteAllText($stubTool, "@exit /b 9`r`n")

	function Set-SignPassword { param([string]$Value) [Environment]::SetEnvironmentVariable($passwordName, $Value) }

	# 함수가 아직 없거나 예외가 나도 나머지 사례가 돌도록 실패 하나로 센다. 환경 변수는 사례마다 원래대로 돌린다.
	function Invoke-Case
	{
		param([string]$CaseTitle, [scriptblock]$CaseBody)
		try { . $CaseBody }
		catch { Assert-True $false "$CaseTitle 실행 중 예외" "$($_.Exception.Message)" }
		finally { [Environment]::SetEnvironmentVariable($passwordName, $originalPassword) }
	}

	function Resolve-Case
	{
		param([hashtable]$Given)
		$all = @{ SignThumbprint = ''; SignPfx = ''; TimestampUrl = ''; SignToolPath = '' }
		foreach ($key in $Given.Keys) { $all[$key] = $Given[$key] }
		Resolve-SigningConfig @all
	}

	# git 실행 함수 대체: 따로 정하지 않으면 태그 없음, HEAD는 커밋 B. 호출 수를 센다.
	function Reset-Git
	{
		param([object[]]$Tags = @(), [string]$Failure = '')
		$script:GitState = @{ Head = 'B'; Tags = @($Tags) }
		$script:GitFailure = $Failure
		$script:GitCalls = 0
	}
	function Get-GitReleaseState
	{
		param([string]$RepoRoot)
		$script:GitCalls++
		if ($script:GitFailure) { throw $script:GitFailure }
		$script:GitState
	}
	function New-Tag { param([string]$Name, [string]$Commit) @{ Name = $Name; Commit = $Commit } }

	# 가짜 경로: RepoRoot, Publish, Msi를 임시 폴더로 바꾼다. Publish의 파일 내용은 아무 글자다.
	function New-SigningLayout
	{
		param([string]$Without = '')
		$root = Join-Path $signRoot ('case-' + [guid]::NewGuid().ToString('N'))
		$publish = Join-Path $root 'install\publish'
		New-Item -ItemType Directory -Path $publish -Force | Out-Null
		foreach ($name in $signTargets + @('symsrv.dll', 'dbghelp.dll', 'appsettings.json'))
		{
			if ($name -cne $Without) { [IO.File]::WriteAllText((Join-Path $publish $name), 'x') }
		}
		Write-RootVersion $root
		$script:FakePaths = @{
			RepoRoot = $root; Publish = $publish; Msi = (Join-Path $root 'install\bin\Release\PurplexAgent-9.8.7.msi')
			WixProject = (Join-Path $root 'install\PurplexAgent.wixproj')
		}
		$script:ToolCalls = New-Object System.Collections.ArrayList
		$script:SignExit = { 0 }
		$script:FakePaths
	}

	# Invoke-Tool 대체: 호출을 순서대로 기록한다. dotnet(7단계 WiX)은 MSI를 쓰고, 나머지(signtool)는 사례가 정한 코드를 돌려준다.
	function Invoke-Tool
	{
		param([string]$FilePath, [string[]]$Arguments)
		$call = @{ FilePath = $FilePath; Arguments = @($Arguments) }
		[void]$script:ToolCalls.Add($call)
		if ($FilePath -ceq 'dotnet')
		{
			New-Item -ItemType Directory -Force (Split-Path -Parent $script:FakePaths.Msi) | Out-Null
			[IO.File]::WriteAllText($script:FakePaths.Msi, 'NEW')
			return 0
		}
		[int](& $script:SignExit $call)
	}
	function Get-SignCalls { @($script:ToolCalls | Where-Object { $_.FilePath -cne 'dotnet' }) }
	function Format-Call { param($Call) "$($Call.Arguments[0])|$($Call.Arguments[-1])" }

	function New-ThumbSigning
	{
		param([string]$ToolPath)
		@{ Mode = 'Thumbprint'; Thumbprint = $thumbUpper; PfxPath = ''; TimestampUrl = $stampUrl; SignToolPath = $ToolPath; Password = '' }
	}

	# 함수 하나를 부르고 (종료 코드, 출력 줄)을 돌려준다. 정수는 종료 코드, 나머지는 출력 줄이다.
	function Invoke-Captured
	{
		param([scriptblock]$Body)
		$captured = @(& $Body 6>&1 3>&1 2>&1)
		$ints = @($captured | Where-Object { $_ -is [int] })
		@{
			ExitCode = if ($ints.Count -gt 0) { $ints[-1] } else { $null }
			Lines    = @($captured | Where-Object { $_ -isnot [int] } | ForEach-Object { "$_" })
		}
	}
	# 진입 함수(Invoke-Build)를 명령줄과 같은 인수로 같은 프로세스에서 부른다.
	function Invoke-Entry { param([hashtable]$Arguments = @{}) Invoke-Captured { Invoke-Build @Arguments } }
	function Get-ThumbArguments { @{ SignThumbprint = $thumbLower; TimestampUrl = $stampUrl; SignToolPath = $stubTool } }

	function Get-FolderSnapshot
	{
		param([string]$Folder)
		(Get-ChildItem -LiteralPath $Folder -Recurse -Force | ForEach-Object { "$($_.FullName)|$($_.Length)|$($_.LastWriteTimeUtc.Ticks)" }) -join "`n"
	}

	# ---- INS-004 1. 서명 인수 판정 ----
	$bothError = '서명 인수 오류: -SignThumbprint와 -SignPfx는 함께 쓸 수 없습니다'
	$noCertError = '서명 인수 오류: 인증서가 없습니다 (-SignThumbprint 또는 -SignPfx)'
	$noUrlError = '서명 인수 오류: 타임스탬프 주소가 없습니다 (-TimestampUrl)'
	# Scenario: INS-004/S-01 인수 조합으로 서명 설정이 정해진다
	$combos = @(
		@{ Label = '인수 없음'; Given = @{}; Expected = @{ Mode = 'None'; Error = '' } },
		@{ Label = '지문과 주소'; Given = @{ SignThumbprint = $thumbLower; TimestampUrl = $stampUrl }; Expected = @{ Mode = 'Thumbprint'; Thumbprint = $thumbUpper; TimestampUrl = $stampUrl; Error = '' } },
		@{ Label = '지문과 signtool 경로'; Given = @{ SignThumbprint = $thumbLower; TimestampUrl = $stampUrl; SignToolPath = $stubTool }; Expected = @{ Mode = 'Thumbprint'; SignToolPath = $stubTool; Error = '' } },
		@{ Label = 'PFX와 주소'; Given = @{ SignPfx = $tempPfx; TimestampUrl = $stampUrl }; Expected = @{ Mode = 'Pfx'; PfxPath = $tempPfx; TimestampUrl = $stampUrl; Error = '' } },
		@{ Label = '지문과 PFX'; Given = @{ SignThumbprint = $thumbLower; SignPfx = $tempPfx; TimestampUrl = $stampUrl }; Expected = @{ Error = $bothError } },
		@{ Label = '주소만'; Given = @{ TimestampUrl = $stampUrl }; Expected = @{ Error = $noCertError } },
		@{ Label = 'signtool 경로만'; Given = @{ SignToolPath = $stubTool }; Expected = @{ Error = $noCertError } },
		@{ Label = '지문만'; Given = @{ SignThumbprint = $thumbLower }; Expected = @{ Error = $noUrlError } },
		@{ Label = 'PFX만'; Given = @{ SignPfx = $tempPfx }; Expected = @{ Error = $noUrlError } }
	)
	foreach ($row in $combos)
	{
		Invoke-Case "INS-004 S-01 [$($row.Label)]" {
			$config = Resolve-Case $row.Given
			foreach ($key in $row.Expected.Keys)
			{
				Assert-True ([string]$config.$key -ceq [string]$row.Expected[$key]) "INS-004 S-01 [$($row.Label)] $key" "기대 '$($row.Expected[$key])' 실제 '$($config.$key)'"
			}
		}
	}

	# Scenario: INS-004/S-02 인증서 지문은 16진수 40자만 받는다
	$thumbRows = @(
		@{ Label = '소문자 40자'; Thumb = $thumbLower; Length = 0 },
		@{ Label = '대문자 40자'; Thumb = $thumbUpper; Length = 0 },
		@{ Label = '39자'; Thumb = $thumbLower.Substring(0, 39); Length = 39 },
		@{ Label = '41자'; Thumb = "${thumbLower}8"; Length = 41 },
		@{ Label = 'U+200E 붙음'; Thumb = ([string][char]0x200E) + $thumbLower; Length = 41 },
		@{ Label = '공백으로 나눔'; Thumb = '01 23 45 67 89 ab cd ef 01 23 45 67 89 ab cd ef 01 23 45 67'; Length = 59 },
		@{ Label = '16진수가 아닌 글자'; Thumb = 'G' + $thumbLower.Substring(1); Length = 40 }
	)
	foreach ($row in $thumbRows)
	{
		Invoke-Case "INS-004 S-02 [$($row.Label)]" {
			$config = Resolve-Case @{ SignThumbprint = $row.Thumb; TimestampUrl = $stampUrl }
			if ($row.Length -eq 0)
			{
				Assert-True ([string]$config.Error -ceq '' -and $config.Mode -ceq 'Thumbprint' -and $config.Thumbprint -ceq $thumbUpper) "INS-004 S-02 [$($row.Label)] 대문자 지문으로 서명" "Mode '$($config.Mode)' 지문 '$($config.Thumbprint)' 오류 '$($config.Error)'"
			}
			else
			{
				$expected = "서명 인수 오류: 인증서 지문은 16진수 40자여야 합니다 (받은 글자 수 $($row.Length))"
				Assert-True ([string]$config.Error -ceq $expected) "INS-004 S-02 [$($row.Label)] 오류 문구" "실제 '$($config.Error)'"
				$leaked = ([string]$config.Error).IndexOf('456789', [StringComparison]::OrdinalIgnoreCase) -ge 0 -or ([string]$config.Error).Contains('45 67')
				Assert-True ([string]$config.Error -ne '' -and -not $leaked) "INS-004 S-02 [$($row.Label)] 오류 문구에 지문 글자가 없음" "실제 '$($config.Error)'"
			}
		}
	}

	# Scenario: INS-004/S-03 타임스탬프 주소는 http 또는 https 절대 주소만 받는다
	$urlRows = @(
		@{ Url = 'http://timestamp.example.com'; Good = $true },
		@{ Url = 'https://timestamp.example.com/rfc3161'; Good = $true },
		@{ Url = 'ftp://timestamp.example.com'; Good = $false },
		@{ Url = 'timestamp.example.com'; Good = $false },
		@{ Url = 'https://'; Good = $false }
	)
	foreach ($row in $urlRows)
	{
		Invoke-Case "INS-004 S-03 [$($row.Url)]" {
			$config = Resolve-Case @{ SignThumbprint = $thumbLower; TimestampUrl = $row.Url }
			if ($row.Good) { Assert-True ([string]$config.Error -ceq '' -and $config.Mode -ceq 'Thumbprint' -and $config.TimestampUrl -ceq $row.Url) "INS-004 S-03 [$($row.Url)] 받음" "주소 '$($config.TimestampUrl)' 오류 '$($config.Error)'" }
			else { Assert-True ([string]$config.Error -ceq "서명 인수 오류: 타임스탬프 주소는 http:// 또는 https://로 시작하는 절대 주소여야 합니다: $($row.Url)") "INS-004 S-03 [$($row.Url)] 거부" "실제 '$($config.Error)'" }
		}
	}

	# Scenario: INS-004/S-04 PFX 파일이 없으면 오류이고 상대 경로는 전체 경로로 바뀐다
	foreach ($pfxName in 'missing.pfx', 'sign.pfx')
	{
		Invoke-Case "INS-004 S-04 [$pfxName]" {
			Push-Location $signRoot
			try { $config = Resolve-Case @{ SignPfx = $pfxName; TimestampUrl = $stampUrl } }
			finally { Pop-Location }
			$full = Join-Path $signRoot $pfxName
			if ($pfxName -ceq 'missing.pfx') { Assert-True ([string]$config.Error -ceq "서명 인수 오류: PFX 파일이 없습니다: $full") 'INS-004 S-04 없는 PFX는 전체 경로와 함께 오류' "실제 '$($config.Error)'" }
			else { Assert-True ([string]$config.Error -ceq '' -and $config.Mode -ceq 'Pfx' -and $config.PfxPath -ceq $full) 'INS-004 S-04 상대 경로는 현재 폴더 기준 전체 경로' "Mode '$($config.Mode)' 경로 '$($config.PfxPath)' 오류 '$($config.Error)'" }
		}
	}

	# Scenario: INS-004/S-05 서명 인수 오류면 어떤 단계도 시작하지 않고 종료 코드 2로 끝난다
	# 판정이 빠진 구현이 진짜 저장소를 빌드하지 않도록, build.ps1을 임시 폴더의 가짜 저장소에 복사해 실행한다.
	Invoke-Case 'INS-004 S-05' {
		$fakeRoot = Join-Path $signRoot 's05'
		New-Item -ItemType Directory -Path (Join-Path $fakeRoot 'install\publish') -Force | Out-Null
		Copy-Item -LiteralPath $buildScript -Destination (Join-Path $fakeRoot 'install\build.ps1')
		Write-RootVersion $fakeRoot
		[IO.File]::WriteAllText((Join-Path $fakeRoot 'install\publish\purplex-agent.exe'), 'x')
		$before = Get-FolderSnapshot (Join-Path $fakeRoot 'install\publish')
		$previous = $ErrorActionPreference
		$ErrorActionPreference = 'Continue'
		try
		{
			$output = @(& $powershellHost -NoProfile -ExecutionPolicy Bypass -File (Join-Path $fakeRoot 'install\build.ps1') -SignThumbprint $thumbLower -SignPfx $tempPfx -TimestampUrl $stampUrl 2>&1 | ForEach-Object { "$_" })
			$exit = $LASTEXITCODE
		}
		finally { $ErrorActionPreference = $previous }
		Assert-True ($exit -eq 2) 'INS-004 S-05 종료 코드 2' "실제 ${exit}: $($output -join ' | ')"
		Assert-True (@($output | Where-Object { $_.Trim() -ceq $bothError }).Count -eq 1) 'INS-004 S-05 오류 줄이 하나' ($output -join ' | ')
		Assert-True (-not (($output -join "`n").Contains('[1/8]'))) 'INS-004 S-05 [1/8]이 없음' ($output -join ' | ')
		Assert-True ((Test-Path -LiteralPath (Join-Path $fakeRoot 'install\publish')) -and (Get-FolderSnapshot (Join-Path $fakeRoot 'install\publish')) -ceq $before) 'INS-004 S-05 install\publish가 그대로'
	}

	# Scenario: INS-004/S-37 signtool에 넘길 수 없는 PFX 비밀번호는 빌드 전에 거부한다
	# 탭 행과 지문 행은 시나리오 표에 없지만 BR-47의 조건(공백이나 탭, PFX로 서명할 때만)을 지키려고 더했다.
	$unpassableError = '서명 인수 오류: PURPLEX_SIGN_PFX_PASSWORD의 값은 signtool에 넘길 수 없습니다 (큰따옴표가 있거나, 공백이 있으면서 \로 끝남)'
	$passRows = @(
		@{ Label = '큰따옴표'; Password = 'q"uote'; Mode = 'Pfx'; Rejected = $true },
		@{ Label = '공백 있고 \로 끝남'; Password = 'pass word\'; Mode = 'Pfx'; Rejected = $true },
		@{ Label = '탭 있고 \로 끝남'; Password = "pass`tword\"; Mode = 'Pfx'; Rejected = $true },
		@{ Label = '공백만 있음'; Password = 'pass word'; Mode = 'Pfx'; Rejected = $false },
		@{ Label = '\로 끝나기만 함'; Password = 'password\'; Mode = 'Pfx'; Rejected = $false },
		@{ Label = '지문 서명은 비밀번호를 보지 않음'; Password = 'q"uote'; Mode = 'Thumbprint'; Rejected = $false }
	)
	foreach ($row in $passRows)
	{
		Invoke-Case "INS-004 S-37 [$($row.Label)]" {
			$null = New-SigningLayout
			Reset-Git
			$arguments = @{ SignThumbprint = ''; SignPfx = ''; TimestampUrl = $stampUrl; SignToolPath = $stubTool }
			if ($row.Mode -ceq 'Pfx') { $arguments.SignPfx = $tempPfx } else { $arguments.SignThumbprint = $thumbLower }
			Set-SignPassword $row.Password
			$prepared = Initialize-Signing @arguments
			$tag = "INS-004 S-37 [$($row.Label)]"
			$expectedCode = if ($row.Rejected) { 2 } else { 0 }
			$expectedError = if ($row.Rejected) { $unpassableError } else { '' }
			Assert-True ($prepared.ExitCode -eq $expectedCode) "$tag 준비 종료 코드 $expectedCode" "실제 $($prepared.ExitCode) 오류 '$($prepared.Error)'"
			Assert-True ([string]$prepared.Error -ceq $expectedError) "$tag 오류 문구" "실제 '$($prepared.Error)'"
			Assert-True (-not ([string]$prepared.Error).Contains($row.Password)) "$tag 오류 문구에 비밀번호 글자가 없음"
			Assert-True ($null -eq [Environment]::GetEnvironmentVariable($passwordName)) "$tag 환경 변수를 지움"
			if (-not $row.Rejected)
			{
				$held = if ($row.Mode -ceq 'Pfx') { $row.Password } else { '' }
				Assert-True ([string]$prepared.Signing.Password -ceq $held) "$tag 들고 있는 비밀번호는 받은 값 그대로" "길이 $(([string]$prepared.Signing.Password).Length)"
				return
			}
			# BR-47: 진입 함수는 그 한 줄만 쓰고 종료 코드 2로 끝나며 어떤 단계도 시작하지 않는다.
			Set-SignPassword $row.Password
			$run = Invoke-Entry @{ SignPfx = $tempPfx; TimestampUrl = $stampUrl; SignToolPath = $stubTool }
			Assert-True ($run.ExitCode -eq 2) "$tag 빌드 종료 코드 2" "실제 $($run.ExitCode)"
			Assert-SameLines @($unpassableError) $run.Lines "$tag 출력은 오류 한 줄뿐"
			Assert-True ($script:ToolCalls.Count -eq 0) "$tag 어떤 도구도 실행하지 않음" "호출 $($script:ToolCalls.Count)번"
		}
	}

	# ---- INS-004 2. signtool 찾기 ----
	$notFoundBoth = 'signtool을 찾을 수 없습니다 (PATH와 Windows Kits 모두 실패)'
	# Scenario: INS-004/S-06 signtool은 지정 경로, PATH, 가장 높은 Windows Kits 순서로 찾는다
	$findRows = @(
		@{ Label = '지정 파일 있음'; Given = 'present'; OnPath = $true; Kits = @('10.0.26100.0\x64'); Expected = 'given' },
		@{ Label = '지정 파일 없음'; Given = 'absent'; OnPath = $true; Kits = @('10.0.26100.0\x64'); Expected = 'givenError' },
		@{ Label = 'PATH'; Given = ''; OnPath = $true; Kits = @('10.0.26100.0\x64'); Expected = 'path' },
		@{ Label = '높은 버전'; Given = ''; OnPath = $false; Kits = @('10.0.9600.0\x64', '10.0.26100.0\x64'); Expected = 'kit:10.0.26100.0\x64' },
		@{ Label = '높은 버전에 x64 없음'; Given = ''; OnPath = $false; Kits = @('10.0.9600.0\x64', '10.0.26100.0\x86'); Expected = 'kit:10.0.9600.0\x64' },
		@{ Label = '쓸 수 있는 폴더 없음'; Given = ''; OnPath = $false; Kits = @('10.0.26100.0\x86', 'tools\x64'); Expected = 'noneError' },
		@{ Label = '폴더 없음'; Given = ''; OnPath = $false; Kits = @(); Expected = 'noneError' }
	)
	foreach ($row in $findRows)
	{
		Invoke-Case "INS-004 S-06 [$($row.Label)]" {
			$case = Join-Path $signRoot ('find-' + [guid]::NewGuid().ToString('N'))
			$kitsBin = Join-Path $case 'bin'
			New-Item -ItemType Directory -Path $case | Out-Null
			foreach ($relative in $row.Kits)
			{
				New-Item -ItemType Directory -Path (Join-Path $kitsBin $relative) -Force | Out-Null
				[IO.File]::WriteAllText((Join-Path $kitsBin "$relative\signtool.exe"), 'x')
			}
			$pathTool = ''
			if ($row.OnPath) { $pathTool = Join-Path $case 'onpath-signtool.exe'; [IO.File]::WriteAllText($pathTool, 'x') }
			$givenTool = ''
			if ($row.Given) { $givenTool = Join-Path $case "$($row.Given)-signtool.exe" }
			if ($row.Given -ceq 'present') { [IO.File]::WriteAllText($givenTool, 'x') }
			$found = Find-SignTool -SignToolPath $givenTool -PathSignTool $pathTool -KitsBinDir $kitsBin
			$expectedPath = ''
			$expectedError = ''
			switch -Wildcard ($row.Expected)
			{
				'given' { $expectedPath = $givenTool }
				'givenError' { $expectedError = "signtool을 찾을 수 없습니다: $givenTool" }
				'path' { $expectedPath = $pathTool }
				'kit:*' { $expectedPath = Join-Path $kitsBin "$($row.Expected.Substring(4))\signtool.exe" }
				'noneError' { $expectedError = $notFoundBoth }
			}
			Assert-True ([string]$found.Path -ceq $expectedPath) "INS-004 S-06 [$($row.Label)] 경로" "기대 '$expectedPath' 실제 '$($found.Path)'"
			Assert-True ([string]$found.Error -ceq $expectedError) "INS-004 S-06 [$($row.Label)] 오류" "기대 '$expectedError' 실제 '$($found.Error)'"
		}
	}

	# Scenario: INS-004/S-06 signtool은 지정 경로, PATH, 가장 높은 Windows Kits 순서로 찾는다
	Invoke-Case 'INS-004 S-06 [진입 함수]' {
		$null = New-SigningLayout
		Reset-Git
		$missingTool = Join-Path $signRoot 'nowhere\signtool.exe'
		$run = Invoke-Entry @{ SignThumbprint = $thumbLower; TimestampUrl = $stampUrl; SignToolPath = $missingTool }
		Assert-True ($run.ExitCode -eq 1) 'INS-004 S-06 signtool이 없으면 종료 코드 1' "실제 $($run.ExitCode): $($run.Lines -join ' | ')"
		Assert-True ($run.Lines -ccontains "signtool을 찾을 수 없습니다: $missingTool") 'INS-004 S-06 찾을 수 없다는 줄' ($run.Lines -join ' | ')
		Assert-True (-not (Has-Line $run '[1/8]') -and $script:ToolCalls.Count -eq 0) 'INS-004 S-06 단계를 시작하지 않음' ($run.Lines -join ' | ')
	}

	# ---- INS-004 3. signtool 명령 ----
	# Scenario: INS-004/S-07 지문으로 서명하는 명령과 확인 명령
	Invoke-Case 'INS-004 S-07' {
		$sign = @(Get-SignArguments -Signing (New-ThumbSigning 'C:\sdk\signtool.exe') -Target 'C:\x\purplex-ldap.dll')
		Assert-SameLines @('sign', '/fd', 'SHA256', '/tr', $stampUrl, '/td', 'SHA256', '/sha1', $thumbUpper, 'C:\x\purplex-ldap.dll') $sign 'INS-004 S-07 서명 명령 배열'
		$verify = @(Get-VerifyArguments -Target 'C:\x\purplex-ldap.dll')
		Assert-SameLines @('verify', '/pa', 'C:\x\purplex-ldap.dll') $verify 'INS-004 S-07 확인 명령 배열'
		Assert-True ($sign.Count -gt 0 -and $sign -cnotcontains '/f' -and $sign -cnotcontains '/p') 'INS-004 S-07 지문 서명에는 /f, /p가 없음' ($sign -join ' ')
	}

	# Scenario: INS-004/S-08 PFX로 서명하는 명령은 비밀번호가 있을 때만 /p를 넣는다
	foreach ($password in $fakeSecret, '')
	{
		Invoke-Case "INS-004 S-08 [비밀번호 길이 $($password.Length)]" {
			$signing = @{ Mode = 'Pfx'; Thumbprint = ''; PfxPath = 'C:\k\sign.pfx'; TimestampUrl = $stampUrl; SignToolPath = 'C:\sdk\signtool.exe'; Password = $password }
			$expected = @('sign', '/fd', 'SHA256', '/tr', $stampUrl, '/td', 'SHA256', '/f', 'C:\k\sign.pfx')
			if ($password) { $expected += '/p', $password }
			$expected += 'C:\x\purplex-rpc.dll'
			Assert-SameLines $expected @(Get-SignArguments -Signing $signing -Target 'C:\x\purplex-rpc.dll') "INS-004 S-08 서명 명령 배열(비밀번호 길이 $($password.Length))"
		}
	}

	# ---- INS-004 4. 비밀번호 지키기 ----
	# Scenario: INS-004/S-09 출력 줄의 비밀번호 글자는 모두 ***로 바뀐다
	$maskRows = @(
		@{ Secret = $fakeSecret; Line = "/p $fakeSecret x $fakeSecret"; Masked = '/p *** x ***' },
		@{ Secret = $fakeSecret; Line = 'Successfully signed: C:\x\purplex-rpc.dll'; Masked = 'Successfully signed: C:\x\purplex-rpc.dll' },
		@{ Secret = ''; Line = "/p $fakeSecret"; Masked = "/p $fakeSecret" },
		@{ Secret = 'a.b'; Line = 'a.b axb'; Masked = '*** axb' }
	)
	foreach ($row in $maskRows)
	{
		Invoke-Case "INS-004 S-09 [$($row.Line)]" {
			$masked = Hide-BuildSecret -Line $row.Line -Secret $row.Secret
			Assert-True ($masked -ceq $row.Masked) "INS-004 S-09 [$($row.Line)] 가린 결과" "비밀번호 길이 $($row.Secret.Length), 실제 '$masked'"
		}
	}

	# Scenario: INS-004/S-10 비밀번호는 인수로 받지 않고 빌드 전에 프로세스 환경에서 지운다
	$prepareRows = @(
		@{ Label = 'PFX로 서명'; Given = @{ SignPfx = $tempPfx; TimestampUrl = $stampUrl; SignToolPath = $stubTool }; Mode = 'Pfx'; Held = $fakeSecret },
		@{ Label = '지문으로 서명'; Given = @{ SignThumbprint = $thumbLower; TimestampUrl = $stampUrl; SignToolPath = $stubTool }; Mode = 'Thumbprint'; Held = '' },
		@{ Label = '서명 안 함'; Given = @{}; Mode = 'None'; Held = '' }
	)
	foreach ($row in $prepareRows)
	{
		Invoke-Case "INS-004 S-10 [$($row.Label)]" {
			$ast = [Management.Automation.Language.Parser]::ParseFile($buildScript, [ref]$null, [ref]$null)
			$parameterNames = @($ast.ParamBlock.Parameters | ForEach-Object { $_.Name.VariablePath.UserPath })
			Assert-SameLines (@('DryRun', 'SignThumbprint', 'SignPfx', 'TimestampUrl', 'SignToolPath') | Sort-Object) ($parameterNames | Sort-Object) "INS-004 S-10 [$($row.Label)] build.ps1 매개변수는 다섯뿐"
			Assert-True (@($parameterNames | Where-Object { $_ -match 'Password' }).Count -eq 0) "INS-004 S-10 [$($row.Label)] Password가 든 매개변수가 없음"
			$null = New-SigningLayout
			Reset-Git
			Set-SignPassword $fakeSecret
			$arguments = @{ SignThumbprint = ''; SignPfx = ''; TimestampUrl = ''; SignToolPath = '' }
			foreach ($key in $row.Given.Keys) { $arguments[$key] = $row.Given[$key] }
			$prepared = Initialize-Signing @arguments
			Assert-True ($prepared.ExitCode -eq 0 -and $prepared.Signing.Mode -ceq $row.Mode) "INS-004 S-10 [$($row.Label)] 준비 성공" "코드 $($prepared.ExitCode) 방식 '$($prepared.Signing.Mode)' 오류 '$($prepared.Error)'"
			Assert-True ($null -eq [Environment]::GetEnvironmentVariable($passwordName)) "INS-004 S-10 [$($row.Label)] 환경 변수를 지움"
			Assert-True ($null -ne $prepared.Signing -and [string]$prepared.Signing.Password -ceq $row.Held) "INS-004 S-10 [$($row.Label)] 들고 있는 비밀번호" "길이 $(([string]$prepared.Signing.Password).Length)"
		}
	}

	# Scenario: INS-004/S-11 signtool 출력에 비밀번호가 나와도 화면에는 ***로 보인다
	# 진짜 Invoke-Tool의 화면 출력까지 모으려고 자식 PowerShell에서 build.ps1을 불러온다. 가짜 signtool은 표준 출력과 오류 출력 두 경우를 본다.
	foreach ($stream in 'stdout', 'stderr')
	{
		Invoke-Case "INS-004 S-11 [$stream]" {
			$layout = New-SigningLayout
			$tool = Join-Path $layout.RepoRoot 'signtool.cmd'
			$toolLog = Join-Path $layout.RepoRoot 'signtool.log'
			$echoLine = if ($stream -eq 'stderr') { '1>&2 echo %*' } else { 'echo %*' }
			# shift는 %0도 밀기 때문에 기록 파일 경로는 먼저 변수에 담는다.
			$toolLines = @('@echo off', 'set "LOG=%~dp0signtool.log"', $echoLine, '>>"%LOG%" echo --call--', ':next', 'if "%~1"=="" goto done', '>>"%LOG%" echo(%~1', 'shift', 'goto next', ':done', 'exit /b 0', '')
			[IO.File]::WriteAllText($tool, ($toolLines -join "`r`n"), [Text.Encoding]::ASCII)
			$childScript = Join-Path $layout.RepoRoot 'child.ps1'
			$childLines = @(
				'param($Build, $Root, $Pfx, $Url, $Tool)',
				'. $Build',
				'$script:Root = $Root',
				'function Get-BuildPaths { @{ RepoRoot = $script:Root; Publish = (Join-Path $script:Root ''install\publish''); Msi = (Join-Path $script:Root ''install\bin\Release\PurplexAgent-9.8.7.msi'') } }',
				'function Get-GitReleaseState { param([string]$RepoRoot) @{ Head = ''B''; Tags = @() } }',
				'$prepared = Initialize-Signing -SignThumbprint '''' -SignPfx $Pfx -TimestampUrl $Url -SignToolPath $Tool',
				'if ($prepared.ExitCode -ne 0) { Write-Host $prepared.Error; exit 90 }',
				'$result = @(Invoke-CodeSigning -Signing $prepared.Signing 3>&1 | ForEach-Object { if ($_ -is [int]) { $_ } else { Write-Host "$_" } })',
				'if ($result.Count -eq 0) { exit 91 }',
				'exit [int]$result[-1]'
			)
			[IO.File]::WriteAllText($childScript, ($childLines -join "`r`n"), (New-Object Text.UTF8Encoding $true))
			Set-SignPassword $fakeSecret
			$previous = $ErrorActionPreference
			$ErrorActionPreference = 'Continue'
			try
			{
				$output = @(& $powershellHost -NoProfile -ExecutionPolicy Bypass -File $childScript $buildScript $layout.RepoRoot $tempPfx $stampUrl $tool 2>&1 | ForEach-Object { "$_" })
				$exit = $LASTEXITCODE
			}
			finally { $ErrorActionPreference = $previous }
			# 콘솔 폭에서 줄이 접혀도 글자를 찾도록 줄을 이어 붙인다.
			$all = $output -join ''
			$shown = $all.Replace($fakeSecret, '<비밀번호>')
			Assert-True ($exit -eq 0) "INS-004 S-11 [$stream] 6단계 종료 코드 0" "실제 ${exit}: $shown"
			Assert-True ($exit -eq 0 -and -not $all.Contains($fakeSecret)) "INS-004 S-11 [$stream] 출력에 비밀번호가 없음" $shown
			$maskedCount = [regex]::Matches($all, [regex]::Escape('/p ***')).Count
			Assert-True ($maskedCount -eq 4) "INS-004 S-11 [$stream] /p ***가 4번" "실제 ${maskedCount}번: $shown"
			$logged = if (Test-Path -LiteralPath $toolLog) { [IO.File]::ReadAllLines($toolLog) -join "`n" } else { '' }
			$calls = @($logged -split '--call--' | Where-Object { $_.Trim() -ne '' } | ForEach-Object { , @($_.Trim() -split "`n") })
			$withPassword = @($calls | Where-Object { $at = [array]::IndexOf([string[]]$_, '/p'); $_[0] -ceq 'sign' -and $at -ge 0 -and $_[$at + 1] -ceq $fakeSecret })
			Assert-True ($withPassword.Count -eq 4) "INS-004 S-11 [$stream] signtool은 진짜 비밀번호를 받은 sign 호출 4번" "실제 $($withPassword.Count)번, 전체 호출 $($calls.Count)번"
		}
	}

	# PFX로 서명하는 빌드를 진입 함수로 돌리고, 가려진 줄이 있고 비밀번호는 어디에도 없는지 본다.
	# 줄 전체를 비교하는 이유: 의도한 자리가 아닌 다른 실패로 ***가 보여 통과하는 일을 막는다.
	function Assert-MaskedBuild
	{
		param([string]$Tag, [string[]]$MaskedLines)
		Set-SignPassword $fakeSecret
		$run = Invoke-Entry @{ SignPfx = $tempPfx; TimestampUrl = $stampUrl; SignToolPath = $stubTool }
		$all = $run.Lines -join "`n"
		$shown = $all.Replace($fakeSecret, '<비밀번호>')
		Assert-True ($run.ExitCode -eq 1) "$Tag 종료 코드 1" "실제 $($run.ExitCode): $shown"
		Assert-True ($run.Lines.Count -gt 0 -and -not $all.Contains($fakeSecret)) "$Tag 출력에 비밀번호가 없음" $shown
		foreach ($line in $MaskedLines) { Assert-True ($run.Lines -ccontains $line) "$Tag 가려진 줄 '$line'" $shown }
	}
	$thrown = "시험 예외 $fakeSecret 끝"
	$maskedThrown = '시험 예외 *** 끝'

	# Scenario: INS-004/S-38 예외와 단계 실패 문구의 비밀번호도 ***로 보인다
	# 아래 함수 대체는 Invoke-Case의 범위에만 남으므로 다음 사례에 영향을 주지 않는다.
	Invoke-Case 'INS-004 S-38 [빌드 단계]' {
		$null = New-SigningLayout
		Reset-Git
		function Invoke-NativeTargetBuild { param([string]$Target) throw $thrown }
		Assert-MaskedBuild 'INS-004 S-38 [빌드 단계]' @("오류: $maskedThrown", '단계 실패: purplex-rules 빌드 (종료 코드 1)')
	}

	# Scenario: INS-004/S-38 예외와 단계 실패 문구의 비밀번호도 ***로 보인다
	Invoke-Case 'INS-004 S-38 [MSI 서명 단계]' {
		$null = New-SigningLayout
		Reset-Git
		$script:SignExit = { param($call) if ($call.Arguments[-1] -ceq $script:FakePaths.Msi) { throw $thrown }; 0 }
		Assert-MaskedBuild 'INS-004 S-38 [MSI 서명 단계]' @("오류: $maskedThrown", '단계 실패: MSI 서명 (종료 코드 1)')
	}

	# Scenario: INS-004/S-38 예외와 단계 실패 문구의 비밀번호도 ***로 보인다
	# 여기부터는 시나리오 표에 없지만 spec 4.2절(예외 문구와 단계 실패 문구를 가림)의 나머지 출력 자리를 지키려고 더했다.
	# 단계 실패 줄에 비밀번호가 들어가는 길은 단계 이름뿐이라 가짜 단계를 쓴다. 단계 시작 줄은 가리기 대상이 아니므로 실패 줄만 본다.
	Invoke-Case 'INS-004 S-38 [단계 실패 줄]' {
		$null = New-SigningLayout
		Reset-Git
		function Get-BuildSteps { param($Signing) @{ Name = "시험 $fakeSecret 단계"; Skip = $false; Action = { 1 } } }
		Set-SignPassword $fakeSecret
		$run = Invoke-Entry @{ SignPfx = $tempPfx; TimestampUrl = $stampUrl; SignToolPath = $stubTool }
		$failureLines = @($run.Lines | Where-Object { $_.StartsWith('단계 실패: ') })
		Assert-True ($run.ExitCode -eq 1) 'INS-004 S-38 [단계 실패 줄] 종료 코드 1' "실제 $($run.ExitCode)"
		Assert-SameLines @('단계 실패: 시험 *** 단계 (종료 코드 1)') $failureLines 'INS-004 S-38 [단계 실패 줄] 비밀번호를 가린 줄'
	}

	# Scenario: INS-004/S-38 예외와 단계 실패 문구의 비밀번호도 ***로 보인다
	Invoke-Case 'INS-004 S-38 [단계 밖 예외]' {
		$null = New-SigningLayout
		Reset-Git
		function Get-BuildSteps { param($Signing) throw $thrown }
		Assert-MaskedBuild 'INS-004 S-38 [단계 밖 예외]' @("오류: $maskedThrown")
	}

	# Scenario: INS-004/S-38 예외와 단계 실패 문구의 비밀번호도 ***로 보인다
	Invoke-Case 'INS-004 S-38 [빌드 전 확인 실패]' {
		$null = New-SigningLayout
		Reset-Git -Failure $thrown
		Assert-MaskedBuild 'INS-004 S-38 [빌드 전 확인 실패]' @("출시 버전 확인 실패: git 태그를 읽을 수 없습니다 ($maskedThrown)")
	}

	# Scenario: INS-004/S-38 예외와 단계 실패 문구의 비밀번호도 ***로 보인다
	Invoke-Case 'INS-004 S-38 [이전 MSI 지우기 실패]' {
		$layout = New-SigningLayout
		Reset-Git
		New-Item -ItemType Directory -Force (Split-Path -Parent $layout.Msi) | Out-Null
		[IO.File]::WriteAllText($layout.Msi, 'OLD')
		function Remove-Item { param([string]$LiteralPath, [switch]$Force, [switch]$Recurse) throw $thrown }
		Assert-MaskedBuild 'INS-004 S-38 [이전 MSI 지우기 실패]' @("이전 MSI를 지울 수 없습니다: $($layout.Msi) ($maskedThrown)")
	}

	# Scenario: INS-004/S-38 예외와 단계 실패 문구의 비밀번호도 ***로 보인다
	Invoke-Case 'INS-004 S-38 [서명 못 한 MSI 지우기 실패]' {
		$layout = New-SigningLayout
		Reset-Git
		$script:SignExit = { param($call) if ($call.Arguments[-1] -ceq $script:FakePaths.Msi) { 3 } else { 0 } }
		function Remove-Item { param([string]$LiteralPath, [switch]$Force, [switch]$Recurse) throw $thrown }
		Assert-MaskedBuild 'INS-004 S-38 [서명 못 한 MSI 지우기 실패]' @("서명하지 못한 MSI를 지울 수 없습니다: $($layout.Msi) ($maskedThrown)")
	}

	# ---- INS-004 5. 6단계 코드 서명 ----
	$signTool = 'C:\sdk\signtool.exe'

	# Scenario: INS-004/S-12 지문으로 서명하면 파일 4개를 서명하고 바로 확인한다
	Invoke-Case 'INS-004 S-12' {
		$layout = New-SigningLayout
		$run = Invoke-Captured { Invoke-CodeSigning -Signing (New-ThumbSigning $signTool) }
		Assert-True ($run.ExitCode -eq 0) 'INS-004 S-12 단계 종료 코드 0' "실제 $($run.ExitCode): $($run.Lines -join ' | ')"
		$calls = @(Get-SignCalls)
		Assert-True ($calls.Count -eq 8 -and @($calls | Where-Object { $_.FilePath -cne $signTool }).Count -eq 0) 'INS-004 S-12 signtool 호출 8번' "호출 $($calls.Count)번"
		$expected = foreach ($name in $signTargets)
		{
			$target = Join-Path $layout.Publish $name
			"sign /fd SHA256 /tr $stampUrl /td SHA256 /sha1 $thumbUpper $target"
			"verify /pa $target"
		}
		Assert-SameLines @($expected) @($calls | ForEach-Object { $_.Arguments -join ' ' }) 'INS-004 S-12 서명하고 바로 확인하는 순서와 인수'
		Assert-True ($calls.Count -gt 0 -and @($calls | ForEach-Object { $_.Arguments } | Where-Object { $_ -match 'symsrv\.dll|dbghelp\.dll|appsettings\.json' }).Count -eq 0) 'INS-004 S-12 다른 파일에는 signtool을 부르지 않음'
	}

	# Scenario: INS-004/S-13 두 번째 파일 서명이 실패하면 남은 파일과 MSI 단계를 하지 않는다
	Invoke-Case 'INS-004 S-13' {
		$layout = New-SigningLayout
		Reset-Git
		$script:SignExit = { param($call) if ($call.Arguments[0] -ceq 'sign' -and $call.Arguments[-1].EndsWith('purplex-ldap.dll')) { 1 } else { 0 } }
		$run = Invoke-Entry (Get-ThumbArguments)
		Assert-True ($run.ExitCode -eq 1) 'INS-004 S-13 종료 코드 1' "실제 $($run.ExitCode): $($run.Lines -join ' | ')"
		Assert-True ($run.Lines -ccontains '코드 서명 실패: purplex-ldap.dll (종료 코드 1)') 'INS-004 S-13 서명 실패 줄' ($run.Lines -join ' | ')
		Assert-True ($run.Lines -ccontains '단계 실패: 코드 서명 (종료 코드 1)') 'INS-004 S-13 단계 실패 줄' ($run.Lines -join ' | ')
		$agent = Join-Path $layout.Publish 'purplex-agent.exe'
		Assert-SameLines @("sign|$agent", "verify|$agent", "sign|$(Join-Path $layout.Publish 'purplex-ldap.dll')") @(Get-SignCalls | ForEach-Object { Format-Call $_ }) 'INS-004 S-13 signtool 호출 3번'
		Assert-True (@($script:ToolCalls | Where-Object { $_.FilePath -ceq 'dotnet' }).Count -eq 0) 'INS-004 S-13 MSI 생성을 부르지 않음'
		Assert-True ($run.Lines.Count -gt 0 -and -not (Has-Line $run '[7/8]') -and -not (Has-Line $run '[8/8]') -and -not (Has-Line $run '빌드 완료')) 'INS-004 S-13 7·8단계와 빌드 완료 줄이 없음' ($run.Lines -join ' | ')
	}

	# Scenario: INS-004/S-14 서명은 됐는데 확인이 실패하면 단계가 실패한다
	Invoke-Case 'INS-004 S-14' {
		$null = New-SigningLayout
		$script:SignExit = { param($call) if ($call.Arguments[0] -ceq 'verify' -and $call.Arguments[-1].EndsWith('purplex-agent.exe')) { 5 } else { 0 } }
		$run = Invoke-Captured { Invoke-CodeSigning -Signing (New-ThumbSigning $signTool) }
		Assert-True ($run.ExitCode -eq 1) 'INS-004 S-14 단계 종료 코드 1' "실제 $($run.ExitCode)"
		Assert-True ($run.Lines -ccontains '서명 확인 실패: purplex-agent.exe (종료 코드 5)') 'INS-004 S-14 확인 실패 줄' ($run.Lines -join ' | ')
		Assert-True (@(Get-SignCalls).Count -eq 2) 'INS-004 S-14 signtool 호출 2번' "실제 $(@(Get-SignCalls).Count)번"
	}

	# Scenario: INS-004/S-15 서명할 파일이 하나라도 없으면 signtool을 부르지 않는다
	Invoke-Case 'INS-004 S-15' {
		$layout = New-SigningLayout -Without 'purplex-rpc.dll'
		$run = Invoke-Captured { Invoke-CodeSigning -Signing (New-ThumbSigning $signTool) }
		Assert-True ($run.ExitCode -eq 1) 'INS-004 S-15 단계 종료 코드 1' "실제 $($run.ExitCode)"
		Assert-True ($run.Lines -ccontains "서명할 파일을 찾을 수 없습니다: $(Join-Path $layout.Publish 'purplex-rpc.dll')") 'INS-004 S-15 찾을 수 없다는 줄' ($run.Lines -join ' | ')
		Assert-True ($script:ToolCalls.Count -eq 0) 'INS-004 S-15 signtool 호출 0번' "실제 $($script:ToolCalls.Count)번"
	}

	# ---- INS-004 6. 8단계 MSI 서명과 끝 줄 ----
	# Scenario: INS-004/S-16 서명하는 빌드가 성공하면 MSI도 서명·확인하고 건너뛴 단계가 없다
	Invoke-Case 'INS-004 S-16' {
		$layout = New-SigningLayout
		Reset-Git
		$run = Invoke-Entry (Get-ThumbArguments)
		Assert-True ($run.ExitCode -eq 0) 'INS-004 S-16 종료 코드 0' "실제 $($run.ExitCode): $($run.Lines -join ' | ')"
		$calls = @(Get-SignCalls)
		Assert-True ($calls.Count -eq 10) 'INS-004 S-16 signtool 호출 10번' "실제 $($calls.Count)번"
		Assert-SameLines @("sign|$($layout.Msi)", "verify|$($layout.Msi)") @($calls | Select-Object -Last 2 | ForEach-Object { Format-Call $_ }) 'INS-004 S-16 마지막 두 호출은 MSI 서명과 확인'
		Assert-True ($run.Lines.Count -gt 0 -and @($run.Lines | Where-Object { $_.Contains('건너뜀') -or $_.Contains($untrustedWarning) }).Count -eq 0) 'INS-004 S-16 건너뜀과 미서명 경고가 없음' ($run.Lines -join ' | ')
		$lastLine = if ($run.Lines.Count -gt 0) { $run.Lines[-1] } else { '<출력 없음>' }
		Assert-True ($lastLine -ceq '빌드 완료: install/bin/Release/PurplexAgent-9.8.7.msi (건너뛴 단계 0개)') 'INS-004 S-16 마지막 줄' "실제 '$lastLine'"
	}

	# Scenario: INS-004/S-17 MSI 서명이나 확인이 실패하면 MSI를 지우고 실패한다
	foreach ($variant in @(@{ Call = 'sign'; Prefix = 'MSI 서명 실패' }, @{ Call = 'verify'; Prefix = 'MSI 서명 확인 실패' }))
	{
		Invoke-Case "INS-004 S-17 [$($variant.Call)]" {
			$layout = New-SigningLayout
			Reset-Git
			$script:SignExit = { param($call) if ($call.Arguments[0] -ceq $variant.Call -and $call.Arguments[-1] -ceq $script:FakePaths.Msi) { 3 } else { 0 } }
			$run = Invoke-Entry (Get-ThumbArguments)
			$tag = "INS-004 S-17 [$($variant.Call)]"
			Assert-True ($run.ExitCode -eq 1) "$tag 종료 코드 1" "실제 $($run.ExitCode): $($run.Lines -join ' | ')"
			$expected = @("$($variant.Prefix): PurplexAgent-9.8.7.msi (종료 코드 3)", "서명하지 못한 MSI를 지웠습니다: $($layout.Msi)", '단계 실패: MSI 서명 (종료 코드 1)')
			$positions = @($expected | ForEach-Object { [array]::IndexOf([string[]]$run.Lines, $_) })
			Assert-True ($positions[0] -ge 0 -and $positions[1] -gt $positions[0] -and $positions[2] -gt $positions[1]) "$tag 세 줄이 순서대로 있음" "위치 $($positions -join ','): $($run.Lines -join ' | ')"
			Assert-True (@($script:ToolCalls | Where-Object { $_.FilePath -ceq 'dotnet' }).Count -eq 1 -and -not (Test-Path -LiteralPath $layout.Msi)) "$tag 만든 MSI가 남지 않음"
			Assert-True ($run.Lines.Count -gt 0 -and -not (Has-Line $run '빌드 완료')) "$tag 빌드 완료 줄이 없음"
		}
	}

	# Scenario: INS-004/S-17 MSI 서명이나 확인이 실패하면 MSI를 지우고 실패한다
	# 지우지 못하는 경우(BR-24): 서명 호출 동안 MSI를 삭제 공유 없이 열어 둔다.
	Invoke-Case 'INS-004 S-17 [지울 수 없음]' {
		$layout = New-SigningLayout
		Reset-Git
		$script:MsiHandle = $null
		$script:SignExit = {
			param($call)
			if ($call.Arguments[-1] -cne $script:FakePaths.Msi) { return 0 }
			$script:MsiHandle = [IO.File]::Open($script:FakePaths.Msi, 'Open', 'Read', 'None')
			3
		}
		try { $run = Invoke-Entry (Get-ThumbArguments) }
		finally { if ($script:MsiHandle) { $script:MsiHandle.Dispose() } }
		Assert-True ($run.ExitCode -eq 1) 'INS-004 S-17 지울 수 없어도 종료 코드 1' "실제 $($run.ExitCode)"
		Assert-True (Has-Line $run "서명하지 못한 MSI를 지울 수 없습니다: $($layout.Msi) (") 'INS-004 S-17 지울 수 없다는 줄' ($run.Lines -join ' | ')
		Assert-True ($run.Lines.Count -gt 0 -and -not (Has-Line $run '서명하지 못한 MSI를 지웠습니다')) 'INS-004 S-17 지웠다는 줄은 없음' ($run.Lines -join ' | ')
	}

	# Scenario: INS-004/S-18 서명 인수가 없으면 두 서명 단계를 건너뛰고 경고를 남긴다
	Invoke-Case 'INS-004 S-18' {
		$null = New-SigningLayout
		Reset-Git
		$run = Invoke-Entry
		Assert-True ($run.ExitCode -eq 0) 'INS-004 S-18 종료 코드 0' "실제 $($run.ExitCode): $($run.Lines -join ' | ')"
		Assert-True ($run.Lines -ccontains '[6/8] 코드 서명: 건너뜀 (서명 인수 없음)') 'INS-004 S-18 6단계 건너뜀 줄' ($run.Lines -join ' | ')
		Assert-True ($run.Lines -ccontains '[8/8] MSI 서명: 건너뜀 (서명 인수 없음)') 'INS-004 S-18 8단계 건너뜀 줄' ($run.Lines -join ' | ')
		Assert-True (@(Get-SignCalls).Count -eq 0 -and $script:GitCalls -eq 0) 'INS-004 S-18 signtool과 git을 부르지 않음' "signtool $(@(Get-SignCalls).Count), git $($script:GitCalls)"
		$tail = @($run.Lines | Select-Object -Last 2)
		Assert-SameLines @($untrustedWarning, '빌드 완료: install/bin/Release/PurplexAgent-9.8.7.msi (건너뛴 단계 2개)') $tail 'INS-004 S-18 끝 두 줄'
		Assert-True (@($run.Lines | Where-Object { $_ -ceq $untrustedWarning }).Count -eq 1) 'INS-004 S-18 미서명 경고는 한 번'
	}

	# Scenario: INS-004/S-19 서명 인수를 준 DryRun은 검사만 하고 서명하지 않으며 비밀번호를 쓰지 않는다
	Invoke-Case 'INS-004 S-19' {
		$layout = New-SigningLayout
		Reset-Git
		Set-SignPassword $fakeSecret
		$before = Get-FolderSnapshot $layout.Publish
		$run = Invoke-Entry @{ DryRun = $true; SignPfx = $tempPfx; TimestampUrl = $stampUrl; SignToolPath = $stubTool }
		Assert-True ($run.ExitCode -eq 0) 'INS-004 S-19 종료 코드 0' "실제 $($run.ExitCode): $($run.Lines -join ' | ')"
		Assert-SameLines @('[1/8] purplex-rules 빌드', '[2/8] purplex-ldap 빌드', '[3/8] purplex-rpc 빌드', '[4/8] 에이전트 게시', '[5/8] 설치 파일 모으기', '[6/8] 코드 서명', '[7/8] MSI 생성', '[8/8] MSI 서명') $run.Lines 'INS-004 S-19 출력은 단계 줄 8개뿐(끝 줄과 경고 없음)'
		Assert-True ($run.Lines.Count -gt 0 -and -not (($run.Lines -join "`n").Contains($fakeSecret))) 'INS-004 S-19 출력에 비밀번호가 없음'
		Assert-True ($script:GitCalls -eq 1) 'INS-004 S-19 git 호출 1번' "실제 $($script:GitCalls)번"
		Assert-True ($script:ToolCalls.Count -eq 0) 'INS-004 S-19 signtool을 실행하지 않음' "호출 $($script:ToolCalls.Count)번"
		Assert-True ((Get-FolderSnapshot $layout.Publish) -ceq $before) 'INS-004 S-19 install\publish가 그대로'
	}

	# Scenario: INS-004/S-20 서명 인수 없는 DryRun은 두 서명 단계를 새 사유로 건너뛴다고 알린다
	# 자식 프로세스의 결과는 위 AGT-001 S-33이 모은 것($childOutput, $stepLines)을 쓴다.
	Assert-True ($childExitCode -eq 0) 'INS-004 S-20 종료 코드 0' "실제 $childExitCode"
	Assert-True ($stepLines.Count -eq 8 -and $stepLines[5] -ceq '[6/8] 코드 서명: 건너뜀 (서명 인수 없음)') 'INS-004 S-20 6번째 단계 줄' ($stepLines -join ' | ')
	Assert-True ($stepLines.Count -eq 8 -and $stepLines[7] -ceq '[8/8] MSI 서명: 건너뜀 (서명 인수 없음)') 'INS-004 S-20 8번째 단계 줄' ($stepLines -join ' | ')
	$childText = $childOutput -join "`n"
	Assert-True ($childText.Contains('[1/8]') -and -not $childText.Contains('Phase 8에서 구현') -and -not $childText.Contains('빌드 완료')) 'INS-004 S-20 옛 사유와 빌드 완료 줄이 없음' $childText

	# ---- INS-004 7. 출시 버전 확인 ----
	$sameVersion = { param($v) "출시 버전 확인 실패: ${v}는 이미 다른 커밋에서 v${v}로 출시했습니다. version.props를 올리세요" }
	# Scenario: INS-004/S-21 태그 목록과 HEAD로 출시 버전을 판정한다
	$releaseRows = @(
		@{ Version = '2.0.0'; Tags = @(); Message = '' },
		@{ Version = '2.0.1'; Tags = @('v2.0.0=A'); Message = '' },
		@{ Version = '2.0.0'; Tags = @('v2.0.0=B'); Message = '' },
		@{ Version = '2.0.0'; Tags = @('v2.0.0=A'); Message = (& $sameVersion '2.0.0') },
		@{ Version = '2.0.9'; Tags = @('v2.0.10=A'); Message = '출시 버전 확인 실패: 2.0.9가 이미 출시한 v2.0.10보다 낮습니다' },
		@{ Version = '2.0.0'; Tags = @('v1.9.0=A', 'v2.1.0=A', 'v2.0.5=A'); Message = '출시 버전 확인 실패: 2.0.0가 이미 출시한 v2.1.0보다 낮습니다' },
		@{ Version = '2.0.0'; Tags = @('v2.0.0=A', 'v3.0.0=A'); Message = (& $sameVersion '2.0.0') },
		@{ Version = '2.0.0'; Tags = @('v2.0=A', 'release-1=A', 'v2.0.0-rc1=A', 'v9=A'); Message = '' }
	)
	foreach ($row in $releaseRows)
	{
		$label = "$($row.Version) [$($row.Tags -join ', ')]"
		Invoke-Case "INS-004 S-21 $label" {
			$tags = @($row.Tags | ForEach-Object { $parts = $_ -split '='; New-Tag $parts[0] $parts[1] })
			$verdict = Test-ReleaseVersion -Version $row.Version -Head 'B' -Tags $tags
			Assert-True ($verdict.Passed -eq ($row.Message -ceq '')) "INS-004 S-21 $label 판정" "Passed=$($verdict.Passed)"
			Assert-True ([string]$verdict.Message -ceq $row.Message) "INS-004 S-21 $label 문구" "실제 '$($verdict.Message)'"
		}
	}

	# Scenario: INS-004/S-22 git은 서명하는 빌드에서만 부르고 읽지 못하면 멈춘다
	$gitRows = @(
		@{ Label = '서명 안 함'; Signed = $false; Tags = @(); Failure = '부르면 안 됨'; Code = 0; Calls = 0; Line = '빌드 완료'; Step1 = $true },
		@{ Label = '태그 없음'; Signed = $true; Tags = @(); Failure = ''; Code = 0; Calls = 1; Line = '빌드 완료'; Step1 = $true },
		@{ Label = '읽기 실패'; Signed = $true; Tags = @(); Failure = 'not a git repository'; Code = 1; Calls = 1; Line = '출시 버전 확인 실패: git 태그를 읽을 수 없습니다 (not a git repository)'; Step1 = $false },
		@{ Label = '이미 출시'; Signed = $true; Tags = @(New-Tag 'v9.8.7' 'A'); Failure = ''; Code = 1; Calls = 1; Line = (& $sameVersion '9.8.7'); Step1 = $false }
	)
	foreach ($row in $gitRows)
	{
		Invoke-Case "INS-004 S-22 [$($row.Label)]" {
			$null = New-SigningLayout
			Reset-Git -Tags $row.Tags -Failure $row.Failure
			$arguments = @{}
			if ($row.Signed) { $arguments = Get-ThumbArguments }
			$run = Invoke-Entry $arguments
			$tag = "INS-004 S-22 [$($row.Label)]"
			Assert-True ($run.ExitCode -eq $row.Code) "$tag 종료 코드 $($row.Code)" "실제 $($run.ExitCode): $($run.Lines -join ' | ')"
			Assert-True ($script:GitCalls -eq $row.Calls) "$tag git 호출 $($row.Calls)번" "실제 $($script:GitCalls)번"
			Assert-True (Has-Line $run $row.Line) "$tag 출력 줄" ($run.Lines -join ' | ')
			Assert-True ((Has-Line $run '[1/8]') -eq $row.Step1) "$tag [1/8] 줄 여부" ($run.Lines -join ' | ')
			if (-not $row.Step1) { Assert-True ($script:ToolCalls.Count -eq 0) "$tag 어떤 도구도 실행하지 않음" "호출 $($script:ToolCalls.Count)번" }
		}
	}

	# ---- INS-004 8. 버전 값과 버전 검사 ----
	# Scenario: INS-004/S-23 버전 값은 Windows Installer 범위 안이어야 한다
	foreach ($row in @(@{ Value = '255.255.65535'; Good = $true }, @{ Value = '0.0.0'; Good = $true }, @{ Value = '256.0.0'; Good = $false }, @{ Value = '1.256.0'; Good = $false }, @{ Value = '1.0.65536'; Good = $false }))
	{
		$read = Read-VersionCase (Write-VersionFile $row.Value)
		if ($row.Good) { Assert-True ($read.Value -ceq $row.Value) "INS-004 S-23 $($row.Value) 받음" "실제 '$($read.Value)' 오류 '$($read.Message)'" }
		else { Assert-True ($null -eq $read.Value -and $read.Message.StartsWith("버전 값이 올바르지 않습니다: $($row.Value)")) "INS-004 S-23 $($row.Value) 거부" "실제 '$($read.Value)' 오류 '$($read.Message)'" }
	}

	# Scenario: INS-004/S-24 파일 하나의 버전이 기대 버전과 맞는지 판정한다
	$judgeRows = @(
		@{ Numbers = '2.0.0.0'; Product = '2.0.0'; Good = $true },
		@{ Numbers = '2.0.0.0'; Product = '2.0.0.0'; Good = $true },
		@{ Numbers = '2.0.0.0'; Product = '2.0.0+abf8cd0'; Good = $true },
		@{ Numbers = '0.0.0.0'; Product = ''; Good = $false },
		@{ Numbers = '2.0.1.0'; Product = '2.0.1'; Good = $false },
		@{ Numbers = '2.0.0.1'; Product = '2.0.0'; Good = $false },
		@{ Numbers = '2.0.0.0'; Product = '2.0.00'; Good = $false },
		@{ Numbers = '2.0.0.0'; Product = '2.0.0-beta'; Good = $false }
	)
	foreach ($row in $judgeRows)
	{
		$label = "$($row.Numbers)/$($row.Product)"
		Invoke-Case "INS-004 S-24 $label" {
			$binary = @{ Numbers = [int[]]($row.Numbers -split '\.'); ProductVersion = $row.Product }
			$verdict = Test-BinaryVersion -FileName 'purplex-rpc.dll' -Binary $binary -Expected '2.0.0'
			Assert-True ($verdict.Passed -eq $row.Good) "INS-004 S-24 $label 판정" "Passed=$($verdict.Passed)"
			$message = if ($row.Good) { '' } else { "버전 검사 실패: purplex-rpc.dll의 버전은 ${label}이고 기대 값은 2.0.0.0/2.0.0입니다" }
			Assert-True ([string]$verdict.Message -ceq $message) "INS-004 S-24 $label 문구" "실제 '$($verdict.Message)'"
		}
	}

	# Scenario: INS-004/S-25 5단계는 우리 파일 4개의 버전을 차례로 검사하고 처음 틀린 파일에서 실패한다
	$collectRows = @(
		@{ Wrong = ''; Code = 0; Read = $signTargets; Lines = @() },
		@{ Wrong = 'purplex-ldap.dll'; Code = 1; Read = @('purplex-agent.exe', 'purplex-ldap.dll'); Lines = @('버전 검사 실패: purplex-ldap.dll의 버전은 0.0.0.0/이고 기대 값은 9.8.7.0/9.8.7입니다') },
		@{ Wrong = 'symsrv.dll'; Code = 0; Read = $signTargets; Lines = @() }
	)
	foreach ($row in $collectRows)
	{
		$label = if ($row.Wrong) { $row.Wrong } else { '틀린 파일 없음' }
		Invoke-Case "INS-004 S-25 [$label]" {
			$layout = New-CollectLayout ('ins004-s25-' + [guid]::NewGuid().ToString('N'))
			$script:WrongBinary = $row.Wrong
			$collect = Invoke-RealCollect
			$script:WrongBinary = ''
			$tag = "INS-004 S-25 [$label]"
			Assert-True ($collect.Codes.Count -gt 0 -and $collect.Codes[-1] -eq $row.Code) "$tag 단계 종료 코드 $($row.Code)" "코드 $($collect.Codes -join ','): $($collect.Lines -join ' | ')"
			Assert-SameLines $row.Read @($script:VersionReads | ForEach-Object { Split-Path -Leaf $_ }) "$tag 읽은 파일 순서"
			Assert-True ($script:VersionReads.Count -gt 0 -and @($script:VersionReads | Where-Object { (Split-Path -Parent $_) -cne $layout.Publish }).Count -eq 0) "$tag publish 폴더의 파일을 읽음"
			Assert-SameLines $row.Lines @($collect.Lines | Where-Object { $_.StartsWith('버전 검사 실패') }) "$tag 버전 검사 실패 줄"
		}
	}

	# Scenario: INS-004/S-26 네이티브 빌드 정의는 version.props를 읽고 버전 숫자를 적지 않는다
	$rootCMake = [IO.File]::ReadAllText((Join-Path $repoRoot 'CMakeLists.txt'))
	Assert-True ($rootCMake.Contains('version.props')) 'INS-004 S-26 최상위 CMakeLists.txt가 version.props를 읽음'
	Assert-True ($rootCMake.Contains('CMAKE_CONFIGURE_DEPENDS')) 'INS-004 S-26 version.props를 구성 의존 파일로 등록'
	foreach ($relative in 'CMakeLists.txt', 'purplex-rules\CMakeLists.txt', 'purplex-ldap\CMakeLists.txt', 'purplex-rpc\CMakeLists.txt')
	{
		$numbers = @([regex]::Matches([IO.File]::ReadAllText((Join-Path $repoRoot $relative)), '[0-9]+\.[0-9]+\.[0-9]+') | ForEach-Object { $_.Value })
		Assert-True ($numbers.Count -eq 0) "INS-004 S-26 $relative 에 버전 숫자 모양의 글자가 없음" ($numbers -join ', ')
	}
	foreach ($module in @(@{ Name = 'purplex-rules'; Text = 'Purplex rule engine' }, @{ Name = 'purplex-ldap'; Text = 'Purplex LDAP protection' }, @{ Name = 'purplex-rpc'; Text = 'Purplex RPC protection' }))
	{
		$text = [IO.File]::ReadAllText((Join-Path $repoRoot "$($module.Name)\CMakeLists.txt"))
		$calls = @([regex]::Matches($text, '(?m)^[ \t]*purplex_add_version_resource[ \t]*\('))
		$exact = '(?m)^[ \t]*purplex_add_version_resource[ \t]*\(\s*' + [regex]::Escape($module.Name) + '\s+"' + [regex]::Escape($module.Text) + '"\s*\)'
		Assert-True ($calls.Count -eq 1 -and $text -cmatch $exact) "INS-004 S-26 $($module.Name) 는 버전 리소스 함수를 자기 DLL과 설명으로 한 번 부름" "호출 $($calls.Count)번"
	}
	$resourceFiles = @(foreach ($folder in 'purplex-agent', 'purplex-rules', 'purplex-hostkit', 'purplex-ldap', 'purplex-rpc', 'install')
	{
		$base = Join-Path $repoRoot $folder
		Get-ChildItem -LiteralPath $base -Recurse -File -Filter '*.rc' -ErrorAction SilentlyContinue |
			Where-Object { $_.Extension -ieq '.rc' -and $_.FullName.Substring($base.Length) -notmatch '\\(build|bin|obj|publish)\\' } |
			ForEach-Object { $_.FullName }
	})
	Assert-True ($resourceFiles.Count -eq 0) 'INS-004 S-26 저장소의 소스 폴더에 .rc 파일이 없음' ($resourceFiles -join ', ')

	# ======================================================================
	# INS-005: 설치 화면 (wixproj와 두 wxs 읽기. WiX를 실행하지 않고 MSI를 만들지 않는다)
	# 화면 동작은 조건식과 Publish를 아래의 작은 평가기로 차례대로 따라가 "어느 화면으로 가고 속성이 무엇이 되는가"를 본다.
	# ======================================================================

	# Windows Installer 조건식 중 이 스펙이 쓰는 부분(NOT AND OR 괄호, = <> >< << >>, ~ 대소문자 무시)만 평가한다. 모르는 글자는 예외다.
	function Get-ConditionTokens
	{
		param([string]$Condition)
		$pattern = [regex]'\G\s*(?:(?<str>"[^"]*")|(?<op>~?(?:><|<<|>>|<>|<=|>=|=|<|>))|(?<par>[()])|(?<num>-?\d+)|(?<name>[A-Za-z_][A-Za-z0-9_.]*))'
		$text = $Condition.Trim()
		$at = 0
		while ($at -lt $text.Length)
		{
			$match = $pattern.Match($text, $at)
			if (-not $match.Success) { throw "조건식을 읽을 수 없음: $Condition" }
			foreach ($kind in 'str', 'op', 'par', 'num', 'name')
			{
				if ($match.Groups[$kind].Success) { @{ Kind = $kind; Text = $match.Groups[$kind].Value }; break }
			}
			$at = $match.Index + $match.Length
		}
	}

	function Test-NextWord
	{
		param([hashtable]$State, [string]$Word)
		$State.At -lt $State.Tokens.Count -and $State.Tokens[$State.At].Text -ieq $Word
	}

	function Read-Operand
	{
		param([hashtable]$State)
		if ($State.At -ge $State.Tokens.Count) { throw '조건식이 중간에 끝남' }
		$token = $State.Tokens[$State.At]
		$State.At++
		if ($token.Kind -eq 'str') { return @{ Value = $token.Text.Substring(1, $token.Text.Length - 2); Number = $false } }
		if ($token.Kind -eq 'num') { return @{ Value = $token.Text; Number = $true } }
		if ($token.Kind -ne 'name') { throw "조건식에서 값이 올 자리: $($token.Text)" }
		@{ Value = [string]$State.Props[$token.Text]; Number = $false }
	}

	function Read-Term
	{
		param([hashtable]$State)
		if (Test-NextWord $State '(')
		{
			$State.At++
			$inner = Read-Or $State
			if (-not (Test-NextWord $State ')')) { throw '조건식의 괄호가 닫히지 않음' }
			$State.At++
			return $inner
		}
		$left = Read-Operand $State
		if ($State.At -ge $State.Tokens.Count -or $State.Tokens[$State.At].Kind -ne 'op') { return ($left.Value -ne '') }
		$operator = $State.Tokens[$State.At].Text
		$State.At++
		$right = Read-Operand $State
		$comparison = if ($operator.StartsWith('~')) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
		$operator = $operator.TrimStart('~')
		if ($left.Number -or $right.Number)
		{
			$a = 0; $b = 0
			if (-not ([int]::TryParse($left.Value, [ref]$a) -and [int]::TryParse($right.Value, [ref]$b))) { return ($operator -eq '<>') }
			if ($operator -eq '=') { return ($a -eq $b) }
			if ($operator -eq '<>') { return ($a -ne $b) }
			throw "시험 평가기가 모르는 숫자 비교: $operator"
		}
		switch ($operator)
		{
			'=' { return [string]::Equals($left.Value, $right.Value, $comparison) }
			'<>' { return -not [string]::Equals($left.Value, $right.Value, $comparison) }
			'><' { return $left.Value.IndexOf($right.Value, $comparison) -ge 0 }
			'<<' { return $left.Value.StartsWith($right.Value, $comparison) }
			'>>' { return $left.Value.EndsWith($right.Value, $comparison) }
			default { throw "시험 평가기가 모르는 비교: $operator" }
		}
	}

	function Read-Not
	{
		param([hashtable]$State)
		if (Test-NextWord $State 'NOT') { $State.At++; return -not (Read-Not $State) }
		Read-Term $State
	}

	function Read-And
	{
		param([hashtable]$State)
		$value = Read-Not $State
		while (Test-NextWord $State 'AND') { $State.At++; $next = Read-Not $State; $value = $value -and $next }
		$value
	}

	function Read-Or
	{
		param([hashtable]$State)
		$value = Read-And $State
		while (Test-NextWord $State 'OR') { $State.At++; $next = Read-And $State; $value = $value -or $next }
		$value
	}

	function Test-MsiCondition
	{
		param([string]$Condition, $Props)
		if ([string]::IsNullOrWhiteSpace($Condition)) { return $true }
		$state = @{ Tokens = @(Get-ConditionTokens $Condition); At = 0; Props = $Props }
		$value = Read-Or $state
		if ($state.At -ne $state.Tokens.Count) { throw "조건식 끝에 남는 글자: $Condition" }
		[bool]$value
	}

	# 속성 이름은 Windows Installer처럼 대소문자를 구분한다.
	function New-Session
	{
		param([hashtable]$Given = @{})
		$session = New-Object System.Collections.Hashtable ([StringComparer]::Ordinal)
		# RUN_OFFSET_EXTRACTION은 패키지의 기본값이 늘 들어 있다.
		$session['RUN_OFFSET_EXTRACTION'] = '0'
		foreach ($key in $Given.Keys) { $session[$key] = [string]$Given[$key] }
		, $session
	}

	function Expand-MsiText
	{
		param([string]$Text, $Props)
		if ($Text -ceq '{}') { return '' }
		[regex]::Replace($Text, '\[(?:\\(?<escaped>.)|(?<name>[A-Za-z_][A-Za-z0-9_.]*))\]', [Text.RegularExpressions.MatchEvaluator] {
				param($m)
				if ($m.Groups['escaped'].Success) { $m.Groups['escaped'].Value } else { [string]$Props[$m.Groups['name'].Value] }
			})
	}

	# WiX UI 확장 5.0.2의 WixUI_InstallDir이 이미 가진 화면 이동이다(패키지 안의 ControlEvent 표에서 읽음).
	# 우리 Publish는 Order가 이보다 커야 실제 설치에서 이긴다. 같은 Order면 기본 이동이 이긴 것으로 센다.
	$builtInMoves = @(
		@{ Dialog = 'WelcomeDlg'; Control = 'Next'; Value = 'LicenseAgreementDlg'; Condition = 'NOT Installed'; Order = 1 },
		@{ Dialog = 'InstallDirDlg'; Control = 'Back'; Value = 'LicenseAgreementDlg'; Condition = ''; Order = 1 },
		@{ Dialog = 'InstallDirDlg'; Control = 'Next'; Value = 'VerifyReadyDlg'; Condition = 'WIXUI_DONTVALIDATEPATH OR WIXUI_INSTALLDIR_VALID="1"'; Order = 4 },
		@{ Dialog = 'VerifyReadyDlg'; Control = 'Back'; Value = 'InstallDirDlg'; Condition = 'NOT Installed'; Order = 1 },
		@{ Dialog = 'VerifyReadyDlg'; Control = 'Back'; Value = 'MaintenanceTypeDlg'; Condition = 'Installed AND NOT PATCH'; Order = 2 },
		@{ Dialog = 'MaintenanceWelcomeDlg'; Control = 'Next'; Value = 'MaintenanceTypeDlg'; Condition = ''; Order = 1 }
	)

	# Publish 하나를 (화면, 단추)와 함께 읽는다. Control 안에 적은 형태와 UI 아래에 Dialog·Control을 적은 형태 모두 받는다.
	function Get-Publishes
	{
		$index = 0
		foreach ($node in @(Get-Nodes $screens 'Publish'))
		{
			$dialog = $node.GetAttribute('Dialog')
			$control = $node.GetAttribute('Control')
			$parent = $node.ParentNode
			if (-not $control -and $parent.LocalName -ceq 'Control')
			{
				$control = $parent.GetAttribute('Id')
				$dialog = $parent.ParentNode.GetAttribute('Id')
			}
			$order = 0
			$hasOrder = [int]::TryParse($node.GetAttribute('Order'), [ref]$order)
			@{
				Dialog = $dialog; Control = $control; Event = $node.GetAttribute('Event'); Value = $node.GetAttribute('Value')
				Property = $node.GetAttribute('Property'); Condition = $node.GetAttribute('Condition'); Order = $order; HasOrder = $hasOrder; Index = $index
			}
			$index++
		}
	}

	function Get-ControlPublishes
	{
		param([string]$Dialog, [string]$Control)
		@(Get-Publishes | Where-Object { $_.Dialog -ceq $Dialog -and $_.Control -ceq $Control })
	}

	# 단추를 한 번 누른다. Order 순서로 조건을 그때그때 평가해 속성을 바꾸고 일어난 일을 모은다.
	# Target은 마지막으로 참이 된 NewDialog(없으면 빈 글자 = 같은 화면), Events는 나머지 이벤트다.
	function Invoke-Press
	{
		param([string]$Dialog, [string]$Control, $Props)
		$rows = @(Get-ControlPublishes $Dialog $Control | ForEach-Object { $_.Rank = $_.Order * 10000 + $_.Index; $_ })
		$rows += @($builtInMoves | Where-Object { $_.Dialog -ceq $Dialog -and $_.Control -ceq $Control } | ForEach-Object {
				@{ Event = 'NewDialog'; Value = $_.Value; Property = ''; Condition = $_.Condition; Rank = $_.Order * 10000 + 5000 }
			})
		$target = ''
		$events = New-Object System.Collections.ArrayList
		$notices = New-Object System.Collections.ArrayList
		foreach ($row in @($rows | Sort-Object { $_.Rank }))
		{
			if (-not (Test-MsiCondition $row.Condition $Props)) { continue }
			if ($row.Property) { $Props[$row.Property] = Expand-MsiText $row.Value $Props }
			elseif ($row.Event -ceq 'NewDialog') { $target = $row.Value }
			elseif ($row.Event -ceq 'SpawnDialog') { [void]$notices.Add("$($row.Value)|$([string]$Props['PxNoticeText'])") }
			else { [void]$events.Add("$($row.Event)=$($row.Value)") }
		}
		@{ Target = $target; Events = @($events); Spawns = @($notices) }
	}

	function Get-Dialog
	{
		param([string]$Id)
		@(Get-Nodes $screens 'Dialog' | Where-Object { $_.GetAttribute('Id') -ceq $Id }) | Select-Object -First 1
	}

	function Get-DialogControls
	{
		param([string]$Id)
		$dialog = Get-Dialog $Id
		if ($null -eq $dialog) { return @() }
		@($dialog.SelectNodes("*[local-name()='Control']"))
	}

	function Get-ElementChildren
	{
		param($Node)
		if ($null -eq $Node) { return @() }
		@($Node.ChildNodes | Where-Object { $_.NodeType -eq [Xml.XmlNodeType]::Element })
	}

	function Format-Attributes
	{
		param($Node)
		if ($null -eq $Node) { return '<요소 없음>' }
		(@($Node.Attributes | Where-Object { -not $_.Name.StartsWith('xmlns') } | ForEach-Object { "$($_.Name)=$($_.Value)" } | Sort-Object)) -join '; '
	}

	$firstInstall = @{}
	$otherVersion = @{ WIX_UPGRADE_DETECTED = '{11111111-1111-1111-1111-111111111111}' }
	$sameProduct = @{ Installed = '00:00:00' }

	Invoke-Case '설치와 제거 완료 화면의 재부팅 안내' {
		$localizationPath = Join-Path $repoRoot 'install\PurplexAgent.wxl'
		Assert-True (Test-Path -LiteralPath $localizationPath) '완료 화면의 안내 문구 파일이 있음'
		if (-not (Test-Path -LiteralPath $localizationPath)) { return }
		[xml]$localization = [IO.File]::ReadAllText($localizationPath)
		Assert-True ($localization.DocumentElement.NamespaceURI -ceq 'http://wixtoolset.org/schemas/v4/wxl') 'WiX 5의 문구 파일 이름공간'
		Assert-True ($localization.DocumentElement.GetAttribute('Culture') -ceq 'en-US') '현재 설치 화면과 같은 영어 문구'
		$messages = @($localization.SelectNodes("//*[local-name()='String' and @Id='ExitDialogDescription']"))
		$expected = 'Restart this server after installing or uninstalling Purplex Agent. Restart is not automatic. Click Finish to exit.'
		Assert-True ($messages.Count -eq 1 -and $messages[0].GetAttribute('Value') -ceq $expected) '설치와 제거에 공통으로 쓰는 완료 본문에 재부팅 필요와 자동 재부팅 안 함을 안내'
	}

	# Scenario: INS-005/S-01 WiX 프로젝트는 UI 확장 하나만 더한다
	Invoke-Case 'INS-005 S-01' {
		$children = @(if ($proj) { Get-ElementChildren $proj.DocumentElement })
		Assert-SameLines @('Import', 'PropertyGroup', 'ItemGroup') @($children | ForEach-Object { $_.LocalName }) 'INS-005 S-01 Project의 자식은 Import, PropertyGroup, ItemGroup 하나씩'
		$references = @(Get-Nodes $proj 'PackageReference')
		Assert-True ($references.Count -eq 1 -and (Format-Attributes $references[0]) -ceq 'Include=WixToolset.UI.wixext; Version=5.0.2') 'INS-005 S-01 PackageReference는 WixToolset.UI.wixext 5.0.2 하나' "개수 $($references.Count)"
		$itemGroup = @(Get-Nodes $proj 'ItemGroup') | Select-Object -First 1
		Assert-SameLines @('PackageReference') @(Get-ElementChildren $itemGroup | ForEach-Object { $_.LocalName }) 'INS-005 S-01 ItemGroup에는 PackageReference만 있음'
		Assert-True ($proj -and $proj.DocumentElement.GetAttribute('Sdk') -ceq 'WixToolset.Sdk/5.0.2') 'INS-005 S-01 Sdk는 WixToolset.Sdk/5.0.2'
		$group = @(Get-Nodes $proj 'PropertyGroup') | Select-Object -First 1
		Assert-SameLines @('Cultures', 'DefineConstants', 'InstallerPlatform', 'OutputName') @(Get-ElementChildren $group | ForEach-Object { $_.LocalName } | Sort-Object) 'INS-005 S-01 PropertyGroup은 기본 속성과 문구 언어 묶음을 가짐'
		Assert-True (@(Get-Nodes $proj 'Cultures' | Where-Object { $_.InnerText -ceq 'neutral,en-US' }).Count -eq 1) '공통 안내 문구와 영어 기본 문구를 합쳐 기존 MSI 경로로 빌드'
	}

	# Scenario: INS-005/S-02 정의 파일은 셋이고 이름공간과 WixUI 흐름이 정해져 있다
	Invoke-Case 'INS-005 S-02' {
		Assert-SameLines @('PurplexAgent.wxl', 'PurplexAgent.wxs', 'PurplexAgentScreens.wxs') @($definitionFiles | Sort-Object) 'INS-005 S-02 정의 파일은 셋'
		Assert-SameLines @() @(@(Get-ForeignNamespaces $pkg) + @(Get-ForeignNamespaces $screens)) 'INS-005 S-02 이름공간은 WiX 기본과 ui뿐'
		Assert-True ($pkg -and $pkg.DocumentElement.GetAttribute('xmlns') -ceq $wixNamespace -and $pkg.DocumentElement.GetAttribute('xmlns:ui') -ceq $wixUiNamespace) 'INS-005 S-02 패키지 파일의 루트는 두 이름공간을 선언'
		Assert-True ($screens -and $screens.DocumentElement.GetAttribute('xmlns') -ceq $wixNamespace) 'INS-005 S-02 화면 파일의 기본 이름공간은 WiX'
		$wixUi = @(Get-DefNodes 'WixUI')
		Assert-True ($wixUi.Count -eq 1 -and $wixUi[0].NamespaceURI -ceq $wixUiNamespace -and (Format-Attributes $wixUi[0]) -ceq 'Id=WixUI_InstallDir; InstallDirectory=INSTALLFOLDER') 'INS-005 S-02 ui:WixUI 하나(WixUI_InstallDir, INSTALLFOLDER)' "개수 $($wixUi.Count)"
		$uiRefs = @(Get-DefNodes 'UIRef')
		Assert-True ($uiRefs.Count -eq 1 -and @(Get-Nodes $pkg 'UIRef').Count -eq 1 -and (Format-Attributes $uiRefs[0]) -ceq 'Id=PurplexScreenFlow') 'INS-005 S-02 패키지 파일의 UIRef 하나는 PurplexScreenFlow' "개수 $($uiRefs.Count)"
		$flows = @(Get-Nodes $screens 'UI' | Where-Object { $_.NamespaceURI -ceq $wixNamespace })
		Assert-True ($flows.Count -eq 1 -and $flows[0].GetAttribute('Id') -ceq 'PurplexScreenFlow' -and $flows[0].ParentNode.LocalName -ceq 'Fragment') 'INS-005 S-02 화면 파일의 Fragment 안에 UI PurplexScreenFlow 하나' "개수 $($flows.Count)"
	}

	# Scenario: INS-005/S-03 두 정의 파일은 새 허용 목록 그대로이고 무인 설치에 쓰이는 부분은 바뀌지 않는다
	Invoke-Case 'INS-005 S-03' {
		Assert-True ($null -ne $pkg -and $null -ne $screens) 'INS-005 S-03 두 정의 파일을 XML로 읽을 수 있음'
		Assert-SameLines @() @($outsideAllowed) 'INS-005 S-03 허용 목록 밖의 요소·속성이 없음'
		Assert-SameLines @() @('Binary', 'RegistryKey', 'RegistryValue', 'ScheduleReboot', 'ForceReboot', 'Environment' | Where-Object { @(Get-DefNodes $_).Count -gt 0 }) 'INS-005 S-03 금지 요소가 없음'
		$counts = [ordered]@{
			Property = 20; CustomAction = 9; SetProperty = 11; Dialog = 4; StandardDirectory = 3; Component = 33
			RegistrySearch = 6; ComponentSearch = 0; CreateFolder = 0; PermissionEx = 0; WixUI = 1; UIRef = 1; Fragment = 1; UI = 1; ComboBox = 1; ListItem = 3
		}
		foreach ($name in $counts.Keys)
		{
			$found = @(Get-DefNodes $name).Count
			Assert-True ($found -eq $counts[$name]) "INS-005 S-03 $name $($counts[$name])개" "실제 $found"
		}
		Assert-True (@(Get-DefNodes 'Component' | Where-Object { $_.Attributes.Count -gt 0 }).Count -eq 0) 'INS-005 S-03 Component에는 속성이 없음'
		$setup = @(Get-ById 'CustomAction' 'Id' 'RunAgentSetup') | Select-Object -First 1
		Assert-True ((Get-Attr $setup 'ExeCommand') -ceq $expectedCommand) 'INS-005 S-03 RunAgentSetup의 ExeCommand는 그대로'
		foreach ($attribute in $actionValues.Keys) { Assert-True ((Get-Attr $setup $attribute) -ceq $actionValues[$attribute]) "INS-005 S-03 RunAgentSetup/@$attribute 는 그대로" "실제 '$(Get-Attr $setup $attribute)'" }
		$setupStep = @(Get-ById 'Custom' 'Action' 'RunAgentSetup') | Select-Object -First 1
		Assert-True ((Format-Attributes $setupStep) -ceq 'Action=RunAgentSetup; After=InstallServices; Condition=NOT REMOVE~="ALL" AND NOT TOKEN_ONLY="1"') 'INS-005 S-03 RunAgentSetup의 순서와 조건은 그대로' (Format-Attributes $setupStep)
		foreach ($name in $removalActions)
		{
			$node = @(Get-ById 'CustomAction' 'Id' $name) | Select-Object -First 1
			Assert-True ((Get-Attr $node 'ExeCommand') -ceq $removalExpected[$name].ExeCommand -and (Get-Attr $node 'Execute') -ceq $removalExpected[$name].Execute -and (Get-Attr $node 'Return') -ceq 'ignore' -and (Get-Attr $node 'Impersonate') -ceq 'no' -and (Get-Attr $node 'FileRef') -ceq 'AgentExe') "INS-005 S-03 $name 의 값은 그대로" (Format-Attributes $node)
			$step = @(Get-ById 'Custom' 'Action' $name) | Select-Object -First 1
			Assert-True ((Get-Attr $step 'Before') -ceq $removalBefore[$name] -and (Get-Attr $step 'Condition') -ceq $removalCondition) "INS-005 S-03 $name 의 순서와 조건은 그대로" (Format-Attributes $step)
		}
		$profileProperty = @(Get-ById 'Property' 'Id' 'AGENT_PROFILE') | Select-Object -First 1
		Assert-True ((Format-Attributes $profileProperty) -ceq 'Id=AGENT_PROFILE; Secure=yes') 'INS-005 S-03 AGENT_PROFILE에는 Value가 없음' (Format-Attributes $profileProperty)
		$offsets = @(Get-ById 'Property' 'Id' 'RUN_OFFSET_EXTRACTION') | Select-Object -First 1
		Assert-True ((Get-Attr $offsets 'Value') -ceq '0') 'INS-005 S-03 RUN_OFFSET_EXTRACTION은 Value=0'
		Assert-SameLines @('PORTAL_TOKEN=yes') @(Get-DefNodes 'Property' | Where-Object { $_.HasAttribute('Hidden') } | ForEach-Object { "$($_.GetAttribute('Id'))=$($_.GetAttribute('Hidden'))" }) 'INS-005 S-03 Hidden은 PORTAL_TOKEN 하나뿐'
	}

	# Scenario: INS-005/S-23 포털 주소 기본값은 값이 없는 처음 설치에만 들어간다
	$urlRows = @(
		@{ Given = @{}; Expect = 'https://172.22.9.12:8443' },
		@{ Given = @{ SERVER_PORTAL_URL = 'https://cli.example' }; Expect = 'https://cli.example' },
		@{ Given = @{ PX_LAST_PORTAL_URL = 'https://old.example' }; Expect = '' },
		@{ Given = @{ Installed = '1' }; Expect = '' }
	)
	foreach ($row in $urlRows)
	{
		$label = (@($row.Given.Keys | Sort-Object | ForEach-Object { "$_=$($row.Given[$_])" })) -join ', '
		Invoke-Case "INS-005 S-23 [$label]" {
			$fills = @(Get-Nodes $pkg 'SetProperty' | Where-Object { $_.GetAttribute('Action') -ceq 'PxDefaultPortalUrl' })
			$fill = $fills | Select-Object -First 1
			Assert-True ($fills.Count -eq 1 -and $fill.GetAttribute('Id') -ceq 'SERVER_PORTAL_URL' -and $fill.GetAttribute('Sequence') -ceq 'both' -and $fill.GetAttribute('After') -ceq 'AppSearch') "INS-005 S-23 [$label] PxDefaultPortalUrl 하나"
			if ($fills.Count -ne 1) { return }
			$session = New-Session $row.Given
			if (Test-MsiCondition $fill.GetAttribute('Condition') $session) { $session[$fill.GetAttribute('Id')] = Expand-MsiText $fill.GetAttribute('Value') $session }
			Assert-True ([string]$session['SERVER_PORTAL_URL'] -ceq $row.Expect) "INS-005 S-23 [$label] SERVER_PORTAL_URL" "기대 '$($row.Expect)' 실제 '$($session['SERVER_PORTAL_URL'])'"
		}
	}

	# Scenario: INS-002/S-51 MSI의 TOKEN_ONLY는 설치된 같은 패키지에서만 토큰을 바꾼다
	Invoke-Case 'INS-002 S-51' {
		$only = @(Get-ById 'Property' 'Id' 'TOKEN_ONLY') | Select-Object -First 1
		Assert-True ((Format-Attributes $only) -ceq 'Id=TOKEN_ONLY; Secure=yes') 'INS-002 S-51 TOKEN_ONLY는 Secure'
		Assert-SameLines @('Installed OR NOT TOKEN_ONLY', 'NOT TOKEN_ONLY OR PORTAL_TOKEN') @(Get-Nodes $pkg 'Launch' | ForEach-Object { $_.GetAttribute('Condition') }) 'INS-002 S-51 Launch 조건 둘'
		$change = @(Get-ById 'CustomAction' 'Id' 'RunAgentTokenChange') | Select-Object -First 1
		Assert-True ((Get-Attr $change 'ExeCommand') -ceq 'set-token "PORTAL_TOKEN=[PORTAL_TOKEN]"' -and (Get-Attr $change 'HideTarget') -ceq 'yes' -and (Get-Attr $change 'Execute') -ceq 'deferred') 'INS-002 S-51 RunAgentTokenChange'
		$step = @(Get-ById 'Custom' 'Action' 'RunAgentTokenChange') | Select-Object -First 1
		Assert-True ((Get-Attr $step 'Condition') -ceq 'Installed AND TOKEN_ONLY="1" AND NOT REMOVE~="ALL"') 'INS-002 S-51 실행 조건'
	}

	# Scenario: INS-002/S-54 Reinstall은 CLEAN_INSTALL을 켜고 clean-data는 setup 앞에서 돈다
	Invoke-Case 'INS-002 S-54' {
		$clean = @(Get-ById 'CustomAction' 'Id' 'CleanAgentData') | Select-Object -First 1
		Assert-True ((Get-Attr $clean 'ExeCommand') -ceq 'clean-data' -and (Get-Attr $clean 'Execute') -ceq 'deferred' -and (Get-Attr $clean 'Impersonate') -ceq 'no') 'INS-002 S-54 CleanAgentData'
		$step = @(Get-ById 'Custom' 'Action' 'CleanAgentData') | Select-Object -First 1
		Assert-True ((Get-Attr $step 'Before') -ceq 'RunAgentSetup' -and (Get-Attr $step 'Condition') -ceq 'CLEAN_INSTALL="1" AND NOT REMOVE~="ALL" AND NOT TOKEN_ONLY="1"') 'INS-002 S-54 순서와 조건'
	}

	# Scenario: INS-005/S-04 지난번 값은 별도 속성으로만 읽는다
	$searchRows = [ordered]@{
		PX_LAST_PORTAL_URL = 'SERVER_PORTAL_URL'; PX_LAST_PROFILE = 'AGENT_PROFILE'; PX_LAST_AGENT_ID = 'AGENT_ID'
		PX_LAST_PORTAL_TLS = 'USE_TLS'; PX_LAST_GRPC_TLS = 'GRPC_TLS'; PX_LAST_CERT_DIR = 'TLS_CERT_DIR'
	}
	foreach ($propertyName in @($searchRows.Keys))
	{
		Invoke-Case "INS-005 S-04 [$propertyName]" {
			$nodes = @(Get-Nodes $pkg 'Property' | Where-Object { $_.GetAttribute('Id') -ceq $propertyName })
			$node = $nodes | Select-Object -First 1
			Assert-True ($nodes.Count -eq 1 -and (Format-Attributes $node) -ceq "Id=$propertyName") "INS-005 S-04 [$propertyName] Property는 하나이고 Value·Secure가 없음" (Format-Attributes $node)
			$children = @(Get-ElementChildren $node)
			$child = $children | Select-Object -First 1
			$expected = "Bitness=always64; Key=Software\PurpleXAgent\Settings; Name=$($searchRows[$propertyName]); Root=HKLM; Type=raw"
			Assert-True ($children.Count -eq 1 -and $child.LocalName -ceq 'RegistrySearch' -and (Format-Attributes $child) -ceq $expected) "INS-005 S-04 [$propertyName] RegistrySearch 하나" (Format-Attributes $child)
		}
	}

	# Scenario: INS-005/S-05 미리 채우기 동작 9개는 화면 순서에만 정해진 차례로 있다
	$fillRows = @(
		'PxFillPortalUrl|SERVER_PORTAL_URL|[PX_LAST_PORTAL_URL]', 'PxFillProfile|AGENT_PROFILE|[PX_LAST_PROFILE]', 'PxDefaultProfile|AGENT_PROFILE|Production',
		'PxFillAgentId|AGENT_ID|[PX_LAST_AGENT_ID]', 'PxDefaultAgentId|AGENT_ID|auto', 'PxFillCertDir|TLS_CERT_DIR|[PX_LAST_CERT_DIR]',
		'PxShowPortalTls|PxScreenPortalTls|1', 'PxShowGrpcTls|PxScreenGrpcTls|1', 'PxShowOffsets|PxScreenOffsets|1'
	)
	Invoke-Case 'INS-005 S-05' {
		$fills = @(Get-Nodes $screens 'SetProperty')
		Assert-SameLines $fillRows @($fills | ForEach-Object { "$($_.GetAttribute('Action'))|$($_.GetAttribute('Id'))|$($_.GetAttribute('Value'))" }) 'INS-005 S-05 Action, Id, Value가 BR-13 표의 순서'
		$expectedAfter = @('AppSearch') + @($fillRows | Select-Object -First 8 | ForEach-Object { ($_ -split '\|')[0] })
		Assert-SameLines $expectedAfter @($fills | ForEach-Object { $_.GetAttribute('After') }) 'INS-005 S-05 첫째는 AppSearch 뒤, 나머지는 바로 앞 Action 뒤'
		Assert-True ($fills.Count -eq 9 -and @($fills | Where-Object { $_.GetAttribute('Sequence') -cne 'ui' }).Count -eq 0) 'INS-005 S-05 모두 Sequence=ui'
		$needs = @{ PxFillPortalUrl = 'PX_LAST_PORTAL_URL'; PxFillProfile = 'PX_LAST_PROFILE'; PxFillAgentId = 'PX_LAST_AGENT_ID'; PxFillCertDir = 'PX_LAST_CERT_DIR' }
		foreach ($actionName in $needs.Keys)
		{
			$node = @($fills | Where-Object { $_.GetAttribute('Action') -ceq $actionName }) | Select-Object -First 1
			$condition = Get-Attr $node 'Condition'
			$target = if ($node) { $node.GetAttribute('Id') } else { '<없음>' }
			Assert-True ($condition -cmatch "\bNOT\s+$target\b" -and $condition -cmatch "\b$($needs[$actionName])\b") "INS-005 S-05 $actionName 조건에 NOT $target 과 $($needs[$actionName])" "실제 '$condition'"
		}
		Assert-True ($fills.Count -eq 9 -and @($fills | Where-Object { $_.GetAttribute('Id') -cin 'PORTAL_TOKEN', 'PROTECTION_MODE', 'RUN_OFFSET_EXTRACTION' }).Count -eq 0) 'INS-005 S-05 토큰·보호 모드·함수 위치 확인에는 값을 넣지 않음'
	}

	# Scenario: INS-005/S-05 미리 채우기 동작 9개는 화면 순서에만 정해진 차례로 있다
	# 조건이 BR-13의 말과 같은지 본다. 문서 순서대로 조건을 평가해 속성을 넣은 뒤 결과를 비교한다.
	$priorityRows = @(
		@{ Given = @{}; Expect = @{ AGENT_PROFILE = 'Production'; AGENT_ID = 'auto'; PxScreenPortalTls = '1'; PxScreenGrpcTls = ''; PxScreenOffsets = ''; SERVER_PORTAL_URL = ''; TLS_CERT_DIR = '' } },
		@{ Given = @{ PX_LAST_PROFILE = 'Dev'; PX_LAST_PORTAL_URL = 'https://p1.example' }; Expect = @{ AGENT_PROFILE = 'Dev'; SERVER_PORTAL_URL = 'https://p1.example' } },
		@{ Given = @{ PX_LAST_PROFILE = 'Dev'; AGENT_PROFILE = 'Local' }; Expect = @{ AGENT_PROFILE = 'Local' } },
		@{ Given = @{ PX_LAST_PORTAL_URL = 'https://old.example'; SERVER_PORTAL_URL = 'https://cli.example' }; Expect = @{ SERVER_PORTAL_URL = 'https://cli.example' } },
		@{ Given = @{ PX_LAST_AGENT_ID = 'dc7' }; Expect = @{ AGENT_ID = 'dc7' } },
		@{ Given = @{ PX_LAST_AGENT_ID = 'dc7'; AGENT_ID = 'dc8' }; Expect = @{ AGENT_ID = 'dc8' } },
		@{ Given = @{ PX_LAST_CERT_DIR = 'D:\certs' }; Expect = @{ TLS_CERT_DIR = 'D:\certs' } },
		@{ Given = @{ PX_LAST_CERT_DIR = 'D:\certs'; TLS_CERT_DIR = 'E:\pki' }; Expect = @{ TLS_CERT_DIR = 'E:\pki' } },
		@{ Given = @{ PX_LAST_PORTAL_TLS = '0' }; Expect = @{ PxScreenPortalTls = '' } },
		@{ Given = @{ PX_LAST_PORTAL_TLS = '1' }; Expect = @{ PxScreenPortalTls = '1' } },
		@{ Given = @{ PX_LAST_PORTAL_TLS = '0'; USE_TLS = 'TRUE' }; Expect = @{ PxScreenPortalTls = '1' } },
		@{ Given = @{ PX_LAST_PORTAL_TLS = '0'; USE_TLS = '1' }; Expect = @{ PxScreenPortalTls = '1' } },
		@{ Given = @{ PX_LAST_PORTAL_TLS = '1'; USE_TLS = '0' }; Expect = @{ PxScreenPortalTls = '' } },
		@{ Given = @{ USE_TLS = 'yes' }; Expect = @{ PxScreenPortalTls = '' } },
		@{ Given = @{ PX_LAST_GRPC_TLS = '1' }; Expect = @{ PxScreenGrpcTls = '1' } },
		@{ Given = @{ PX_LAST_GRPC_TLS = '0' }; Expect = @{ PxScreenGrpcTls = '' } },
		@{ Given = @{ PX_LAST_GRPC_TLS = '1'; GRPC_TLS = '0' }; Expect = @{ PxScreenGrpcTls = '' } },
		@{ Given = @{ GRPC_TLS = 'True' }; Expect = @{ PxScreenGrpcTls = '1' } },
		@{ Given = @{ GRPC_TLS = '1' }; Expect = @{ PxScreenGrpcTls = '1' } },
		@{ Given = @{ RUN_OFFSET_EXTRACTION = '1' }; Expect = @{ PxScreenOffsets = '1' } }
	)
	foreach ($row in $priorityRows)
	{
		$label = (@($row.Given.Keys | Sort-Object | ForEach-Object { "$_=$($row.Given[$_])" })) -join ', '
		Invoke-Case "INS-005 S-05 [$label]" {
			$session = New-Session $row.Given
			$fills = @(Get-Nodes $screens 'SetProperty')
			Assert-True ($fills.Count -eq 9) "INS-005 S-05 [$label] 미리 채우기 동작 9개" "개수 $($fills.Count)"
			if ($fills.Count -eq 0) { return }
			foreach ($fill in $fills)
			{
				if (Test-MsiCondition $fill.GetAttribute('Condition') $session) { $session[$fill.GetAttribute('Id')] = Expand-MsiText $fill.GetAttribute('Value') $session }
			}
			foreach ($name in $row.Expect.Keys)
			{
				Assert-True ([string]$session[$name] -ceq $row.Expect[$name]) "INS-005 S-05 [$label] $name" "기대 '$($row.Expect[$name])' 실제 '$($session[$name])'"
			}
		}
	}

	# Scenario: INS-005/S-06 입력 화면의 컨트롤은 정해진 속성과 글자를 갖는다
	$screenRows = @(
		@{
			Dialog = 'PurplexConnectionDlg'; Window = '[ProductName] Setup - Portal Connection'; Title = 'Portal Connection'
			Controls = @('Edit|SERVER_PORTAL_URL', 'ComboBox|AGENT_PROFILE|ComboList=yes', 'Edit|AGENT_ID')
			Texts = @(
				'Portal Connection', 'Enter how the agent connects to the management portal.',
				'Management portal URL:', 'Leave blank to use the agent default. The agent gets the Collector list from the portal at startup.',
				'Agent profile:', 'Choose Local, Dev, or Production.',
				'Agent ID:', 'auto = computer name',
				'&Back', '&Next', 'Cancel')
		},
		@{
			Dialog = 'PurplexTransportDlg'; Window = '[ProductName] Setup - TLS and Advanced Options'; Title = 'TLS and Advanced Options'
			Controls = @('CheckBox|PxScreenPortalTls|CheckBoxValue=1', 'CheckBox|PxScreenGrpcTls|CheckBoxValue=1', 'Edit|TLS_CERT_DIR', 'CheckBox|PxScreenOffsets|CheckBoxValue=1')
			Texts = @(
				'TLS and Advanced Options', 'Choose transport security and domain controller options.',
				'Validate the portal TLS certificate', 'Use TLS (mTLS) for Collector gRPC',
				'TLS certificate folder:', 'Leave blank to keep the saved folder, or C:\ProgramData\PurpleXAgent\certs if none is saved. Expected files: client.crt, client.key, collector-ca.crt.',
				'Check ntdsai.dll function locations during setup (up to 120 seconds)',
				'Command-line installation still works. These values are passed to purplex-agent.exe setup.',
				'&Back', '&Next', 'Cancel')
		}
	)
	foreach ($row in $screenRows)
	{
		Invoke-Case "INS-005 S-06 [$($row.Dialog)]" {
			$tag = "INS-005 S-06 [$($row.Dialog)]"
			$dialog = Get-Dialog $row.Dialog
			$controls = @(Get-DialogControls $row.Dialog)
			$bound = @($controls | Where-Object { $_.HasAttribute('Property') } | Sort-Object { [int]$_.GetAttribute('Y') })
			$described = @($bound | ForEach-Object {
					$control = $_
					$parts = @($control.GetAttribute('Type'), $control.GetAttribute('Property'))
					foreach ($extra in 'Password', 'ComboList', 'CheckBoxValue') { if ($control.HasAttribute($extra)) { $parts += "$extra=$($control.GetAttribute($extra))" } }
					$parts -join '|'
				})
			Assert-SameLines $row.Controls $described "$tag 위에서부터의 입력 컨트롤"
			Assert-True ((Get-Attr $dialog 'Title') -ceq $row.Window) "$tag 창 제목" "실제 '$(Get-Attr $dialog 'Title')'"
			$shownControls = @($controls | Where-Object { $_.HasAttribute('Text') -and $_.GetAttribute('Type') -cnotin 'Bitmap', 'Icon', 'Line' })
			$texts = @($shownControls | ForEach-Object { $_.GetAttribute('Text') -replace '^\{\\[^}]*\}', '' })
			Assert-SameLines @($row.Texts | Sort-Object) @($texts | Sort-Object) "$tag 화면 글자는 BR-19 표 그대로"
			Assert-True (@($shownControls | Where-Object { $_.GetAttribute('Text') -ceq "{\WixUI_Font_Title}$($row.Title)" }).Count -eq 1) "$tag 제목은 WixUI 제목 글꼴"
			$allText = (@($row.Window) + @(if ($dialog) { $dialog.GetAttribute('Title') }) + @($controls | ForEach-Object { $_.GetAttribute('Text') })) -join ''
			Assert-True ($controls.Count -gt 0 -and @($allText.ToCharArray() | Where-Object { [int]$_ -gt 0x7F }).Count -eq 0) "$tag 0x7F보다 큰 글자가 없음"
			Assert-True ($controls.Count -gt 0 -and @($controls | Where-Object { $_.GetAttribute('Property') -cin 'PROTECTION_MODE', 'KEEP_DATA' }).Count -eq 0) "$tag PROTECTION_MODE·KEEP_DATA 컨트롤이 없음"
			if ($row.Dialog -ceq 'PurplexConnectionDlg')
			{
				$combo = @(Get-Nodes $screens 'ComboBox' | Where-Object { $_.GetAttribute('Property') -ceq 'AGENT_PROFILE' }) | Select-Object -First 1
				$items = @(Get-ElementChildren $combo)
				Assert-SameLines @('Local', 'Dev', 'Production') @($items | ForEach-Object { $_.GetAttribute('Value') }) "$tag 프로필 항목과 순서"
				Assert-True ($items.Count -eq 3 -and @($items | Where-Object { $_.HasAttribute('Text') -and $_.GetAttribute('Text') -cne $_.GetAttribute('Value') }).Count -eq 0) "$tag 항목에 보이는 글자는 값과 같음"
			}
		}
	}

	# Scenario: INS-005/S-07 TLS·고급 화면의 Next는 체크 값 셋을 늘 1 또는 0으로 넘긴 뒤 화면을 옮긴다
	$checkPairs = [ordered]@{ USE_TLS = 'PxScreenPortalTls'; GRPC_TLS = 'PxScreenGrpcTls'; RUN_OFFSET_EXTRACTION = 'PxScreenOffsets' }
	Invoke-Case 'INS-005 S-07' {
		$publishes = @(Get-ControlPublishes 'PurplexTransportDlg' 'Next')
		Assert-True ($publishes.Count -gt 0 -and @($publishes | Where-Object { -not $_.HasOrder }).Count -eq 0) 'INS-005 S-07 Next의 모든 Publish에 Order가 있음' "개수 $($publishes.Count)"
		$setters = @()
		foreach ($name in $checkPairs.Keys)
		{
			$helper = $checkPairs[$name]
			$own = @($publishes | Where-Object { $_.Property -ceq $name })
			$setters += $own
			Assert-SameLines @("0|NOT $helper", "1|$helper") @($own | ForEach-Object { "$($_.Value)|$($_.Condition)" } | Sort-Object) "INS-005 S-07 $name 의 Publish 둘"
		}
		$moves = @($publishes | Where-Object { $_.Event -cin 'NewDialog', 'ReinstallMode', 'Reinstall', 'EndDialog' })
		$lastSetter = (@($setters | ForEach-Object { $_.Order }) | Measure-Object -Maximum).Maximum
		$firstMove = (@($moves | ForEach-Object { $_.Order }) | Measure-Object -Minimum).Minimum
		Assert-True ($setters.Count -eq 6 -and $moves.Count -ge 4 -and $lastSetter -lt $firstMove) 'INS-005 S-07 여섯 Publish가 화면 이동보다 먼저' "마지막 값 Order $lastSetter, 첫 이동 Order $firstMove"
	}

	# Scenario: INS-005/S-07 TLS·고급 화면의 Next는 체크 값 셋을 늘 1 또는 0으로 넘긴 뒤 화면을 옮긴다
	$transportRows = @(
		@{ Label = '처음 설치'; State = $firstInstall; Target = 'VerifyReadyDlg'; Events = @() },
		@{ Label = '다른 판'; State = $otherVersion; Target = 'VerifyReadyDlg'; Events = @() },
		@{ Label = '같은 MSI'; State = $sameProduct; Target = ''; Events = @('ReinstallMode=ecmus', 'Reinstall=ALL', 'EndDialog=Return') }
	)
	foreach ($row in $transportRows)
	{
		foreach ($checked in $true, $false)
		{
			Invoke-Case "INS-005 S-07 [$($row.Label), 체크 $checked]" {
				$tag = "INS-005 S-07 [$($row.Label), 체크 $checked]"
				$session = New-Session $row.State
				# 명령줄이나 지난번 값이 반대로 들어 있어도 체크 상자가 이긴다.
				foreach ($name in $checkPairs.Keys) { $session[$name] = if ($checked) { '0' } else { 'TRUE' } }
				if ($checked) { foreach ($helper in $checkPairs.Values) { $session[$helper] = '1' } }
				$press = Invoke-Press 'PurplexTransportDlg' 'Next' $session
				$expected = if ($checked) { '1' } else { '0' }
				foreach ($name in $checkPairs.Keys) { Assert-True ([string]$session[$name] -ceq $expected) "$tag $name=$expected" "실제 '$($session[$name])'" }
				Assert-True ($press.Target -ceq $row.Target) "$tag 다음 화면 '$($row.Target)'" "실제 '$($press.Target)'"
				Assert-SameLines $row.Events $press.Events "$tag 이벤트와 순서"
				Assert-True ($press.Spawns.Count -eq 0) "$tag 알림이 없음" ($press.Spawns -join ' / ')
			}
		}
	}

	# Scenario: INS-005/S-08 화면 이동과 제거 갈래가 정해진 대로다
	$urlNotice = 'The management portal URL must start with http:// or https://.'
	$urlQuoteNotice = 'The management portal URL must not contain a double quotation mark (") or end with a backslash (\).'
	$idNotice = 'The agent ID must not contain a double quotation mark (") or end with a backslash (\).'
	$folderNotice = 'The TLS certificate folder must not contain a double quotation mark (") or end with a backslash (\).'
	$moveRows = @(
		@{ From = 'WelcomeDlg'; Control = 'Next'; State = $firstInstall; Target = 'PurplexConnectionDlg' },
		@{ From = 'WelcomeDlg'; Control = 'Next'; State = $otherVersion; Target = 'PurplexExistingDlg' },
		@{ From = 'MaintenanceWelcomeDlg'; Control = 'Next'; State = $sameProduct; Target = 'PurplexExistingDlg' },
		@{ From = 'PurplexConnectionDlg'; Control = 'Back'; State = $firstInstall; Target = 'WelcomeDlg' },
		@{ From = 'PurplexConnectionDlg'; Control = 'Back'; State = $otherVersion; Target = 'PurplexExistingDlg' },
		@{ From = 'PurplexConnectionDlg'; Control = 'Back'; State = $sameProduct; Target = 'PurplexExistingDlg' },
		@{ From = 'PurplexTransportDlg'; Control = 'Back'; State = $firstInstall; Target = 'PurplexConnectionDlg' },
		@{ From = 'PurplexTransportDlg'; Control = 'Back'; State = $sameProduct; Target = 'PurplexConnectionDlg' },
		@{ From = 'VerifyReadyDlg'; Control = 'Back'; State = $firstInstall; Target = 'PurplexTransportDlg' },
		@{ From = 'VerifyReadyDlg'; Control = 'Back'; State = $otherVersion; Target = 'PurplexTransportDlg' },
		@{ From = 'PurplexExistingDlg'; Control = 'Reinstall'; State = $sameProduct; Target = 'PurplexConnectionDlg' },
		@{ From = 'PurplexExistingDlg'; Control = 'Reinstall'; State = $otherVersion; Target = 'PurplexConnectionDlg' }
	)
	foreach ($row in $moveRows)
	{
		$label = "$($row.From).$($row.Control) {$((@($row.State.Keys | ForEach-Object { "$_=$($row.State[$_])" })) -join ', ')}"
		Invoke-Case "INS-005 S-08 [$label]" {
			Assert-True (@(Get-ControlPublishes $row.From $row.Control).Count -gt 0 -or $row.Target -ceq '') "INS-005 S-08 [$label] 우리 Publish가 있음"
			$press = Invoke-Press $row.From $row.Control (New-Session $row.State)
			Assert-True ($null -ne $screens -and $press.Target -ceq $row.Target) "INS-005 S-08 [$label] 가는 화면 '$($row.Target)'" "실제 '$($press.Target)'"
		}
	}

	# Scenario: INS-005/S-08 화면 이동과 제거 갈래가 정해진 대로다
	Invoke-Case 'INS-005 S-08 [라이선스 화면과 Order]' {
		$publishes = @(Get-Publishes)
		Assert-True ($publishes.Count -gt 0 -and @($publishes | Where-Object { $_.Value -ceq 'LicenseAgreementDlg' }).Count -eq 0) 'INS-005 S-08 LicenseAgreementDlg로 가는 Publish가 없음'
		$unordered = @($publishes | Where-Object { -not $_.HasOrder } | ForEach-Object { "$($_.Dialog).$($_.Control)" })
		Assert-True ($publishes.Count -gt 0 -and $unordered.Count -eq 0) 'INS-005 S-08 모든 Publish에 Order가 있음' ($unordered -join ', ')
		foreach ($dialogId in 'PurplexConnectionDlg', 'PurplexTransportDlg', 'PurplexExistingDlg')
		{
			$cancel = @(Get-DialogControls $dialogId | Where-Object { $_.GetAttribute('Cancel') -ceq 'yes' }) | Select-Object -First 1
			$press = Invoke-Press $dialogId 'Cancel' (New-Session)
			Assert-True ((Get-Attr $cancel 'Id') -ceq 'Cancel' -and $press.Target -ceq '' -and ($press.Spawns.Count -eq 1) -and $press.Spawns[0].StartsWith('CancelDlg|')) "INS-005 S-08 $dialogId 의 Cancel은 CancelDlg를 띄움" ($press.Spawns -join ' / ')
		}
		$noticeControls = @(Get-DialogControls 'PurplexInputNoticeDlg')
		Assert-True ((Get-Attr (Get-Dialog 'PurplexInputNoticeDlg') 'Title') -ceq '[ProductName] Setup') 'INS-005 S-08 입력 알림 창 제목'
		Assert-True (@($noticeControls | Where-Object { $_.GetAttribute('Text') -ceq '[PxNoticeText]' }).Count -eq 1) 'INS-005 S-08 입력 알림 창은 PxNoticeText를 보여 줌'
		Assert-True (@($noticeControls | Where-Object { $_.GetAttribute('Id') -ceq 'OK' -and $_.GetAttribute('Text') -ceq 'OK' }).Count -eq 1) 'INS-005 S-08 입력 알림 창의 OK 단추'
		Assert-SameLines @('EndDialog=Return') (Invoke-Press 'PurplexInputNoticeDlg' 'OK' (New-Session)).Events 'INS-005 S-08 OK는 알림 창만 닫음'
	}

	# Scenario: INS-005/S-08 화면 이동과 제거 갈래가 정해진 대로다
	$inputRows = @(
		@{ Url = ''; Token = ''; Id = 'auto'; Notice = '' },
		@{ Url = 'http://portal.example'; Token = 'abc'; Id = 'dc01'; Notice = '' },
		@{ Url = 'HTTPS://portal.example'; Token = 'a\b'; Id = 'a\b'; Notice = '' },
		@{ Url = 'portal.example'; Token = ''; Id = 'auto'; Notice = $urlNotice },
		@{ Url = 'ftp://portal.example'; Token = ''; Id = 'auto'; Notice = $urlNotice },
		@{ Url = ''; Token = ''; Id = 'd"c'; Notice = $idNotice },
		@{ Url = ''; Token = ''; Id = 'dc01\'; Notice = $idNotice },
		@{ Url = 'portal.example'; Token = 'ab"c'; Id = 'dc01\'; Notice = $urlNotice },
		@{ Url = 'https://portal.example/'; Token = ''; Id = 'auto'; Notice = '' },
		@{ Url = 'https://a"b'; Token = ''; Id = 'auto'; Notice = $urlQuoteNotice },
		@{ Url = 'https://portal.example\'; Token = ''; Id = 'auto'; Notice = $urlQuoteNotice },
		@{ Url = 'https://a"b'; Token = 'ab"c'; Id = 'dc01\'; Notice = $urlQuoteNotice },
		@{ Url = 'portal"example\'; Token = ''; Id = 'auto'; Notice = $urlNotice }
	)
	foreach ($row in $inputRows)
	{
		$label = "url=$($row.Url) token=$($row.Token) id=$($row.Id)"
		Invoke-Case "INS-005 S-08 [$label]" {
			$tag = "INS-005 S-08 [$label]"
			$press = Invoke-Press 'PurplexConnectionDlg' 'Next' (New-Session @{ SERVER_PORTAL_URL = $row.Url; PORTAL_TOKEN = $row.Token; AGENT_ID = $row.Id })
			$spawns = @(if ($row.Notice) { "PurplexInputNoticeDlg|$($row.Notice)" })
			$target = if ($row.Notice) { '' } else { 'PurplexTransportDlg' }
			Assert-SameLines $spawns $press.Spawns "$tag 알림"
			Assert-True ($null -ne $screens -and $press.Target -ceq $target) "$tag 가는 화면 '$target'" "실제 '$($press.Target)'"
		}
	}

	# Scenario: INS-005/S-08 화면 이동과 제거 갈래가 정해진 대로다
	# 알림을 본 뒤 값을 고치고 다시 누르면 지나가야 한다. 앞에서 넣은 알림 문구가 남아 막으면 안 된다.
	Invoke-Case 'INS-005 S-08 [고친 뒤 다시 Next]' {
		$session = New-Session @{ SERVER_PORTAL_URL = 'portal.example'; AGENT_ID = 'auto' }
		$null = Invoke-Press 'PurplexConnectionDlg' 'Next' $session
		$session['SERVER_PORTAL_URL'] = 'https://portal.example'
		$press = Invoke-Press 'PurplexConnectionDlg' 'Next' $session
		Assert-True ($press.Target -ceq 'PurplexTransportDlg' -and $press.Spawns.Count -eq 0) 'INS-005 S-08 고친 뒤에는 알림 없이 다음 화면' "화면 '$($press.Target)', 알림 $($press.Spawns -join ' / ')"
	}

	# Scenario: INS-005/S-08 화면 이동과 제거 갈래가 정해진 대로다
	foreach ($row in @(@{ Dir = 'D:\certs'; Blocked = $false }, @{ Dir = ''; Blocked = $false }, @{ Dir = 'D:\certs\'; Blocked = $true }, @{ Dir = 'D:\ce"rts'; Blocked = $true }))
	{
		foreach ($state in $firstInstall, $sameProduct)
		{
			$mode = if ($state.ContainsKey('Installed')) { '같은 MSI' } else { '처음 설치' }
			Invoke-Case "INS-005 S-08 [인증서 폴더 $($row.Dir), $mode]" {
				$tag = "INS-005 S-08 [인증서 폴더 '$($row.Dir)', $mode]"
				$session = New-Session $state
				$session['TLS_CERT_DIR'] = $row.Dir
				$press = Invoke-Press 'PurplexTransportDlg' 'Next' $session
				$moved = $press.Target -ne '' -or $press.Events.Count -gt 0
				$spawns = @(if ($row.Blocked) { "PurplexInputNoticeDlg|$folderNotice" })
				Assert-SameLines $spawns $press.Spawns "$tag 알림"
				Assert-True ($null -ne $screens -and $moved -eq (-not $row.Blocked)) "$tag 다음으로 가는지" "화면 '$($press.Target)', 이벤트 $($press.Events -join ', ')"
			}
		}
	}

	# Scenario: INS-005/S-08 화면 이동과 제거 갈래가 정해진 대로다
	Invoke-Case 'INS-005 S-08 [PurplexExistingDlg.Uninstall]' {
		$same = Invoke-Press 'PurplexExistingDlg' 'Uninstall' (New-Session $sameProduct)
		Assert-SameLines @('Remove=ALL', 'EndDialog=Return') $same.Events 'INS-005 S-08 같은 MSI의 Uninstall'
		Assert-True ($same.Target -ceq '' -and $same.Spawns.Count -eq 0) 'INS-005 S-08 같은 MSI의 Uninstall은 다른 화면을 열지 않음'
		$other = Invoke-Press 'PurplexExistingDlg' 'Uninstall' (New-Session $otherVersion)
		Assert-SameLines @('DoAction=PxStartOldRemoval', 'EndDialog=Exit') $other.Events 'INS-005 S-08 다른 판의 Uninstall'
		Assert-True ($other.Target -ceq '' -and $other.Spawns.Count -eq 0) 'INS-005 S-08 다른 판의 Uninstall은 다른 화면을 열지 않음'
		$button = @(Get-DialogControls 'PurplexExistingDlg' | Where-Object { $_.GetAttribute('Id') -ceq 'Uninstall' }) | Select-Object -First 1
		$disable = Get-Attr $button 'DisableCondition'
		Assert-True ($disable.Contains('WIX_UPGRADE_DETECTED') -and $disable.Contains('";"')) 'INS-005 S-08 DisableCondition에 WIX_UPGRADE_DETECTED와 ";"' "실제 '$disable'"
		if ($button -and $button.HasAttribute('DisableCondition'))
		{
			$two = @{ WIX_UPGRADE_DETECTED = "$($otherVersion.WIX_UPGRADE_DETECTED);{22222222-2222-2222-2222-222222222222}" }
			Assert-True (Test-MsiCondition $disable (New-Session $two)) 'INS-005 S-08 제품 코드가 둘이면 눌리지 않음'
			Assert-True (-not (Test-MsiCondition $disable (New-Session $otherVersion))) 'INS-005 S-08 제품 코드가 하나면 눌림'
			Assert-True (-not (Test-MsiCondition $disable (New-Session $sameProduct))) 'INS-005 S-08 같은 MSI에서는 눌림'
		}
	}

	# Scenario: INS-005/S-08 화면 이동과 제거 갈래가 정해진 대로다
	# 기존 설치 화면의 글자(BR-19)와, 상황에 따라 바뀌는 Uninstall 설명(BR-6). 숨김은 HideCondition으로만 할 수 있다.
	$sameDescription = 'Removes the agent and its whole data folder, unless KEEP_DATA=1 is given on the command line.'
	$otherDescription = 'Opens the removal of the installed version in a new window and closes this setup.'
	foreach ($row in @(@{ Label = '같은 MSI'; State = $sameProduct; Shown = $sameDescription; Hidden = $otherDescription }, @{ Label = '다른 판'; State = $otherVersion; Shown = $otherDescription; Hidden = $sameDescription }))
	{
		Invoke-Case "INS-005 S-08 [기존 설치 화면 글자, $($row.Label)]" {
			$tag = "INS-005 S-08 [기존 설치 화면, $($row.Label)]"
			Assert-True ((Get-Attr (Get-Dialog 'PurplexExistingDlg') 'Title') -ceq '[ProductName] Setup - Existing Installation') "$tag 창 제목"
			$session = New-Session $row.State
			$visible = @(Get-DialogControls 'PurplexExistingDlg' | Where-Object { -not $_.HasAttribute('HideCondition') -or -not (Test-MsiCondition $_.GetAttribute('HideCondition') $session) } | ForEach-Object { $_.GetAttribute('Text') -replace '^\{\\[^}]*\}', '' })
			$required = @('[ProductName] is already installed', 'Reinstall the agent with new settings, or remove it completely.', '&Reinstall',
				'Deletes all agent files and data (rules, logs, certificates), then installs again.', '&Uninstall', $row.Shown,
				'Windows is never restarted automatically. Files in use by LSASS are replaced at the next restart.', 'Cancel')
			Assert-SameLines @() @($required | Where-Object { $visible -cnotcontains $_ }) "$tag 보여야 하는 글자가 모두 있음"
			Assert-True ($visible.Count -gt 0 -and $visible -cnotcontains $row.Hidden) "$tag 다른 상황의 설명은 숨김"
			$all = (@(Get-DialogControls 'PurplexExistingDlg' | ForEach-Object { $_.GetAttribute('Text') })) -join ''
			Assert-True ($all.Length -gt 0 -and @($all.ToCharArray() | Where-Object { [int]$_ -gt 0x7F }).Count -eq 0) "$tag 0x7F보다 큰 글자가 없음"
		}
	}

	# Scenario: INS-005/S-09 옛 제품 제거 실행은 정해진 값이고 설치 폴더 권한 요소는 없다
	Invoke-Case 'INS-005 S-09' {
		$actions = @(Get-DefNodes 'CustomAction' | Where-Object { $_.GetAttribute('Id') -ceq 'PxStartOldRemoval' })
		$action = $actions | Select-Object -First 1
		$expected = 'Directory=System64Folder; ExeCommand=msiexec.exe /x [WIX_UPGRADE_DETECTED]; Execute=immediate; Id=PxStartOldRemoval; Return=asyncNoWait'
		Assert-True ($actions.Count -eq 1 -and (Format-Attributes $action) -ceq $expected) 'INS-005 S-09 PxStartOldRemoval의 속성은 이것뿐' (Format-Attributes $action)
		Assert-True ($actions.Count -eq 1 -and @(Get-DefNodes 'Custom' | Where-Object { $_.GetAttribute('Action') -ceq 'PxStartOldRemoval' }).Count -eq 0) 'INS-005 S-09 어느 순서에도 PxStartOldRemoval을 부르는 Custom이 없음'
		$system = @(Get-Nodes $pkg 'StandardDirectory' | Where-Object { $_.GetAttribute('Id') -ceq 'System64Folder' })
		Assert-True ($system.Count -eq 1 -and @(Get-ElementChildren $system[0]).Count -eq 0) 'INS-005 S-09 자식 없는 System64Folder 하나'
		Assert-SameLines @() @('CreateFolder', 'PermissionEx', 'ComponentSearch' | Where-Object { @(Get-DefNodes $_).Count -gt 0 }) 'INS-005 S-09 CreateFolder, PermissionEx, ComponentSearch가 없음'
	}

	# Scenario: INS-005/S-21 설치 폴더는 항상 기본 폴더로 고정된다
	Invoke-Case 'INS-005 S-21 [고정 동작]' {
		$fixes = @(Get-DefNodes 'SetProperty' | Where-Object { $_.GetAttribute('Id') -ceq 'INSTALLFOLDER' })
		$fix = $fixes | Select-Object -First 1
		$expected = 'Action=PxFixFolder; Before=CostFinalize; Id=INSTALLFOLDER; Sequence=both; Value=[ProgramFiles64Folder]PurpleXAgent\'
		Assert-True ($fixes.Count -eq 1 -and (Format-Attributes $fix) -ceq $expected) 'INS-005 S-21 INSTALLFOLDER에 넣는 SetProperty는 조건 없는 PxFixFolder 하나' "개수 $($fixes.Count): $(Format-Attributes $fix)"
		Assert-True ($fixes.Count -eq 1 -and @(Get-Nodes $pkg 'SetProperty' | Where-Object { $_.GetAttribute('Action') -ceq 'PxFixFolder' }).Count -eq 1) 'INS-005 S-21 PxFixFolder는 패키지 파일에 있음'
		Assert-True (@(Get-DefNodes 'Property' | Where-Object { $_.GetAttribute('Id') -ceq 'INSTALLFOLDER' }).Count -eq 0) 'INS-005 S-21 Id가 INSTALLFOLDER인 Property 요소가 없음'
	}

	# Scenario: INS-005/S-21 설치 폴더는 항상 기본 폴더로 고정된다
	Invoke-Case 'INS-005 S-21 [폴더 화면 없음]' {
		$publishes = @(Get-DefNodes 'Publish')
		Assert-True ($publishes.Count -gt 0) 'INS-005 S-21 Publish를 읽음'
		Assert-True (@($publishes | Where-Object { $_.GetAttribute('Dialog') -ceq 'InstallDirDlg' }).Count -eq 0) 'INS-005 S-21 Dialog=InstallDirDlg인 Publish가 없음'
		$toFolder = @($publishes | Where-Object { $_.GetAttribute('Value') -ceq 'InstallDirDlg' })
		Assert-True ($toFolder.Count -eq 0) 'INS-005 S-21 InstallDirDlg로 가는 NewDialog가 없음' "개수 $($toFolder.Count)"
		Assert-True (@($publishes | Where-Object { $_.GetAttribute('Property') -ceq 'INSTALLFOLDER' }).Count -eq 0) 'INS-005 S-21 Property=INSTALLFOLDER인 Publish가 없음'
	}
}
finally
{
	[Environment]::SetEnvironmentVariable('PURPLEX_SIGN_PFX_PASSWORD', $originalPassword)
	Remove-Item -LiteralPath $tmpRoot -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
