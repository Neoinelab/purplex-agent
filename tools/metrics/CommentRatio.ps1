# R3: 주석 비율. 주석만 있는 줄 / 비어 있지 않은 줄 (백분율, 정수).
# 주석만 있는 줄 = 원문에 글자가 있지만 Remove-NonCode 결과는 비어 있고, 전처리기(#) 줄이 아닌 줄.
# (문자열만 있는 줄도 같은 모양이지만 드물어서 구분하지 않습니다.)
# 짧은 파일은 비율이 쉽게 튀므로 비어 있지 않은 줄이 $script:MinCommentRatioLines 이상인 파일만 검사합니다.
$script:MaxCommentPercent = 70
$script:MinCommentRatioLines = 30

function Get-CommentPercent
{
	param([string]$Text, [string]$Stripped)
	$original = $Text.Split("`n")
	$code = $Stripped.Split("`n")
	$nonBlank = 0
	$commentOnly = 0
	for ($i = 0; $i -lt $original.Length; $i++)
	{
		$line = $original[$i].Trim()
		if ($line.Length -eq 0) { continue }
		$nonBlank++
		if ($line.StartsWith('#')) { continue }
		if ($code[$i].Trim().Length -eq 0) { $commentOnly++ }
	}
	if ($nonBlank -lt $script:MinCommentRatioLines) { return $null }
	[int][Math]::Floor($commentOnly * 100 / $nonBlank)
}
