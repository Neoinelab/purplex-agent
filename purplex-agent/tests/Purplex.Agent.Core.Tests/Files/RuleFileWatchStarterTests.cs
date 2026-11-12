using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Files;

/// <summary>
/// 규칙 파일 감시 시작(BR-26). 규칙 폴더가 없으면 에이전트가 폴더를 만든 뒤 감시를 건다. 계약: <c>new RuleFileWatchStarter(string rulesFilePath, RuleChangeProcessor)</c>
/// (Infrastructure.Rules)의 <c>Start()</c>가 폴더를 만들어 예외 없이 끝난다. 폴더를 만들 수 없는 경우에는 IOException을 던진다(시작 경로가 경고로 바꿈).
/// </summary>
public sealed class RuleFileWatchStarterTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private sealed class NeverReads : IRuleFileReader
    {
        public RuleFileContent Read() => throw new IOException("읽지 않는 시험용 대역");
    }

    private sealed class NeverApplies : IRuleApplier
    {
        public RulePublishOutcome Apply(RuleFileContent file, ApplyOrigin origin) => new(true, []);
    }

    private static RuleChangeProcessor NewProcessor()
    {
        var options = new RuleChangeOptions { Clock = new ManualTimeProvider(), Reasons = new StatusReasons(new ListAgentLog()), Log = new ListAgentLog() };
        return new RuleChangeProcessor(new NeverReads(), new NeverApplies(), options);
    }

    // Scenario: LDAP-002/S-55 시작 경로가 BR-56의 순서로 돈다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-55")]
    public void Start_RulesFolderMissing_CreatesFolderAndStartsWatching()
    {
        var path = _folder.PathOf(@"rules\ldap-rules.json");
        using var starter = new RuleFileWatchStarter(path, NewProcessor());

        starter.Start();

        Assert.True(Directory.Exists(_folder.PathOf("rules")));
    }

    // Scenario: LDAP-002/S-55 시작 경로가 BR-56의 순서로 돈다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-55")]
    public void Start_RulesFolderCannotBeCreated_FailsWithIoException()
    {
        var blocker = _folder.Write("rules", "이 이름의 파일이 있어서 같은 이름의 폴더를 만들 수 없다");
        using var starter = new RuleFileWatchStarter(Path.Combine(blocker, "ldap-rules.json"), NewProcessor());

        Assert.Throws<IOException>(starter.Start);
    }
}
