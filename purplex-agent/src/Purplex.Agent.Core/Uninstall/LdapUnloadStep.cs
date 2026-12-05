using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>
/// LDAP DLL에 빼기 신호를 켜고 LSASS에서 사라지기를 기다린다(INS-003 BR-22~BR-25). 결과는 기록 줄 하나다.
/// 신호를 켰다는 사실이 아니라 모듈 목록으로 빠졌는지를 판단한다.
/// </summary>
public sealed class LdapUnloadStep
{
    private readonly IUnloadTrigger _trigger;
    private readonly ILsassModuleList _modules;
    private readonly TimeProvider _clock;

    public LdapUnloadStep(IUnloadTrigger trigger, ILsassModuleList modules, TimeProvider timeProvider)
    {
        _trigger = trigger;
        _modules = modules;
        _clock = timeProvider;
    }

    public async Task<string> RunAsync(string dllPath, CancellationToken cancellationToken)
    {
        var reading = _modules.Read();
        // 목록을 읽지 못해도 DLL이 있을 수 있으므로 신호는 켜 본다.
        var openError = _trigger.OpenAndSet();
        if (reading.Paths is null)
        {
            return Unreadable(reading.ErrorCode);
        }

        if (!Holds(reading, dllPath))
        {
            return Done("LSASS에 DLL이 없습니다");
        }

        if (openError != 0)
        {
            return Warning($"빼기 신호를 열지 못했습니다: 오류 {PlatformFilterStepNames.Code(openError)}");
        }

        var settled = await HalfSecondPoll.UntilAsync(
            () =>
            {
                reading = _modules.Read();
                return reading.Paths is null || !Holds(reading, dllPath);
            },
            _clock,
            cancellationToken).ConfigureAwait(false);
        if (reading.Paths is null)
        {
            return Unreadable(reading.ErrorCode);
        }

        return settled ? Done(null) : Warning("30초 안에 빠지지 않았습니다. 재부팅하면 사라집니다");
    }

    private static bool Holds(LsassModulePaths reading, string dllPath) =>
        reading.Paths is { } paths && paths.Contains(dllPath, StringComparer.OrdinalIgnoreCase);

    private static string Unreadable(uint errorCode) =>
        Warning($"LSASS 모듈 목록을 읽지 못했습니다: 오류 {PlatformFilterStepNames.Code(errorCode)}");

    private static string Done(string? detail) => SetupStepResult.Done(UninstallStepNames.LdapUnload, detail).Lines[0];

    private static string Warning(string reason) => SetupStepResult.Warning(UninstallStepNames.LdapUnload, reason).Lines[0];
}
