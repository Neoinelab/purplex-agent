# PostToolUse (Edit|Write|MultiEdit) hook
#
# 1) 수정된 파일 경로를 세션별 목록에 기록합니다 (Stop hook 이 테스트 대상을 고를 때 사용).
# 2) 레거시 코드에 대량 diff 가 생기지 않도록 "필요한 만큼만" 포맷합니다.
#    - C++ : clang-format --lines 로 HEAD 대비 변경된 줄만 포맷. 새 파일은 전체.
#            파일이 탭 들여쓰기면 UseTab: ForIndentation 으로 맞춥니다.
#    - C#  : dotnet format whitespace. 새 파일이거나, HEAD 버전이 이미 포맷 규칙을
#            만족하는 파일만 전체 포맷합니다 (레거시 파일은 포맷 전용 커밋 후 자동 대상이 됨).
# 포맷 실패는 작업을 막지 않습니다 (항상 exit 0).

# 5.1 에서 'Stop' 이면 네이티브 명령의 stderr 가 예외가 되므로 Continue 를 사용합니다.
$ErrorActionPreference = 'Continue'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

try {
    $payload = [Console]::In.ReadToEnd() | ConvertFrom-Json
} catch {
    exit 0
}

$filePath = $payload.tool_input.file_path
if (-not $filePath) { exit 0 }

$root = $env:CLAUDE_PROJECT_DIR
if (-not $root) { $root = $payload.cwd }
$root = [IO.Path]::GetFullPath($root).TrimEnd('\', '/')
$full = [IO.Path]::GetFullPath($filePath)

if (-not $full.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase)) { exit 0 }
if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { exit 0 }

$rel = $full.Substring($root.Length + 1) -replace '\\', '/'

# ── 1) Stop hook 용 기록 ──
$stateDir = Join-Path $root '.claude\.state'
if (-not (Test-Path $stateDir)) { New-Item -ItemType Directory -Force $stateDir | Out-Null }
$sessionId = if ($payload.session_id) { $payload.session_id } else { 'default' }
Add-Content -LiteralPath (Join-Path $stateDir "edited-$sessionId.txt") -Value $rel -Encoding UTF8

# ── 2) 포맷 대상 판별 ──
if ($rel -match '(^|/)(third_party|packages|build|bin|obj|publish|TestResults)/') { exit 0 }

$ext = [IO.Path]::GetExtension($full).ToLowerInvariant()
$isCpp = @('.cpp', '.cc', '.cxx', '.c', '.h', '.hpp', '.inl') -contains $ext
$isCs = $ext -eq '.cs'
if (-not ($isCpp -or $isCs)) { exit 0 }

Push-Location $root
try {
    git ls-files --error-unmatch -- $rel 2>$null | Out-Null
    $tracked = ($LASTEXITCODE -eq 0)

    if ($isCpp) {
        $clangFormat = (Get-Command clang-format -ErrorAction SilentlyContinue).Source
        if (-not $clangFormat) {
            $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
            if (Test-Path $vswhere) {
                $vsPath = & $vswhere -latest -prerelease -products * -property installationPath
                $candidate = Join-Path "$vsPath" 'VC\Tools\Llvm\x64\bin\clang-format.exe'
                if (Test-Path $candidate) { $clangFormat = $candidate }
            }
        }
        if (-not $clangFormat) { exit 0 }

        $lineArgs = @()
        if ($tracked) {
            foreach ($line in (git diff -U0 --no-color HEAD -- $rel)) {
                if ($line -match '^@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@') {
                    $start = [int]$Matches[1]
                    $count = if ($Matches[2]) { [int]$Matches[2] } else { 1 }
                    if ($count -gt 0) { $lineArgs += "--lines=$($start):$($start + $count - 1)" }
                }
            }
            if ($lineArgs.Count -eq 0) { exit 0 }
        }

        # 파일의 주 들여쓰기가 탭이면 탭을 유지합니다.
        $content = Get-Content -LiteralPath $full -Raw -Encoding UTF8
        $tabLines = ([regex]::Matches($content, '(?m)^\t')).Count
        $spaceLines = ([regex]::Matches($content, '(?m)^ {4}')).Count
        $styleArg = '--style=file'
        if ($tabLines -gt $spaceLines) {
            $tmpStyle = Join-Path $env:TEMP "claude-clang-format-tabs-$PID.yaml"
            $style = [IO.File]::ReadAllText((Join-Path $root '.clang-format'), [Text.Encoding]::UTF8)
            $style = $style -replace '(?m)^UseTab:.*$', 'UseTab: ForIndentation'
            [IO.File]::WriteAllText($tmpStyle, $style, (New-Object Text.UTF8Encoding($false)))
            $styleArg = "--style=file:$tmpStyle"
        }

        & $clangFormat -i $styleArg @lineArgs -- $full
        if ($tmpStyle) { Remove-Item -LiteralPath $tmpStyle -ErrorAction SilentlyContinue }
        exit 0
    }

    if ($isCs) {
        if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { exit 0 }

        $eligible = -not $tracked
        if ($tracked) {
            # HEAD 버전이 이미 규칙을 만족하는지 임시 폴더에서 확인
            $tmpDir = Join-Path $env:TEMP "claude-fmtcheck-$PID"
            New-Item -ItemType Directory -Force $tmpDir | Out-Null
            try {
                Copy-Item -LiteralPath (Join-Path $root '.editorconfig') -Destination $tmpDir
                $headFile = Join-Path $tmpDir 'Head.cs'
                # cmd 리다이렉션으로 바이트를 그대로 보존 (PowerShell 파이프는 인코딩/줄바꿈을 바꿈)
                cmd /c "git show `"HEAD:$rel`" > `"$headFile`" 2>nul"
                if ($LASTEXITCODE -eq 0) {
                    dotnet format whitespace $tmpDir --folder --include Head.cs --verify-no-changes 2>&1 | Out-Null
                    $eligible = ($LASTEXITCODE -eq 0)
                }
            } finally {
                Remove-Item -LiteralPath $tmpDir -Recurse -Force -ErrorAction SilentlyContinue
            }
        }

        if ($eligible) {
            dotnet format whitespace $root --folder --include $rel 2>&1 | Out-Null
        }
        exit 0
    }
} catch {
    # 포맷 실패로 작업을 막지 않습니다.
    exit 0
} finally {
    Pop-Location
}
