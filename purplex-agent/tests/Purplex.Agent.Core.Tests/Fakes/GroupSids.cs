using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>계정 조회 대역을 감싼 <see cref="GroupSidMemory"/>를 짧게 만든다.</summary>
public static class GroupSids
{
    public static GroupSidMemory Over(ISidResolver resolver, StatusReasons reasons) => new(resolver, new GroupSidMemoryOptions
    {
        Reasons = reasons,
        Log = new ListAgentLog(),
        Clock = new ManualTimeProvider(),
    });
}
