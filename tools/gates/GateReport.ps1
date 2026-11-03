# 게이트 결과 보고(콘솔·artifacts\30-review\gate.md 공용). 결과 하나 = @{ Gate; Target; Status(pass|fail|blocked); Summary; Owner; Detail }

function Get-GateExitCode
{
	param([object[]]$Results)
	if (@($Results | Where-Object { $_.Status -ne 'pass' }).Count -gt 0) { 1 } else { 0 }
}

# Request: Results, Command
function Format-GateReport
{
	param([hashtable]$Request)
	$results = @($Request.Results)
	$passed = @($results | Where-Object { $_.Status -eq 'pass' })
	$verdict = if ((Get-GateExitCode $results) -eq 0) { 'PASS' } else { 'FAIL' }
	"## 게이트 결과: $verdict ($($passed.Count)/$($results.Count) 통과)"
	"- 실행 명령: $($Request.Command)"
	if ($results.Count -eq 0) { '- 검사할 변경 없음' }
	foreach ($r in ($results | Where-Object { $_.Status -eq 'fail' })) { "- 실패: $($r.Gate) $($r.Target) → $($r.Owner) / $($r.Summary)" }
	foreach ($r in ($results | Where-Object { $_.Status -eq 'blocked' })) { "- 차단(미검증): $($r.Gate) $($r.Target) → $($r.Owner) / $($r.Summary)" }
	foreach ($r in $passed) { "- 통과: $($r.Gate) $($r.Target) ($($r.Summary))" }
	foreach ($r in ($results | Where-Object { $_.Status -ne 'pass' -and $_.Detail }))
	{
		''
		"### $($r.Gate) $($r.Target)"
		'```'
		$r.Detail
		'```'
	}
}
