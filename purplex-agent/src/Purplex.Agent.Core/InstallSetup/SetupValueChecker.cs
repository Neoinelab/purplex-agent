using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.InstallSetup;

/// <summary>속성 값 하나씩 BR-14 표로 검증한다. 틀린 값은 오류 줄로 모으고, 호출 순서가 줄 순서다.</summary>
internal sealed class SetupValueChecker
{
    private const string BoolAllowed = "1, 0, true, false";
    private readonly IReadOnlyDictionary<string, string> _values;
    private readonly List<string> _errors = [];

    public SetupValueChecker(IReadOnlyDictionary<string, string> values)
    {
        _values = values;
    }

    public IReadOnlyList<string> Errors => _errors;

    /// <summary>기억해 둔 설치 입력값 하나가 속성과 같은 허용 범위인지 본다(INS-003 BR-42). 오류 줄은 만들지 않는다.</summary>
    public static bool IsAllowed(string name, string value)
    {
        var checker = new SetupValueChecker(new Dictionary<string, string>(StringComparer.Ordinal) { [name] = value });
        _ = name switch
        {
            SetupPropertyNames.ServerPortalUrl => checker.Url(),
            SetupPropertyNames.ProtectionMode => checker.Mode(),
            SetupPropertyNames.AgentProfile => checker.Profile(),
            SetupPropertyNames.AgentId => checker.AgentId(),
            SetupPropertyNames.TlsCertDir => checker.CertificateDirectory(),
            _ => checker.Switch(name)?.ToString(),
        };
        return checker.Errors.Count == 0;
    }

    public string? Url()
    {
        var value = _values[SetupPropertyNames.ServerPortalUrl];
        var valid = value.Length == 0 || PortalUrlRule.IsPlainHttpUrl(value);
        return Accept(new Rule(SetupPropertyNames.ServerPortalUrl, PortalUrlRule.AllowedText), value, valid) && value.Length > 0 ? value : null;
    }

    public string? Mode() => Enumerated<ProtectionMode>(SetupPropertyNames.ProtectionMode, optional: true);

    public string Profile() => Enumerated<AgentProfile>(SetupPropertyNames.AgentProfile, optional: false) ?? string.Empty;

    public string? AgentId()
    {
        var value = _values[SetupPropertyNames.AgentId];
        var valid = value.Length == 0 || !string.IsNullOrWhiteSpace(value);
        return Accept(new Rule(SetupPropertyNames.AgentId, "auto 또는 비어 있지 않은 이름"), value, valid) && value.Length > 0 ? value : null;
    }

    public bool? Switch(string name)
    {
        var value = _values[name];
        var on = value is "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
        var off = value is "0" || value.Equals("false", StringComparison.OrdinalIgnoreCase);
        Accept(new Rule(name, BoolAllowed), value, value.Length == 0 || on || off);
        return on || off ? on : null;
    }

    /// <summary>빈 값이면 null이다. 값을 준 경우에만 절대 경로여야 한다.</summary>
    public string? CertificateDirectory()
    {
        var value = _values[SetupPropertyNames.TlsCertDir];
        var valid = value.Length == 0 || Path.IsPathFullyQualified(value);
        return Accept(new Rule(SetupPropertyNames.TlsCertDir, "절대 경로"), value, valid) && value.Length > 0 ? value : null;
    }

    public bool OffsetExtraction()
    {
        var value = _values[SetupPropertyNames.RunOffsetExtraction];
        return Accept(new Rule(SetupPropertyNames.RunOffsetExtraction, "0, 1"), value, value is "" or "0" or "1") && value == "1";
    }

    public string? Token()
    {
        var value = _values[SetupPropertyNames.PortalToken];
        if (value.Length == 0)
        {
            return null;
        }

        var token = PortalTokenParser.Parse(value);
        if (token is null)
        {
            _errors.Add(SettingsMessages.Invalid(SetupPropertyNames.PortalToken, "(숨김)", "공백·제어 문자가 없는 글자"));
        }

        return token?.Reveal();
    }

    private string? Enumerated<T>(string name, bool optional)
        where T : struct, Enum
    {
        var value = _values[name];
        if (optional && value.Length == 0)
        {
            return null;
        }

        if (EnumText.TryParse<T>(value, out var parsed))
        {
            return parsed.ToString();
        }

        _errors.Add(SettingsMessages.Invalid(name, value, EnumText.Allowed<T>()));
        return null;
    }

    private bool Accept(Rule rule, string value, bool valid)
    {
        if (!valid)
        {
            _errors.Add(SettingsMessages.Invalid(rule.Name, value, rule.Allowed));
        }

        return valid;
    }

    private readonly record struct Rule(string Name, string Allowed);
}
