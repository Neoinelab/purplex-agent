using System.Globalization;

namespace Purplex.Agent.Core.Rules;

/// <summary>DLL 호출 상태 코드(0 정상)를 운영자 메시지로 바꾼다. 문서 거부는 상태가 아니라 판정이다.</summary>
public static class RulesCallStatus
{
    public static void EnsureOk(int status)
    {
        if (status == 0)
        {
            return;
        }

        var code = status.ToString(CultureInfo.InvariantCulture);
        throw new RulesLibraryException($"규칙 해석 DLL 호출에 실패했습니다 (상태 {code})");
    }
}
