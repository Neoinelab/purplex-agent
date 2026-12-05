namespace Purplex.Agent.Core.InstallSetup;

/// <summary>설치 입력값 7개를 속성, 기억한 값, 기본값 순서로 정한다(INS-003 BR-38~BR-42). 값은 기록 줄에 싣지 않는다.</summary>
internal static class SetupInputMerger
{
    // 비밀(토큰)과 이번 설치에서 한 번 할 일(함수 주소 계산)은 기억하지 않으므로 이 목록에 없다.
    public static IReadOnlyList<string> Names { get; } =
    [
        SetupPropertyNames.ServerPortalUrl, SetupPropertyNames.ProtectionMode, SetupPropertyNames.AgentProfile,
        SetupPropertyNames.AgentId, SetupPropertyNames.UseTls, SetupPropertyNames.GrpcTls, SetupPropertyNames.TlsCertDir,
    ];

    public static MergedSetupInputs Merge(IReadOnlyDictionary<string, string> properties, IReadOnlyDictionary<string, string> stored)
    {
        var inputs = new Dictionary<string, SetupInput>(StringComparer.Ordinal);
        var lines = new List<string>();
        foreach (var name in Names)
        {
            var remembered = stored.TryGetValue(name, out var value) && value.Length > 0 ? value : null;
            if (properties[name].Length > 0)
            {
                inputs[name] = new SetupInput(properties[name], SetupInputSource.Property);
            }
            else if (remembered is not null && SetupValueChecker.IsAllowed(name, remembered))
            {
                inputs[name] = new SetupInput(remembered, SetupInputSource.Registry);
            }
            else
            {
                // 손으로 바꾼 값 하나가 업그레이드를 되돌리지 않게 틀린 값은 버리고 기본값으로 간다.
                if (remembered is not null)
                {
                    lines.AddRange(SetupStepResult.Warning(SetupStepNames.PreviousInput, $"{name} 값이 올바르지 않아 쓰지 않습니다").Lines);
                }

                inputs[name] = new SetupInput(DefaultOf(name), SetupInputSource.Default);
            }
        }

        lines.AddRange(SetupStepResult.Done(SetupStepNames.PreviousInput, Summary(inputs)).Lines);
        return new MergedSetupInputs(inputs, lines);
    }

    private static string? DefaultOf(string name) =>
        name == SetupPropertyNames.AgentProfile ? nameof(Settings.AgentProfile.Production) : null;

    private static string Summary(Dictionary<string, SetupInput> inputs)
    {
        var restored = Names.Where(name => inputs[name].Source == SetupInputSource.Registry).ToList();
        var list = restored.Count == 0 ? string.Empty : ": " + string.Join(", ", restored);
        return $"가져온 값 {restored.Count}개{list}";
    }
}
