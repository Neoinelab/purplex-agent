using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>Windows 호출 하나가 실패했다는 내부 신호. 엔진 연산의 맨 바깥에서 <see cref="EngineFailure"/>로 바꾼다.</summary>
internal sealed class FilterEngineException : Exception
{
    public FilterEngineException(PlatformFilterStep step, uint errorCode)
        : base(PlatformFilterStepNames.Of(step) + " " + PlatformFilterStepNames.Code(errorCode))
    {
        Failure = new EngineFailure(step, errorCode);
    }

    public EngineFailure Failure { get; }

    public static void ThrowIfFailed(uint code, PlatformFilterStep step)
    {
        if (code != 0)
        {
            throw new FilterEngineException(step, code);
        }
    }
}
