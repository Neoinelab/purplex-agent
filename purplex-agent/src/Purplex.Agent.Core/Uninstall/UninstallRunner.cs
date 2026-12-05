using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>uninstall 명령의 입구(INS-003 BR-11·BR-12). 인수 모양, 계정 순서로 확인한 뒤에야 무언가를 바꾼다.</summary>
public sealed class UninstallRunner
{
    private const string LocalSystemSid = "S-1-5-18";
    private const string NotInstaller = "사용 오류: uninstall은 설치 프로그램만 실행합니다";

    private readonly SetupPaths _paths;
    private readonly UninstallPorts _ports;
    private readonly TimeProvider _clock;

    public UninstallRunner(SetupPaths paths, UninstallPorts ports, TimeProvider timeProvider)
    {
        _paths = paths;
        _ports = ports;
        _clock = timeProvider;
    }

    /// <param name="arguments">명령 이름 <c>uninstall</c> 뒤의 인수.</param>
    /// <param name="cancellationToken">기다리는 단계를 취소한다.</param>
    public async Task<UninstallOutcome> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var parsed = UninstallArgumentParser.Parse(arguments);
        if (parsed.Request is not { } request)
        {
            return UninstallOutcome.UsageError(parsed.UsageLine!);
        }

        // 손으로 실행해 보호가 풀리고 데이터가 지워지지 않게 한다.
        if (_ports.Account.Sid != LocalSystemSid)
        {
            return UninstallOutcome.UsageError(NotInstaller);
        }

        return request.Action switch
        {
            UninstallAction.Prepare => new UninstallMarkerCommands(_paths, _ports.Data).Prepare(),
            UninstallAction.Cancel => new UninstallMarkerCommands(_paths, _ports.Data).Cancel(),
            _ => await new UninstallCleanup(_paths, _ports, _clock)
                .RunAsync(KeepDataValue.Read(request.KeepData), cancellationToken).ConfigureAwait(false),
        };
    }
}
