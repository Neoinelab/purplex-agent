namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>"모두 지우기" 결과의 글자(RPC-005 4.5절). <c>filters remove</c>와 제거 정리가 같은 글자를 쓴다(INS-003 BR-27).</summary>
public static class PlatformFilterRemovalText
{
    public static string Removed(EngineRemoval removal)
    {
        ArgumentNullException.ThrowIfNull(removal);
        return $"filters-removed: decision={removal.Counts.Decision} audit={removal.Counts.Audit} "
            + $"sublayer={PlatformFilterListing.YesNo(removal.SublayerRemoved)} provider={PlatformFilterListing.YesNo(removal.ProviderRemoved)}";
    }

    /// <summary>접근 거부는 권한 안내로, 그 밖은 단계와 오류 코드로 알린다.</summary>
    public static string Failed(EngineFailure failure)
    {
        var code = PlatformFilterStepNames.Code(failure.ErrorCode);
        return failure.ErrorCode is 0x00000005 or 0x80070005
            ? $"Windows 필터 엔진을 쓸 권한이 없습니다. 관리자 권한으로 실행하세요 (오류 {code})"
            : $"Windows 필터 엔진 오류: {PlatformFilterStepNames.Of(failure.Step)} (오류 {code})";
    }
}
