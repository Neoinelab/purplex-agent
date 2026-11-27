using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// 가짜 내장 필터 처리(PORTAL-002 BR-48). RPC-005의 처리를 부른 횟수와 순서를 세고, 테스트가 정한 결과를 돌려준다.
/// 호출 순서 기록에는 "내장 필터 처리"를 적는다.
/// </summary>
public sealed class FakePlatformFilterReprocessor : IPlatformFilterReprocessor
{
    private readonly CallOrder _order;
    private int _calls;

    public FakePlatformFilterReprocessor(CallOrder order)
    {
        _order = order;
    }

    public int Calls => Volatile.Read(ref _calls);

    public PlatformFilterReprocessResult Result { get; set; } = new(PlatformFilterReprocessKind.AllCreated, null);

    public PlatformFilterReprocessResult Reprocess()
    {
        _order.Add("내장 필터 처리");
        Interlocked.Increment(ref _calls);
        return Result;
    }
}
