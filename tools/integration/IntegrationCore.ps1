# integration test 실행의 판단 부분(HAR-002). 설정 검사, 결과 읽기·합치기, md 만들기, 종료 코드 판정을 합니다.
# 프로세스는 직접 띄우지 않고 받은 실행기(Executor)에 맡깁니다. 그래서 파일 예시와 가짜 실행기로 테스트할 수 있습니다.
# 실제 실행기는 IntegrationProcess.ps1, 입구는 tools/run-integration-tests.ps1 입니다.
Add-Type -AssemblyName System.Web.Extensions

$script:IntegrationPrefix = 'PURPLEX_IT_'
$script:IntegrationSecretPrefix = 'PURPLEX_IT_SECRET_'
$script:IntegrationDefaultConfig = 'tools/integration/integration-tests.local.json'
$script:IntegrationProject = 'Purplex.Agent.Integration.Tests'
$script:IntegrationNoScenario = '(없음)'
$script:IntegrationTextEncoding = New-Object Text.UTF8Encoding $false

# PowerShell 5.1 의 ConvertFrom-Json 은 대소문자만 다른 키를 오류로 내므로, 키를 그대로 주는 serializer 를 씁니다(BR-31 "같은 환경 변수").
function ConvertFrom-JsonText
{
	param([string]$Text)
	$serializer = New-Object System.Web.Script.Serialization.JavaScriptSerializer
	$serializer.MaxJsonLength = [int]::MaxValue
	$serializer.DeserializeObject($Text)
}

# ---- 설정 ----
function Get-IntegrationVariableName
{
	param([string]$Key)
	$script:IntegrationPrefix + $Key.Replace('.', '_').ToUpperInvariant()
}

function Test-SecretKey
{
	param([string]$Key)
	$lower = $Key.ToLowerInvariant()
	@('password', 'passwd', 'secret', 'token', 'apikey', 'credential', 'privatekey' | Where-Object { $lower.Contains($_) }).Count -gt 0
}

# 값은 어떤 오류 문구에도 넣지 않습니다(BR-32).
function Get-ValuesProblem
{
	param([Collections.IDictionary]$Values)
	$seen = @{}
	foreach ($key in $Values.Keys)
	{
		$value = $Values[$key]
		if ($key -cnotmatch '^[a-z][a-zA-Z0-9]*(\.[a-z][a-zA-Z0-9]*)*$') { return "설정 파일 오류: 키 형식이 올바르지 않습니다: $key" }
		if (Test-SecretKey $key) { return "비밀 값을 설정 파일에 둘 수 없습니다: $key" }
		if ($value -isnot [string]) { return "설정 파일 오류: 값은 문자열이어야 합니다: $key" }
		if ($value -match '://[^/\s@]+@') { return "값에 사용자 정보를 넣을 수 없습니다: $key" }
		$variable = Get-IntegrationVariableName $key
		if ($seen.ContainsKey($variable)) { return "설정 파일 오류: 같은 환경 변수가 됩니다: $($seen[$variable]), $key" }
		$seen[$variable] = $key
	}
	$null
}

function Get-ConfigProblem
{
	param([Collections.IDictionary]$Data)
	$version = $Data['schemaVersion']
	if ($version -isnot [int] -or $version -ne 1) { return '설정 파일 오류: schemaVersion은 1이어야 합니다' }
	$timeout = $Data['timeoutSeconds']
	if ($timeout -isnot [int] -or $timeout -lt 1 -or $timeout -gt 7200) { return '설정 파일 오류: timeoutSeconds는 1~7200의 정수여야 합니다' }
	if ($Data['values'] -isnot [Collections.IDictionary]) { return '설정 파일 오류: values가 없습니다' }
	foreach ($name in $Data.Keys)
	{
		if ($name -cnotin 'schemaVersion', 'timeoutSeconds', 'values') { return "설정 파일 오류: 모르는 항목입니다: $name" }
	}
	Get-ValuesProblem $Data['values']
}

function Read-IntegrationConfig
{
	param([string]$Path)
	if (-not (Test-Path -LiteralPath $Path -PathType Leaf))
	{
		return @{ Ok = $false; Error = "설정 파일이 없습니다: $Path (tools/integration/integration-tests.example.json을 복사해 만드세요)" }
	}
	$data = $null
	try { $data = ConvertFrom-JsonText ([IO.File]::ReadAllText($Path, $script:IntegrationTextEncoding)) } catch { $data = $null }
	if ($data -isnot [Collections.IDictionary]) { return @{ Ok = $false; Error = "설정 파일을 읽을 수 없습니다: $Path" } }
	$problem = Get-ConfigProblem $data
	if ($problem) { return @{ Ok = $false; Error = $problem } }
	@{ Ok = $true; Error = $null; TimeoutSeconds = $data['timeoutSeconds']; Values = $data['values'] }
}

# 시험 조건이 설정 파일 밖에서 몰래 바뀌지 않게 부모에 남은 값은 지웁니다. 비밀 값만 남깁니다(BR-34).
function Get-IntegrationEnvironment
{
	param([hashtable]$Config, [hashtable]$ParentEnvironment)
	$set = @{}
	foreach ($key in $Config.Values.Keys)
	{
		if ($Config.Values[$key]) { $set[(Get-IntegrationVariableName $key)] = $Config.Values[$key] }
	}
	$remove = @($ParentEnvironment.Keys | Where-Object {
			$_.StartsWith($script:IntegrationPrefix, [StringComparison]::OrdinalIgnoreCase) -and
			-not $_.StartsWith($script:IntegrationSecretPrefix, [StringComparison]::OrdinalIgnoreCase) -and -not $set.ContainsKey($_)
		})
	@{ Set = $set; Remove = $remove }
}

function Get-SecretValues
{
	param([hashtable]$ParentEnvironment)
	@($ParentEnvironment.Keys | Where-Object { $_.StartsWith($script:IntegrationSecretPrefix, [StringComparison]::OrdinalIgnoreCase) -and $ParentEnvironment[$_] } | ForEach-Object { $ParentEnvironment[$_] })
}

# ---- 판정 ----
function Get-RunVerdict
{
	param([int]$Pass, [int]$Fail, [int]$Skip, [bool]$FailOnSkip)
	if ($Fail -gt 0 -or ($FailOnSkip -and $Skip -gt 0)) { return @{ ExitCode = 1; Verdict = 'FAIL' } }
	if ($Pass -eq 0) { return @{ ExitCode = 3; Verdict = 'NO-RUN' } }
	@{ ExitCode = 0; Verdict = 'PASS' }
}

function Get-CaseCount
{
	param([object[]]$Cases, [string]$Result)
	@($Cases | Where-Object { $_.Result -ceq $Result }).Count
}

function Get-CasesVerdict
{
	param([object[]]$Cases, [bool]$FailOnSkip)
	Get-RunVerdict -Pass (Get-CaseCount $Cases '성공') -Fail (Get-CaseCount $Cases '실패') -Skip (Get-CaseCount $Cases '건너뜀') -FailOnSkip $FailOnSkip
}

# 표시가 문장 중간에 있으면 실패입니다. 연결 실패가 건너뜀으로 가려지면 안 됩니다(BR-39).
function Resolve-CaseOutcome
{
	param([hashtable]$Case)
	$first = ("$($Case.Message)" -split "`r?`n")[0]
	if ($Case.Result -cne '성공' -and $first -match '^(?:[\w.+`]+ : )?\[integration-skip\] (.*)$')
	{
		$Case.Result = '건너뜀'
		$Case.Message = $Matches[1]
	}
	$Case
}

# ---- 결과 읽기 ----
function New-DotnetTestArguments
{
	param([string]$ResultsDirectory, [string]$Scenario)
	$project = "purplex-agent/tests/$script:IntegrationProject/$script:IntegrationProject.csproj"
	$arguments = @('test', $project, '-c', 'Release', '-p:PurplexRunTierTests=true', '--nologo', '--logger', 'trx;LogFileName=csharp.trx', '--results-directory', $ResultsDirectory)
	if ($Scenario) { $arguments += @('--filter', "Scenario=$Scenario") }
	$arguments
}

function ConvertTo-CaseResult
{
	param([string]$Outcome)
	switch -CaseSensitive ($Outcome)
	{
		'Passed' { return '성공' }
		'NotExecuted' { return '건너뜀' }
		# Failed 와 모르는 값: 알 수 없는 결과를 성공으로 보고하지 않습니다(BR-41).
		default { return '실패' }
	}
}

function Read-TrxCases
{
	param([string]$Path)
	$document = New-Object Xml.XmlDocument
	$document.Load($Path)
	foreach ($node in $document.SelectNodes("//*[local-name()='UnitTestResult']"))
	{
		$message = $node.SelectSingleNode("*[local-name()='Output']/*[local-name()='ErrorInfo']/*[local-name()='Message']")
		$duration = $node.GetAttribute('duration')
		@{
			Result     = ConvertTo-CaseResult $node.GetAttribute('outcome')
			ScenarioId = $script:IntegrationNoScenario
			TestName   = $node.GetAttribute('testName')
			Target     = 'csharp'
			Seconds    = $(if ($duration) { [TimeSpan]::Parse($duration, [Globalization.CultureInfo]::InvariantCulture).TotalSeconds } else { 0.0 })
			Message    = $(if ($message) { $message.InnerText } else { '' })
		}
	}
}

function ConvertFrom-ReportLine
{
	param([string]$Line)
	try { $data = ConvertFrom-JsonText $Line } catch { return $null }
	if ($data -isnot [Collections.IDictionary]) { return $null }
	$elapsed = $data['elapsedMs']
	if ($data['name'] -isnot [string] -or $data['message'] -isnot [string]) { return $null }
	if (($elapsed -isnot [int] -and $elapsed -isnot [long]) -or $elapsed -lt 0) { return $null }
	$result = switch -CaseSensitive ("$($data['status'])") { 'pass' { '성공' } 'fail' { '실패' } 'skip' { '건너뜀' } }
	if (-not $result) { return $null }
	@{ Result = $result; ScenarioId = $script:IntegrationNoScenario; TestName = $data['name']; Target = 'native'; Seconds = $elapsed / 1000.0; Message = $data['message'] }
}

function Read-NativeReport
{
	param([string]$Path)
	if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return @{ State = 'missing'; BadLine = 0; Cases = @() } }
	$text = [IO.File]::ReadAllText($Path, $script:IntegrationTextEncoding).TrimEnd("`r", "`n")
	if (-not $text) { return @{ State = 'empty'; BadLine = 0; Cases = @() } }
	$cases = New-Object Collections.ArrayList
	$lines = @($text -split "`r?`n")
	for ($i = 0; $i -lt $lines.Count; $i++)
	{
		$case = ConvertFrom-ReportLine $lines[$i]
		if ($null -eq $case) { return @{ State = 'badline'; BadLine = $i + 1; Cases = $cases.ToArray() } }
		[void]$cases.Add($case)
	}
	@{ State = 'ok'; BadLine = 0; Cases = $cases.ToArray() }
}

# ---- 시나리오 ID 잇기 ----
function Add-CsharpScenarioIds
{
	param([hashtable]$Map, [string[]]$Lines)
	# 중첩 클래스가 끝나면 바깥 클래스로 돌아와야 합니다. 문자열 안의 중괄호에 흔들리지 않도록 괄호 대신 들여쓰기로 판단합니다.
	$classes = New-Object Collections.ArrayList
	$pending = New-Object Collections.ArrayList
	foreach ($line in $Lines)
	{
		foreach ($match in [regex]::Matches($line, 'Trait\s*\(\s*"Scenario"\s*,\s*"([^"]+)"\s*\)')) { [void]$pending.Add($match.Groups[1].Value) }
		$code = ($line -replace '\[[^\]]*\]', '') -replace '//.*$', ''
		$indent = $line.Length - $line.TrimStart().Length
		if ($code -match '\b(?:class|record|struct)\s+(\w+)')
		{
			$name = $Matches[1]
			Remove-EndedCsharpClasses $classes $indent
			[void]$classes.Add(@{ Indent = $indent; Name = $name })
			$pending.Clear()
			continue
		}
		if ($pending.Count -gt 0 -and $code -match '\b(\w+)\s*(?:<[^>]*>)?\s*\(')
		{
			$method = $Matches[1]
			Remove-EndedCsharpClasses $classes $indent
			$class = if ($classes.Count -gt 0) { $classes[$classes.Count - 1].Name } else { '' }
			$Map["$class.$method"] = $pending.ToArray()
			$pending.Clear()
		}
	}
}

function Remove-EndedCsharpClasses
{
	param([Collections.ArrayList]$Classes, [int]$Indent)
	while ($Classes.Count -gt 0 -and $Classes[$Classes.Count - 1].Indent -ge $Indent) { $Classes.RemoveAt($Classes.Count - 1) }
}

function Add-NativeScenarioIds
{
	param([hashtable]$Map, [string[]]$Lines)
	$pending = New-Object Collections.ArrayList
	foreach ($line in $Lines)
	{
		if ($line -match '^\s*//\s*Scenario:\s*(\S+)') { [void]$pending.Add($Matches[1]); continue }
		if ($pending.Count -gt 0 -and $line -match '^\s*PURPLEX_(?:TEST|SKIP)\((\w+)\)') { $Map[$Matches[1]] = $pending.ToArray() }
		$pending.Clear()
	}
}

# TRX 는 일반 Trait 을 담는다고 보장하지 않으므로 소스의 표시를 읽습니다(BR-42).
function Get-ScenarioIdMap
{
	param([string[]]$SourceRoot)
	$map = @{}
	foreach ($dir in $SourceRoot)
	{
		if (-not (Test-Path -LiteralPath $dir -PathType Container)) { continue }
		foreach ($file in (Get-ChildItem -LiteralPath $dir -Recurse -File))
		{
			if ($file.FullName -match '[\\/](bin|obj)[\\/]') { continue }
			if ($file.Extension -eq '.cs') { Add-CsharpScenarioIds $map ([IO.File]::ReadAllLines($file.FullName)) }
			elseif ($file.Extension -in '.cpp', '.h') { Add-NativeScenarioIds $map ([IO.File]::ReadAllLines($file.FullName)) }
		}
	}
	$map
}

function Get-CaseScenarioId
{
	param([string]$TestName, [hashtable]$Map)
	$pieces = @(($TestName -split '\(')[0].Trim() -split '\.')
	$key = if ($pieces.Count -ge 2) { ($pieces[-2] -replace '^.*\+', '') + '.' + $pieces[-1] } else { $pieces[0] }
	if (-not $Map.ContainsKey($key)) { return $script:IntegrationNoScenario }
	[string[]]$ids = @($Map[$key] | Select-Object -Unique)
	[array]::Sort($ids, [StringComparer]::Ordinal)
	$ids -join ', '
}

# ---- 대상 결과 합치기 ----
function New-TargetFailureCase
{
	param([string]$Target, [string]$Name, [string]$Message)
	@{ Result = '실패'; ScenarioId = $script:IntegrationNoScenario; TestName = $Name; Target = $Target; Seconds = 0.0; Message = $Message }
}

# 프로세스가 죽어도 조용히 성공으로 보이지 않게 대상 전체 실패 줄을 더합니다(BR-44). 대상을 믿을 수 없으면 Error 를 돌려줍니다(BR-27).
function Merge-TargetCases
{
	param([string]$Target, [string]$Name, [int]$ExitCode, [string]$ReportPath, [hashtable]$SourceMap)
	$failure = $null
	if ($Target -eq 'csharp')
	{
		if (-not (Test-Path -LiteralPath $ReportPath -PathType Leaf))
		{
			if ($ExitCode -eq 0) { return @{ Cases = @(); Error = $null } }
			return @{ Cases = @(); Error = "dotnet test가 종료 코드 $ExitCode(으)로 끝났고 TRX가 없습니다. 빌드 실패일 수 있습니다" }
		}
		try { $raw = @(Read-TrxCases $ReportPath) }
		catch { return @{ Cases = @(); Error = "TRX를 읽을 수 없습니다: $ReportPath" } }
	}
	else
	{
		$report = Read-NativeReport $ReportPath
		$raw = @($report.Cases)
		if ($report.State -eq 'badline') { $failure = "케이스 결과 줄을 읽을 수 없습니다: $($report.BadLine)" }
		elseif ($ExitCode -eq 0 -and $report.State -ne 'ok') { $failure = '케이스 결과 파일이 없습니다' }
	}
	if (-not $failure -and $ExitCode -ne 0 -and (Get-CaseCount $raw '실패') -eq 0) { $failure = "실행 프로그램이 케이스 결과 없이 끝났습니다 (종료 코드 $ExitCode)" }
	$cases = @(foreach ($case in $raw)
		{
			$case.ScenarioId = Get-CaseScenarioId -TestName $case.TestName -Map $SourceMap
			Resolve-CaseOutcome $case
		})
	if ($failure) { $cases += New-TargetFailureCase $Target $Name $failure }
	@{ Cases = $cases; Error = $null }
}

# ---- 결과 파일 ----
function ConvertTo-MessageCell
{
	param([string]$Message, [string[]]$SecretValues = @())
	$text = $Message.Trim()
	foreach ($secret in @($SecretValues | Where-Object { $_ } | Sort-Object Length -Descending)) { $text = $text.Replace($secret, '***') }
	if ($text.Length -gt 500) { $text = $text.Substring(0, 500) + ' … (잘림)' }
	$text.Replace('|', '\|') -replace "`r?`n", '<br>'
}

function ConvertTo-SecondsText
{
	param([double]$Seconds)
	$Seconds.ToString('0.00', [Globalization.CultureInfo]::InvariantCulture)
}

# 서수 정렬은 Sort-Object 가 아니라 StringComparer 로 합니다. Sort-Object 는 문화권을 따릅니다(BR-48).
function Get-SortedCases
{
	param([object[]]$Cases)
	$rank = @{ '실패' = 0; '건너뜀' = 1; '성공' = 2 }
	$sorted = New-Object 'System.Collections.Generic.SortedDictionary[string,object]' ([StringComparer]::Ordinal)
	for ($i = 0; $i -lt $Cases.Count; $i++)
	{
		$case = $Cases[$i]
		$sorted["$($rank[$case.Result])`0$($case.ScenarioId)`0$($case.TestName)`0$i"] = $case
	}
	$sorted.Values
}

function New-ReportTable
{
	param([object[]]$Cases, [string[]]$SecretValues)
	if ($Cases.Count -eq 0) { return '실행한 케이스가 없습니다.' }
	'| 결과 | 시나리오 ID | 테스트 | 대상 | 시간(초) | 메시지 |'
	'| --- | --- | --- | --- | --- | --- |'
	foreach ($case in @(Get-SortedCases $Cases))
	{
		$name = ConvertTo-MessageCell -Message $case.TestName -SecretValues $SecretValues
		$message = ConvertTo-MessageCell -Message "$($case.Message)" -SecretValues $SecretValues
		"| $($case.Result) | $($case.ScenarioId) | $name | $($case.Target) | $(ConvertTo-SecondsText $case.Seconds) | $message |"
	}
}

function New-ReportMarkdown
{
	param([hashtable]$Report)
	$cases = @($Report.Cases)
	$secrets = @($Report.SecretValues)
	$verdict = if ($Report.Error) { 'ERROR' } else { (Get-CasesVerdict $cases ([bool]$Report.FailOnSkip)).Verdict }
	$noScenario = @($cases | Where-Object { $_.ScenarioId -ceq $script:IntegrationNoScenario }).Count
	$lines = @('# Integration test 결과', '', "- 판정: $verdict")
	if ($Report.Error) { $lines += "- 오류: $(ConvertTo-MessageCell -Message $Report.Error -SecretValues $secrets)" }
	$lines += @(
		"- 합계: 전체 $($cases.Count)건, 성공 $(Get-CaseCount $cases '성공')건, 실패 $(Get-CaseCount $cases '실패')건, 건너뜀 $(Get-CaseCount $cases '건너뜀')건"
		"- 걸린 시간: $(ConvertTo-SecondsText $Report.ElapsedSeconds)초"
		"- 시작 시각: $($Report.StartedAt)"
		"- 명령: $($Report.Command)"
		"- 설정 파일: $($Report.ConfigPath)"
		"- 커밋: $($Report.Commit)"
		"- 시나리오 없는 케이스: $($noScenario)건"
		"- 원본 결과: $($Report.RawResultsPath)"
		''
		'## 케이스'
		''
	)
	$lines += @(New-ReportTable $cases $secrets)
	($lines -join "`n") + "`n"
}

# ---- 실행 흐름 ----
function Get-RunOptionsProblem
{
	param([hashtable]$Options)
	if ($Options.Target -notin 'all', 'csharp', 'native') { return "-Target 값이 올바르지 않습니다: $($Options.Target) (all, csharp, native 중 하나)" }
	if (-not $Options.Scenario) { return $null }
	if ($Options.Target -ne 'csharp') { return '-Scenario는 -Target csharp와 함께 씁니다' }
	if ($Options.Scenario -cnotmatch '^[A-Z]{2,6}-\d{3}/S-\d{2,3}$') { return "-Scenario 형식이 올바르지 않습니다: $($Options.Scenario)" }
	$null
}

function Resolve-RunPath
{
	param([string]$Root, [string]$Path)
	if ([IO.Path]::IsPathRooted($Path)) { return [IO.Path]::GetFullPath($Path) }
	[IO.Path]::GetFullPath((Join-Path $Root $Path))
}

function Get-RawResultsText
{
	param([string]$ReportText)
	if ($ReportText -match '^(.*)\.md$') { return $Matches[1] }
	"$ReportText.raw"
}

function Get-RunCommandText
{
	param([hashtable]$Options)
	$text = "tools\run-integration-tests.ps1 -Target $($Options.Target)"
	if ($Options.Scenario) { $text += " -Scenario $($Options.Scenario)" }
	if ($Options.FailOnSkip) { $text += ' -FailOnSkip' }
	$text
}

function Clear-OldResult
{
	param([string]$Path)
	if (Test-Path -LiteralPath $Path -PathType Leaf) { Remove-Item -LiteralPath $Path -Force }
}

# 실행기를 부르고, 사람이 원인을 찾을 수 있게 출력을 원본 결과 폴더에 남깁니다.
function Invoke-RunStep
{
	param([hashtable]$Run, [hashtable]$Step)
	$request = @{ Kind = $Step.Kind; FilePath = $Step.FilePath; Arguments = @($Step.Arguments); Environment = $Step.Environment; TimeoutSeconds = $Run.TimeoutSeconds; WorkingDirectory = $Run.Root }
	$result = & $Run.Executor $request
	[string[]]$lines = @($result.Output)
	if ($lines.Count -gt 0) { [IO.File]::AppendAllLines((Join-Path $Run.RawPath "$($Step.Kind).log"), $lines, $script:IntegrationTextEncoding) }
	$result
}

function Invoke-CsharpTarget
{
	param([hashtable]$Run)
	$trx = Join-Path $Run.RawPath 'csharp.trx'
	Clear-OldResult $trx
	$result = Invoke-RunStep $Run @{ Kind = 'dotnet-test'; FilePath = 'dotnet'; Arguments = (New-DotnetTestArguments -ResultsDirectory $Run.RawPath -Scenario $Run.Scenario); Environment = $Run.Environment }
	if ($result.TimedOut)
	{
		[void]$Run.Cases.Add((New-TargetFailureCase 'csharp' $script:IntegrationProject "시간 초과 ($($Run.TimeoutSeconds)초)"))
		return
	}
	$merged = Merge-TargetCases -Target 'csharp' -Name $script:IntegrationProject -ExitCode $result.ExitCode -ReportPath $trx -SourceMap $Run.SourceMap
	$Run.Error = $merged.Error
	[void]$Run.Cases.AddRange(@($merged.Cases))
}

function Test-StepFailed { param($Result) $Result.TimedOut -or $Result.ExitCode -ne 0 }

function Invoke-NativeEntry
{
	param([hashtable]$Run, [string]$Name)
	$ctest = $Run.CTestPath
	$build = Invoke-RunStep $Run @{ Kind = 'cmake-build'; FilePath = $Run.CmakePath; Arguments = @('--build', '--preset', 'release', '--target', $Name); Environment = $Run.Environment }
	if (Test-StepFailed $build) { $Run.Error = "네이티브 빌드가 실패했습니다: $Name"; return }
	$report = Join-Path $Run.RawPath "$Name.jsonl"
	Clear-OldResult $report
	$set = $Run.Environment.Set.Clone()
	$set['PURPLEX_TEST_REPORT'] = $report
	$result = Invoke-RunStep $Run @{ Kind = 'ctest-run'; FilePath = $ctest; Arguments = @('--preset', 'integration', '-R', "^$([regex]::Escape($Name))`$"); Environment = @{ Set = $set; Remove = $Run.Environment.Remove } }
	if ($result.TimedOut)
	{
		[void]$Run.Cases.Add((New-TargetFailureCase 'native' $Name "시간 초과 ($($Run.TimeoutSeconds)초)"))
		return
	}
	$merged = Merge-TargetCases -Target 'native' -Name $Name -ExitCode $result.ExitCode -ReportPath $report -SourceMap $Run.SourceMap
	[void]$Run.Cases.AddRange(@($merged.Cases))
}

function Invoke-NativeTargets
{
	param([hashtable]$Run)
	if (-not $Run.CmakePath) { $Run.Error = 'cmake를 찾지 못했습니다'; return }
	$Run.CTestPath = [IO.Path]::Combine([IO.Path]::GetDirectoryName($Run.CmakePath), 'ctest.exe')
	$configure = Invoke-RunStep $Run @{ Kind = 'cmake-configure'; FilePath = $Run.CmakePath; Arguments = @('--preset', 'msvc-x64'); Environment = $Run.Environment }
	if (Test-StepFailed $configure) { $Run.Error = '네이티브 구성이 실패했습니다'; return }
	$list = Invoke-RunStep $Run @{ Kind = 'ctest-list'; FilePath = $Run.CTestPath; Arguments = @('--preset', 'integration', '-N'); Environment = $Run.Environment }
	if (Test-StepFailed $list) { $Run.Error = 'ctest 항목을 읽지 못했습니다'; return }
	$names = @($list.Output | ForEach-Object { if ($_ -match '^\s*Test\s+#\d+:\s+(\S+)') { $Matches[1] } })
	foreach ($name in $names)
	{
		Invoke-NativeEntry $Run $name
		if ($Run.Error) { return }
	}
}

function Get-SourceRoots
{
	param([string]$Root)
	@("purplex-agent/tests/$script:IntegrationProject") + @('rules', 'hostkit', 'ldap', 'rpc' | ForEach-Object { "purplex-$_/tests/integration" }) | ForEach-Object { Join-Path $Root $_ }
}

function Write-ReportFile
{
	param([string]$Path, [string]$Text)
	New-Item -ItemType Directory -Force (Split-Path -Parent $Path) -ErrorAction Stop | Out-Null
	[IO.File]::WriteAllText($Path, $Text, $script:IntegrationTextEncoding)
}

# Options: Root, Target, Scenario, Config, Report, FailOnSkip, Now, Executor, ParentEnvironment, Commit, CmakePath
function Invoke-IntegrationRun
{
	param([hashtable]$Options)
	$problem = Get-RunOptionsProblem $Options
	if ($problem) { return @{ ExitCode = 2; Output = @($problem); Cases = @(); ReportPath = $null } }
	$configText = if ($Options.Config) { $Options.Config } else { $script:IntegrationDefaultConfig }
	$config = Read-IntegrationConfig (Resolve-RunPath $Options.Root $configText)
	if (-not $config.Ok) { return @{ ExitCode = 2; Output = @($config.Error); Cases = @(); ReportPath = $null } }
	$reportText = if ($Options.Report) { $Options.Report } else { "artifacts/integration/integration-$($Options.Now.ToString('yyyyMMdd-HHmmss')).md" }
	$reportPath = Resolve-RunPath $Options.Root $reportText
	$rawText = Get-RawResultsText $reportText
	$run = @{
		Root = $Options.Root; Scenario = $Options.Scenario; TimeoutSeconds = $config.TimeoutSeconds; Executor = $Options.Executor; CmakePath = $Options.CmakePath
		Environment = (Get-IntegrationEnvironment -Config $config -ParentEnvironment $Options.ParentEnvironment)
		RawPath = (Resolve-RunPath $Options.Root $rawText); SourceMap = (Get-ScenarioIdMap -SourceRoot @(Get-SourceRoots $Options.Root))
		Cases = (New-Object Collections.ArrayList); Error = $null
	}
	$clock = [Diagnostics.Stopwatch]::StartNew()
	try { New-Item -ItemType Directory -Force $run.RawPath -ErrorAction Stop | Out-Null }
	catch { return @{ ExitCode = 2; Output = @("결과 파일을 쓸 수 없습니다: $reportText"); Cases = @(); ReportPath = $reportPath } }
	if ($Options.Target -in 'all', 'csharp') { Invoke-CsharpTarget $run }
	if (-not $run.Error -and $Options.Target -in 'all', 'native') { Invoke-NativeTargets $run }
	$cases = $run.Cases.ToArray()
	$failOnSkip = [bool]$Options.FailOnSkip
	$verdict = if ($run.Error) { @{ ExitCode = 2; Verdict = 'ERROR' } } else { Get-CasesVerdict $cases $failOnSkip }
	$markdown = New-ReportMarkdown @{
		Cases = $cases; FailOnSkip = $failOnSkip; ElapsedSeconds = $clock.Elapsed.TotalSeconds; Command = (Get-RunCommandText $Options); ConfigPath = $configText
		StartedAt = $Options.Now.ToString('yyyy-MM-dd HH:mm:ss zzz', [Globalization.CultureInfo]::InvariantCulture); Commit = $Options.Commit
		RawResultsPath = "$rawText/"; Error = $run.Error; SecretValues = (Get-SecretValues $Options.ParentEnvironment)
	}
	try { Write-ReportFile $reportPath $markdown }
	catch { return @{ ExitCode = 2; Output = @("결과 파일을 쓸 수 없습니다: $reportText"); Cases = $cases; ReportPath = $reportPath } }
	$output = @("판정: $($verdict.Verdict)")
	if ($run.Error) { $output += "오류: $($run.Error)" }
	@{ ExitCode = $verdict.ExitCode; Output = ($output + "결과 파일: $reportText"); Cases = $cases; ReportPath = $reportPath }
}
