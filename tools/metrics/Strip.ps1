# 소스에서 주석·문자열·문자 리터럴·전처리기 줄의 내용을 공백으로 지웁니다.
# 길이와 줄바꿈 위치는 그대로 유지하므로 인덱스/줄 번호가 원본과 일치합니다.
# 상태 기계가 필요해 정규식 대신 작은 C# 헬퍼로 구현했습니다 (Add-Type, 프로세스당 1회 컴파일).
if (-not ([System.Management.Automation.PSTypeName]'MetricsStripper').Type)
{
	Add-Type -TypeDefinition @'
using System;

public static class MetricsStripper
{
	public static string Strip(string t, bool cpp)
	{
		char[] o = t.ToCharArray();
		int n = t.Length, i = 0;
		bool lineStart = true;
		while (i < n)
		{
			char c = t[i];
			if (c == '\n') { lineStart = true; i++; continue; }
			if (c == ' ' || c == '\t' || c == '\r') { i++; continue; }
			if (lineStart && c == '#') { i = Directive(t, o, i); continue; }
			lineStart = false;
			if (c == '/' && i + 1 < n && t[i + 1] == '/') { i = ToLineEnd(t, o, i); continue; }
			if (c == '/' && i + 1 < n && t[i + 1] == '*') { i = BlockComment(t, o, i); continue; }
			if (c == '"') { i = cpp ? CppString(t, o, i) : CsString(t, o, i); continue; }
			if (c == '\'') { i = CharLiteral(t, o, i, cpp); continue; }
			i++;
		}
		return new string(o);
	}

	static void Blank(string t, char[] o, int k)
	{
		if (t[k] != '\n' && t[k] != '\r') o[k] = ' ';
	}

	static int ToLineEnd(string t, char[] o, int i)
	{
		while (i < t.Length && t[i] != '\n') { Blank(t, o, i); i++; }
		return i;
	}

	static int Directive(string t, char[] o, int i)
	{
		int n = t.Length;
		while (i < n)
		{
			if (t[i] == '\n')
			{
				int p = i - 1;
				if (p >= 0 && t[p] == '\r') p--;
				if (p < 0 || t[p] != '\\') break;
			}
			Blank(t, o, i);
			i++;
		}
		return i;
	}

	static int BlockComment(string t, char[] o, int i)
	{
		int n = t.Length;
		Blank(t, o, i); Blank(t, o, i + 1);
		i += 2;
		while (i < n && !(t[i] == '*' && i + 1 < n && t[i + 1] == '/')) { Blank(t, o, i); i++; }
		if (i < n) { Blank(t, o, i); if (i + 1 < n) Blank(t, o, i + 1); i += 2; }
		return Math.Min(i, n);
	}

	static int CsString(string t, char[] o, int i)
	{
		int n = t.Length;
		if (i + 2 < n && t[i + 1] == '"' && t[i + 2] == '"') return RawString(t, o, i);
		bool verbatim = false, interp = false;
		for (int k = i - 1; k >= 0 && k >= i - 2; k--)
		{
			if (t[k] == '@') verbatim = true; else if (t[k] == '$') interp = true; else break;
		}
		int j = i + 1;
		while (j < n)
		{
			char ch = t[j];
			if (interp && ch == '{')
			{
				if (j + 1 < n && t[j + 1] == '{') { Blank(t, o, j); Blank(t, o, j + 1); j += 2; continue; }
				j = Hole(t, o, j);
				continue;
			}
			if (verbatim && ch == '"')
			{
				if (j + 1 < n && t[j + 1] == '"') { o[j] = ' '; o[j + 1] = ' '; j += 2; continue; }
				return j + 1;
			}
			if (!verbatim && ch == '\\' && j + 1 < n) { Blank(t, o, j); Blank(t, o, j + 1); j += 2; continue; }
			if (!verbatim && ch == '"') return j + 1;
			if (!verbatim && ch == '\n') return j;
			Blank(t, o, j);
			j++;
		}
		return n;
	}

	static int Hole(string t, char[] o, int j)
	{
		int n = t.Length, depth = 0;
		while (j < n)
		{
			char ch = t[j];
			if (ch == '"') { j = CsString(t, o, j); continue; }
			if (ch == '{') depth++;
			if (ch == '}') depth--;
			Blank(t, o, j);
			j++;
			if (depth == 0) return j;
		}
		return n;
	}

	static int RawString(string t, char[] o, int i)
	{
		int n = t.Length, q = 0;
		while (i + q < n && t[i + q] == '"') q++;
		string close = new string('"', q);
		int end = t.IndexOf(close, i + q, StringComparison.Ordinal);
		int stop = end < 0 ? n : end + q;
		for (int k = i + q; k < (end < 0 ? n : end); k++) Blank(t, o, k);
		return stop;
	}

	static int CppString(string t, char[] o, int i)
	{
		int n = t.Length;
		if (i > 0 && t[i - 1] == 'R')
		{
			int open = t.IndexOf('(', i + 1);
			if (open > 0 && open - i <= 17)
			{
				string term = ")" + t.Substring(i + 1, open - i - 1) + "\"";
				int end = t.IndexOf(term, open, StringComparison.Ordinal);
				int stop = end < 0 ? n : end + term.Length;
				for (int k = i + 1; k < (end < 0 ? n : end + term.Length - 1); k++) Blank(t, o, k);
				return stop;
			}
		}
		int j = i + 1;
		while (j < n)
		{
			char ch = t[j];
			if (ch == '\\' && j + 1 < n) { Blank(t, o, j); Blank(t, o, j + 1); j += 2; continue; }
			if (ch == '"') return j + 1;
			if (ch == '\n') return j;
			Blank(t, o, j);
			j++;
		}
		return n;
	}

	static bool IsHex(char c) { return Uri.IsHexDigit(c); }

	static int CharLiteral(string t, char[] o, int i, bool cpp)
	{
		int n = t.Length;
		if (cpp && i > 0 && i + 1 < n && IsHex(t[i - 1]) && IsHex(t[i + 1])) return i + 1;
		int j = i + 1;
		if (j < n && t[j] == '\\') j += 2;
		else j++;
		int limit = Math.Min(n, i + 12);
		while (j < limit && t[j] != '\'' && t[j] != '\n') j++;
		if (j >= limit || t[j] != '\'') return i + 1;
		for (int k = i + 1; k < j; k++) Blank(t, o, k);
		return j + 1;
	}
}
'@
}

function Remove-NonCode
{
	param([string]$Text, [string]$Language)
	[MetricsStripper]::Strip($Text, ($Language -eq 'cpp'))
}
