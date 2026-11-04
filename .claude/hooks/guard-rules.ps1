# PreToolUse 가드 판정(docs/harness-guide.md 13.3절). guard.ps1 이 부르고 tools\tests\Test-GuardRules.ps1 이 검증합니다.
# deny: 되돌릴 수 없거나 비밀이 대화로 나가는 호출. ask: 시스템 전역에 영향을 주거나 파일을 지우는 호출.
# 파일 생성·수정은 묻지 않습니다(사용자 위임 2026-11-04). 삭제만 사람이 확인합니다.

$script:ProtectedTargets ='^["'']?(\.|\.\.|/|~|\*|\./\*|\.\\\*|[A-Za-z]:[\\/]?|\$CLAUDE_PROJECT_DIR|(\.[\\/])?(purplex-agent|purplex-rules|purplex-ldap|purplex-rpc|purplex-hostkit|install|contracts|docs|tools|\.git|\.claude)[\\/]?)["'']?$'
$script:GitPrefix = '^git(\.exe)?(\s+-[Cc]\s+\S+)*\s+'

$script:SegmentRules = @(
	@{ Decision = 'deny'; Pattern = "$($script:GitPrefix)push\b.*\s(--force(-with-lease)?|-f)(\s|=|$)"; Reason = '강제 push는 원격 이력을 지웁니다. 필요하면 사람이 직접 실행합니다' },
	@{ Decision = 'deny'; Pattern = "$($script:GitPrefix)reset\b.*\s--hard\b"; Reason = 'git reset --hard는 작업 트리 변경을 되돌릴 수 없게 지웁니다' },
	@{ Decision = 'deny'; Pattern = "$($script:GitPrefix)clean\b.*\s(-[a-zA-Z]*f|--force)"; Reason = 'git clean은 미추적 파일을 되돌릴 수 없게 지웁니다' },
	@{ Decision = 'ask'; Pattern = '^(&\s*)?["'']?msiexec(\.exe)?\b'; Reason = 'MSI 설치·제거는 이 PC에 서비스와 LSASS 주입을 설치합니다. 사람이 확인합니다' },
	@{ Decision = 'ask'; Pattern = '^["'']?sc(\.exe)?["'']?\s+(\\\\\S+\s+)?(create|delete|config|start|stop|failure)\b'; Reason = '서비스 등록·제어는 시스템 전역 변경입니다' },
	@{ Decision = 'ask'; Pattern = '^(New|Remove|Start|Stop|Restart|Set)-Service\b'; Reason = '서비스 등록·제어는 시스템 전역 변경입니다' },
	@{ Decision = 'ask'; Pattern = '^(&\s*)?("[^"]*[\\/]|''[^'']*[\\/]|[^\s"'']*[\\/])?purplex-agent(\.exe)?["'']?(\s*$|\s+(?!(validate|injection|filters|offsets|status|--help|-h)\b)\S)'; Reason = 'purplex-agent.exe 를 읽기 전용 하위 명령 없이 실행하면 LSASS·RPC 프로세스에 DLL 을 넣고 WFP 필터를 바꿉니다' },
	@{ Decision = 'ask'; Pattern = '^dotnet(\.exe)?\s+run\b.*Purplex\.Agent\.Service'; Reason = '에이전트를 콘솔로 띄우면 이 PC 에서 주입·필터 등록이 시작될 수 있습니다' }
)

# 다시 만들 수 있는 빌드 산출물과 임시 폴더는 확인 없이 지웁니다. 단 .. 가 들어간 경로는 그 밖을 가리킬 수 있어 예외가 아닙니다.
# 임시 폴더는 경로 맨 앞(변수, /tmp, 사용자·Windows Temp)일 때만, build 는 저장소 최상위일 때만 인정합니다.
$script:DisposableTargets = '(?i)^["'']?(\$(tmp|temp)\b|\$env:(TEMP|TMP)\b|/tmp/|[A-Za-z]:[\\/]Users[\\/][^\\/]+[\\/]AppData[\\/]Local[\\/]Temp[\\/]|[A-Za-z]:[\\/]Windows[\\/]Temp[\\/]|(\.[\\/])?build([\\/]|["'']?$))|(^|[\\/])(bin|obj|TestResults)([\\/]|["'']?$)'
$script:RepoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..')).TrimEnd('\')
$script:TopFolders = '(purplex-agent|purplex-rules|purplex-ldap|purplex-rpc|purplex-hostkit|install|contracts|docs|tools|\.git|\.claude)'
# 셸 명령이 아닌 API 로 지우는 형태
$script:DeleteApi = '(?i)\[(System\.)?IO\.(File|Directory)\]::Delete\b|\bshutil\.rmtree\b|\bos\.(remove|unlink|rmdir)\b'
$script:ParentSegment = '(^|[\\/"''])\.\.([\\/"'']|$)'
# 삭제 명령 이름. 경로(/usr/bin/rm)·확장자(rm.exe)를 붙여도 같은 명령으로 봅니다.
$script:DeleteVerb = '(?:[^\s"''|;&]*[\\/])?(?:rm|unlink|Remove-Item|ri|rmdir|rd|del|erase)(?:\.exe)?'

function New-Decision { param([string]$Decision, [string]$Reason) @{ Decision = $Decision; Reason = "[harness] $Reason" } }

# heredoc·here-string 본문은 명령이 아니라 데이터(커밋 메시지, 파일 내용)이므로 검사에서 뺍니다.
function Remove-EmbeddedText
{
	param([string]$Command)
	$text = [regex]::Replace($Command, "(?s)<<-?\s*['""]?(\w+)['""]?.*?\n\1\b", '')
	[regex]::Replace($text, "(?s)@(['""])\r?\n.*?\r?\n\1@", '')
}

function Get-CommandSegments
{
	param([string]$Command)
	(Remove-EmbeddedText $Command) -split '(\r?\n|;|&&|\|\||\|)' | ForEach-Object { $_.Trim() } | Where-Object { $_ -and $_ -notmatch '^(\r?\n|;|&&|\|\||\|)$' }
}

function Test-TokenFileAccess
{
	param([string]$Text)
	$Text -match '(?i)ProgramData' -and $Text -match '(?i)\.portal-token'
}

# rm -r / Remove-Item -Recurse 의 대상 중 저장소 루트·최상위 폴더·드라이브 루트가 있는지
function Test-ProtectedRecursiveDelete
{
	param([string]$Segment)
	$isRm = $Segment -match '^(?:[^\s"'']*[\\/])?rm(?:\.exe)?\s' -and $Segment -match '\s(-[a-zA-Z]*[rR][a-zA-Z]*|--recursive)(\s|$)'
	$isRemoveItem = $Segment -match '(?i)^(?:[^\s"'']*[\\/])?(Remove-Item|ri|rmdir|rd|del)(?:\.exe)?\s' -and $Segment -match '(?i)\s-Recurse\b'
	if (-not ($isRm -or $isRemoveItem)) { return $false }
	$targets = @($Segment -split '\s+' | Select-Object -Skip 1 | Where-Object { $_ -notmatch '^-' })
	@($targets | Where-Object { $_ -match $script:ProtectedTargets -or $_ -match $script:ParentSegment -or (Test-RepoTopPath $_) }).Count -gt 0
}

# Git Bash 표기(/c/...)와 $CLAUDE_PROJECT_DIR 도 같은 위치로 판정하도록 Windows 절대 경로로 바꿉니다.
function ConvertTo-WindowsPath
{
	param([string]$Target)
	$path = $Target.Trim('"', "'") -replace '^\$\{?CLAUDE_PROJECT_DIR\}?', ($script:RepoRoot -replace '\\', '/')
	$path = [regex]::Replace($path, '^/([A-Za-z])(?=/|$)', { param($m) $m.Groups[1].Value + ':' })
	($path -replace '/', '\').TrimEnd('\')
}

# 저장소 안을 가리키는 절대 경로는 산출물 판정을 위해 .\ 상대 경로로 바꿉니다.
function ConvertTo-RepoRelative
{
	param([string]$Target)
	$path = ConvertTo-WindowsPath $Target
	$prefix = $script:RepoRoot + '\'
	if ($path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { return '.\' + $path.Substring($prefix.Length) }
	$Target
}

# 절대 경로로 쓴 저장소 루트·최상위 폴더인지
function Test-RepoTopPath
{
	param([string]$Target)
	$path = ConvertTo-WindowsPath $Target
	if (-not $path) { return $false }
	$root = [regex]::Escape($script:RepoRoot)
	$path -match "(?i)^$root(\\$($script:TopFolders))?$"
}

# 삭제 명령의 대상 중 산출물·임시 폴더가 아닌 것이 있는지. git rm --cached 는 파일을 남기므로 뺍니다.
# 다른 명령에 감싼 삭제(cmd /c del, powershell -Command, xargs rm, find -delete)는 대상을 알 수 없어 늘 확인합니다.
function Test-FileDelete
{
	param([string]$Segment)
	if ($Segment -match "$($script:GitPrefix)rm\s") { return $Segment -notmatch '\s--cached\b' }
	if ($Segment -match "(?i)^$($script:DeleteVerb)\s")
	{
		$targets = @($Segment -split '\s+' | Select-Object -Skip 1 | Where-Object { $_ -notmatch '^-' })
		return @($targets | Where-Object { (ConvertTo-RepoRelative $_) -notmatch $script:DisposableTargets -or $_ -match $script:ParentSegment }).Count -gt 0
	}
	$Segment -match "(?i)(^|[\s""'(])$($script:DeleteVerb)(\s|$)" -or $Segment -match '(?i)\s-delete\b' -or $Segment -match $script:DeleteApi
}

function Get-CommandDecision
{
	param([string]$Command)
	if (Test-TokenFileAccess (Remove-EmbeddedText $Command)) { return New-Decision 'deny' '포털 토큰 파일 내용은 대화로 읽거나 출력하지 않습니다' }
	$ask = $null
	foreach ($segment in (Get-CommandSegments $Command))
	{
		if (Test-ProtectedRecursiveDelete $segment) { return New-Decision 'deny' '저장소 루트·최상위 폴더·드라이브의 재귀 삭제는 막습니다. 필요하면 사람이 직접 실행합니다' }
		if ((Test-FileDelete $segment) -and -not $ask) { $ask = New-Decision 'ask' '파일 삭제는 사용자 확인이 필요합니다(산출물·임시 폴더 제외)' }
		foreach ($rule in $script:SegmentRules)
		{
			if ($segment -notmatch $rule.Pattern) { continue }
			if ($rule.Decision -eq 'deny') { return New-Decision 'deny' $rule.Reason }
			if (-not $ask) { $ask = New-Decision 'ask' $rule.Reason }
		}
	}
	$ask
}

# Call: ToolName, ToolInput(hook 입력의 tool_input). 결과: $null(허용) 또는 @{ Decision = deny|ask; Reason }
function Get-GuardDecision
{
	param([hashtable]$Call)
	$in = $Call.ToolInput
	switch ($Call.ToolName)
	{
		{ $_ -in 'Bash', 'PowerShell' } { return Get-CommandDecision ([string]$in.command) }
		{ $_ -in 'Read', 'Grep' }
		{
			$path = [string]$(if ($in.file_path) { $in.file_path } else { $in.path })
			if (Test-TokenFileAccess $path) { return New-Decision 'deny' '포털 토큰 파일 내용은 대화로 읽거나 출력하지 않습니다' }
			return $null
		}
	}
	$null
}
