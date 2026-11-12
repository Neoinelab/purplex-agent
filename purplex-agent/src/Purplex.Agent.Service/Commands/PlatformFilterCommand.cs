using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Service.Bootstrap;

namespace Purplex.Agent.Service.Commands;

/// <summary>
/// <c>filters</c>·<c>filters remove</c> 하위 명령. 규칙 파일과 설정은 읽지 않고 Windows에 있는 우리 필터만 다룬다(BR-44~46).
/// 사람이 관리자 권한으로 직접 실행하므로 안전 잠금은 거치지 않는다(BR-49).
/// </summary>
public sealed class PlatformFilterCommand
{
    private readonly ConsoleStreams _console;
    private readonly IPlatformFilterEngine _engine;

    public PlatformFilterCommand(ConsoleStreams console, IPlatformFilterEngine engine)
    {
        _console = console;
        _engine = engine;
    }

    public int List()
    {
        var result = _engine.ReadOwn();
        if (!result.Succeeded)
        {
            return Fail(result.Failure!.Value);
        }

        foreach (var line in PlatformFilterListing.Lines(result.Value!))
        {
            _console.Output.WriteLine(line);
        }

        return ExitCodes.Success;
    }

    public int Remove()
    {
        var result = _engine.RemoveAll();
        if (!result.Succeeded)
        {
            return Fail(result.Failure!.Value);
        }

        var removal = result.Value!;
        _console.Output.WriteLine(
            $"filters-removed: decision={removal.Counts.Decision} audit={removal.Counts.Audit} "
            + $"sublayer={PlatformFilterListing.YesNo(removal.SublayerRemoved)} provider={PlatformFilterListing.YesNo(removal.ProviderRemoved)}");
        return ExitCodes.Success;
    }

    /// <summary>접근 거부는 권한 안내로, 그 밖은 단계와 오류 코드로 표준 오류에 쓴다. 표준 출력에는 아무것도 쓰지 않는다(BR-46).</summary>
    private int Fail(EngineFailure failure)
    {
        var code = PlatformFilterStepNames.Code(failure.ErrorCode);
        _console.Error.WriteLine(
            failure.ErrorCode is 0x00000005 or 0x80070005
                ? $"Windows 필터 엔진을 쓸 권한이 없습니다. 관리자 권한으로 실행하세요 (오류 {code})"
                : $"Windows 필터 엔진 오류: {PlatformFilterStepNames.Of(failure.Step)} (오류 {code})");
        return ExitCodes.PlatformFilterError;
    }
}
