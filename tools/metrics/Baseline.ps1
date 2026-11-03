# baseline(ratchet): 기존 위반을 동결하고, 신규 위반과 악화만 실패로 봅니다.
# 파일 형식: { version, limits, r1: { 경로: 줄수 }, r2: { "경로::함수명#순번": 파라미터수 }, r3: { 경로: 주석비율% } }
# r3 키가 없는 baseline은 R3를 강제하지 않으며, 다음 -Mode Update가 현재 값을 한 번 채택합니다(규칙 도입 시점).
$script:MaxFileLines = 300

function ConvertTo-Hashtable
{
	param($Object)
	$table = @{}
	if ($null -ne $Object) { foreach ($p in $Object.PSObject.Properties) { $table[$p.Name] = [int]$p.Value } }
	$table
}

function Read-Baseline
{
	param([string]$Path)
	if (-not (Test-Path -LiteralPath $Path)) { return $null }
	$json = Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json
	$r3 = if ($json.PSObject.Properties.Name -contains 'r3') { ConvertTo-Hashtable $json.r3 } else { $null }
	@{ R1 = (ConvertTo-Hashtable $json.r1); R2 = (ConvertTo-Hashtable $json.r2); R3 = $r3 }
}

function ConvertTo-SortedMap
{
	param([hashtable]$Table)
	$sorted = [ordered]@{}
	foreach ($k in ($Table.Keys | Sort-Object { $_.ToLowerInvariant() })) { $sorted[$k] = $Table[$k] }
	$sorted
}

function Write-Baseline
{
	param([string]$Path, [hashtable]$Snapshot)
	$doc = [ordered]@{
		version = 1
		limits  = [ordered]@{ maxFileLines = $script:MaxFileLines; maxParams = $script:MaxParams }
		r1      = ConvertTo-SortedMap $Snapshot.R1
		r2      = ConvertTo-SortedMap $Snapshot.R2
		r3      = ConvertTo-SortedMap $Snapshot.R3
	}
	$json = $doc | ConvertTo-Json -Depth 4
	[IO.File]::WriteAllText($Path, $json + "`n", (New-Object Text.UTF8Encoding $false))
}

function Compare-Rule
{
	param([hashtable]$Current, [hashtable]$Base, [string]$Rule)
	foreach ($key in ($Current.Keys | Sort-Object))
	{
		if (-not $Base.ContainsKey($key)) { "[FAIL] $Rule $key  $($Current[$key]) (신규 위반)"; continue }
		if ($Current[$key] -gt $Base[$key]) { "[FAIL] $Rule $key  $($Base[$key]) -> $($Current[$key]) (baseline 대비 증가 불가)" }
	}
}

# 반환: @{ Failures = string[]; Improved = int }  ($Full 이면 사라진/줄어든 baseline 항목도 개선으로 셉니다)
function Compare-MetricsToBaseline
{
	param([hashtable]$Snapshot, [hashtable]$Baseline, [bool]$Full)
	$failures = @()
	$failures += @(Compare-Rule $Snapshot.R1 $Baseline.R1 'R1(파일 줄 수)')
	$failures += @(Compare-Rule $Snapshot.R2 $Baseline.R2 'R2(파라미터 수)')
	$pairs = @(@($Snapshot.R1, $Baseline.R1), @($Snapshot.R2, $Baseline.R2))
	if ($null -ne $Baseline.R3)
	{
		$failures += @(Compare-Rule $Snapshot.R3 $Baseline.R3 'R3(주석 비율 %)')
		$pairs += , @($Snapshot.R3, $Baseline.R3)
	}
	$failures += @($Snapshot.Errors | ForEach-Object { "[FAIL] $_" })
	$improved = 0
	if ($Full)
	{
		foreach ($pair in $pairs)
		{
			foreach ($k in $pair[1].Keys) { if (-not $pair[0].ContainsKey($k) -or $pair[0][$k] -lt $pair[1][$k]) { $improved++ } }
		}
	}
	@{ Failures = @($failures | Where-Object { $_ }); Improved = $improved }
}
