# 메트릭 검사 진입 로직. tools\check-code-metrics.ps1 과 테스트가 함께 사용합니다.
. (Join-Path $PSScriptRoot 'Strip.ps1')
. (Join-Path $PSScriptRoot 'SourceFiles.ps1')
. (Join-Path $PSScriptRoot 'ParamScanner.ps1')
. (Join-Path $PSScriptRoot 'Baseline.ps1')
. (Join-Path $PSScriptRoot 'CommentRatio.ps1')

function Add-ParamEntries
{
	param([hashtable]$Snapshot, [hashtable]$File, [hashtable]$Allow)
	foreach ($line in ($Allow.Keys | Where-Object { -not $Allow[$_] }))
	{
		$Snapshot.Errors.Add("$($File.Path):$line  metrics:allow-params 사유 누락")
	}
	$seen = @{}
	foreach ($v in (Get-ParamViolations $File $Allow))
	{
		if ($v.Allowed) { $Snapshot.AllowCount++; continue }
		$seen[$v.Name] = 1 + [int]$seen[$v.Name]
		$Snapshot.R2["$($File.Path)::$($v.Name)#$($seen[$v.Name])"] = $v.Count
	}
}

# 파일 단위 측정. NativeMethods*.cs 는 OS 시그니처 선언이라 R2에서 제외합니다.
function Measure-File
{
	param([hashtable]$Snapshot, [hashtable]$Info)
	$text = [IO.File]::ReadAllText($Info.FullPath)
	if (Test-GeneratedText $text) { return }
	$lines = Get-LineCount $text
	if ($lines -gt $script:MaxFileLines) { $Snapshot.R1[$Info.Path] = $lines }
	$stripped = Remove-NonCode $text $Info.Language
	$commentPercent = Get-CommentPercent $text $stripped
	if ($null -ne $commentPercent -and $commentPercent -gt $script:MaxCommentPercent) { $Snapshot.R3[$Info.Path] = $commentPercent }
	if ($Info.Language -eq 'cs' -and $Info.Path -match '(^|/)[^/]*NativeMethods[^/]*\.cs$') { return }
	$file = @{ Path = $Info.Path; Language = $Info.Language; Stripped = $stripped }
	Add-ParamEntries $Snapshot $file (Get-AllowComments $text)
}

function Get-MetricsSnapshot
{
	param([string]$Root, [string[]]$Only)
	$snapshot = @{ R1 = @{}; R2 = @{}; R3 = @{}; Errors = (New-Object System.Collections.Generic.List[string]); AllowCount = 0; FileCount = 0 }
	foreach ($info in (Get-SourceFiles $Root $Only))
	{
		$snapshot.FileCount++
		Measure-File $snapshot $info
	}
	$snapshot
}

function New-Result
{
	param([int]$ExitCode, [string[]]$Lines, [hashtable]$Snapshot)
	@{ ExitCode = $ExitCode; Lines = $Lines; Snapshot = $Snapshot }
}

function Test-AgainstBaseline
{
	param([hashtable]$Snapshot, [hashtable]$Baseline, [bool]$Full)
	$cmp = Compare-MetricsToBaseline $Snapshot $Baseline $Full
	$r3 = if ($null -eq $Baseline.R3) { 'R3 미적용(baseline에 r3 없음 — -Mode Update로 채택)' } else { "R3 위반 $($Snapshot.R3.Count)" }
	$summary = "검사 $($Snapshot.FileCount)개 파일 · R1 위반 $($Snapshot.R1.Count) · R2 위반 $($Snapshot.R2.Count) · $r3 (baseline 대비 신규/악화 $($cmp.Failures.Count), 개선 $($cmp.Improved), 예외 주석 $($Snapshot.AllowCount))"
	New-Result ([int]($cmp.Failures.Count -gt 0)) (@($cmp.Failures) + $summary) $Snapshot
}

# $Context: Root, Mode(Check|Init|Update), Files(선택), BaselinePath
# 종료 코드: 0 통과, 1 위반, 2 사용 오류(baseline 없음 등)
function Invoke-MetricsCheck
{
	param([hashtable]$Context)
	$root = [IO.Path]::GetFullPath($Context.Root)
	$only = @($Context.Files)
	$full = ($only.Count -eq 0)
	$path = $Context.BaselinePath
	$mode = $Context.Mode
	if ($mode -ne 'Check' -and -not $full) { return New-Result 2 @('Init/Update는 -Files 없이 전체 검사로만 실행할 수 있습니다.') $null }
	$snapshot = Get-MetricsSnapshot $root $only
	$baseline = Read-Baseline $path
	switch ($mode)
	{
		'Init'
		{
			if ($baseline) { return New-Result 2 @("baseline이 이미 있습니다: $path (감소만 반영하려면 -Mode Update)") $snapshot }
			Write-Baseline $path $snapshot
			return New-Result 0 @("baseline 생성: R1 $($snapshot.R1.Count)건, R2 $($snapshot.R2.Count)건 -> $path") $snapshot
		}
		'Update'
		{
			if (-not $baseline) { return New-Result 2 @("baseline이 없습니다: $path (-Mode Init)") $snapshot }
			$result = Test-AgainstBaseline $snapshot $baseline $true
			if ($result.ExitCode -ne 0) { $result.Lines += 'baseline은 감소만 반영할 수 있어 갱신하지 않았습니다.'; return $result }
			Write-Baseline $path $snapshot
			return New-Result 0 @('baseline 갱신(감소 반영).') $snapshot
		}
		default
		{
			if (-not $baseline) { return New-Result 2 @("baseline이 없습니다: $path (먼저 -Mode Init)") $snapshot }
			return Test-AgainstBaseline $snapshot $baseline $full
		}
	}
}
