using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Offsets;

/// <summary>
/// 서비스 실행 한 번에 계산을 한 번만 하고 성공이든 실패든 첫 결과를 돌려준다(BR-20).
/// 호출 사이에 결과가 바뀌어 멀쩡한 규칙 파일이 "깨짐"으로 분류되는 일을 없앤다.
/// </summary>
public sealed class OnceOffsetsSource : IHookOffsetsSource
{
    private readonly Lazy<HookOffsets?> _result;

    public OnceOffsetsSource(IHookOffsetsSource inner)
    {
        ArgumentNullException.ThrowIfNull(inner);
        _result = new Lazy<HookOffsets?>(inner.Find, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public HookOffsets? Find() => _result.Value;
}
