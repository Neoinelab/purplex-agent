# Stop hook — 이번 세션에서 수정한 파일 기준으로 tools/run-gates.ps1 과 같은 게이트를 실행합니다.
#
# format-on-edit.ps1 이 기록한 .claude/.state/edited-<session>.txt 를 읽어 영향 영역(tools/gates/AffectedTargets.ps1)의
# 게이트(구조 제한, 네이티브 설계, 스펙 추적, 하네스 도구 테스트, 아키텍처·영향 테스트, 네이티브 빌드)를 돌립니다.
# 실패하면 {"decision":"block"} 으로 Claude 에게 결과를 돌려주어 계속 고치게 합니다.
# 무한 루프 방지: 연속 3회 실패하면 더 이상 막지 않고 경고만 남깁니다.

# 5.1 에서 'Stop' 이면 네이티브 명령의 stderr 가 예외가 되므로 Continue 를 사용합니다.
$ErrorActionPreference = 'Continue'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$env:VSLANG = '1033'
$env:DOTNET_NOLOGO = '1'

$MaxConsecutiveBlocks = 3

function ConvertTo-AsciiJson([hashtable]$obj)
{
    $json = $obj | ConvertTo-Json -Compress -Depth 4
    # PowerShell 5.1 은 비 ASCII 를 이스케이프하지 않으므로 직접 \uXXXX 로 변환
    $sb = New-Object Text.StringBuilder
    foreach ($ch in $json.ToCharArray()) {
        if ([int]$ch -gt 127) { [void]$sb.AppendFormat('\u{0:x4}', [int]$ch) } else { [void]$sb.Append($ch) }
    }
    $sb.ToString()
}

try {
    $payload = [Console]::In.ReadToEnd() | ConvertFrom-Json
} catch {
    exit 0
}

$root = $env:CLAUDE_PROJECT_DIR
if (-not $root) { $root = $payload.cwd }
$root = [IO.Path]::GetFullPath($root).TrimEnd('\', '/')
$sessionId = if ($payload.session_id) { $payload.session_id } else { 'default' }
$stateDir = Join-Path $root '.claude\.state'
$editedFile = Join-Path $stateDir "edited-$sessionId.txt"
$blockFile = Join-Path $stateDir "stop-blocks-$sessionId.txt"

if (-not (Test-Path -LiteralPath $editedFile)) { exit 0 }
$edited = @(Get-Content -LiteralPath $editedFile -Encoding UTF8 | Where-Object { $_ } | Sort-Object -Unique)
if (-not $edited) { exit 0 }

foreach ($module in 'AffectedTargets', 'GateOwners', 'GateReport', 'GateRunner') { . (Join-Path $root "tools\gates\$module.ps1") }

$targets = Get-AffectedTargets @{ Root = $root; Files = $edited; All = $false }
if (Test-NoTargets $targets) {
    Remove-Item -LiteralPath $editedFile -ErrorAction SilentlyContinue
    exit 0
}

$results = @(Invoke-Gates @{ Root = $root; Targets = $targets })

if ((Get-GateExitCode $results) -eq 0) {
    Remove-Item -LiteralPath $editedFile, $blockFile -ErrorAction SilentlyContinue
    $passed = $results | ForEach-Object { "$($_.Gate) $($_.Target)" }
    ConvertTo-AsciiJson @{ systemMessage = "Gates passed: $($passed -join '; ')" }
    exit 0
}

# 실패: 연속 차단 횟수 확인 후 block
$blocks = 0
if (Test-Path -LiteralPath $blockFile) { $blocks = [int](Get-Content -LiteralPath $blockFile -Raw) }
if ($blocks -ge $MaxConsecutiveBlocks) {
    Remove-Item -LiteralPath $blockFile -ErrorAction SilentlyContinue
    ConvertTo-AsciiJson @{ systemMessage = "Gates still failing after $MaxConsecutiveBlocks attempts; not blocking again. Report the failures to the user." }
    exit 0
}
Set-Content -LiteralPath $blockFile -Value ($blocks + 1)

$report = (Format-GateReport @{ Results = $results; Command = "Stop hook (이번 세션 수정 파일 $($edited.Count)개)" }) -join "`n"
$reason = "Gates failed after your edits. Fix the code (do not weaken or delete tests, do not edit baselines or KnownDebt unless the user asked for a behavior change), then finish again.`n`n" + $report
ConvertTo-AsciiJson @{ decision = 'block'; reason = $reason }
exit 0
