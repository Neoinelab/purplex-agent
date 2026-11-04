namespace Purplex.Agent.Core.Settings;

/// <summary>PURPLEX_PROFILE 값을 프로필로 바꾼다. 없거나 비어 있으면 Local이다.</summary>
public static class AgentProfileParser
{
    public const string VariableName = "PURPLEX_PROFILE";

    public static ProfileParseResult Parse(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return new ProfileParseResult(AgentProfile.Local, null);
        }

        if (EnumText.TryParse<AgentProfile>(value, out var profile))
        {
            return new ProfileParseResult(profile, null);
        }

        var error = SettingsMessages.Invalid(VariableName, value, EnumText.Allowed<AgentProfile>());
        return new ProfileParseResult(null, error);
    }
}
