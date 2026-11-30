using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Service.Runtime;

/// <summary>
/// RPC 배포 뒤 Windows 내장 RPC 필터를 한 번 다시 처리한다(PORTAL-002 BR-17). 시작 때 처리와 같은 길(<see cref="PlatformFilterChangeProcessor.ProcessStartup"/>)이라
/// 마지막 처리 바이트와 같아도 건너뛰지 않고, 파일 변경 처리와 같은 잠금으로 하나씩 돈다(RPC-005 BR-26).
/// 결과는 그 순간 켜진 내장 필터 상태 사유로 정한다. 실패 사유는 응답에 글자 그대로 싣는다.
/// </summary>
public sealed class PlatformFilterReprocessor : IPlatformFilterReprocessor
{
    private const string NotAppliedPrefix = "RPC platform filters not applied";

    private readonly PlatformFilterChangeProcessor _processor;
    private readonly StatusReasons _reasons;

    public PlatformFilterReprocessor(PlatformFilterChangeProcessor processor, StatusReasons reasons)
    {
        _processor = processor;
        _reasons = reasons;
    }

    public PlatformFilterReprocessResult Reprocess()
    {
        _processor.ProcessStartup();
        var reason = _reasons.Get(StatusReasonSlot.PlatformFilters);
        if (reason is null)
        {
            return new PlatformFilterReprocessResult(PlatformFilterReprocessKind.AllCreated, null);
        }

        // 일부만 만든 경우(R5)는 성공이다. 모든 규칙을 만들지 못한 것은 포털에 알릴 실패가 아니다.
        return reason.StartsWith(NotAppliedPrefix, StringComparison.Ordinal)
            ? new PlatformFilterReprocessResult(PlatformFilterReprocessKind.ApplyFailed, reason)
            : new PlatformFilterReprocessResult(PlatformFilterReprocessKind.PartiallyCreated, null);
    }
}
