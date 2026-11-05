# check-doc-wording 테스트. 실행: powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-CheckDocWording.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'check-doc-wording.ps1')

$script:Failed = 0
$script:Passed = 0

function Assert-True
{
	param([bool]$Condition, [string]$Name, [string]$Detail = '')
	if ($Condition) { $script:Passed++; return }
	$script:Failed++
	Write-Host "  FAIL: $Name $Detail" -ForegroundColor Red
}

$words = @(@{ Word = '어려운말'; Plain = '쉬운 말' }, @{ Word = '두 낱말'; Plain = '한 낱말' })

# 결과가 하나면 PowerShell 이 배열을 풀어 해시테이블의 키 개수를 세게 되므로 배열로 감싸 돌려줍니다.
function Hits { param([string]$Text) , @(Find-HardWords @{ Text = $Text; Words = $words }) }

function Invoke-Wording
{
	param([hashtable]$Files)
	$root = Join-Path ([IO.Path]::GetTempPath()) ('doc-wording-' + [guid]::NewGuid().ToString('N'))
	New-Item -ItemType Directory -Force $root | Out-Null
	foreach ($rel in $Files.Keys)
	{
		$full = Join-Path $root $rel
		New-Item -ItemType Directory -Force (Split-Path -Parent $full) | Out-Null
		[IO.File]::WriteAllText($full, $Files[$rel], (New-Object Text.UTF8Encoding $false))
	}
	try { @(Test-DocWording @{ BaseDir = $root; Words = $words }) } finally { Remove-Item -Recurse -Force $root -ErrorAction SilentlyContinue }
}

# ---- 문장 판정 ----
Assert-True ((Hits "쉬운 문장입니다.`n").Count -eq 0) '목록에 없는 말만 있으면 통과'
$h = Hits "첫 줄`n이 문서는 어려운말을 씁니다.`n"
Assert-True ($h.Count -eq 1 -and $h[0].Line -eq 2 -and $h[0].Word -eq '어려운말' -and $h[0].Plain -eq '쉬운 말') '일반 문장의 말은 줄 번호·바꿀 말과 함께 보고'
Assert-True ((Hits "두 낱말 예`n").Count -eq 1) '띄어쓰기가 있는 말도 찾음'
Assert-True ((Hits "| 어려운말 | 값 |`n").Count -eq 1) '표 칸도 문장으로 검사'
Assert-True ((Hits "## 어려운말 제목`n").Count -eq 1) '제목도 문장으로 검사'
Assert-True ((Hits "어려운말과 어려운말`n").Count -eq 1) '한 줄의 같은 말은 한 번만 보고'
Assert-True ((Hits "어려운말과 두 낱말`n").Count -eq 2) '한 줄의 다른 말은 각각 보고'
Assert-True ((Hits "이것은 대어려운말입니다`n").Count -eq 0) '다른 낱말의 일부면 제외(대표지만의 표지, 수정본의 정본)'
Assert-True ((Hits "(어려운말)과 어려운말을`n").Count -eq 1) '낱말 앞이 문장부호나 공백이면 찾음'

# ---- 검사하지 않는 곳 ----
Assert-True ((Hits "말 ``어려운말`` 설명`n").Count -eq 0) '인라인 코드는 제외'
Assert-True ((Hits "표기 ```` ``N 어려운말 ```` 끝`n").Count -eq 0) '이중 백틱 인라인 코드는 제외(안에 백틱이 있어도)'
Assert-True ((Hits "표기 ```` ``N ```` 다음 어려운말 그리고 ``값```n").Count -eq 1) '이중 백틱 뒤의 문장은 검사(백틱 짝을 잘못 맞추지 않음)'
Assert-True ((Hits "오류 `"어려운말 오류`" 출력`n").Count -eq 0) '큰따옴표 안은 제외(출력 문자열)'
Assert-True ((Hits "``````text`n어려운말`n```````n").Count -eq 0) '코드 블록은 제외'
Assert-True ((Hits "``````gherkin`n어려운말`n```````n어려운말`n").Count -eq 1) '코드 블록이 끝나면 다시 검사'
Assert-True ((Hits "````````text`n``````gherkin`n어려운말`n``````gherkin`n어려운말`n```````````n어려운말`n").Count -eq 1) '네 개짜리 백틱 블록은 같은 길이로 닫힘(안의 세 개짜리는 닫는 줄이 아님)'
Assert-True ((Hits "## 변경 이력 규칙`n어려운말`n").Count -eq 1) '제목이 정확히 변경 이력이 아니면 검사'
Assert-True ((Hits "## 12. 변경 이력`n어려운말`n").Count -eq 0) '번호가 붙은 변경 이력 절도 제외'
Assert-True ((Hits "## 변경 이력`n`n| 날짜 | 어려운말 |`n").Count -eq 0) '변경 이력 절은 제외(지난 기록)'
Assert-True ((Hits "## 변경 이력`n어려운말`n## 다음 절`n어려운말`n").Count -eq 1) '같은 수준 제목이 나오면 변경 이력 절이 끝남'
Assert-True ((Hits "## 변경 이력`n### 2026년`n어려운말`n# 다음 장`n어려운말`n").Count -eq 1) '더 낮은 수준 제목은 변경 이력 절 안'

# ---- 파일 범위 ----
$bad = "어려운말`n"
$p = @(Invoke-Wording @{ 'docs/dev/a.md' = $bad })
Assert-True ($p.Count -eq 1 -and $p[0] -match 'docs/dev/a\.md:1' -and $p[0] -match '어려운말' -and $p[0] -match '쉬운 말') '위반은 경로:줄과 바꿀 말로 보고' ($p -join '|')
Assert-True ((Invoke-Wording @{ 'docs/specs/X-001/spec.md' = $bad }).Count -eq 1) '하위 폴더의 스펙도 검사'
Assert-True ((Invoke-Wording @{ 'docs/specs/_template/spec.md' = $bad }).Count -eq 1) '템플릿도 검사(새 문서의 출발점)'
Assert-True ((Invoke-Wording @{ 'docs/a.txt' = $bad; 'README.md' = $bad; 'tools/a.md' = $bad }).Count -eq 0) 'docs 밖이나 Markdown이 아니면 제외'
$p = @(Invoke-Wording @{ 'docs/dev/open.md' = "문장`n``````text`n어려운말`n" })
Assert-True ($p.Count -eq 1 -and $p[0] -match 'docs/dev/open\.md:2' -and $p[0] -match '닫히지') '닫히지 않은 코드 블록은 뒤 문장을 못 보므로 실패로 보고' ($p -join '|')
Assert-True ((Invoke-Wording @{ 'docs/dev/a.md' = "쉬운 문장`n" }).Count -eq 0) '깨끗한 문서는 통과'
Assert-True ((@(Test-DocWording @{ BaseDir = (Join-Path ([IO.Path]::GetTempPath()) 'no-such-doc-root'); Words = $words })).Count -eq 0) 'docs 폴더가 없으면 통과'

# ---- 목록 파일 ----
$listPath = Join-Path ([IO.Path]::GetTempPath()) ('hard-words-' + [guid]::NewGuid().ToString('N') + '.txt')
[IO.File]::WriteAllText($listPath, "# 설명`n`n가나 => 다라, 마바`n사아=>자차`n", (New-Object Text.UTF8Encoding $false))
try { $list = @(Read-HardWords $listPath) } finally { Remove-Item -LiteralPath $listPath -ErrorAction SilentlyContinue }
Assert-True ($list.Count -eq 2 -and $list[0].Word -eq '가나' -and $list[0].Plain -eq '다라, 마바' -and $list[1].Word -eq '사아' -and $list[1].Plain -eq '자차') '목록은 주석·빈 줄을 빼고 "말 => 쉬운 말"로 읽음' ($list.Count)
$real = @(Read-HardWords $DefaultWordList)
Assert-True ($real.Count -gt 0 -and @($real | Where-Object { $_.Word -eq '정본' }).Count -eq 1) '저장소 목록을 읽을 수 있음(UTF-8 한글)'

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
