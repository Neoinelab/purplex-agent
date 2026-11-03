# check-native-encoding(N3) 테스트. 실행: powershell -NoProfile -ExecutionPolicy Bypass -File tools\tests\Test-CheckNativeEncoding.ps1
# 바이트 메모: '다' = EB 8B A4 (마지막 A4가 CP949 선행 바이트로 남음), '가' = EA B0 80 (80은 선행 바이트가 아님)
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'check-native-encoding.ps1')

$script:Failed = 0
$script:Passed = 0

function Assert-True
{
	param([bool]$Condition, [string]$Name, [string]$Detail = '')
	if ($Condition) { $script:Passed++; return }
	$script:Failed++
	Write-Host "  FAIL: $Name $Detail" -ForegroundColor Red
}

function Lines { param([string]$Text) @(Get-SwallowedLines ([Text.Encoding]::UTF8.GetBytes($Text))) }

function Invoke-Encoding
{
	param([hashtable]$Files, [hashtable]$Debt = @{ Lines = @() })
	$root = Join-Path ([IO.Path]::GetTempPath()) ('native-encoding-' + [guid]::NewGuid().ToString('N'))
	foreach ($rel in $Files.Keys)
	{
		$full = Join-Path $root $rel
		New-Item -ItemType Directory -Force (Split-Path -Parent $full) | Out-Null
		$bytes = $Files[$rel]
		if ($bytes -is [string]) { $bytes = [Text.Encoding]::UTF8.GetBytes($bytes) }
		[IO.File]::WriteAllBytes($full, [byte[]]$bytes)
	}
	New-Item -ItemType Directory -Force $root | Out-Null
	try { @(Test-NativeEncoding $root $Debt) } finally { Remove-Item -Recurse -Force $root -ErrorAction SilentlyContinue }
}

$hazard = "int a;`n// 설명 다`nint b;`n"

# ---- 줄 판정 ----
Assert-True ((Lines "int a;`n// ascii only`nint b;`n").Count -eq 0) 'ASCII만 있으면 통과'
$l = Lines $hazard
Assert-True ($l.Count -eq 1 -and $l[0] -eq 2) '선행 바이트로 끝나는 주석 줄 + 다음 줄 코드 → 그 줄 번호' ($l -join ',')
Assert-True ((Lines "// 다다`nint b;`n").Count -eq 0) '짝이 맞게 끝나면 통과'
Assert-True ((Lines "// 가`nint b;`n").Count -eq 0) '마지막 바이트가 선행 바이트가 아니면 통과(글자 수가 아니라 바이트로 판정)'
Assert-True ((Lines "// 다.`nint b;`n").Count -eq 0) 'ASCII 문장부호로 끝내면 통과'
Assert-True ((Lines "// 다`n`nint b;`n").Count -eq 0) '다음 줄이 비어 있으면 통과'
Assert-True ((Lines "// 다`n    // next comment`nint b;`n").Count -eq 0) '다음 줄이 주석이면 통과'
Assert-True ((Lines "// 다`r`nint b;`r`n").Count -eq 0) 'CRLF면 CR이 먹히고 줄바꿈은 남아 통과'
Assert-True ((Lines "const char* s = `"다`";`nint b;`n").Count -eq 0) '문자열 안이어도 줄 끝이 ASCII면 통과'
Assert-True ((Lines "// 다").Count -eq 0) '마지막 줄은 삼킬 다음 줄이 없음'

# ---- 파일 범위 ----
Assert-True ((Invoke-Encoding @{ 'purplex-rpc/host/a.cpp' = $hazard }).Count -eq 1) '네이티브 소스의 위험 줄은 실패'
$p = @(Invoke-Encoding @{ 'purplex-rules/core/rules.h' = $hazard })
Assert-True ($p.Count -eq 1 -and $p[0] -match 'purplex-rules/core/rules\.h:2') '위반은 경로:줄로 보고' ($p -join '|')
Assert-True ((Invoke-Encoding @{ 'purplex-hostkit/core/x.h' = $hazard }).Count -eq 1) 'purplex-hostkit/ 도 검사'
Assert-True ((Invoke-Encoding @{ 'purplex-rpc/tests/main.cpp' = $hazard }).Count -eq 1) '테스트 소스도 검사(같이 컴파일됨)'
$bom = [byte[]](0xEF, 0xBB, 0xBF) + [Text.Encoding]::UTF8.GetBytes($hazard)
Assert-True ((Invoke-Encoding @{ 'purplex-rpc/a/b.cpp' = $bom }).Count -eq 0) 'BOM 있는 파일은 UTF-8로 읽히므로 통과'
Assert-True ((Invoke-Encoding @{ 'purplex-rpc/third_party/x/y.h' = $hazard; 'purplex-ldap/build/z.h' = $hazard }).Count -eq 0) 'vendored·빌드 산출물 제외'
Assert-True ((Invoke-Encoding @{ 'purplex-agent/src/X.cs' = $hazard; 'purplex-rpc/a/readme.txt' = $hazard }).Count -eq 0) '네이티브 소스가 아니면 제외'
Assert-True ((Invoke-Encoding @{ 'purplex-rpc/a/b.cpp' = $hazard } @{ Lines = @('purplex-rpc/a/b.cpp:2') }).Count -eq 0) '알려진 부채는 통과'
Assert-True ((Invoke-Encoding @{ 'purplex-rpc/a/b.cpp' = 'int a;' } @{ Lines = @('purplex-rpc/a/b.cpp:2') }).Count -eq 1) '해소된 부채가 남아 있으면 실패'

Write-Host "통과 $($script:Passed), 실패 $($script:Failed)"
exit ([int]($script:Failed -gt 0))
