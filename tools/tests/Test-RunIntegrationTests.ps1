# run-integration-tests(HAR-002) 테스트. 순수 함수는 tools/integration/IntegrationCore.ps1을 읽어 직접 부르고,
# 프로세스 실행은 가짜 실행기(Executor)로 바꿉니다. 실제 dotnet·cmake·외부 시스템은 쓰지 않습니다. 실행:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-RunIntegrationTests.ps1
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$runner = Join-Path $repo 'tools/run-integration-tests.ps1'
$utf8 = New-Object Text.UTF8Encoding $false

$script:Failed = 0
$script:Passed = 0
$script:Roots = @()

function Assert-True
{
	param([bool]$Condition, [string]$Name, [string]$Detail = '')
	if ($Condition) { $script:Passed++; return }
	$script:Failed++
	Write-Host "  FAIL: $Name $Detail" -ForegroundColor Red
}

# 본문에서 예외(없는 함수·없는 파일)가 나면 그 시나리오만 실패로 셉니다.
function Test-Case
{
	param([string]$Name, [scriptblock]$Body)
	try { & $Body }
	catch
	{
		$script:Failed++
		Write-Host "  FAIL: $Name 예외: $($_.Exception.Message)" -ForegroundColor Red
	}
}

try { . (Join-Path $repo 'tools/integration/IntegrationCore.ps1') }
catch { Write-Host "  참고: IntegrationCore.ps1을 읽지 못했습니다: $($_.Exception.Message)" -ForegroundColor Yellow }

# ---- 도우미 ----
function Write-Text { param([string]$Path, [string]$Text) New-Item -ItemType Directory -Force (Split-Path -Parent $Path) | Out-Null; [IO.File]::WriteAllText($Path, $Text, $utf8) }

function New-Root
{
	param([string]$ConfigJson)
	$root = Join-Path ([IO.Path]::GetTempPath()) ('it-run-' + [guid]::NewGuid().ToString('N'))
	New-Item -ItemType Directory -Force $root | Out-Null
	$script:Roots += $root
	if ($ConfigJson) { Write-Text (Join-Path $root 'tools/integration/integration-tests.local.json') $ConfigJson }
	$root
}

function Config-Json
{
	param([string]$Values = '', [int]$Timeout = 600)
	"{`"schemaVersion`":1,`"timeoutSeconds`":$Timeout,`"values`":{$Values}}"
}
$validConfig = Config-Json '"collector.url":"https://collector.test"'

function Get-Mds { param([string]$Root) $dir = Join-Path $Root 'artifacts'; if (Test-Path -LiteralPath $dir) { @(Get-ChildItem -LiteralPath $dir -Recurse -File -Filter '*.md') } else { @() } }

function Write-Trx
{
	param([string]$Path, [object[]]$Cases)
	$text = '<?xml version="1.0" encoding="utf-8"?><TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>'
	foreach ($c in $Cases)
	{
		$duration = if ($c.Duration) { $c.Duration } else { '00:00:00.1000000' }
		$message = if ($c.Message) { '<Output><ErrorInfo><Message>' + [Security.SecurityElement]::Escape($c.Message) + '</Message></ErrorInfo></Output>' } else { '' }
		$text += "<UnitTestResult testName=`"$($c.Name)`" outcome=`"$($c.Outcome)`" duration=`"$duration`">$message</UnitTestResult>"
	}
	Write-Text $Path ($text + '</Results></TestRun>')
}

function Get-ResultsDirectory { param($Request) $a = @($Request.Arguments); [string]$a[[array]::IndexOf($a, '--results-directory') + 1] }

# 가짜 실행기: 요청 종류(Kind)별 처리기를 받고 모든 요청을 Log에 모읍니다. 처리기가 없는 종류는 성공(종료 코드 0)입니다.
function New-Executor
{
	param([hashtable]$Handlers)
	$log = New-Object System.Collections.ArrayList
	$h = $Handlers
	$block = {
		param($request)
		[void]$log.Add($request)
		if ($h.ContainsKey($request.Kind)) { return (& $h[$request.Kind] $request) }
		@{ ExitCode = 0; TimedOut = $false; Output = @() }
	}.GetNewClosure()
	@{ Executor = $block; Log = $log }
}

function Get-Kinds { param($Fake) @($Fake.Log | ForEach-Object { $_.Kind }) }
$okResult = @{ ExitCode = 0; TimedOut = $false; Output = @() }
$ctestOne = @{ ExitCode = 0; TimedOut = $false; Output = @('Test project x', '  Test #1: purplex-hostkit-integration-tests', '', 'Total Tests: 1') }
$ctestNone = @{ ExitCode = 0; TimedOut = $false; Output = @('Test project x', '', 'Total Tests: 0') }

function Invoke-Run
{
	param([string]$Root, $Fake, [hashtable]$Extra = @{})
	$options = @{ Root = $Root; Target = 'all'; Scenario = $null; Config = $null; Report = $null; FailOnSkip = $false; Now = [datetime]'2026-11-05 14:03:21'; ParentEnvironment = @{}; Commit = '알 수 없음'; CmakePath = 'cmake'; Executor = $Fake.Executor }
	foreach ($k in $Extra.Keys) { $options[$k] = $Extra[$k] }
	Invoke-IntegrationRun $options
}

function Invoke-Script
{
	param([string]$Root, [string]$ArgumentText)
	$info = New-Object Diagnostics.ProcessStartInfo
	$info.FileName = 'powershell.exe'
	$info.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$runner`" -Root `"$Root`" $ArgumentText"
	$info.UseShellExecute = $false
	$info.RedirectStandardOutput = $true
	$info.RedirectStandardError = $true
	$info.StandardOutputEncoding = [Text.Encoding]::UTF8
	$info.StandardErrorEncoding = [Text.Encoding]::UTF8
	$process = [Diagnostics.Process]::Start($info)
	$out = $process.StandardOutput.ReadToEnd() + $process.StandardError.ReadToEnd()
	$process.WaitForExit()
	@{ ExitCode = $process.ExitCode; Text = $out }
}

function Has-Pair { param([string[]]$Items, [string]$First, [string]$Second) $i = [array]::IndexOf($Items, $First); ($i -ge 0) -and ($i + 1 -lt $Items.Count) -and ($Items[$i + 1] -ceq $Second) }

# ---- 매개변수 검사 ----
# Scenario: HAR-002/S-10 잘못된 매개변수는 실행 전에 거부한다
$badArgs = @(
	@('-Target web', '-Target 값이 올바르지 않습니다: web (all, csharp, native 중 하나)'),
	@('-Scenario HAR-900/S-01', '-Scenario는 -Target csharp와 함께 씁니다'),
	@('-Target native -Scenario HAR-900/S-01', '-Scenario는 -Target csharp와 함께 씁니다'),
	@('-Target csharp -Scenario S-01', '-Scenario 형식이 올바르지 않습니다: S-01'),
	@('-Target csharp -Scenario HAR-900/S-1000', '-Scenario 형식이 올바르지 않습니다: HAR-900/S-1000')
)
foreach ($row in $badArgs)
{
	Test-Case "S-10 $($row[0])" {
		$root = New-Root $validConfig
		$r = Invoke-Script $root $row[0]
		Assert-True ($r.ExitCode -eq 2) "S-10 [$($row[0])] 종료 코드 2" "실제 $($r.ExitCode)"
		Assert-True ($r.Text.Contains($row[1])) "S-10 [$($row[0])] 안내 문구" $r.Text
		Assert-True ((Get-Mds $root).Count -eq 0) "S-10 [$($row[0])] md를 만들지 않음"
	}
}

# Scenario: HAR-002/S-10 잘못된 매개변수는 실행 전에 거부한다
Test-Case 'S-10 세 자리 시나리오 번호는 거부하지 않음' {
	$root = New-Root $validConfig
	$fake = New-Executor @{}
	$r = Invoke-Run $root $fake @{ Target = 'csharp'; Scenario = 'HAR-900/S-100' }
	Assert-True (-not (($r.Output -join "`n").Contains('-Scenario 형식이 올바르지 않습니다'))) 'S-10 [S-100] 형식 오류 문구 없음' ($r.Output -join '|')
	$dotnet = @($fake.Log | Where-Object { $_.Kind -eq 'dotnet-test' })
	Assert-True ($dotnet.Count -eq 1 -and (Has-Pair @($dotnet[0].Arguments) '--filter' 'Scenario=HAR-900/S-100')) 'S-10 [S-100] 해당 시나리오로 dotnet test를 실행함'
}

# ---- 종료 코드 ----
# Scenario: HAR-002/S-11 종료 코드와 판정은 합계로 정해진다
$verdicts = @(
	@(1, 0, 0, $false, 0, 'PASS'), @(1, 0, 1, $false, 0, 'PASS'), @(1, 0, 1, $true, 1, 'FAIL'), @(1, 1, 0, $false, 1, 'FAIL'),
	@(0, 1, 2, $false, 1, 'FAIL'), @(0, 0, 0, $false, 3, 'NO-RUN'), @(0, 0, 2, $false, 3, 'NO-RUN'), @(0, 0, 2, $true, 1, 'FAIL')
)
foreach ($v in $verdicts)
{
	Test-Case "S-11 $($v -join ',')" {
		$r = Get-RunVerdict -Pass $v[0] -Fail $v[1] -Skip $v[2] -FailOnSkip $v[3]
		Assert-True ($r.ExitCode -eq $v[4] -and $r.Verdict -ceq $v[5]) "S-11 성공 $($v[0]) 실패 $($v[1]) 건너뜀 $($v[2]) FailOnSkip $($v[3])" "실제 $($r.ExitCode)/$($r.Verdict)"
	}
}

# Scenario: HAR-002/S-12 대상이 제한 시간을 넘기면 실패 줄을 남기고 다음 대상으로 넘어간다
Test-Case 'S-12' {
	$root = New-Root (Config-Json '' 5)
	$fake = New-Executor @{
		'dotnet-test' = { param($q) @{ ExitCode = -1; TimedOut = $true; Output = @() } }
		'ctest-list'  = { param($q) $ctestOne }
		'ctest-run'   = { param($q) Write-Text $q.Environment.Set['PURPLEX_TEST_REPORT'] "{`"name`":`"symbol_ok`",`"status`":`"pass`",`"elapsedMs`":10,`"message`":`"`"}`n"; @{ ExitCode = 0; TimedOut = $false; Output = @() } }
	}
	$r = Invoke-Run $root $fake
	Assert-True (@($r.Cases | Where-Object { $_.Result -ceq '실패' -and $_.Message -ceq '시간 초과 (5초)' }).Count -eq 1) 'S-12 시간 초과 실패 줄' (($r.Cases | ForEach-Object { "$($_.Result):$($_.Message)" }) -join '|')
	Assert-True (@($r.Cases | Where-Object { $_.Result -ceq '성공' -and $_.TestName -ceq 'symbol_ok' }).Count -eq 1) 'S-12 다음 대상의 성공 케이스'
	Assert-True ($r.ExitCode -eq 1) 'S-12 종료 코드 1' "실제 $($r.ExitCode)"
	$dotnet = @($fake.Log | Where-Object { $_.Kind -eq 'dotnet-test' })[0]
	Assert-True ($dotnet.TimeoutSeconds -eq 5) 'S-12 실행기에 설정의 제한 시간을 넘김'
}

# Scenario: HAR-002/S-13 빌드가 실패해 TRX가 없으면 종료 코드 2와 ERROR md를 남긴다
Test-Case 'S-13' {
	$root = New-Root $validConfig
	$fake = New-Executor @{ 'dotnet-test' = { param($q) @{ ExitCode = 1; TimedOut = $false; Output = @('error CS0001') } } }
	$r = Invoke-Run $root $fake
	Assert-True ($r.ExitCode -eq 2) 'S-13 종료 코드 2' "실제 $($r.ExitCode)"
	$mds = Get-Mds $root
	Assert-True ($mds.Count -eq 1) 'S-13 md가 하나 만들어짐'
	$md = if ($mds.Count -eq 1) { [IO.File]::ReadAllText($mds[0].FullName) } else { '' }
	Assert-True ($md -match '(?m)^- 판정: ERROR\s*$') 'S-13 판정 ERROR'
	Assert-True ($md -match '(?m)^- 오류: .+') 'S-13 오류 줄'
	Assert-True (@(Get-Kinds $fake | Where-Object { $_ -like 'cmake-*' -or $_ -like 'ctest-*' }).Count -eq 0) 'S-13 네이티브 대상은 실행하지 않음'
}

# Scenario: HAR-002/S-14 결과 파일을 쓸 수 없으면 종료 코드 2로 끝난다
Test-Case 'S-14' {
	$root = New-Root $validConfig
	New-Item -ItemType Directory -Force (Join-Path $root 'artifacts/blocked.md') | Out-Null
	$r = Invoke-Run $root (New-Executor @{}) @{ Target = 'csharp'; Report = 'artifacts/blocked.md' }
	Assert-True ($r.ExitCode -eq 2) 'S-14 종료 코드 2' "실제 $($r.ExitCode)"
	Assert-True ((($r.Output -join "`n")).Contains('결과 파일을 쓸 수 없습니다: ')) 'S-14 안내 문구' ($r.Output -join '|')
}

# Scenario: HAR-002/S-15 C# 대상의 실행 인수를 만든다
foreach ($scenario in $null, 'HAR-900/S-01')
{
	Test-Case "S-15 $scenario" {
		$a = @(New-DotnetTestArguments -ResultsDirectory 'R' -Scenario $scenario)
		Assert-True ((Has-Pair $a '-c' 'Release') -and ($a -contains '-p:PurplexRunTierTests=true') -and ($a -contains '--nologo')) "S-15 [$scenario] 구성·스위치 인수"
		Assert-True ((Has-Pair $a '--logger' 'trx;LogFileName=csharp.trx') -and (Has-Pair $a '--results-directory' 'R')) "S-15 [$scenario] 로거·결과 폴더 인수"
		if ($scenario) { Assert-True (Has-Pair $a '--filter' "Scenario=$scenario") 'S-15 필터 인수' }
		else { Assert-True ($a -notcontains '--filter') 'S-15 시나리오가 없으면 필터 없음' }
	}
}

# ---- 설정 ----
# Scenario: HAR-002/S-16 올바른 설정은 환경 변수가 된다
Test-Case 'S-16' {
	$root = New-Root (Config-Json '"collector.url":"https://collector.test","symbolServer.url":"https://symbols.test","portal.url":""')
	$config = Read-IntegrationConfig (Join-Path $root 'tools/integration/integration-tests.local.json')
	$env = Get-IntegrationEnvironment -Config $config -ParentEnvironment @{}
	Assert-True ($env.Set['PURPLEX_IT_COLLECTOR_URL'] -ceq 'https://collector.test') 'S-16 COLLECTOR_URL'
	Assert-True ($env.Set['PURPLEX_IT_SYMBOLSERVER_URL'] -ceq 'https://symbols.test') 'S-16 SYMBOLSERVER_URL'
	Assert-True (-not $env.Set.ContainsKey('PURPLEX_IT_PORTAL_URL')) 'S-16 빈 값은 넘기지 않음'
}

# Scenario: HAR-002/S-17 잘못된 설정은 실행 전에 거부한다
$badConfigs = @(
	@('없음', $null, 'tools/integration/integration-tests.example.json을 복사해 만드세요'),
	@('JSON이 깨짐', '{ not json', '설정 파일을 읽을 수 없습니다: '),
	@('schemaVersion이 2', '{"schemaVersion":2,"timeoutSeconds":600,"values":{}}', '설정 파일 오류: schemaVersion은 1이어야 합니다'),
	@('timeoutSeconds가 0', (Config-Json '' 0), '설정 파일 오류: timeoutSeconds는 1~7200의 정수여야 합니다'),
	@('timeoutSeconds가 7201', (Config-Json '' 7201), '설정 파일 오류: timeoutSeconds는 1~7200의 정수여야 합니다'),
	@('values 없음', '{"schemaVersion":1,"timeoutSeconds":600}', '설정 파일 오류: values가 없습니다'),
	@('최상위에 extra 항목', '{"schemaVersion":1,"timeoutSeconds":600,"values":{},"extra":1}', '설정 파일 오류: 모르는 항목입니다: extra'),
	@('키가 Collector.url', (Config-Json '"Collector.url":"x"'), '설정 파일 오류: 키 형식이 올바르지 않습니다: Collector.url'),
	@('a.url 값이 숫자 5', (Config-Json '"a.url":5'), '설정 파일 오류: 값은 문자열이어야 합니다: a.url'),
	@('키가 a.bC와 a.bc', (Config-Json '"a.bC":"1","a.bc":"2"'), '설정 파일 오류: 같은 환경 변수가 됩니다: a.bC, a.bc')
)
foreach ($row in $badConfigs)
{
	Test-Case "S-17 $($row[0])" {
		$root = New-Root $row[1]
		$fake = New-Executor @{}
		$r = Invoke-Run $root $fake
		Assert-True ($r.ExitCode -eq 2) "S-17 [$($row[0])] 종료 코드 2" "실제 $($r.ExitCode)"
		Assert-True (($r.Output -join "`n").Contains($row[2])) "S-17 [$($row[0])] 안내 문구" ($r.Output -join '|')
		Assert-True ((Get-Mds $root).Count -eq 0) "S-17 [$($row[0])] md를 만들지 않음"
		Assert-True ($fake.Log.Count -eq 0) "S-17 [$($row[0])] 아무 프로세스도 실행하지 않음"
	}
}

# Scenario: HAR-002/S-18 비밀을 뜻하는 키는 값을 출력하지 않고 거부한다
foreach ($key in 'portal.token', 'db.password', 'collector.apiKey', 'ad.credential', 'tls.privateKey')
{
	Test-Case "S-18 $key" {
		$root = New-Root (Config-Json "`"$key`":`"s3cr3t-value`"")
		$r = Invoke-Run $root (New-Executor @{})
		$text = $r.Output -join "`n"
		Assert-True ($r.ExitCode -eq 2) "S-18 [$key] 종료 코드 2" "실제 $($r.ExitCode)"
		Assert-True ($text.Contains("비밀 값을 설정 파일에 둘 수 없습니다: $key")) "S-18 [$key] 키만 안내" $text
		Assert-True (-not $text.Contains('s3cr3t-value')) "S-18 [$key] 값은 출력하지 않음"
	}
}

# Scenario: HAR-002/S-19 URL에 사용자 정보가 있으면 값을 출력하지 않고 거부한다
Test-Case 'S-19' {
	$root = New-Root (Config-Json '"collector.url":"https://svc:s3cr3t-value@collector.test"')
	$r = Invoke-Run $root (New-Executor @{})
	$text = $r.Output -join "`n"
	Assert-True ($r.ExitCode -eq 2) 'S-19 종료 코드 2' "실제 $($r.ExitCode)"
	Assert-True ($text.Contains('값에 사용자 정보를 넣을 수 없습니다: collector.url')) 'S-19 키만 안내' $text
	Assert-True (-not $text.Contains('s3cr3t-value')) 'S-19 값은 출력하지 않음'
}

# Scenario: HAR-002/S-20 설정 파일 밖의 값은 자식 환경에서 지우고 비밀 값은 남긴다
Test-Case 'S-20' {
	$root = New-Root (Config-Json '"portal.url":""')
	$config = Read-IntegrationConfig (Join-Path $root 'tools/integration/integration-tests.local.json')
	$parent = @{ PURPLEX_IT_PORTAL_URL = 'https://stale.test'; PURPLEX_IT_SECRET_PORTAL = 's3cr3t-value' }
	$env = Get-IntegrationEnvironment -Config $config -ParentEnvironment $parent
	Assert-True (@($env.Remove) -contains 'PURPLEX_IT_PORTAL_URL') 'S-20 설정에 없는 값은 지울 목록에 있음'
	Assert-True (@($env.Remove) -notcontains 'PURPLEX_IT_SECRET_PORTAL') 'S-20 비밀 값은 지울 목록에 없음'
}

# ---- 건너뜀과 실패 ----
# Scenario: HAR-002/S-24 실패 메시지의 첫 줄로 건너뜀과 실패를 가른다
$classify = @(
	@('[integration-skip] 설정 값이 없습니다: collector.url', '건너뜀', '설정 값이 없습니다: collector.url'),
	@('Sample.MissingValue : [integration-skip] 설정 값이 없습니다: a.b', '건너뜀', '설정 값이 없습니다: a.b'),
	@('Assert.Equal() Failure: [integration-skip]', '실패', 'Assert.Equal() Failure: [integration-skip]'),
	@('연결이 거부됐습니다: collector.test:443', '실패', '연결이 거부됐습니다: collector.test:443'),
	@('System.Net.Sockets.SocketException : 연결 시간 초과', '실패', 'System.Net.Sockets.SocketException : 연결 시간 초과')
)
foreach ($row in $classify)
{
	Test-Case "S-24 $($row[0])" {
		$case = Resolve-CaseOutcome @{ Result = '실패'; Message = $row[0]; TestName = 'Sample.T'; Target = 'csharp'; Seconds = 0.0; ScenarioId = '(없음)' }
		Assert-True ($case.Result -ceq $row[1]) "S-24 [$($row[0])] 결과" "실제 $($case.Result)"
		Assert-True ($case.Message -ceq $row[2]) "S-24 [$($row[0])] 표시 메시지" "실제 $($case.Message)"
	}
}

# ---- 결과 합치기 ----
# Scenario: HAR-002/S-25 TRX의 outcome을 케이스 결과로 바꾼다
foreach ($row in @(@('Passed', '성공'), @('Failed', '실패'), @('NotExecuted', '건너뜀'), @('Timeout', '실패')))
{
	Test-Case "S-25 $($row[0])" {
		$root = New-Root
		$trx = Join-Path $root 'r/csharp.trx'
		Write-Trx $trx @(@{ Name = 'Sample.A.One'; Outcome = $row[0]; Duration = '00:00:01.2000000' })
		$cases = @(Read-TrxCases $trx)
		Assert-True ($cases.Count -eq 1 -and $cases[0].Result -ceq $row[1]) "S-25 [$($row[0])] 결과" "실제 $($cases[0].Result)"
		Assert-True ($cases.Count -eq 1 -and [math]::Round([double]$cases[0].Seconds, 2) -eq 1.2) "S-25 [$($row[0])] 시간 1.20초"
	}
}

# Scenario: HAR-002/S-26 시나리오 ID는 테스트 소스에서 잇는다
$sourceText = @'
namespace Sample;

public class A
{
    // Scenario: HAR-900/S-01 설명
    [Fact]
    [Trait("Scenario", "HAR-900/S-01")]
    public void One() { }

    [Fact]
    [Trait("Scenario", "HAR-900/S-03")]
    [Trait("Scenario", "HAR-900/S-02")]
    public void Two() { }

    [Theory]
    [InlineData(1)]
    [Trait("Scenario", "HAR-900/S-04")]
    public void Three(int value) { }

    [Fact]
    public void Four() { }
}

public class B
{
    private sealed class Helper
    {
        public void Work() { }
    }

    [Fact]
    [Trait("Scenario", "HAR-900/S-05")]
    public void Five() { }

    public class Inner
    {
        [Fact]
        [Trait("Scenario", "HAR-900/S-06")]
        public void Six() { }
    }

    [Fact]
    [Trait("Scenario", "HAR-900/S-07")]
    public void Seven() { }
}
'@
foreach ($row in @(@('Sample.A.One', 'HAR-900/S-01'), @('Sample.A.Two', 'HAR-900/S-02, HAR-900/S-03'), @('Sample.A.Three(value: 1)', 'HAR-900/S-04'), @('Sample.A.Four', '(없음)'), @('Sample.B.Five', 'HAR-900/S-05'), @('Sample.B+Inner.Six', 'HAR-900/S-06'), @('Sample.B.Seven', 'HAR-900/S-07')))
{
	Test-Case "S-26 $($row[0])" {
		$root = New-Root
		Write-Text (Join-Path $root 'src/ATests.cs') $sourceText
		$map = Get-ScenarioIdMap -SourceRoot (Join-Path $root 'src')
		$id = Get-CaseScenarioId -TestName $row[0] -Map $map
		Assert-True ($id -ceq $row[1]) "S-26 [$($row[0])] 시나리오 ID 칸" "실제 $id"
	}
}

# Scenario: HAR-002/S-30 스크립트는 계약 예시를 케이스로 읽는다
Test-Case 'S-30' {
	$report = Read-NativeReport (Join-Path $repo 'contracts/test-report/cases.jsonl')
	$cases = @($report.Cases)
	Assert-True ($report.State -ceq 'ok' -and $cases.Count -eq 3) 'S-30 줄마다 케이스 하나' "상태 $($report.State), 수 $($cases.Count)"
	if ($cases.Count -eq 3)
	{
		Assert-True ($cases[0].Result -ceq '성공' -and $cases[1].Result -ceq '건너뜀' -and $cases[2].Result -ceq '실패') 'S-30 status가 성공·건너뜀·실패로 바뀜'
		Assert-True ([math]::Round([double]$cases[0].Seconds, 2) -eq 0.34) 'S-30 elapsedMs 340은 0.34초'
		Assert-True ($cases[2].Message -ceq 'check failed: portal_tests.cpp(42): path == "C:\temp"') 'S-30 큰따옴표와 역슬래시가 복원됨' $cases[2].Message
	}
}

# Scenario: HAR-002/S-31 대상이 비정상으로 끝나면 대상 전체 실패 줄을 남긴다
$bad = @(
	@('csharp', 3, 'trx-pass', '실행 프로그램이 케이스 결과 없이 끝났습니다 (종료 코드 3)'),
	@('native', 5, 'passes', '실행 프로그램이 케이스 결과 없이 끝났습니다 (종료 코드 5)'),
	@('native', 0, 'missing', '케이스 결과 파일이 없습니다'),
	@('native', 0, 'empty', '케이스 결과 파일이 없습니다'),
	@('native', 1, 'badline', '케이스 결과 줄을 읽을 수 없습니다: 2')
)
foreach ($row in $bad)
{
	Test-Case "S-31 $($row[0]) $($row[2])" {
		$root = New-Root
		$path = Join-Path $root 'r/report'
		$good = '{"name":"a_ok","status":"pass","elapsedMs":1,"message":""}'
		switch ($row[2])
		{
			'trx-pass' { Write-Trx $path @(@{ Name = 'Sample.A.One'; Outcome = 'Passed' }) }
			'passes' { Write-Text $path "$good`n" }
			'empty' { Write-Text $path '' }
			'badline' { Write-Text $path "$good`nnot json`n" }
		}
		$name = if ($row[0] -eq 'csharp') { 'Purplex.Agent.Integration.Tests' } else { 'purplex-hostkit-integration-tests' }
		$merged = Merge-TargetCases -Target $row[0] -Name $name -ExitCode $row[1] -ReportPath $path -SourceMap @{}
		$hit = @($merged.Cases | Where-Object { $_.Result -ceq '실패' -and $_.Message -ceq $row[3] })
		Assert-True ($hit.Count -eq 1) "S-31 [$($row[0]) $($row[2])] 대상 전체 실패 줄" (($merged.Cases | ForEach-Object { "$($_.Result):$($_.Message)" }) -join '|')
		if ($hit.Count -eq 1 -and $row[2] -ne 'badline') { Assert-True ($hit[0].TestName -ceq $name -and $hit[0].ScenarioId -ceq '(없음)') "S-31 [$($row[0]) $($row[2])] 줄의 테스트 이름과 시나리오 ID" }
	}
}

# Scenario: HAR-002/S-32 네이티브 항목이 0개면 오류 없이 넘어간다
Test-Case 'S-32' {
	$root = New-Root $validConfig
	$fake = New-Executor @{
		'dotnet-test' = { param($q) Write-Trx (Join-Path (Get-ResultsDirectory $q) 'csharp.trx') @(@{ Name = 'Sample.A.One'; Outcome = 'Passed' }); $okResult }
		'ctest-list'  = { param($q) $ctestNone }
	}
	$r = Invoke-Run $root $fake
	$kinds = Get-Kinds $fake
	Assert-True ($kinds -contains 'ctest-list') 'S-32 항목 목록은 읽음'
	Assert-True (@($kinds | Where-Object { $_ -in 'cmake-build', 'ctest-run' }).Count -eq 0) 'S-32 네이티브 빌드와 실행은 부르지 않음'
	Assert-True ($r.ExitCode -eq 0) 'S-32 종료 코드 0' "실제 $($r.ExitCode)"
}

# ---- 결과 파일 ----
function New-SampleReport
{
	param([object[]]$Cases)
	@{ Cases = $Cases; FailOnSkip = $false; StartedAt = '2026-11-05 14:03:21 +09:00'; ElapsedSeconds = 12.4; Command = 'tools\run-integration-tests.ps1 -Target all'
		ConfigPath = 'tools/integration/integration-tests.local.json'; Commit = 'b4bd5f3 (작업 트리 변경 있음)'; RawResultsPath = 'artifacts/integration/integration-20261105-140321/'; Error = $null; SecretValues = @() }
}
function New-Case { param([string]$Result, [string]$Id, [string]$Name, [string]$Message = '') @{ Result = $Result; ScenarioId = $Id; TestName = $Name; Target = 'csharp'; Seconds = 0.5; Message = $Message } }

# Scenario: HAR-002/S-33 머리에 합계를 쓰고 케이스를 실패, 건너뜀, 성공 순으로 쓴다
Test-Case 'S-33' {
	$cases = @((New-Case '성공' 'HAR-900/S-01' 'Sample.T1'), (New-Case '실패' 'HAR-900/S-02' 'Sample.T2' 'Assert.Equal() Failure'), (New-Case '건너뜀' 'HAR-900/S-03' 'Sample.T3' '설정 값이 없습니다: a.b'))
	$md = New-ReportMarkdown (New-SampleReport $cases)
	$lines = @($md -split "`r?`n")
	Assert-True ($lines[0] -ceq '# Integration test 결과') 'S-33 첫 줄'
	foreach ($expected in '- 판정: FAIL', '- 합계: 전체 3건, 성공 1건, 실패 1건, 건너뜀 1건', '- 걸린 시간: 12.40초', '- 시나리오 없는 케이스: 0건', '| 결과 | 시나리오 ID | 테스트 | 대상 | 시간(초) | 메시지 |')
	{
		Assert-True ($lines -contains $expected) "S-33 줄 [$expected]"
	}
	$a = $md.IndexOf('HAR-900/S-02'); $b = $md.IndexOf('HAR-900/S-03'); $c = $md.IndexOf('HAR-900/S-01')
	Assert-True (($a -ge 0) -and ($a -lt $b) -and ($b -lt $c)) 'S-33 표의 줄 순서는 실패, 건너뜀, 성공'
}

# Scenario: HAR-002/S-34 케이스가 0건이면 표 대신 문장을 쓴다
Test-Case 'S-34' {
	$md = New-ReportMarkdown (New-SampleReport @())
	$lines = @($md -split "`r?`n")
	Assert-True ($lines -contains '- 판정: NO-RUN') 'S-34 판정 NO-RUN'
	Assert-True ($lines -contains '- 합계: 전체 0건, 성공 0건, 실패 0건, 건너뜀 0건') 'S-34 합계'
	Assert-True ($lines -contains '실행한 케이스가 없습니다.') 'S-34 안내 문장'
	Assert-True (-not $md.Contains('| 결과 |')) 'S-34 표 머리가 없음'
}

# Scenario: HAR-002/S-35 메시지 칸은 표를 깨지 않는다
$long501 = 'x' * 501
$long500 = 'y' * 500
$cells = @(
	@('a | b', 'a \| b'), @("첫 줄`n둘째 줄", '첫 줄<br>둘째 줄'), @('  앞뒤 공백을 지운 값  ', '앞뒤 공백을 지운 값'),
	@($long501, (('x' * 500) + ' … (잘림)')), @($long500, $long500)
)
foreach ($row in $cells)
{
	Test-Case "S-35 길이 $($row[0].Length)" {
		$cell = ConvertTo-MessageCell -Message $row[0] -SecretValues @()
		Assert-True ($cell -ceq $row[1]) "S-35 [$($row[0].Substring(0, [math]::Min(8, $row[0].Length)))] 칸의 값" "실제 $cell"
	}
}

# Scenario: HAR-002/S-36 비밀 값은 메시지에서 가리고 설정 값은 md에 쓰지 않는다
Test-Case 'S-36' {
	$root = New-Root $validConfig
	$fake = New-Executor @{
		'dotnet-test' = { param($q) Write-Trx (Join-Path (Get-ResultsDirectory $q) 'csharp.trx') @(@{ Name = 'Sample.PortalTests.Rejects'; Outcome = 'Failed'; Message = '거부됨: s3cr3t-value' }); @{ ExitCode = 1; TimedOut = $false; Output = @() } }
	}
	$r = Invoke-Run $root $fake @{ Target = 'csharp'; ParentEnvironment = @{ PURPLEX_IT_SECRET_PORTAL = 's3cr3t-value' } }
	$mds = Get-Mds $root
	$md = if ($mds.Count -eq 1) { [IO.File]::ReadAllText($mds[0].FullName) } else { '' }
	Assert-True ($md.Contains('거부됨: ***')) 'S-36 비밀 값을 ***로 가림' $md
	Assert-True (-not $md.Contains('s3cr3t-value')) 'S-36 md에 비밀 값이 없음'
	Assert-True (-not $md.Contains('https://collector.test')) 'S-36 md에 설정 값이 없음'
}

# Scenario: HAR-002/S-37 기본 위치에 쓰고 마지막 줄에 경로를 알린다
Test-Case 'S-37' {
	$root = New-Root $validConfig
	$fake = New-Executor @{}
	$r = Invoke-Run $root $fake @{ Target = 'csharp' }
	$rel = 'artifacts/integration/integration-20261105-140321'
	Assert-True (Test-Path -LiteralPath (Join-Path $root "$rel.md") -PathType Leaf) 'S-37 md 위치'
	Assert-True (Test-Path -LiteralPath (Join-Path $root $rel) -PathType Container) 'S-37 원본 결과 폴더'
	$sent = @($fake.Log | Where-Object { $_.Kind -eq 'dotnet-test' })
	$dir = if ($sent.Count -eq 1) { [IO.Path]::GetFullPath((Get-ResultsDirectory $sent[0])).TrimEnd('\', '/') } else { '' }
	Assert-True ($dir -ieq [IO.Path]::GetFullPath((Join-Path $root $rel)).TrimEnd('\', '/')) 'S-37 dotnet 결과 폴더가 원본 결과 폴더' $dir
	Assert-True (@($r.Output)[-1] -ceq "결과 파일: $rel.md") 'S-37 마지막 출력 줄' "실제 $(@($r.Output)[-1])"
}

foreach ($root in $script:Roots) { Remove-Item -Recurse -Force $root -ErrorAction SilentlyContinue }
Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
