using System.Text;
using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>후킹 설정 문서를 purplex-rules.dll로 만든다. 문서 형식은 DLL 한 곳에만 있고 C#은 글자를 이어 붙이지 않는다(Q19).</summary>
public sealed class NativeHookConfigBuilder : IHookConfigBuilder, IDisposable
{
    private readonly NativeRulesLibrary _library;

    public NativeHookConfigBuilder(string libraryDirectory)
    {
        _library = new NativeRulesLibrary(libraryDirectory);
    }

    public HookConfigResult Build(ReadOnlySpan<byte> ruleSet, HookOffsets offsets, string logPath)
    {
        using var lease = _library.Lease();
        _library.VerifyAbiOnce(lease.Native);
        using var result = new RulesResultHandle(lease.Native);

        var logBytes = Encoding.UTF8.GetBytes(logPath + '\0');
        var offsetValues = offsets.Values.ToArray();
        var status = lease.Native.BuildHookConfig(ruleSet, offsetValues, logBytes, out var produced);
        result.Adopt(produced);
        Core.Rules.RulesCallStatus.EnsureOk(status);

        if (!result.IsAccepted())
        {
            return new HookConfigResult(false, result.ReadErrors());
        }

        return new HookConfigResult(true, [])
        {
            Document = result.ReadCanonical(),
            Hash = result.ReadHash(),
            Kind = (int)result.ReadSummary().Kind,
        };
    }

    public void Dispose() => _library.Dispose();
}
