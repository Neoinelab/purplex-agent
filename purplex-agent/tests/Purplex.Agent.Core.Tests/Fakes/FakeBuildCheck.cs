using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>빌드 확인 포트 대역. 정해 둔 실패를 돌려주고, 정하지 않으면 같은 빌드(null)로 답한다.</summary>
public sealed class FakeBuildCheck : ILoadedBuildCheck
{
    public AttemptResult? Failure { get; set; }

    public CallOrder? Order { get; set; }

    public AttemptResult? FindProblem(int processId)
    {
        Order?.Add("ntdsai 빌드 확인");
        return Failure;
    }
}
