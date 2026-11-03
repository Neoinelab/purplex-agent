# PreToolUse hook — 도구 호출 직전 가드. 판정 규칙은 guard-rules.ps1(테스트: tools/tests/Test-GuardRules.ps1).
# deny 는 호출을 막고, ask 는 사용자 확인 창을 띄웁니다. 가드 자체의 오류로 작업을 막지 않습니다(항상 exit 0).

$ErrorActionPreference = 'Continue'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

function ConvertTo-AsciiJson([hashtable]$obj)
{
    $json = $obj | ConvertTo-Json -Compress -Depth 5
    $sb = New-Object Text.StringBuilder
    foreach ($ch in $json.ToCharArray()) {
        if ([int]$ch -gt 127) { [void]$sb.AppendFormat('\u{0:x4}', [int]$ch) } else { [void]$sb.Append($ch) }
    }
    $sb.ToString()
}

try {
    $payload = [Console]::In.ReadToEnd() | ConvertFrom-Json
    . (Join-Path $PSScriptRoot 'guard-rules.ps1')
    $toolInput = @{}
    if ($payload.tool_input) { $payload.tool_input.PSObject.Properties | ForEach-Object { $toolInput[$_.Name] = $_.Value } }
    $decision = Get-GuardDecision @{ ToolName = [string]$payload.tool_name; ToolInput = $toolInput }
    if ($decision) {
        ConvertTo-AsciiJson @{ hookSpecificOutput = @{
            hookEventName = 'PreToolUse'
            permissionDecision = $decision.Decision
            permissionDecisionReason = $decision.Reason
        } }
    }
} catch {
    # 가드 오류는 통과시킵니다(권한 규칙과 Stop hook 이 남아 있음).
}
exit 0
