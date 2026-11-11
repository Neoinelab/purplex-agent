namespace Purplex.Agent.Core.Events;

/// <summary>
/// 버퍼에 쌓인 이벤트를 모두 꺼내 처리한다. 관리 이벤트를 먼저 처리한다.
/// 규칙 적용 보고가 일반 이벤트에 밀려 늦으면 LDAP은 정상 배포가 시간 초과로 되돌려지고, RPC는 적용 상태가 늦게 보이기 때문이다.
/// </summary>
internal static class EntryDrain
{
    public static int Run<TEntry>(IBufferedEntries<TEntry> source, Action<TEntry> management, Action<TEntry> general)
        where TEntry : class
    {
        var processed = 0;
        while (source.TryTakeManagement(out var next) && next is not null)
        {
            management(next);
            processed++;
        }

        while (source.TryTakeGeneral(out var next) && next is not null)
        {
            general(next);
            processed++;
        }

        return processed;
    }
}
