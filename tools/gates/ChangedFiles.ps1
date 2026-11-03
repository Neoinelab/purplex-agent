# 검사 대상 변경 파일: 작업 트리(스테이징·미추적 포함)와, -Base 를 주면 <Base>...HEAD 커밋 변경까지.

function ConvertFrom-GitPorcelain
{
	param([string[]]$Lines)
	foreach ($line in @($Lines))
	{
		if (-not $line -or $line.Length -lt 4) { continue }
		$path = $line.Substring(3)
		if ($path -match ' -> ') { $path = ($path -split ' -> ')[-1] }
		$path = $path.Trim().Trim('"') -replace '\\', '/'
		if ($path.EndsWith('/')) { continue }
		$path
	}
}

# Request: Root, Base(선택)
function Get-ChangedFiles
{
	param([hashtable]$Request)
	$files = @(ConvertFrom-GitPorcelain @(& git -C $Request.Root -c core.quotepath=false status --porcelain=v1 -uall))
	if ($Request.Base)
	{
		$files += @(& git -C $Request.Root -c core.quotepath=false diff --name-only "$($Request.Base)...HEAD")
	}
	@($files | Where-Object { $_ } | Sort-Object -Unique)
}
