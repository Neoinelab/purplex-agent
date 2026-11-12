using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>
/// 이 Windows가 opnum 조건을 받는지 알아본다(BR-17). 동적 세션의 트랜잭션 안에서 시험 필터를 더해 보고 늘 취소하므로 아무것도 남지 않는다.
/// "이 계층은 그 조건을 모른다"(FWP_E_CONDITION_NOT_FOUND)만 "받지 않음"이고, 그 밖의 오류는 판별 실패다. 일시 오류를 지원 안 함으로 기억하지 않기 위해서다.
/// </summary>
internal static class OpnumProbe
{
    public static EngineResult<OpnumProbeResult> Run()
    {
        try
        {
            using var session = FilterSession.OpenNew(dynamic: true);
            using var transaction = FilterTransaction.Begin(session.Handle);
            using var scope = new NativeScope();
            var code = FilterNativeMethods.FwpmFilterAdd0(session.Handle, FilterRecordWriter.ProbeFilter(scope), 0, out _);
            return code switch
            {
                0 => EngineResult<OpnumProbeResult>.Ok(new OpnumProbeResult(true, 0)),
                FilterNativeValues.ConditionNotFound => EngineResult<OpnumProbeResult>.Ok(new OpnumProbeResult(false, code)),
                _ => EngineResult<OpnumProbeResult>.Fail(new EngineFailure(PlatformFilterStep.OpnumProbe, code)),
            };
        }
        catch (FilterEngineException exception)
        {
            return EngineResult<OpnumProbeResult>.Fail(exception.Failure);
        }
    }
}
