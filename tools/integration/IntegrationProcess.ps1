# integration test 실행의 프로세스·git 부분(HAR-002). 판단은 IntegrationCore.ps1 이 합니다.

function ConvertTo-ProcessArgument
{
	param([string]$Value)
	if ($Value -and $Value -notmatch '[\s"]') { return $Value }
	'"' + ($Value -replace '(\\*)"', '$1$1\"' -replace '(\\+)$', '$1$1') + '"'
}

# 제한 시간을 넘기면 자식까지 끝냅니다. .NET Framework 의 Process.Kill 은 프로세스 트리를 끝내지 못합니다(BR-25).
function Stop-ProcessTree
{
	param([int]$ProcessId)
	& taskkill.exe /PID $ProcessId /T /F 2>&1 | Out-Null
}

# 요청: Kind, FilePath, Arguments, Environment(Set, Remove), TimeoutSeconds, WorkingDirectory. 응답: ExitCode, TimedOut, Output
function Invoke-IntegrationProcess
{
	param([hashtable]$Request)
	$info = New-Object Diagnostics.ProcessStartInfo
	$info.FileName = $Request.FilePath
	$info.Arguments = (@($Request.Arguments) | ForEach-Object { ConvertTo-ProcessArgument $_ }) -join ' '
	$info.WorkingDirectory = $Request.WorkingDirectory
	$info.UseShellExecute = $false
	$info.CreateNoWindow = $true
	$info.RedirectStandardOutput = $true
	$info.RedirectStandardError = $true
	foreach ($name in @($Request.Environment.Remove)) { [void]$info.EnvironmentVariables.Remove($name) }
	foreach ($name in $Request.Environment.Set.Keys) { $info.EnvironmentVariables[$name] = $Request.Environment.Set[$name] }
	$process = [Diagnostics.Process]::Start($info)
	$standardOutput = $process.StandardOutput.ReadToEndAsync()
	$standardError = $process.StandardError.ReadToEndAsync()
	if (-not $process.WaitForExit($Request.TimeoutSeconds * 1000))
	{
		Stop-ProcessTree $process.Id
		return @{ ExitCode = -1; TimedOut = $true; Output = @() }
	}
	# 빌드 서버 같은 손자 프로세스가 출력을 붙들어도 멈추지 않게 조금만 기다립니다.
	[void][Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]@($standardOutput, $standardError), 10000)
	$text = @($standardOutput, $standardError | Where-Object { $_.IsCompleted } | ForEach-Object { $_.Result }) -join "`n"
	@{ ExitCode = $process.ExitCode; TimedOut = $false; Output = @($text -split "`r?`n") }
}

function Get-RepositoryCommit
{
	param([string]$Root)
	$ErrorActionPreference = 'Continue'
	try
	{
		$commit = @(& git -C $Root rev-parse --short HEAD 2>$null)[0]
		if ($LASTEXITCODE -ne 0 -or -not $commit) { return '알 수 없음' }
		$changes = @(& git -C $Root status --porcelain 2>$null)
		if ($changes.Count -gt 0) { return "$commit (작업 트리 변경 있음)" }
		"$commit"
	}
	catch { '알 수 없음' }
}
