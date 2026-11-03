# PostToolUse (Edit|Write|MultiEdit) hook — 구조 제한(R1 300줄, R2 파라미터 3개, R3 주석 비율 70%) 경고
#
# 수정한 파일 하나만 tools/check-code-metrics 로 검사하고, baseline 대비 신규 위반·악화가 있으면
# 모델에게 additionalContext 로 알려 줍니다. 편집 흐름을 끊지 않도록 차단하지 않습니다 (항상 exit 0).
# 최종 차단은 Stop hook(run-affected-tests.ps1)이 담당합니다.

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
} catch {
    exit 0
}

$filePath = $payload.tool_input.file_path
if (-not $filePath) { exit 0 }
if ([IO.Path]::GetExtension($filePath).ToLowerInvariant() -notin '.cs', '.cpp', '.cc', '.cxx', '.c', '.h', '.hpp') { exit 0 }

$root = $env:CLAUDE_PROJECT_DIR
if (-not $root) { $root = $payload.cwd }
$root = [IO.Path]::GetFullPath($root).TrimEnd('\', '/')
$full = [IO.Path]::GetFullPath($filePath)
if (-not $full.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase)) { exit 0 }
if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { exit 0 }

$lib = Join-Path $root 'tools\metrics\Invoke-MetricsCheck.ps1'
$baseline = Join-Path $root 'tools\metrics-baseline.json'
if (-not ((Test-Path $lib) -and (Test-Path $baseline))) { exit 0 }

try {
    . $lib
    $rel = $full.Substring($root.Length + 1) -replace '\\', '/'
    $result = Invoke-MetricsCheck @{ Root = $root; Mode = 'Check'; Files = @($rel); BaselinePath = $baseline }
    if ($result.ExitCode -ne 1) { exit 0 }

    $details = ($result.Lines | Where-Object { $_ -like '`[FAIL`]*' }) -join "`n"
    $message = "구조 제한 위반 (tools/check-code-metrics.ps1):`n$details`n" +
        "조치: 새 코드는 기존 큰 파일에 덧붙이지 말고 새 파일/타입으로 분리하세요. 파라미터 4개 이상은 파라미터 객체(record/struct)로 묶습니다. " +
        "R3(주석 비율)는 언어 설명·폐기된 설계 서술을 지우고 멤버 주석을 한 줄 요약으로 줄여 해소합니다(코드를 늘려 맞추지 않음). " +
        "OS 시그니처가 강제되는 경우만 선언 위에 '// metrics:allow-params <사유>'를 씁니다. 기존 위반 파일을 요청 없이 분할하거나 baseline 파일을 직접 고치지 마세요."
    ConvertTo-AsciiJson @{ hookSpecificOutput = @{ hookEventName = 'PostToolUse'; additionalContext = $message } }
} catch {
    # 검사 실패로 작업을 막지 않습니다.
}
exit 0
