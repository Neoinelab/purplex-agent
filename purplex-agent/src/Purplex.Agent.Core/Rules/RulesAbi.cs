using System.Globalization;

namespace Purplex.Agent.Core.Rules;

/// <summary>DLL ABI 버전 확인. 설치 폴더에 다른 빌드의 DLL이 남은 경우를 드러내려고 같음만 받는다.</summary>
public static class RulesAbi
{
    public const uint ExpectedVersion = 1;

    public static void Verify(uint actualVersion)
    {
        if (actualVersion == ExpectedVersion)
        {
            return;
        }

        var expected = ExpectedVersion.ToString(CultureInfo.InvariantCulture);
        var actual = actualVersion.ToString(CultureInfo.InvariantCulture);
        throw new RulesLibraryException($"purplex-rules.dll ABI 버전이 맞지 않습니다 (기대 {expected}, 실제 {actual})");
    }
}
