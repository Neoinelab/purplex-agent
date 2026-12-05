# install\build.ps1 테스트 (AGT-001 S-33~S-35, INS-001 S-01~S-22·S-36~S-41, INS-002 S-27~S-36, INS-003 S-35~S-40). 실행: powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-InstallBuild.ps1
# INS-001 사례는 실제 WiX·dotnet·빌드·msiexec를 실행하지 않는다. 7단계는 점(.)으로 불러온 함수를 같은 이름으로 다시 정의해 대체하고,
# build-msi.cmd 사례만 임시 폴더의 가짜 저장소(또는 -DryRun)로 자식 프로세스를 돌린다. 없는 파일 때문에 중간에 죽지 않고 실패만 센다.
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
	'[7/8] MSI 생성',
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

# ======================================================================
# INS-001: build-msi.cmd, 7단계 MSI 생성, 패키지 정의
# ======================================================================
$tmpRoot = Join-Path ([IO.Path]::GetTempPath()) ('ins001-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmpRoot | Out-Null
$launcherSource = Join-Path $repoRoot 'build-msi.cmd'
$wixprojPath = Join-Path $repoRoot 'install\PurplexAgent.wixproj'
$wxsPath = Join-Path $repoRoot 'install\PurplexAgent.wxs'
$versionPropsPath = Join-Path $repoRoot 'version.props'
$agentPropsPath = Join-Path $repoRoot 'purplex-agent\Directory.Build.props'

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
	param([int]$ExitCode, [bool]$WithScript = $true)
	$root = Join-Path $tmpRoot ('repo with space ' + [guid]::NewGuid().ToString('N'))
	New-Item -ItemType Directory -Path (Join-Path $root 'install') -Force | Out-Null
	if (Test-Path -LiteralPath $launcherSource) { Copy-Item -LiteralPath $launcherSource -Destination $root }
	$argsLog = Join-Path $root 'args.log'
	$runsLog = Join-Path $root 'runs.log'
	if ($WithScript)
	{
		$fake = "[IO.File]::WriteAllLines('$argsLog', [string[]]@(`$args))`r`n" +
			"[IO.File]::AppendAllText('$runsLog', 'x' + [Environment]::NewLine)`r`n" +
			"Write-Output 'fake-build-ran'`r`n" +
			"exit $ExitCode`r`n"
		[IO.File]::WriteAllText((Join-Path $root 'install\build.ps1'), $fake)
	}
	@{ Root = $root; Launcher = (Join-Path $root 'build-msi.cmd'); ArgsLog = $argsLog; RunsLog = $runsLog }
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

try
{
	# ---- 1. 실행기 build-msi.cmd ----
	# Scenario: INS-001/S-01 공백이 있는 경로의 실행기를 다른 폴더에서 부른다
	$repo = New-FakeRepo -ExitCode 0
	$run = Invoke-Launcher $repo.Launcher '' (New-OtherFolder)
	Assert-True (Test-Path -LiteralPath $launcherSource) 'S-01 저장소 최상위에 build-msi.cmd가 있음'
	Assert-True (@(Read-LogLines $repo.RunsLog).Count -eq 1 -and (Test-Path -LiteralPath $repo.RunsLog)) 'S-01 가짜 build.ps1이 한 번 실행됨' ($run.Lines -join ' | ')
	Assert-True ($run.ExitCode -eq 0) 'S-01 종료 코드 0' "실제 $($run.ExitCode)"
	Assert-SameLines @('fake-build-ran') $run.Lines 'S-01 출력은 fake-build-ran 한 줄뿐'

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

	# Scenario: INS-001/S-05 실행기 파일은 ASCII·CRLF이고 빌드 스크립트 실행만 담는다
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
	Assert-True (($null -ne $bytes) -and $text.IndexOf('.msi', [StringComparison]::OrdinalIgnoreCase) -lt 0) 'S-05 .msi 문자열이 없음'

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

	# ---- 2. 단계 구성 (실제 Get-BuildSteps) ----
	# Scenario: INS-001/S-08 8단계 구조를 유지하고 6·8단계만 건너뛴다
	$realSteps = @(Get-BuildSteps)
	Assert-SameLines @('purplex-rules 빌드', 'purplex-ldap 빌드', 'purplex-rpc 빌드', '에이전트 게시', '설치 파일 모으기', '코드 서명', 'MSI 생성', 'MSI 서명') @($realSteps | ForEach-Object { $_.Name }) 'S-08 단계 이름과 순서'
	Assert-SameLines @('코드 서명', 'MSI 서명') @($realSteps | Where-Object { $_.Skip } | ForEach-Object { $_.Name }) 'S-08 건너뛰는 단계는 코드 서명과 MSI 서명뿐'

	# ---- 3. 패키지 정의 (파일 읽기) ----
	$proj = Read-PackageXml $wixprojPath
	$pkg = Read-PackageXml $wxsPath
	$paths = Get-BuildPaths
	$versionDoc = Read-PackageXml $versionPropsPath
	$sourceVersion = @(Get-Nodes $versionDoc 'PurplexVersion' | ForEach-Object { $_.InnerText }) -join ','

	# Scenario: INS-001/S-17 WiX 프로젝트는 SDK 판과 플랫폼을 고정한다
	Assert-True ($null -ne $proj -and $proj.DocumentElement.GetAttribute('Sdk') -ceq 'WixToolset.Sdk/5.0.2') 'S-17 Sdk는 WixToolset.Sdk/5.0.2'
	Assert-True (@(Get-Nodes $proj 'InstallerPlatform' | Where-Object { $_.InnerText.Trim() -ceq 'x64' }).Count -eq 1) 'S-17 InstallerPlatform은 x64'
	Assert-True (($null -ne $proj) -and (@('PackageReference', 'HarvestDirectory', 'SuppressValidation' | ForEach-Object { Get-Nodes $proj $_ }).Count -eq 0)) 'S-17 PackageReference·HarvestDirectory·SuppressValidation이 없음'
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
	$installSources = @('publish\purplex-agent.exe', 'publish\appsettings.json', 'publish\appsettings.Local.json', 'publish\appsettings.Dev.json', 'publish\appsettings.Production.json', 'publish\purplex-rules.dll', 'publish\purplex-ldap.dll', 'publish\purplex-rpc.dll', 'publish\symsrv.dll', 'publish\dbghelp.dll', 'publish\THIRD-PARTY-NOTICES.txt')
	$sampleNames = @((1..9 | ForEach-Object { "b1-$_.json" }) + (1..9 | ForEach-Object { "b2-$_.json" }) + 'b3.json')
	$expectedSources = $installSources + @($sampleNames | ForEach-Object { "publish\samples\$_" })
	$sources = @(Get-Nodes $pkg 'File' | ForEach-Object { $_.GetAttribute('Source') })
	Assert-SameLines ($expectedSources | Sort-Object) ($sources | Sort-Object) 'S-20 File Source 30개(설치 폴더 11 + 예시 규칙 19)'
	Assert-True ($sources.Count -gt 0 -and @($sources | Where-Object { $_ -match '[*?]' }).Count -eq 0) 'S-20 Source에 * ? 가 없음'
	Assert-True ($null -ne $pkg -and @(Get-Nodes $pkg 'Files').Count -eq 0) 'S-20 Files 요소가 없음'

	# Scenario: INS-001/S-22 패키지에 설치 화면·확장이 없다 (INS-002 승인으로 서비스·Custom Action 금지를 뺌)
	$forbidden = 'Binary', 'RegistryKey', 'UI', 'UIRef', 'ScheduleReboot', 'ForceReboot'
	Assert-True ($null -ne $pkg) 'S-22 install/PurplexAgent.wxs를 XML로 읽을 수 있음'
	Assert-SameLines @() @($forbidden | Where-Object { @(Get-Nodes $pkg $_).Count -gt 0 }) 'S-22 금지된 요소가 없음'
	$foreignNamespaces = @(if ($pkg) { @($pkg.DocumentElement.Attributes | Where-Object { ($_.Name -ceq 'xmlns' -or $_.Name.StartsWith('xmlns:')) -and $_.Value -cne 'http://wixtoolset.org/schemas/v4/wxs' }) } else { @('<없음>') })
	Assert-True ($null -ne $pkg -and $foreignNamespaces.Count -eq 0) 'S-22 루트에 WiX 밖 이름공간 선언이 없음'

	# 허용 목록(INS-001 4.5절 + INS-002 4.4절 + INS-003 4.4절): 요소 이름 -> 쓸 수 있는 속성 이름 집합. 목록에 없는 요소나 속성이 들어오면 실패한다.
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
		ServiceConfig     = @('DelayedAutoStart', 'OnInstall', 'OnReinstall')
		ServiceConfigFailureActions = @('OnInstall', 'OnReinstall', 'ResetPeriod')
		Failure           = @('Action', 'Delay')
		ServiceControl    = @('Id', 'Name', 'Start', 'Stop', 'Remove', 'Wait')
		RemoveFile        = @('Id', 'Name', 'On')
		CustomAction      = @('Id', 'FileRef', 'Execute', 'Impersonate', 'Return', 'HideTarget', 'ExeCommand')
		InstallExecuteSequence = @()
		Custom            = @('Action', 'After', 'Before', 'Condition')
	}

	# Scenario: INS-001/S-36 패키지 정의의 요소와 속성은 허용 목록 그대로다
	$allElements = @(if ($pkg) { @($pkg.SelectNodes('//*')) } else { @() })
	Assert-True ($allElements.Count -gt 0) 'S-36 install/PurplexAgent.wxs를 XML로 읽을 수 있음'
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
	Assert-True (@(Get-Nodes $pkg 'Property').Count -eq 12 -and @(Get-Nodes $pkg 'StandardDirectory').Count -eq 2 -and @(Get-Nodes $pkg 'Directory').Count -eq 4) 'S-36 Property 12개, StandardDirectory 2개, Directory 4개(INS-002 4.4절, INS-003 4.4절)'
	Assert-True (@(Get-Nodes $pkg 'StandardDirectory' | Where-Object { $_.GetAttribute('Id') -ceq 'ProgramFiles64Folder' }).Count -eq 1) 'S-36 StandardDirectory의 Id는 ProgramFiles64Folder'
	$features = @(Get-Nodes $pkg 'Feature')
	Assert-True ($features.Count -ge 1 -and @($features | Where-Object { $_.GetAttribute('Level') -cne '1' }).Count -eq 0) 'S-36 Feature의 Level은 1'
	$groups = @(Get-Nodes $pkg 'ComponentGroup')
	$groupDirectories = @($groups | ForEach-Object { "$($_.GetAttribute('Id'))/$($_.GetAttribute('Directory'))" } | Sort-Object)
	Assert-SameLines @('AgentFiles/INSTALLFOLDER', 'RuleSamples/SAMPLESFOLDER') $groupDirectories 'S-36 ComponentGroup는 AgentFiles/INSTALLFOLDER와 RuleSamples/SAMPLESFOLDER'
	$components = @(Get-Nodes $pkg 'Component')
	Assert-True ($components.Count -eq 30 -and @($components | Where-Object { $_.Attributes.Count -gt 0 }).Count -eq 0) 'S-36 Component는 30개이고 속성이 없음' "개수 $($components.Count)"

	# Scenario: INS-001/S-37 WiX 프로젝트의 속성은 정해진 셋뿐이다
	$projChildren = @(if ($proj) { @($proj.DocumentElement.ChildNodes | Where-Object { $_.NodeType -eq [Xml.XmlNodeType]::Element } | ForEach-Object { $_.LocalName }) } else { @('<읽기 실패>') })
	Assert-SameLines @('Import', 'PropertyGroup') $projChildren 'S-37 Project의 자식은 Import와 PropertyGroup 하나씩'
	$projImport = @(Get-Nodes $proj 'Import') | Select-Object -First 1
	Assert-True ($projImport -and $projImport.GetAttribute('Project') -ceq '..\version.props') 'S-37 Import는 ..\version.props'
	$propertyGroups = @(Get-Nodes $proj 'PropertyGroup')
	Assert-True ($propertyGroups.Count -eq 1) 'S-37 PropertyGroup은 하나' "개수 $($propertyGroups.Count)"
	$propertyNames = @(if ($propertyGroups.Count -ge 1) { @($propertyGroups[0].ChildNodes | Where-Object { $_.NodeType -eq [Xml.XmlNodeType]::Element } | ForEach-Object { $_.LocalName } | Sort-Object) } else { @('<없음>') })
	Assert-SameLines @('DefineConstants', 'InstallerPlatform', 'OutputName') $propertyNames 'S-37 PropertyGroup의 자식은 InstallerPlatform, OutputName, DefineConstants 셋뿐'
	Assert-True (@(Get-Nodes $proj 'OutputName' | Where-Object { $_.InnerText -ceq 'PurplexAgent-$(PurplexVersion)' }).Count -eq 1) 'S-37 OutputName은 PurplexAgent-$(PurplexVersion)'
	Assert-True (@(Get-Nodes $proj 'DefineConstants' | Where-Object { $_.InnerText -ceq 'ProductVersion=$(PurplexVersion)' }).Count -eq 1) 'S-37 DefineConstants는 ProductVersion=$(PurplexVersion)'

	# Scenario: INS-001/S-38 WiX가 자동으로 넣는 정의 파일은 PurplexAgent.wxs 하나뿐이다
	$installDirPath = Join-Path $repoRoot 'install'
	$definitionFiles = @(Get-ChildItem -LiteralPath $installDirPath -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object {
		$relative = $_.FullName.Substring($installDirPath.Length).TrimStart('\')
		$segments = $relative -split '\\'
		$underOutput = @($segments | Select-Object -SkipLast 1 | Where-Object { $_ -in 'publish', 'bin', 'obj' }).Count -gt 0
		if (-not $underOutput -and $_.Extension -in '.wxs', '.wxl', '.wxi') { $relative }
	})
	Assert-SameLines @('PurplexAgent.wxs') $definitionFiles 'S-38 install 아래 정의 파일(.wxs .wxl .wxi)은 PurplexAgent.wxs 하나'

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
	Assert-True ([IO.File]::ReadAllText($wxsPath) -cnotmatch $versionPattern) 'S-40 .wxs에 제품 버전 숫자가 없음'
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
	foreach ($good in '2.0.0', '10.3.25')
	{
		$read = Read-VersionCase (Write-VersionFile $good)
		Assert-True ($read.Value -ceq $good) "S-41 $good 은 그대로 읽음" "실제 '$($read.Value)' 오류 '$($read.Message)'"
	}
	foreach ($bad in '2.0', '2.0.0.1', 'v2.0.0', '', "2.0.0`n")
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
	function New-CollectLayout
	{
		param([string]$CaseName, [string]$MissingSample = '')
		$root = Join-Path $tmpRoot $CaseName
		$layout = @{
			RepoRoot = $root; NativeBin = (Join-Path $root 'native'); AgentStage = (Join-Path $root 'stage')
			Publish = (Join-Path $root 'publish'); SettingsDir = (Join-Path $root 'settings')
			Notices = (Join-Path $root 'THIRD-PARTY-NOTICES.txt'); RuleSamples = (Join-Path $root 'contracts\rules\appendix-b')
		}
		foreach ($dirPath in $layout.NativeBin, $layout.AgentStage, $layout.SettingsDir, $layout.RuleSamples) { New-Item -ItemType Directory -Path $dirPath -Force | Out-Null }
		'purplex-rules.dll', 'purplex-ldap.dll', 'purplex-rpc.dll', 'symsrv.dll', 'dbghelp.dll' | ForEach-Object { [IO.File]::WriteAllText((Join-Path $layout.NativeBin $_), 'x') }
		[IO.File]::WriteAllText($layout.Notices, 'license')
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
	# 기대값 변경(INS-002 승인): 설치 폴더 11개 + samples\<이름> 19개의 경로 집합이 패키지 File Source 경로 집합과 같다.
	$layout = New-CollectLayout 's21'
	$collect = Invoke-RealCollect
	Assert-True ($collect.Codes.Count -gt 0 -and $collect.Codes[-1] -eq 0) 'S-21 설치 파일 모으기 종료 코드 0' "출력: $($collect.Lines -join ' | ')"
	$publishRoot = $layout.Publish
	$collectedPaths = @(Get-ChildItem -LiteralPath $publishRoot -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName.Substring($publishRoot.Length + 1) })
	$packagePaths = @($sources | ForEach-Object { ($_ -replace '/', '\') -replace '^publish\\', '' })
	Assert-SameLines ($packagePaths | Sort-Object) ($collectedPaths | Sort-Object) 'S-21 모은 파일 경로(설치 폴더 11 + samples 19)와 패키지 File Source 경로가 같음'
	Assert-True (@($collectedPaths | Where-Object { $_ -like 'samples\*' }).Count -eq 19 -and $collectedPaths.Count -eq 30) 'S-21 모은 파일은 설치 폴더 11 + samples 19의 30개' "개수 $($collectedPaths.Count)"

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
	$properties = @(Get-Nodes $pkg 'Property')
	$propertyIds = @($properties | ForEach-Object { $_.GetAttribute('Id') })
	Assert-True ($properties.Count -eq 12) 'S-27 Property는 12개' "개수 $($properties.Count)"
	Assert-SameLines (($installNames + 'KEEP_DATA', 'REBOOT', 'MSIRESTARTMANAGERCONTROL') | Sort-Object) ($propertyIds | Sort-Object) 'S-27 Property Id는 속성 9개와 KEEP_DATA, REBOOT, MSIRESTARTMANAGERCONTROL'
	$secureNames = $installNames + 'KEEP_DATA'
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
	$actions = @(Get-Nodes $pkg 'CustomAction')
	$setupActions = @(Get-ById 'CustomAction' 'Id' 'RunAgentSetup')
	$action = $setupActions | Select-Object -First 1
	Assert-True ($actions.Count -eq 4 -and $setupActions.Count -eq 1) 'S-28 CustomAction은 4개이고 RunAgentSetup은 하나' "개수 $($actions.Count)"
	$actionValues = [ordered]@{ Id = 'RunAgentSetup'; FileRef = 'AgentExe'; Execute = 'deferred'; Impersonate = 'no'; Return = 'check'; HideTarget = 'yes' }
	foreach ($attribute in $actionValues.Keys) { Assert-True ((Get-Attr $action $attribute) -ceq $actionValues[$attribute]) "S-28 CustomAction/@$attribute" "실제 '$(Get-Attr $action $attribute)'" }
	$expectedCommand = 'setup "SERVER_PORTAL_URL=[SERVER_PORTAL_URL]" "PROTECTION_MODE=[PROTECTION_MODE]" "AGENT_PROFILE=[AGENT_PROFILE]" "AGENT_ID=[AGENT_ID]" "USE_TLS=[USE_TLS]" "GRPC_TLS=[GRPC_TLS]" "TLS_CERT_DIR=[TLS_CERT_DIR]" "RUN_OFFSET_EXTRACTION=[RUN_OFFSET_EXTRACTION]" "PORTAL_TOKEN=[PORTAL_TOKEN]"'
	Assert-True ((Get-Attr $action 'ExeCommand') -ceq $expectedCommand) 'S-28 ExeCommand는 spec 4.3절의 글자' "실제 '$(Get-Attr $action 'ExeCommand')'"
	$setupCustoms = @(Get-ById 'Custom' 'Action' 'RunAgentSetup')
	$custom = $setupCustoms | Select-Object -First 1
	Assert-True ($setupCustoms.Count -eq 1 -and @(Get-Nodes $pkg 'InstallExecuteSequence').Count -eq 1) 'S-28 RunAgentSetup의 Custom은 하나이고 InstallExecuteSequence 안에 있음'
	Assert-True ((Get-Attr $custom 'Action') -ceq 'RunAgentSetup' -and (Get-Attr $custom 'After') -ceq 'InstallServices') 'S-28 Custom은 InstallServices 뒤의 RunAgentSetup' "실제 '$(Get-Attr $custom 'Action')' '$(Get-Attr $custom 'After')'"
	Assert-True ((Get-Attr $custom 'Condition') -ceq 'NOT REMOVE~="ALL"') 'S-28 Custom 조건은 NOT REMOVE~="ALL"' "실제 '$(Get-Attr $custom 'Condition')'"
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
	$configs = @(if ($service) { @($service.SelectNodes("*[local-name()='ServiceConfig']")) } else { @() })
	Assert-True ($configs.Count -eq 1 -and (Get-Attr $configs[0] 'DelayedAutoStart') -ceq 'yes' -and (Get-Attr $configs[0] 'OnInstall') -ceq 'yes' -and (Get-Attr $configs[0] 'OnReinstall') -ceq 'yes') 'S-30 ServiceConfig는 하나이고 DelayedAutoStart·OnInstall·OnReinstall이 yes'
	$failureActions = @(if ($service) { @($service.SelectNodes("*[local-name()='ServiceConfigFailureActions']")) } else { @() })
	$failureNode = $failureActions | Select-Object -First 1
	Assert-True ($failureActions.Count -eq 1 -and (Get-Attr $failureNode 'OnInstall') -ceq 'yes' -and (Get-Attr $failureNode 'OnReinstall') -ceq 'yes' -and (Get-Attr $failureNode 'ResetPeriod') -ceq '86400') 'S-30 ServiceConfigFailureActions는 하나이고 OnInstall·OnReinstall yes, ResetPeriod 86400'
	$failures = @(if ($failureNode) { @($failureNode.SelectNodes("*[local-name()='Failure']")) } else { @() })
	Assert-True ($failures.Count -eq 3 -and @($failures | Where-Object { (Get-Attr $_ 'Action') -cne 'restartService' -or (Get-Attr $_ 'Delay') -cne '5000' }).Count -eq 0) 'S-30 Failure는 셋이고 모두 restartService, 5000'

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

	# Scenario: INS-002/S-35 패키지 정의는 새 허용 목록 그대로이고 확장·재부팅 요소가 없으며 예시 원본이 저장소에 있다
	Assert-SameLines @() @($outsideAllowed) 'S-35 허용 목록(INS-001 4.5절 + INS-002 4.4절, INS-003 4.4절의 변경 반영) 밖의 요소·속성이 없음'
	Assert-True (@(Get-Nodes $pkg 'Property').Count -eq 12 -and @(Get-Nodes $pkg 'StandardDirectory').Count -eq 2 -and @(Get-Nodes $pkg 'Directory').Count -eq 4 -and @(Get-Nodes $pkg 'Component').Count -eq 30 -and @(Get-Nodes $pkg 'CustomAction').Count -eq 4) 'S-35 Property 12, StandardDirectory 2, Directory 4, Component 30, CustomAction 4'
	$stillForbidden = @('Binary', 'RegistryKey', 'RegistryValue', 'RegistrySearch', 'UI', 'UIRef', 'ScheduleReboot', 'ForceReboot' | Where-Object { @(Get-Nodes $pkg $_).Count -gt 0 })
	Assert-SameLines @() $stillForbidden 'S-35 Binary·RegistryKey·RegistryValue·RegistrySearch·UI·UIRef·ScheduleReboot·ForceReboot 요소가 없음'
	$foreign = @(if ($pkg) { @($pkg.DocumentElement.Attributes | Where-Object { ($_.Name -ceq 'xmlns' -or $_.Name.StartsWith('xmlns:')) -and $_.Value -cne 'http://wixtoolset.org/schemas/v4/wxs' }) } else { @('<없음>') })
	Assert-True ($null -ne $pkg -and $foreign.Count -eq 0) 'S-35 WiX 밖 이름공간 선언이 없음'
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

	# Scenario: INS-003/S-35 속성은 12개이고 AGENT_PROFILE에 값이 없으며 KEEP_DATA가 Secure다
	Assert-SameLines (($installNames + 'KEEP_DATA', 'REBOOT', 'MSIRESTARTMANAGERCONTROL') | Sort-Object) ($propertyIds | Sort-Object) 'INS-003 S-35 Property Id 12개'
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
	Assert-True (@(Get-Nodes $pkg 'CustomAction').Count -eq 4) 'INS-003 S-36 CustomAction은 4개' "개수 $(@(Get-Nodes $pkg 'CustomAction').Count)"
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
	Assert-True ((Get-Attr $custom 'Condition') -ceq 'NOT REMOVE~="ALL"') 'INS-003 S-38 RunAgentSetup의 조건은 NOT REMOVE~="ALL"' "실제 '$(Get-Attr $custom 'Condition')'"
	Assert-True ($null -ne $pkg -and @(Get-Nodes $pkg 'RegistryValue').Count -eq 0) 'INS-003 S-38 RegistryValue 요소가 없음'

	# Scenario: INS-003/S-39 서비스 제어는 기다리지 않는 시작과 기다리는 멈춤 둘이다
	Assert-True ($controls.Count -eq 2) 'INS-003 S-39 ServiceControl은 2개' "개수 $($controls.Count)"
	foreach ($attribute in $startValues.Keys) { Assert-True ((Get-Attr $startControl $attribute) -ceq $startValues[$attribute]) "INS-003 S-39 AgentServiceStart/@$attribute" "실제 '$(Get-Attr $startControl $attribute)'" }
	foreach ($attribute in $stopValues.Keys) { Assert-True ((Get-Attr $stopControl $attribute) -ceq $stopValues[$attribute]) "INS-003 S-39 AgentServiceStop/@$attribute" "실제 '$(Get-Attr $stopControl $attribute)'" }
	Assert-True ((Test-InAgentExeComponent $startControl) -and (Test-InAgentExeComponent $stopControl)) 'INS-003 S-39 둘 다 File AgentExe가 든 Component 안에 있음'

	# Scenario: INS-003/S-40 패키지는 새 허용 목록 그대로이고 화면·확장·새 패키지가 없다
	Assert-SameLines @() @($outsideAllowed) 'INS-003 S-40 허용 목록 밖의 요소·속성이 없음'
	$forbiddenNow = @('Binary', 'RegistryKey', 'RegistryValue', 'RegistrySearch', 'UI', 'UIRef', 'ScheduleReboot', 'ForceReboot' | Where-Object { @(Get-Nodes $pkg $_).Count -gt 0 })
	Assert-SameLines @() $forbiddenNow 'INS-003 S-40 금지 요소가 없음'
	Assert-True ($null -ne $pkg -and $foreign.Count -eq 0) 'INS-003 S-40 루트에 WiX 밖 이름공간이 없음'
	Assert-True ($null -ne $proj -and @(Get-Nodes $proj 'PackageReference').Count -eq 0) 'INS-003 S-40 wixproj에 PackageReference가 없음'
}
finally
{
	Remove-Item -LiteralPath $tmpRoot -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
