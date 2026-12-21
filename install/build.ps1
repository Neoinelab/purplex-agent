# 설치 파일 빌드 스크립트 (AGT-001 BR-39~BR-44, FR-INSTALL-10, INS-004).
# 실행: powershell -NoProfile -ExecutionPolicy Bypass -File install\build.ps1 [-DryRun]
#       [-SignThumbprint <40자 16진수> | -SignPfx <경로>] [-TimestampUrl <주소>] [-SignToolPath <경로>]
# PFX 비밀번호는 인수가 아니라 환경 변수 PURPLEX_SIGN_PFX_PASSWORD로만 받는다(INS-004 BR-2).
# 점(.)으로 불러오면 함수만 정의하고 아무것도 실행하지 않는다(tools\tests\Test-InstallBuild.ps1이 그렇게 부른다).
# 위치 인수를 끄는 이유: 모르는 값이 서명 인수에 조용히 묶이지 않고 거부되어야 한다(INS-004 BR-4).
[CmdletBinding(PositionalBinding = $false)]
param(
	[switch]$DryRun,
	[string]$SignThumbprint = '',
	[string]$SignPfx = '',
	[string]$TimestampUrl = '',
	[string]$SignToolPath = ''
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

# 이번 빌드의 PFX 비밀번호. Initialize-Signing만 값을 넣고, 화면에 쓰는 곳이 가리는 데 쓴다.
$script:BuildSecret = ''

# INS-001 BR-33~BR-35: 제품 버전의 원본은 저장소 최상위 version.props 하나다.
# INS-004 BR-35: Windows Installer가 다룰 수 있는 범위(255.255.65535)를 넘으면 멈춘다.
function Get-ProductVersion
{
	param([Parameter(Mandatory)][string]$Path)
	$doc = New-Object Xml.XmlDocument
	try { $doc.Load($Path) } catch { throw "버전 값이 올바르지 않습니다: $Path" }
	$node = $doc.SelectSingleNode('/Project/PropertyGroup/PurplexVersion')
	$value = if ($node) { $node.InnerText } else { '' }
	if ($value -cnotmatch '^[0-9]+\.[0-9]+\.[0-9]+\z') { throw "버전 값이 올바르지 않습니다: $value" }
	$limits = 255, 255, 65535
	$parts = $value -split '\.'
	for ($i = 0; $i -lt $limits.Count; $i++)
	{
		$number = [uint32]0
		if (-not [uint32]::TryParse($parts[$i], [ref]$number) -or $number -gt $limits[$i]) { throw "버전 값이 올바르지 않습니다: $value" }
	}
	$value
}

function Get-BuildPaths
{
	$repoRoot = Split-Path -Parent $PSScriptRoot
	$version = Get-ProductVersion -Path (Join-Path $repoRoot 'version.props')
	@{
		RepoRoot     = $repoRoot
		NativeBin    = Join-Path $repoRoot 'build\msvc-x64\bin\Release'
		AgentStage   = Join-Path $repoRoot 'build\agent-publish'
		Publish      = Join-Path $repoRoot 'install\publish'
		ServiceProj  = Join-Path $repoRoot 'purplex-agent\src\Purplex.Agent.Service\Purplex.Agent.Service.csproj'
		SettingsDir  = Join-Path $repoRoot 'purplex-agent\src\Purplex.Agent.Service'
		Notices      = Join-Path $repoRoot 'install\THIRD-PARTY-NOTICES.txt'
		Msi          = Join-Path $repoRoot "install\bin\Release\PurplexAgent-$version.msi"
		WixProject   = Join-Path $repoRoot 'install\PurplexAgent.wixproj'
		RuleSamples  = Join-Path $repoRoot 'contracts\rules\appendix-b'
		CertSource   = Join-Path $repoRoot 'install\resources\certs'
	}
}

# PATH에 없으면 Visual Studio가 설치한 cmake를 vswhere로 찾는다.
function Find-CMake
{
	$onPath = Get-Command cmake.exe -ErrorAction SilentlyContinue
	if ($onPath) { return $onPath.Source }

	$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
	if (Test-Path -LiteralPath $vswhere)
	{
		$found = & $vswhere -latest -prerelease -products * -find 'Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe' | Select-Object -First 1
		if ($found) { return $found }
	}
	throw 'cmake를 찾을 수 없습니다 (PATH와 vswhere 모두 실패)'
}

# INS-004 4.2절: 비밀번호 글자를 그대로(정규식 아님) ***로 바꾼다.
function Hide-BuildSecret
{
	param([string]$Line, [string]$Secret)
	if (-not $Secret) { return $Line }
	$Line.Replace($Secret, '***')
}

# 외부 명령 하나를 저장소 루트에서 실행하고 종료 코드를 돌려준다. 출력은 호스트로 흘려 종료 코드와 섞이지 않게 한다.
function Invoke-Tool
{
	param([string]$FilePath, [string[]]$Arguments)
	Push-Location (Get-BuildPaths).RepoRoot
	try
	{
		# 명령이 시작조차 못 하면 앞 명령의 0이 남아 성공으로 보이므로 먼저 실패 값으로 덮는다.
		$global:LASTEXITCODE = -1
		if ($script:BuildSecret)
		{
			# Windows PowerShell 5.1은 Stop 상태의 2>&1에서 첫 오류 출력 줄을 예외로 바꾸므로 이 함수 안에서만 낮춘다.
			$ErrorActionPreference = 'Continue'
			& $FilePath @Arguments 2>&1 | ForEach-Object {
				$line = if ($_ -is [Management.Automation.ErrorRecord]) { $_.Exception.Message } else { "$_" }
				Write-Host (Hide-BuildSecret -Line $line -Secret $script:BuildSecret)
			}
		}
		else { & $FilePath @Arguments | Out-Host }
		return [int]$LASTEXITCODE
	}
	finally { Pop-Location }
}

# 명령 목록을 차례로 실행하고 처음 실패한 종료 코드(없으면 0)를 돌려준다.
function Invoke-ToolSequence
{
	param([object[]]$Commands)
	foreach ($command in $Commands)
	{
		$code = Invoke-Tool -FilePath $command.FilePath -Arguments $command.Arguments
		if ($code -ne 0) { return $code }
	}
	return 0
}

function Invoke-NativeTargetBuild
{
	param([string]$Target)
	$cmake = Find-CMake
	Invoke-ToolSequence @(
		@{ FilePath = $cmake; Arguments = @('--preset', 'msvc-x64') },
		@{ FilePath = $cmake; Arguments = @('--build', '--preset', 'release', '--target', $Target) }
	)
}

function Invoke-AgentPublish
{
	$paths = Get-BuildPaths
	if (Test-Path -LiteralPath $paths.AgentStage) { Remove-Item -LiteralPath $paths.AgentStage -Recurse -Force }
	Invoke-Tool -FilePath 'dotnet' -Arguments @('publish', $paths.ServiceProj, '-c', 'Release', '-r', 'win-x64', '-o', $paths.AgentStage)
}

# PE 가져오기 표에서 가져오는 DLL 이름을 읽는다. dumpbin 없이 빌드 머신 어디서나 돌도록 머리글을 직접 해석한다(Windows PowerShell 5.1에는 PEReader가 없다).
function Get-PeImportNames
{
	param([string]$Path)
	$bytes = [IO.File]::ReadAllBytes($Path)
	$peOffset = [BitConverter]::ToInt32($bytes, 0x3C)
	$sectionCount = [BitConverter]::ToUInt16($bytes, $peOffset + 6)
	$optionalSize = [BitConverter]::ToUInt16($bytes, $peOffset + 20)
	$optional = $peOffset + 24
	$importDirectory = if ([BitConverter]::ToUInt16($bytes, $optional) -eq 0x20B) { $optional + 120 } else { $optional + 104 }
	$importRva = [BitConverter]::ToInt32($bytes, $importDirectory)
	if ($importRva -eq 0) { return @() }

	$sections = for ($i = 0; $i -lt $sectionCount; $i++)
	{
		$at = $optional + $optionalSize + 40 * $i
		@{
			Rva  = [BitConverter]::ToInt32($bytes, $at + 12)
			Size = [Math]::Max([BitConverter]::ToInt32($bytes, $at + 8), [BitConverter]::ToInt32($bytes, $at + 16))
			Raw  = [BitConverter]::ToInt32($bytes, $at + 20)
		}
	}
	$toOffset = {
		param([int]$rva)
		foreach ($section in $sections)
		{
			if ($rva -ge $section.Rva -and $rva -lt $section.Rva + $section.Size) { return $rva - $section.Rva + $section.Raw }
		}
		throw "가져오기 표의 주소를 해석할 수 없습니다: $Path"
	}

	$names = New-Object System.Collections.Generic.List[string]
	$offset = & $toOffset $importRva
	while ($true)
	{
		$nameRva = [BitConverter]::ToInt32($bytes, $offset + 12)
		if ($nameRva -eq 0) { break }
		$nameOffset = & $toOffset $nameRva
		$end = $nameOffset
		while ($bytes[$end] -ne 0) { $end++ }
		$names.Add([Text.Encoding]::ASCII.GetString($bytes, $nameOffset, $end - $nameOffset))
		$offset += 20
	}
	return $names.ToArray()
}

# BR-41: VC++ 런타임 DLL을 가져오면 CRT가 정적이지 않은 것이다. 처음 걸린 이름으로 실패를 알린다.
function Test-StaticCrtImports
{
	param(
		[Parameter(Mandatory)][string]$FileName,
		[Parameter(Mandatory)][AllowEmptyCollection()][string[]]$Imports
	)
	foreach ($dll in $Imports)
	{
		if ($dll -match '^(vcruntime140|msvcp140|ucrtbase|api-ms-win-crt-)')
		{
			return [pscustomobject]@{ Passed = $false; Message = "정적 CRT 검사 실패: ${FileName}이(가) ${dll}을(를) 가져옵니다" }
		}
	}
	[pscustomobject]@{ Passed = $true; Message = '' }
}

# Debugging Tools의 x64 바이너리만 선택한다. 시스템 폴더의 DLL은 배포에 쓰지 않는다.
function Get-DebuggerBinary
{
	param([string]$Name, [string]$Directory = '')
	$candidates = if ($Directory) { @((Join-Path $Directory $Name)) } else {
		@(${env:ProgramFiles(x86)}, $env:ProgramFiles) | Where-Object { $_ } | ForEach-Object { Join-Path $_ "Windows Kits\10\Debuggers\x64\$Name" }
	}
	foreach ($candidate in $candidates)
	{
		if (-not (Test-Path -LiteralPath $candidate -PathType Leaf)) { continue }
		$bytes = [IO.File]::ReadAllBytes($candidate)
		if ($bytes.Length -lt 64 -or [BitConverter]::ToUInt16($bytes, 0) -ne 0x5A4D) { throw "디버그 도구의 PE 파일이 아닙니다: $candidate" }
		$peOffset = [BitConverter]::ToInt32($bytes, 0x3C)
		if ($peOffset -lt 64 -or $peOffset -gt $bytes.Length - 6 -or [BitConverter]::ToUInt32($bytes, $peOffset) -ne 0x4550 -or [BitConverter]::ToUInt16($bytes, $peOffset + 4) -ne 0x8664) { throw "디버그 도구의 x64 파일이 아닙니다: $candidate" }
		return [IO.Path]::GetFullPath($candidate)
	}
	throw "Debugging Tools for Windows의 x64 파일을 찾지 못했습니다: $Name"
}

# INS-002 BR-46: 설치할 예시 규칙 19개. B.1.10(쓰지 마세요)과 B.4 거부 예시, 시험용 곁파일은 넣지 않는다.
function Get-RuleSampleNames
{
	@(1..9 | ForEach-Object { "b1-$_.json" }) + @(1..9 | ForEach-Object { "b2-$_.json" }) + 'b3.json'
}

function Get-CertFileNames
{
	'client.crt', 'client.key', 'collector-ca.crt'
}

# 우리가 만든 설치 파일 4개. 5단계의 버전 검사와 6단계의 서명이 이 순서를 함께 쓴다(INS-004 BR-16, BR-42).
function Get-ProductFileNames
{
	'purplex-agent.exe', 'purplex-ldap.dll', 'purplex-rpc.dll', 'purplex-rules.dll'
}

# 버전 리소스 읽기는 이 함수만 거친다(INS-004 BR-45). 리소스가 없으면 숫자는 0, 제품 버전은 빈 값이다.
function Get-BinaryVersion
{
	param([Parameter(Mandatory)][string]$Path)
	$info = [Diagnostics.FileVersionInfo]::GetVersionInfo($Path)
	@{
		Numbers        = [int[]]@($info.FileMajorPart, $info.FileMinorPart, $info.FileBuildPart, $info.FilePrivatePart)
		ProductVersion = [string]$info.ProductVersion
	}
}

# INS-004 BR-43·BR-44: .NET SDK는 exe의 제품 버전 뒤에 +<커밋 해시>를 붙이므로 그 모양도 받는다.
function Test-BinaryVersion
{
	param([string]$FileName, $Binary, [string]$Expected)
	$wanted = @($Expected -split '\.' | ForEach-Object { [int]$_ }) + 0
	$actual = @($Binary.Numbers) -join '.'
	$product = [string]$Binary.ProductVersion
	$productMatches = $product -ceq $Expected -or $product -ceq "$Expected.0" -or $product.StartsWith("$Expected+", [StringComparison]::Ordinal)
	if ($actual -ceq ($wanted -join '.') -and $productMatches) { return [pscustomobject]@{ Passed = $true; Message = '' } }
	[pscustomobject]@{ Passed = $false; Message = "버전 검사 실패: ${FileName}의 버전은 $actual/${product}이고 기대 값은 $Expected.0/${Expected}입니다" }
}

# 명시한 파일을 모은 뒤 제품 네이티브 DLL 3개의 CRT 가져오기와 우리 파일 4개의 버전을 검사한다.
function Invoke-PublishCollect
{
	$paths = Get-BuildPaths
	if (Test-Path -LiteralPath $paths.Publish) { Remove-Item -LiteralPath $paths.Publish -Recurse -Force }
	New-Item -ItemType Directory -Path $paths.Publish | Out-Null

	$sources = @(
		(Join-Path $paths.AgentStage 'purplex-agent.exe'),
		(Join-Path $paths.SettingsDir 'appsettings.json'),
		(Join-Path $paths.SettingsDir 'appsettings.Local.json'),
		(Join-Path $paths.SettingsDir 'appsettings.Dev.json'),
		(Join-Path $paths.SettingsDir 'appsettings.Production.json')
	)
	$nativeNames = 'purplex-rules.dll', 'purplex-ldap.dll', 'purplex-rpc.dll'
	$sources += $nativeNames | ForEach-Object { Join-Path $paths.NativeBin $_ }
	$serverSource = Get-DebuggerBinary -Name 'symsrv.dll'
	$sources += $serverSource
	$sources += Get-DebuggerBinary -Name 'dbghelp.dll' -Directory (Split-Path -Parent $serverSource)
	$sources += $paths.Notices
	foreach ($source in $sources)
	{
		if (-not (Test-Path -LiteralPath $source -PathType Leaf))
		{
			Write-Host "설치 파일을 찾을 수 없습니다: $source"
			return 1
		}
		Copy-Item -LiteralPath $source -Destination $paths.Publish
	}

	# 예시 규칙은 패키지의 RuleSamples 목록과 같은 이름만 samples 폴더로 복사한다(BR-48).
	$samplesPublish = Join-Path $paths.Publish 'samples'
	New-Item -ItemType Directory -Path $samplesPublish | Out-Null
	foreach ($name in Get-RuleSampleNames)
	{
		$sample = Join-Path $paths.RuleSamples $name
		if (-not (Test-Path -LiteralPath $sample -PathType Leaf))
		{
			Write-Host "설치 파일을 찾을 수 없습니다: $sample"
			return 1
		}
		Copy-Item -LiteralPath $sample -Destination $samplesPublish
	}

	# 인증서 3개는 패키지의 TlsCerts 목록과 같은 이름만 certs 폴더로 복사한다.
	$certsPublish = Join-Path $paths.Publish 'certs'
	New-Item -ItemType Directory -Path $certsPublish | Out-Null
	foreach ($name in Get-CertFileNames)
	{
		$cert = Join-Path $paths.CertSource $name
		if (-not (Test-Path -LiteralPath $cert -PathType Leaf))
		{
			Write-Host "설치 파일을 찾을 수 없습니다: $cert"
			return 1
		}
		Copy-Item -LiteralPath $cert -Destination $certsPublish
	}

	foreach ($name in $nativeNames)
	{
		$check = Test-StaticCrtImports -FileName $name -Imports (Get-PeImportNames (Join-Path $paths.Publish $name))
		if (-not $check.Passed)
		{
			Write-Host $check.Message
			return 1
		}
	}

	$expected = Get-ProductVersion -Path (Join-Path $paths.RepoRoot 'version.props')
	foreach ($name in Get-ProductFileNames)
	{
		$verdict = Test-BinaryVersion -FileName $name -Binary (Get-BinaryVersion -Path (Join-Path $paths.Publish $name)) -Expected $expected
		if (-not $verdict.Passed)
		{
			Write-Host $verdict.Message
			return 1
		}
	}
	return 0
}

# INS-001 BR-8~BR-12: 이전 MSI 제거 -> WiX 빌드 -> 새 MSI 존재 확인. 이전 MSI가 성공으로 보이는 일을 막는다.
function Invoke-MsiBuild
{
	$paths = Get-BuildPaths
	try
	{
		if (Test-Path -LiteralPath $paths.Msi) { Remove-Item -LiteralPath $paths.Msi -Force }
	}
	catch
	{
		Write-Host (Hide-BuildSecret -Line "이전 MSI를 지울 수 없습니다: $($paths.Msi) ($($_.Exception.Message))" -Secret $script:BuildSecret)
		return 1
	}

	$code = Invoke-Tool -FilePath 'dotnet' -Arguments @('build', $paths.WixProject, '-c', 'Release', '--no-incremental')
	if ($code -ne 0) { return $code }

	if (-not (Test-Path -LiteralPath $paths.Msi -PathType Leaf))
	{
		Write-Host "MSI가 만들어지지 않았습니다: $($paths.Msi)"
		return 1
	}
	return 0
}

# ---- 서명 설정 (INS-004 3.1~3.3절) ----

function New-SigningConfig
{
	param([string]$Mode = 'None', [hashtable]$Values = @{})
	$config = [ordered]@{ Mode = $Mode; Thumbprint = ''; PfxPath = ''; TimestampUrl = ''; SignToolPath = ''; Password = ''; Error = '' }
	foreach ($key in $Values.Keys) { $config[$key] = $Values[$key] }
	[pscustomobject]$config
}

# 상대 경로는 PowerShell의 현재 위치 기준이다(BR-8). Invoke-Tool이 폴더를 옮기므로 먼저 전체 경로로 바꿔 둔다.
function Resolve-FullPath
{
	param([string]$Path)
	$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
}

function Test-TimestampUrl
{
	param([string]$Url)
	$uri = $null
	$Url -match '^https?://' -and [Uri]::TryCreate($Url, [UriKind]::Absolute, [ref]$uri) -and [bool]$uri.Host
}

# BR-5~BR-8: 인수만 보고 서명 설정을 정한다. 파일 존재 확인 말고는 I/O가 없고, 오류 판정 순서는 BR-6 표의 순서다.
function Resolve-SigningConfig
{
	[CmdletBinding(PositionalBinding = $false)]
	param([string]$SignThumbprint, [string]$SignPfx, [string]$TimestampUrl, [string]$SignToolPath)
	function Deny { param([string]$Message) New-SigningConfig -Values @{ Error = "서명 인수 오류: $Message" } }

	if ($SignThumbprint -and $SignPfx) { return Deny '-SignThumbprint와 -SignPfx는 함께 쓸 수 없습니다' }
	if (-not $SignThumbprint -and -not $SignPfx)
	{
		if ($TimestampUrl -or $SignToolPath) { return Deny '인증서가 없습니다 (-SignThumbprint 또는 -SignPfx)' }
		return New-SigningConfig
	}
	if ($SignThumbprint -and $SignThumbprint -cnotmatch '^[0-9a-fA-F]{40}\z') { return Deny "인증서 지문은 16진수 40자여야 합니다 (받은 글자 수 $($SignThumbprint.Length))" }
	$pfx = ''
	if ($SignPfx)
	{
		$pfx = Resolve-FullPath $SignPfx
		if (-not (Test-Path -LiteralPath $pfx -PathType Leaf)) { return Deny "PFX 파일이 없습니다: $pfx" }
	}
	if (-not $TimestampUrl) { return Deny '타임스탬프 주소가 없습니다 (-TimestampUrl)' }
	if (-not (Test-TimestampUrl $TimestampUrl)) { return Deny "타임스탬프 주소는 http:// 또는 https://로 시작하는 절대 주소여야 합니다: $TimestampUrl" }

	$mode = if ($pfx) { 'Pfx' } else { 'Thumbprint' }
	New-SigningConfig -Mode $mode -Values @{ Thumbprint = $SignThumbprint.ToUpperInvariant(); PfxPath = $pfx; TimestampUrl = $TimestampUrl; SignToolPath = $SignToolPath }
}

# BR-12~BR-14: 지정 경로 -> PATH -> 버전 숫자가 가장 높은 Windows Kits의 x64. 지정 경로가 틀리면 다른 곳을 찾지 않는다.
function Find-SignTool
{
	[CmdletBinding(PositionalBinding = $false)]
	param([string]$SignToolPath, [string]$PathSignTool, [string]$KitsBinDir)
	if ($SignToolPath)
	{
		$given = Resolve-FullPath $SignToolPath
		if (Test-Path -LiteralPath $given -PathType Leaf) { return @{ Path = $given; Error = '' } }
		return @{ Path = ''; Error = "signtool을 찾을 수 없습니다: $SignToolPath" }
	}
	if ($PathSignTool) { return @{ Path = $PathSignTool; Error = '' } }
	if ($KitsBinDir -and (Test-Path -LiteralPath $KitsBinDir -PathType Container))
	{
		$versions = @(Get-ChildItem -LiteralPath $KitsBinDir -Directory | Where-Object { $_.Name -cmatch '^10\.0\.[0-9]+\.[0-9]+\z' } | Sort-Object { [version]$_.Name } -Descending)
		foreach ($folder in $versions)
		{
			$candidate = Join-Path $folder.FullName 'x64\signtool.exe'
			if (Test-Path -LiteralPath $candidate -PathType Leaf) { return @{ Path = $candidate; Error = '' } }
		}
	}
	@{ Path = ''; Error = 'signtool을 찾을 수 없습니다 (PATH와 Windows Kits 모두 실패)' }
}

function Find-InstalledSignTool
{
	param([string]$SignToolPath)
	$onPath = Get-Command signtool.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
	$pathTool = if ($onPath) { $onPath.Source } else { '' }
	$kits = if (${env:ProgramFiles(x86)}) { Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin' } else { '' }
	Find-SignTool -SignToolPath $SignToolPath -PathSignTool $pathTool -KitsBinDir $kits
}

# ---- 출시 버전 확인 (INS-004 3.7절) ----

# v<숫자>.<숫자>.<숫자> 모양의 태그만 버전으로 읽고 나머지는 $null이다(BR-30).
function Get-ReleaseTagVersion
{
	param([string]$Name)
	if ($Name -cmatch '^v([0-9]+\.[0-9]+\.[0-9]+)\z') { [version]$Matches[1] }
}

# git 실행은 이 함수만 거친다(BR-33). 읽기만 하며, 실패하면 이유만 담은 예외를 던진다.
function Get-GitReleaseState
{
	param([Parameter(Mandatory)][string]$RepoRoot)
	$git = Get-Command git.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
	if (-not $git) { throw 'git을 찾을 수 없습니다' }
	$query = {
		param([string[]]$GitArguments)
		$ErrorActionPreference = 'Continue'
		$global:LASTEXITCODE = -1
		$output = @(& $git.Source -C $RepoRoot @GitArguments 2>&1)
		if ($LASTEXITCODE -ne 0)
		{
			$reason = @($output | ForEach-Object { "$_".Trim() } | Where-Object { $_ }) | Select-Object -First 1
			if (-not $reason) { $reason = "git 종료 코드 $LASTEXITCODE" }
			throw $reason
		}
		$output | Where-Object { $_ -isnot [Management.Automation.ErrorRecord] } | ForEach-Object { "$_".Trim() }
	}
	$head = & $query @('rev-parse', '--verify', 'HEAD')
	$names = @(& $query @('for-each-ref', '--format=%(refname:strip=2)', 'refs/tags'))
	# ^{commit}은 주석 태그가 겹쳐 있어도 커밋까지 따라간다.
	$tags = @($names | Where-Object { $null -ne (Get-ReleaseTagVersion $_) } | ForEach-Object {
		@{ Name = $_; Commit = (& $query @('rev-parse', '--verify', "refs/tags/$_^{commit}")) }
	})
	@{ Head = $head; Tags = $tags }
}

# BR-30: 같은 버전이 다른 커밋에 있으면 먼저 알리고, 아니면 더 높은 태그가 있는지 본다.
function Test-ReleaseVersion
{
	param([string]$Version, [string]$Head, [AllowEmptyCollection()][object[]]$Tags = @())
	$current = [version]$Version
	$released = @($Tags | Where-Object { $null -ne (Get-ReleaseTagVersion $_.Name) })
	$reused = @($released | Where-Object { (Get-ReleaseTagVersion $_.Name) -eq $current -and $_.Commit -cne $Head })
	if ($reused.Count -gt 0)
	{
		return [pscustomobject]@{ Passed = $false; Message = "출시 버전 확인 실패: ${Version}는 이미 다른 커밋에서 v${Version}로 출시했습니다. version.props를 올리세요" }
	}
	$highest = $released | Sort-Object { Get-ReleaseTagVersion $_.Name } -Descending | Select-Object -First 1
	if ($highest -and (Get-ReleaseTagVersion $highest.Name) -gt $current)
	{
		return [pscustomobject]@{ Passed = $false; Message = "출시 버전 확인 실패: ${Version}가 이미 출시한 $($highest.Name)보다 낮습니다" }
	}
	[pscustomobject]@{ Passed = $true; Message = '' }
}

# 통과면 빈 문자열, 아니면 오류 문구. git을 읽지 못해도 건너뛰지 않는다(BR-32).
function Get-ReleaseVersionError
{
	$repoRoot = (Get-BuildPaths).RepoRoot
	$version = Get-ProductVersion -Path (Join-Path $repoRoot 'version.props')
	try { $state = Get-GitReleaseState -RepoRoot $repoRoot }
	catch { return "출시 버전 확인 실패: git 태그를 읽을 수 없습니다 ($($_.Exception.Message))" }
	(Test-ReleaseVersion -Version $version -Head $state.Head -Tags @($state.Tags)).Message
}

# BR-47: Windows PowerShell 5.1은 이런 값을 한 인수로 넘기지 못해 뒤의 파일 경로까지 비밀번호에 붙는다.
# PowerShell 7과 전달 방식이 달라 직접 이스케이프하지 않고 거부한다.
function Test-PassablePassword
{
	param([string]$Password)
	-not ($Password.Contains('"') -or ($Password -match '[ \t]' -and $Password.EndsWith('\')))
}

# 1단계 전에 하는 준비 전부(BR-5~BR-14, BR-29~BR-32, BR-47). 종료 코드 2는 인수 오류, 1은 그 밖의 실패다.
function Initialize-Signing
{
	[CmdletBinding(PositionalBinding = $false)]
	param([string]$SignThumbprint, [string]$SignPfx, [string]$TimestampUrl, [string]$SignToolPath)
	$script:BuildSecret = ''
	$passwordName = 'PURPLEX_SIGN_PFX_PASSWORD'
	try
	{
		$signing = Resolve-SigningConfig @PSBoundParameters
		if ($signing.Mode -ceq 'Pfx')
		{
			$signing.Password = [string][Environment]::GetEnvironmentVariable($passwordName)
			$script:BuildSecret = $signing.Password
		}
	}
	# BR-11: cmake·dotnet·WiX·git이 물려받아 빌드 기록에 남기지 않도록, 결과와 관계없이 이 프로세스에서 지운다.
	finally { [Environment]::SetEnvironmentVariable($passwordName, $null) }

	if ($signing.Error) { return @{ ExitCode = 2; Error = $signing.Error; Signing = $signing } }
	if ($signing.Mode -ceq 'None') { return @{ ExitCode = 0; Error = ''; Signing = $signing } }
	if (-not (Test-PassablePassword $signing.Password))
	{
		# 더 쓸 곳이 없으니 버린다. 남겨 두면 짧은 비밀번호가 아래 고정 문구의 글자까지 가려 버린다.
		$signing.Password = ''
		$script:BuildSecret = ''
		return @{ ExitCode = 2; Error = '서명 인수 오류: PURPLEX_SIGN_PFX_PASSWORD의 값은 signtool에 넘길 수 없습니다 (큰따옴표가 있거나, 공백이 있으면서 \로 끝남)'; Signing = $signing }
	}

	$found = Find-InstalledSignTool -SignToolPath $signing.SignToolPath
	if ($found.Error) { return @{ ExitCode = 1; Error = $found.Error; Signing = $signing } }
	$signing.SignToolPath = $found.Path

	$releaseError = Get-ReleaseVersionError
	if ($releaseError) { return @{ ExitCode = 1; Error = $releaseError; Signing = $signing } }
	@{ ExitCode = 0; Error = ''; Signing = $signing }
}

# ---- 서명 실행 (INS-004 3.4·3.5절, 4.2절) ----

function Get-SignArguments
{
	param($Signing, [string]$Target)
	$arguments = @('sign', '/fd', 'SHA256', '/tr', $Signing.TimestampUrl, '/td', 'SHA256')
	if ($Signing.Mode -ceq 'Pfx')
	{
		$arguments += '/f', $Signing.PfxPath
		if ($Signing.Password) { $arguments += '/p', $Signing.Password }
	}
	else { $arguments += '/sha1', $Signing.Thumbprint }
	$arguments + $Target
}

function Get-VerifyArguments
{
	param([string]$Target)
	'verify', '/pa', $Target
}

# 파일 하나를 서명하고 바로 확인한다. Failed는 실패한 쪽('sign'·'verify', 성공이면 빈 값)이다.
function Invoke-SignAndVerify
{
	param($Signing, [string]$Target)
	$code = Invoke-Tool -FilePath $Signing.SignToolPath -Arguments (Get-SignArguments -Signing $Signing -Target $Target)
	if ($code -ne 0) { return @{ Failed = 'sign'; Code = $code } }
	$code = Invoke-Tool -FilePath $Signing.SignToolPath -Arguments (Get-VerifyArguments -Target $Target)
	if ($code -ne 0) { return @{ Failed = 'verify'; Code = $code } }
	@{ Failed = ''; Code = 0 }
}

# 6단계. 파일이 하나라도 없으면 일부만 서명하지 않도록 signtool을 부르기 전에 모두 확인한다(BR-17).
function Invoke-CodeSigning
{
	param($Signing)
	$publish = (Get-BuildPaths).Publish
	$targets = @(Get-ProductFileNames | ForEach-Object { Join-Path $publish $_ })
	foreach ($target in $targets)
	{
		if (-not (Test-Path -LiteralPath $target -PathType Leaf))
		{
			Write-Host "서명할 파일을 찾을 수 없습니다: $target"
			return 1
		}
	}
	foreach ($target in $targets)
	{
		$result = Invoke-SignAndVerify -Signing $Signing -Target $target
		if ($result.Failed)
		{
			$what = if ($result.Failed -ceq 'sign') { '코드 서명 실패' } else { '서명 확인 실패' }
			Write-Host "${what}: $(Split-Path -Leaf $target) (종료 코드 $($result.Code))"
			return 1
		}
	}
	return 0
}

# BR-24: 정식 이름의 서명 없는 MSI가 출시물로 오해받지 않게 지운다.
function Remove-UnsignedMsi
{
	param([string]$Path)
	try
	{
		Remove-Item -LiteralPath $Path -Force
		Write-Host "서명하지 못한 MSI를 지웠습니다: $Path"
	}
	catch { Write-Host (Hide-BuildSecret -Line "서명하지 못한 MSI를 지울 수 없습니다: $Path ($($_.Exception.Message))" -Secret $script:BuildSecret) }
}

# 8단계. signtool이 시작조차 못 해 예외가 나도 서명 없는 MSI를 남기지 않는다.
function Invoke-MsiSigning
{
	param($Signing)
	$msi = (Get-BuildPaths).Msi
	try { $result = Invoke-SignAndVerify -Signing $Signing -Target $msi }
	catch
	{
		Remove-UnsignedMsi -Path $msi
		throw
	}
	if (-not $result.Failed) { return 0 }
	$what = if ($result.Failed -ceq 'sign') { 'MSI 서명 실패' } else { 'MSI 서명 확인 실패' }
	Write-Host "${what}: $(Split-Path -Leaf $msi) (종료 코드 $($result.Code))"
	Remove-UnsignedMsi -Path $msi
	return 1
}

# ---- 단계 구성과 실행 ----

# 서명 설정은 GetNewClosure 대신 Argument로 넘긴다. 닫힌 범위에서는 테스트가 다시 정의한 함수가 보이지 않는다.
function Get-BuildSteps
{
	param($Signing = $null)
	$unsigned = $null -eq $Signing -or $Signing.Mode -ceq 'None'
	$reason = '서명 인수 없음'
	@(
		@{ Name = 'purplex-rules 빌드'; Skip = $false; Action = { Invoke-NativeTargetBuild 'purplex-rules' } },
		@{ Name = 'purplex-ldap 빌드'; Skip = $false; Action = { Invoke-NativeTargetBuild 'purplex-ldap' } },
		@{ Name = 'purplex-rpc 빌드'; Skip = $false; Action = { Invoke-NativeTargetBuild 'purplex-rpc' } },
		@{ Name = '에이전트 게시'; Skip = $false; Action = { Invoke-AgentPublish } },
		@{ Name = '설치 파일 모으기'; Skip = $false; Action = { Invoke-PublishCollect } },
		@{ Name = '코드 서명'; Skip = $unsigned; SkipReason = $reason; Argument = $Signing; Action = { param($config) Invoke-CodeSigning -Signing $config } },
		@{ Name = 'MSI 생성'; Skip = $false; Action = { Invoke-MsiBuild } },
		@{ Name = 'MSI 서명'; Skip = $unsigned; SkipReason = $reason; Argument = $Signing; Action = { param($config) Invoke-MsiSigning -Signing $config } }
	)
}

# 단계를 차례로 실행하고 종료 코드(int)를 출력으로 돌려준다. exit를 부르지 않아 테스트가 직접 호출할 수 있다.
function Invoke-BuildSteps
{
	param([Parameter(Mandatory)][object[]]$Steps, [switch]$DryRun)
	$total = $Steps.Count
	for ($i = 0; $i -lt $total; $i++)
	{
		$step = $Steps[$i]
		$label = "[$($i + 1)/$total] $($step.Name)"
		if ($step.Skip)
		{
			Write-Warning "${label}: 건너뜀 ($($step.SkipReason))"
			continue
		}
		Write-Host $label
		if ($DryRun) { continue }

		$code = 1
		try
		{
			$output = @(& $step.Action $step.Argument)
			$ints = @($output | Where-Object { $_ -is [int] })
			if ($ints.Count -gt 0) { $code = $ints[-1] }
		}
		catch { Write-Host (Hide-BuildSecret -Line "오류: $($_.Exception.Message)" -Secret $script:BuildSecret) }

		if ($code -ne 0)
		{
			Write-Host (Hide-BuildSecret -Line "단계 실패: $($step.Name) (종료 코드 $code)" -Secret $script:BuildSecret)
			return 1
		}
	}
	return 0
}

function Invoke-Build
{
	[CmdletBinding(PositionalBinding = $false)]
	param([switch]$DryRun, [string]$SignThumbprint, [string]$SignPfx, [string]$TimestampUrl, [string]$SignToolPath)
	try
	{
		$null = $PSBoundParameters.Remove('DryRun')
		$prepared = Initialize-Signing @PSBoundParameters
		if ($prepared.ExitCode -ne 0)
		{
			Write-Host (Hide-BuildSecret -Line $prepared.Error -Secret $script:BuildSecret)
			return $prepared.ExitCode
		}
		$steps = Get-BuildSteps -Signing $prepared.Signing
		$code = Invoke-BuildSteps -Steps $steps -DryRun:$DryRun
		if ($code -eq 0 -and -not $DryRun)
		{
			$skipped = @($steps | Where-Object { $_.Skip }).Count
			$msiName = Split-Path -Leaf (Get-BuildPaths).Msi
			if ($prepared.Signing.Mode -ceq 'None') { Write-Warning '서명하지 않은 MSI입니다. 테스트 VM에서만 쓰세요' }
			Write-Host "빌드 완료: install/bin/Release/$msiName (건너뛴 단계 ${skipped}개)"
		}
		return $code
	}
	catch
	{
		# 단계 밖의 예외도 PowerShell 기본 출력에 맡기지 않고 가려서 쓴다(INS-004 4.2절).
		Write-Host (Hide-BuildSecret -Line "오류: $($_.Exception.Message)" -Secret $script:BuildSecret)
		return 1
	}
}

if ($MyInvocation.InvocationName -ne '.')
{
	exit (Invoke-Build @PSBoundParameters)
}
