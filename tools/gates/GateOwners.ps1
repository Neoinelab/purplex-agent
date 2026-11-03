# 게이트 실패의 수정 담당(파일 소유권, docs/harness-guide.md 9.3절). 위에서부터 먼저 맞는 규칙을 씁니다.

$script:OwnerRules = @(
	@('^docs/specs/', 'spec-writer'),
	@('^purplex-agent/tests/Purplex\.Agent\.Architecture\.Tests/', '메인 세션(사람 승인)'),
	@('^(purplex-agent|purplex-rules|purplex-hostkit|purplex-ldap|purplex-rpc)/tests/|^contracts/', 'test-engineer'),
	@('^purplex-agent/src/Purplex\.Agent\.Core/', 'core-engineer'),
	@('^purplex-agent/src/|^install/.+\.cs$', 'adapter-engineer'),
	@('^(purplex-rules|purplex-hostkit|purplex-ldap|purplex-rpc)/', 'native-engineer'),
	@('^(tools|\.claude)/|^(AGENTS|CLAUDE)\.md$', '메인 세션(사람 승인)')
)

function Get-GateOwner
{
	param([string]$Path)
	$p = $Path -replace '\\', '/'
	foreach ($rule in $script:OwnerRules) { if ($p -match $rule[0]) { return $rule[1] } }
	'-'
}

# 검사 도구 출력에 나온 경로들의 담당(중복 없이)
function Get-OwnersFromText
{
	param([string]$Text)
	$paths = [regex]::Matches($Text, '(?:purplex-agent|purplex-rules|purplex-hostkit|purplex-ldap|purplex-rpc|install|docs|tools|contracts)/[^\s:,]+') | ForEach-Object { $_.Value }
	@($paths | ForEach-Object { Get-GateOwner $_ } | Where-Object { $_ -ne '-' } | Sort-Object -Unique)
}

# 테스트 대상이 실패했을 때: 그것이 검증하는 소스의 담당, 테스트 자체 결함이면 test-engineer
function Get-TestProjectOwner
{
	param([string]$Project)
	$owner = switch -Regex ($Project)
	{
		'Purplex\.Agent\.Core\.Tests$' { 'core-engineer'; break }
		'^purplex-agent/tests/' { 'adapter-engineer'; break }
		default { 'native-engineer' }
	}
	"$owner (테스트 결함이면 test-engineer)"
}
