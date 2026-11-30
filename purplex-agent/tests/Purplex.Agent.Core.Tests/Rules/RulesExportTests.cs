using System.Runtime.InteropServices;

namespace Purplex.Agent.Core.Tests.Rules;

/// <summary>purplex-rules.dll의 내보내기 목록(COLL-001 BR-6). 대체 없음: 빌드한 DLL을 읽는다(외부 시스템 아님, HAR-002 BR-2).</summary>
public sealed class RulesExportTests
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint AbiVersion();

    // Scenario: COLL-001/S-05 규칙 DLL은 맞은 규칙 JSON 함수를 내보내지 않는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-05")]
    public void Exports_BuiltLibrary_HasRuleNameButNoRuleJsonAndAbiOne()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "purplex-rules.dll");
        Assert.True(File.Exists(path), $"purplex-rules.dll을 불러올 수 없습니다: {path}");
        var handle = NativeLibrary.Load(path);
        try
        {
            var hasJson = NativeLibrary.TryGetExport(handle, "purplex_rules_policy_rule_json", out _);
            var hasName = NativeLibrary.TryGetExport(handle, "purplex_rules_policy_rule_name", out _);
            var version = Marshal.GetDelegateForFunctionPointer<AbiVersion>(NativeLibrary.GetExport(handle, "purplex_rules_abi_version"))();

            Assert.False(hasJson);
            Assert.True(hasName);
            Assert.Equal(1u, version);
        }
        finally
        {
            NativeLibrary.Free(handle);
        }
    }
}
