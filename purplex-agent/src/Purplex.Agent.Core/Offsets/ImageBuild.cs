using System.Globalization;

namespace Purplex.Agent.Core.Offsets;

/// <summary>DLL의 빌드를 가리는 PE 머리말 값 셋(LDAP-002 BR-100). 파일을 메모리에 올려도 바뀌지 않는 값만 쓴다.</summary>
public sealed record ImageBuild(uint TimeDateStamp, uint ImageSize, uint CheckSum)
{
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{TimeDateStamp:X8}-{ImageSize:X8}-{CheckSum:X8}");
}
