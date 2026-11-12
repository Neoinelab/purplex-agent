using System.Globalization;

namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>단계의 한국어 표시 이름(RPC-005 BR-15·BR-20·BR-46). 로그·상태 사유·명령 오류가 같은 글자를 쓴다.</summary>
public static class PlatformFilterStepNames
{
    public static string Of(PlatformFilterStep step) => step switch
    {
        PlatformFilterStep.OpenEngine => "엔진 열기",
        PlatformFilterStep.BeginTransaction => "트랜잭션 시작",
        PlatformFilterStep.CreateProvider => "공급자 만들기",
        PlatformFilterStep.CreateSublayer => "하위 계층 만들기",
        PlatformFilterStep.DeleteOldFilters => "이전 필터 지우기",
        PlatformFilterStep.AddFilter => "필터 추가",
        PlatformFilterStep.Commit => "커밋",
        PlatformFilterStep.DeleteSublayer => "하위 계층 지우기",
        PlatformFilterStep.DeleteProvider => "공급자 지우기",
        PlatformFilterStep.ReadFilters => "필터 읽기",
        PlatformFilterStep.OpnumProbe => "opnum 판별",
        _ => step.ToString(),
    };

    /// <summary>오류 코드를 <c>0x</c>와 8자리 대문자 16진수로 적는다.</summary>
    public static string Code(uint errorCode) => "0x" + errorCode.ToString("X8", CultureInfo.InvariantCulture);
}
