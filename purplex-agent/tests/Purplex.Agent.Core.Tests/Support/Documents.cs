using System.Text;
using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>적용 추적 시험에서 쓰는 후킹 설정 문서 대역. 이름마다 해시가 다르다.</summary>
internal static class Documents
{
    public static HookDocument Named(string name, string rulesetHash = "", int ruleCount = 3) => new(
        Encoding.UTF8.GetBytes("DOC-" + name),
        "d" + name.PadLeft(15, '0'),
        rulesetHash.Length > 0 ? rulesetHash : "r" + name.PadLeft(15, '0'),
        ruleCount);

    public static HookDocument A { get; } = Named("A");

    public static HookDocument B { get; } = Named("B");

    public static HookDocument C { get; } = Named("C");
}
