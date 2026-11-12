namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>Windows 필터 엔진 포트. 연산마다 세션을 열고 닫는다(BR-18). 구현은 Infrastructure가 한다.</summary>
public interface IPlatformFilterEngine
{
    /// <summary>이 Windows가 opnum 조건을 받는지 시험 필터로 알아본다. 아무것도 남기지 않는다. 판별 자체가 실패하면 <see cref="PlatformFilterStep.OpnumProbe"/> 실패다(BR-17).</summary>
    EngineResult<OpnumProbeResult> ProbeOpnumSupport();

    /// <summary>한 트랜잭션으로 우리 필터를 모두 지우고 계획을 더한다. 반환은 지운 이전 필터 수(BR-15).</summary>
    EngineResult<EngineCounts> Apply(PlatformFilterPlan plan);

    /// <summary>우리 필터만 지운다. 공급자와 하위 계층은 남긴다(BR-20).</summary>
    EngineResult<EngineCounts> RemoveOwnFilters();

    /// <summary>우리 필터, 하위 계층, 공급자를 한 트랜잭션으로 지운다(BR-20).</summary>
    EngineResult<EngineRemoval> RemoveAll();

    /// <summary>Windows에 있는 우리 객체를 읽는다.</summary>
    EngineResult<EngineSnapshot> ReadOwn();
}
