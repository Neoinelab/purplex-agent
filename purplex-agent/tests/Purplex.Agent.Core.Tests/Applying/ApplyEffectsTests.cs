using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>DLL이 적용을 확인한 규칙을 <c>.applied</c> 파일로 남긴다(PRD FR-RULE-34d).</summary>
public sealed class ApplyEffectsTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly ListAgentLog _log = new();
    private readonly ApplyEffects _effects;

    public ApplyEffectsTests()
    {
        var files = new ApplyFileTargets(
            new RuleFileStore(_folder.PathOf("ldap-rules.json"), new PhysicalRuleFileSystem()),
            new RuleApplyHistoryStore(_folder.PathOf("history.json"), _log));
        _effects = new ApplyEffects(new AcceptingWriter(), new RulesetHashWatch(new ManualTimeProvider(), _log), files, _log);
    }

    private string LastAppliedPath => _folder.PathOf("ldap-rules.json.applied");

    public void Dispose() => _folder.Dispose();

    private static HookDocument Document(string text, string hash) => new(Encoding.UTF8.GetBytes(text), hash, "r1", 2);

    private static AppliedRecord Applied(string hash) => new(1, hash, "r1", 2, null, null, DateTimeOffset.UnixEpoch);

    [Fact]
    public void RecordApplied_ConfirmedDocument_StoresItsRuleSetWithAccountsAlreadyAsSids()
    {
        _effects.WriteDocument(Document(ContractSamples.ReadText("hook-config/b1-1.hook-config.json"), "d1"));

        _effects.RecordApplied(Applied("d1"));

        Assert.Equal(ContractSamples.ReadText("rules/appendix-b/b1-1.canonical.json"), File.ReadAllText(LastAppliedPath));
        Assert.Empty(_log.Warnings);
    }

    [Fact]
    public void RecordApplied_AnotherDocumentWasWrittenLast_StoresNothing()
    {
        _effects.WriteDocument(Document("{\"ruleSet\":{}}", "d2"));

        _effects.RecordApplied(Applied("d1"));

        Assert.False(File.Exists(LastAppliedPath));
    }

    [Fact]
    public void RecordApplied_FileCannotBeWritten_WarnsWithoutPathAndKeepsGoing()
    {
        // 같은 이름의 폴더가 있으면 파일을 그 이름으로 바꿀 수 없다.
        _folder.CreateDirectory("ldap-rules.json.applied");
        _effects.WriteDocument(Document("{\"ruleSet\":{}}", "d1"));

        _effects.RecordApplied(Applied("d1"));

        var warning = Assert.Single(_log.Warnings);
        Assert.StartsWith("마지막 적용 규칙을 저장하지 못했습니다: ", warning, StringComparison.Ordinal);
        Assert.DoesNotContain(_folder.Root, warning, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class AcceptingWriter : ISharedRuleWriter
    {
        public SharedRuleWriteResult Write(ReadOnlySpan<byte> document) => new(true, 1, null);
    }
}
