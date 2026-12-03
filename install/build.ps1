# 설치 파일 빌드 스크립트 (AGT-001 BR-39~BR-44, FR-INSTALL-10).
# 실행: powershell -NoProfile -ExecutionPolicy Bypass -File install\build.ps1 [-DryRun]
# 점(.)으로 불러오면 함수만 정의하고 아무것도 실행하지 않는다(tools\tests\Test-InstallBuild.ps1이 그렇게 부른다).
# 서명 인수는 받지 않는다. 6·8단계(코드 서명·MSI 서명)는 Phase 8에서 구현한다(BR-44).
[CmdletBinding()]
param([switch]$DryRun)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

# INS-001 BR-33~BR-35: 제품 버전의 원본은 저장소 최상위 version.props 하나다.
function Get-ProductVersion
{
	param([Parameter(Mandatory)][string]$Path)
	$doc = New-Object Xml.XmlDocument
	try { $doc.Load($Path) } catch { throw "버전 값이 올바르지 않습니다: $Path" }
	$node = $doc.SelectSingleNode('/Project/PropertyGroup/PurplexVersion')
	$value = if ($node) { $node.InnerText } else { '' }
	if ($value -cnotmatch '^[0-9]+\.[0-9]+\.[0-9]+\z') { throw "버전 값이 올바르지 않습니다: $value" }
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

# 외부 명령 하나를 저장소 루트에서 실행하고 종료 코드를 돌려준다. 출력은 호스트로 흘려 종료 코드와 섞이지 않게 한다.
function Invoke-Tool
{
	param([string]$FilePath, [string[]]$Arguments)
	Push-Location (Get-BuildPaths).RepoRoot
	try
	{
		& $FilePath @Arguments | Out-Host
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

# 명시한 파일을 모은 뒤 제품 네이티브 DLL 3개의 CRT 가져오기를 검사한다.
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

	foreach ($name in $nativeNames)
	{
		$check = Test-StaticCrtImports -FileName $name -Imports (Get-PeImportNames (Join-Path $paths.Publish $name))
		if (-not $check.Passed)
		{
			Write-Host $check.Message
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
		Write-Host "이전 MSI를 지울 수 없습니다: $($paths.Msi) ($($_.Exception.Message))"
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

function Get-BuildSteps
{
	@(
		@{ Name = 'purplex-rules 빌드'; Skip = $false; Action = { Invoke-NativeTargetBuild 'purplex-rules' } },
		@{ Name = 'purplex-ldap 빌드'; Skip = $false; Action = { Invoke-NativeTargetBuild 'purplex-ldap' } },
		@{ Name = 'purplex-rpc 빌드'; Skip = $false; Action = { Invoke-NativeTargetBuild 'purplex-rpc' } },
		@{ Name = '에이전트 게시'; Skip = $false; Action = { Invoke-AgentPublish } },
		@{ Name = '설치 파일 모으기'; Skip = $false; Action = { Invoke-PublishCollect } },
		@{ Name = '코드 서명'; Skip = $true; Action = { 0 } },
		@{ Name = 'MSI 생성'; Skip = $false; Action = { Invoke-MsiBuild } },
		@{ Name = 'MSI 서명'; Skip = $true; Action = { 0 } }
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
			Write-Warning "${label}: 건너뜀 (Phase 8에서 구현)"
			continue
		}
		Write-Host $label
		if ($DryRun) { continue }

		$code = 1
		try
		{
			$output = @(& $step.Action)
			$ints = @($output | Where-Object { $_ -is [int] })
			if ($ints.Count -gt 0) { $code = $ints[-1] }
		}
		catch { Write-Host "오류: $($_.Exception.Message)" }

		if ($code -ne 0)
		{
			Write-Host "단계 실패: $($step.Name) (종료 코드 $code)"
			return 1
		}
	}
	return 0
}

function Invoke-Build
{
	param([switch]$DryRun)
	$steps = Get-BuildSteps
	$code = Invoke-BuildSteps -Steps $steps -DryRun:$DryRun
	if ($code -eq 0 -and -not $DryRun)
	{
		$skipped = @($steps | Where-Object { $_.Skip }).Count
		$msiName = Split-Path -Leaf (Get-BuildPaths).Msi
		Write-Host "빌드 완료: install/bin/Release/$msiName (건너뛴 단계 ${skipped}개)"
	}
	return $code
}

if ($MyInvocation.InvocationName -ne '.')
{
	exit (Invoke-Build -DryRun:$DryRun)
}
