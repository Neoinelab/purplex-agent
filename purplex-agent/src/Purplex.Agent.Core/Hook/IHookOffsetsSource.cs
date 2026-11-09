namespace Purplex.Agent.Core.Hook;

/// <summary>함수 위치를 구하는 포트. 실제 구현(심볼 조회)은 Phase 2b다.</summary>
public interface IHookOffsetsSource
{
    /// <summary>구하지 못하면 null.</summary>
    HookOffsets? Find();
}
