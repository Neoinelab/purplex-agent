using System.Globalization;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>RPC DLL이 보낸 누적 수 중 유실·오류 네 값이 0보다 크면 경고를 남긴다(RPC-003 BR-75). 연결 기록 수는 보지 않는다.</summary>
internal static class RpcCounterWarning
{
    public static void Check(RpcEventEntry entry, IAgentLog log)
    {
        if (entry.EventsLost <= 0 && entry.OtherLost <= 0 && entry.DiagnosticsLost <= 0 && entry.FaultsCaught <= 0)
        {
            return;
        }

        // 이름은 아무 서비스나 보낼 수 있는 파이프 글자라 상태 사유와 같은 계산으로 다듬는다(RPC-001 BR-54·BR-67).
        // 요청 내용·사용자는 넣지 않고 프로세스와 숫자만 남긴다.
        var process = RpcReasonTexts.Describe(new RpcProcess(entry.ProcessName, entry.ProcessId));
        log.Warning(
            $"RPC DLL의 유실·오류 수가 늘었습니다 (프로세스 {process}, 이벤트 {Text(entry.EventsLost)}, "
            + $"그 밖 {Text(entry.OtherLost)}, 진단 {Text(entry.DiagnosticsLost)}, 잡은 오류 {Text(entry.FaultsCaught)})");
    }

    private static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);
}
