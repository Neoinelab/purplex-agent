using System.Globalization;

namespace Purplex.Agent.Core.LogRetention;

/// <summary>정리 대상 파일 이름에서 읽은 날짜와 압축 여부.</summary>
public sealed record RetentionFileName(DateOnly Date, bool IsCompressed);

/// <summary>
/// 폴더 하나의 파일 이름이 정리 대상인지 가린다(LOG-001 BR-5·BR-6). 지우는 일이라 날짜가 있는 이름만 받고, 비교는 대소문자를 가리지 않는다.
/// </summary>
public sealed class RetentionNameMatcher
{
    private const string CompressedSuffix = ".gz";
    private const string TemporarySuffix = ".gz.tmp";
    private const int DateLength = 8;
    private const int MinNumberLength = 3;

    private readonly IReadOnlyList<string> _prefixes;
    private readonly string _extension;
    private readonly bool _allowNumber;

    private RetentionNameMatcher(IReadOnlyList<string> prefixes, string extension, bool allowNumber)
    {
        _prefixes = prefixes;
        _extension = extension;
        _allowNumber = allowNumber;
    }

    /// <summary>LogPath 파일 이름 틀(예: agent-.log)의 앞부분·확장자를 쓴다. Serilog가 붙이는 번호도 받는다.</summary>
    public static RetentionNameMatcher ForMainLog(string logPath)
    {
        ArgumentNullException.ThrowIfNull(logPath);
        return new RetentionNameMatcher([Path.GetFileNameWithoutExtension(logPath)], Path.GetExtension(logPath), allowNumber: true);
    }

    /// <summary>ldap-sent-·rpc-sent- 기록 파일. 번호 붙은 이름은 만들지 않으므로 받지 않는다(COLL-001 BR-70).</summary>
    public static RetentionNameMatcher ForSentEvents() => new(["ldap-sent-", "rpc-sent-"], ".log", allowNumber: false);

    /// <summary>압축 파일 이름은 원래 이름 뒤에 .gz를 붙인 것이다(BR-8).</summary>
    public static string CompressedNameOf(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        return fileName + CompressedSuffix;
    }

    /// <summary>정리 대상이 아니면 null.</summary>
    public RetentionFileName? Match(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        var compressed = fileName.EndsWith(CompressedSuffix, StringComparison.OrdinalIgnoreCase);
        var plain = compressed ? fileName[..^CompressedSuffix.Length] : fileName;
        var date = ReadDate(plain);
        return date is null ? null : new RetentionFileName(date.Value, compressed);
    }

    /// <summary>지난 실행이 남긴 임시 압축 파일인가(BR-17). 이미 .gz인 이름의 임시 파일은 우리가 만들지 않으므로 아니다.</summary>
    public bool IsLeftoverTemporary(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        if (!fileName.EndsWith(TemporarySuffix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return Match(fileName[..^TemporarySuffix.Length]) is { IsCompressed: false };
    }

    private DateOnly? ReadDate(string name)
    {
        foreach (var prefix in _prefixes)
        {
            if (name.Length > prefix.Length + _extension.Length
                && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(_extension, StringComparison.OrdinalIgnoreCase))
            {
                return ParseMiddle(name[prefix.Length..^_extension.Length]);
            }
        }

        return null;
    }

    private DateOnly? ParseMiddle(string middle)
    {
        if (middle.Length < DateLength)
        {
            return null;
        }

        var text = middle[..DateLength];
        var rest = middle[DateLength..];
        var restOk = rest.Length == 0 || (_allowNumber && IsNumberPart(rest));
        if (!restOk || !text.All(char.IsAsciiDigit))
        {
            return null;
        }

        return DateOnly.TryParseExact(text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    }

    private static bool IsNumberPart(string rest) =>
        rest.Length >= 1 + MinNumberLength && rest[0] == '_' && rest[1..].All(char.IsAsciiDigit);
}
