namespace Purplex.Agent.Service.Bootstrap;

/// <summary>환경 변수 사본에서 PURPLEX_ 접두어 항목만 골라 구성 키(Agent:LogLevel)로 바꾼다.</summary>
internal sealed record EnvironmentLayer(string? ProfileValue, IReadOnlyDictionary<string, string?> Values)
{
    private const string Prefix = "PURPLEX_";
    private const string ProfileName = "PROFILE";

    public static EnvironmentLayer From(IReadOnlyDictionary<string, string> variables)
    {
        string? profile = null;
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in variables)
        {
            if (!name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) || name.Length == Prefix.Length)
            {
                continue;
            }

            var key = name[Prefix.Length..];
            if (key.Equals(ProfileName, StringComparison.OrdinalIgnoreCase))
            {
                profile = value;
            }
            else
            {
                values[key.Replace("__", ":", StringComparison.Ordinal)] = value;
            }
        }

        return new EnvironmentLayer(profile, values);
    }
}
