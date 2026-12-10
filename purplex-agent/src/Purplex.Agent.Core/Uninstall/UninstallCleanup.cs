using System.Text;
using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>
/// <c>uninstall cleanup</c>의 단계 순서, 종료 코드, 제거 기록(INS-003 BR-14~BR-21). 어떤 단계가 경고로 끝나도 다음 단계를 한다.
/// 서비스를 시작하거나 멈추지 않고 재부팅을 요청하지 않는다.
/// </summary>
internal sealed class UninstallCleanup
{
    private const string LdapDllFileName = "purplex-ldap.dll";
    private const string WarningPrefix = "경고: ";
    private const int WarningCode = 1;

    private readonly SetupPaths _paths;
    private readonly UninstallPorts _ports;
    private readonly TimeProvider _clock;

    public UninstallCleanup(SetupPaths paths, UninstallPorts ports, TimeProvider clock)
    {
        _paths = paths;
        _ports = ports;
        _clock = clock;
    }

    public async Task<UninstallOutcome> RunAsync(KeepDataReading keep, CancellationToken cancellationToken)
    {
        var lines = new List<string>();
        if (keep.WarningLine is { } warning)
        {
            lines.Add(warning);
        }

        var service = await new ServiceStopStep(_ports.Machine.Service, _clock).RunAsync(cancellationToken).ConfigureAwait(false);
        lines.AddRange(service.Step.Lines);
        var steps = new SingleCallRemovalSteps(_paths, _ports);
        lines.AddRange(Guarded(UninstallStepNames.Marker, steps.Marker));
        lines.AddRange(await UnloadAsync(cancellationToken).ConfigureAwait(false));
        lines.AddRange(Guarded(UninstallStepNames.PlatformFilters, steps.PlatformFilters));
        lines.AddRange(Guarded(UninstallStepNames.PortalToken, steps.PortalToken));
        lines.AddRange(DataCleanup(service.Stopped, keep.KeepsData));
        lines.AddRange(Guarded(UninstallStepNames.InstallSettings, () => steps.InstallSettings(keep.KeepsData)));
        lines.AddRange(Guarded(UninstallStepNames.EventSource, steps.EventSource));
        return Finish(lines, keep.KeepsData);
    }

    // 포트가 던진 예외 메시지에는 무엇이 실릴지 알 수 없어 형식 이름만 남긴다.
    private static IReadOnlyList<string> Guarded(string step, Func<SetupStepResult> run)
    {
        try
        {
            return run().Lines;
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return SetupStepResult.Warning(step, exception.GetType().Name).Lines;
        }
    }

    private async Task<IReadOnlyList<string>> UnloadAsync(CancellationToken cancellationToken)
    {
        try
        {
            var step = new LdapUnloadStep(_ports.Protection.Unload, _ports.Protection.Modules, _clock);
            return [await step.RunAsync(Path.Combine(_paths.InstallDirectory, LdapDllFileName), cancellationToken).ConfigureAwait(false)];
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return SetupStepResult.Warning(UninstallStepNames.LdapUnload, exception.GetType().Name).Lines;
        }
    }

    // 아직 도는 서비스가 쓰는 파일은 지우지 않는다.
    private IReadOnlyList<string> DataCleanup(bool serviceStopped, bool keepsData)
    {
        if (!serviceStopped)
        {
            return SetupStepResult.Warning(UninstallStepNames.Data, "서비스가 멈추지 않아 건너뜁니다").Lines;
        }

        var step = new DataCleanupStep(_paths, _ports.Data);
        return Guarded(UninstallStepNames.Data, () => step.Run(keepsData));
    }

    // 문제없이 데이터를 지웠으면 폴더까지 없앤다. 경고가 있으면 원인을 볼 수 있게 제거 기록을 남긴다(INS-003 BR-21).
    private UninstallOutcome Finish(List<string> lines, bool keepsData)
    {
        var code = lines.Any(line => line.StartsWith(WarningPrefix, StringComparison.Ordinal)) ? WarningCode : 0;
        lines.Add($"종료 코드 {code}");
        TryWriteLog(lines, removesFolder: !keepsData && code == 0);
        return new UninstallOutcome(code, lines, []);
    }

    // 믿을 수 없는 폴더에는 기록도 쓰지 않는다. 못 써도 결과는 바뀌지 않는다(표준 출력에 같은 줄이 있다).
    private void TryWriteLog(List<string> lines, bool removesFolder)
    {
        try
        {
            var state = _ports.Data.Security.Inspect(_paths.ProgramDataDirectory);
            if (state.Kind != SetupFolderKind.Directory || SetupFolderRefusal.ReasonFor(state) is not null)
            {
                return;
            }

            if (removesFolder && _ports.Data.Entries.Entries(_paths.ProgramDataDirectory).Count == 0)
            {
                _ports.Data.Entries.DeleteDirectory(_paths.ProgramDataDirectory);
                return;
            }

            var text = string.Join("\r\n", lines) + "\r\n";
            _ports.Data.Files.ReplaceFile(Path.Combine(_paths.ProgramDataDirectory, UninstallFileNames.Log), new UTF8Encoding(false).GetBytes(text));
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            _ = exception;
        }
    }
}
