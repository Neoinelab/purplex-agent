using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>RPC 적용 보고 판단(RPC-001 3.9절). 판단은 Core의 순수 코드라 줄 대신 읽은 값으로 시험한다.</summary>
public sealed class RpcApplyTrackerTests
{
    private const string Prefix = "RPC rules not applied by hook: ";
    private const string Hash7 = "00c1a2b3d4e5f607";

    private static readonly RpcPublishedDocument Doc7 = new(7, Hash7, 2);
    private static readonly RpcProcess Lsass = new("lsass.exe", 712);
    private static readonly RpcProcess Spooler = new("spoolsv.exe", 2048);
    private static readonly RpcProcess Dns = new("dns.exe", 3000);

    private readonly ListAgentLog _log = new();
    private readonly StatusReasons _reasons = new(new ListAgentLog());
    private readonly RpcApplyTracker _tracker;

    public RpcApplyTrackerTests()
    {
        _tracker = new RpcApplyTracker(new RpcApplyTrackerOptions { Reasons = _reasons, Log = _log });
    }

    private string? Reason => _reasons.Get(StatusReasonSlot.RpcRulesNotApplied);

    // Scenario: RPC-001/S-43 현재 문서와 같은 config_updated는 그 프로세스를 적용 집합에 넣는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-43")]
    public void HandleReport_UpdateMatchingCurrentDocument_AddsProcessToAppliedSet()
    {
        _tracker.DocumentWritten(Doc7);

        _tracker.HandleReport(RpcEvents.Updated(Lsass, Doc7));

        Assert.Equal([Lsass], _tracker.Applied);
        Assert.Contains("RPC 규칙 문서를 적용했습니다 (일련번호 7, 프로세스 lsass.exe(712))", _log.Infos);
        Assert.Null(Reason);
    }

    // Scenario: RPC-001/S-44 config_rejected는 문서 출처와 상관없이 파일과 공유 메모리를 바꾸지 않는다
    [Theory]
    [Trait("Scenario", "RPC-001/S-44")]
    [InlineData(ApplyOrigin.Startup)]
    [InlineData(ApplyOrigin.OperatorEdit)]
    [InlineData(ApplyOrigin.PortalDeploy)]
    public void HandleReport_Rejected_ChangesNeitherMemoryNorFilesAndTurnsReasonOn(ApplyOrigin origin)
    {
        using var folder = new TempFolder();
        var rulesPath = folder.Write("rpc-rules.json", "RULES");
        var backupPath = folder.Write("rpc-rules.json.bak", "BAK");
        using var rig = RpcRig.WithNativeRules();
        rig.Applier().Apply(RpcRig.File("appendix-b/b2-1.json"), origin);
        var stepsBefore = rig.Window.Steps.ToList();
        var sequence = rig.Window.ReadSequence();
        var current = rig.Tracker.Current!;

        rig.Tracker.HandleReport(RpcEvents.Rejected(Spooler, current, "문서 해시가 머리말과 다릅니다"));

        var where = $"일련번호 {sequence}, 해시 {current.Hash}, 프로세스 spoolsv.exe(2048)";
        Assert.Equal(stepsBefore, rig.Window.Steps);
        Assert.Equal("RULES", File.ReadAllText(rulesPath));
        Assert.Equal("BAK", File.ReadAllText(backupPath));
        Assert.Contains($"RPC 규칙 문서를 프로세스가 거부했습니다 ({where}): 문서 해시가 머리말과 다릅니다", rig.Log.Warnings);
        Assert.Equal($"{Prefix}DLL이 거부함 ({where}): 문서 해시가 머리말과 다릅니다", rig.NotAppliedReason);
    }

    // Scenario: RPC-001/S-45 거부한 프로세스가 많으면 PID 순서로 5개까지 적고 이유는 가장 작은 PID의 것이다
    [Fact]
    [Trait("Scenario", "RPC-001/S-45")]
    public void HandleReport_SevenRejections_ListsFiveByPidAndUsesSmallestPidReason()
    {
        _tracker.DocumentWritten(Doc7);
        var senders = new (string Name, long Pid)[] { ("a.exe", 17), ("b.exe", 11), ("c.exe", 15), ("d.exe", 13), ("e.exe", 12), ("f.exe", 16), ("g.exe", 14) };

        foreach (var (name, pid) in senders)
        {
            _tracker.HandleReport(RpcEvents.Rejected(new RpcProcess(name, pid), Doc7, pid == 11 ? "이유11" : "이유X"));
        }

        Assert.Equal(
            $"{Prefix}DLL이 거부함 (일련번호 7, 해시 {Hash7}, 프로세스 b.exe(11), e.exe(12), d.exe(13), g.exe(14), c.exe(15) (+2 more)): 이유11",
            Reason);
    }

    // Scenario: RPC-001/S-46 일련번호는 같은데 값이 다른 config_updated는 불일치로 기록하고 되돌리지 않는다
    [Theory]
    [Trait("Scenario", "RPC-001/S-46")]
    [InlineData("DocumentHash")]
    [InlineData("RulesetHash")]
    [InlineData("RuleCount")]
    public void HandleReport_UpdateWithDifferentValue_RecordsMismatchWithoutRollback(string field)
    {
        _tracker.DocumentWritten(Doc7);
        var report = RpcEvents.Updated(Dns, Doc7);
        report = field switch
        {
            "DocumentHash" => report with { DocumentHash = "1111111111111111" },
            "RulesetHash" => report with { RulesetHash = "1111111111111111" },
            _ => report with { RuleCount = 3 },
        };

        _tracker.HandleReport(report);

        Assert.Equal([Dns], _tracker.Mismatched);
        Assert.Empty(_tracker.Applied);
        Assert.Contains("RPC 적용 보고의 해시가 다릅니다 (일련번호 7, 프로세스 dns.exe(3000))", _log.Warnings);
        Assert.Equal($"{Prefix}해시 불일치 (일련번호 7, 프로세스 dns.exe(3000))", Reason);
    }

    // Scenario: RPC-001/S-47 현재 문서가 아닌 적용 보고는 무시한다
    [Fact]
    [Trait("Scenario", "RPC-001/S-47")]
    public void HandleReport_BeforeAnyWrite_IsIgnoredSilently()
    {
        _tracker.HandleReport(RpcEvents.Updated(Lsass, new RpcPublishedDocument(1, Hash7, 2)));

        Assert.Empty(_tracker.Applied);
        Assert.Empty(_log.All);
    }

    // Scenario: RPC-001/S-47 현재 문서가 아닌 적용 보고는 무시한다
    [Fact]
    [Trait("Scenario", "RPC-001/S-47")]
    public void HandleReport_OlderSequence_IsIgnoredSilently()
    {
        _tracker.DocumentWritten(Doc7);

        _tracker.HandleReport(RpcEvents.Rejected(Lsass, new RpcPublishedDocument(6, Hash7, 2), "옛 문서"));

        Assert.Empty(_tracker.Rejected);
        Assert.Empty(_log.All);
        Assert.Null(Reason);
    }

    // Scenario: RPC-001/S-47 현재 문서가 아닌 적용 보고는 무시한다
    [Fact]
    [Trait("Scenario", "RPC-001/S-47")]
    public void HandleReport_NewerSequence_IsIgnoredWithWarning()
    {
        _tracker.DocumentWritten(Doc7);

        _tracker.HandleReport(RpcEvents.Updated(Lsass, new RpcPublishedDocument(9, Hash7, 2)));

        Assert.Empty(_tracker.Applied);
        Assert.Contains("RPC 적용 보고의 일련번호가 현재 문서와 맞지 않습니다 (보고 9, 현재 7, 프로세스 lsass.exe(712))", _log.Warnings);
    }

    // Scenario: RPC-001/S-48 새 문서를 쓰면 세 집합과 사유가 비워진다
    [Fact]
    [Trait("Scenario", "RPC-001/S-48")]
    public void DocumentWritten_NewDocument_ClearsThreeSetsAndReasonAndReportsCountAgain()
    {
        _tracker.DocumentWritten(Doc7);
        _tracker.HandleReport(RpcEvents.Updated(Lsass, Doc7));
        _tracker.HandleReport(RpcEvents.Rejected(Spooler, Doc7, "거부"));
        _tracker.HandleReport(RpcEvents.Updated(Dns, Doc7 with { RuleCount = 9 }));
        var doc8 = new RpcPublishedDocument(8, "00c1a2b3d4e5f608", 2);

        _tracker.DocumentWritten(doc8);

        Assert.Empty(_tracker.Applied);
        Assert.Empty(_tracker.Rejected);
        Assert.Empty(_tracker.Mismatched);
        Assert.Null(Reason);
        _tracker.HandleReport(RpcEvents.Rejected(Spooler, doc8, "거부"));
        Assert.NotNull(Reason);
    }

    // Scenario: RPC-001/S-49 protection_removed는 그 프로세스를 세 집합에서 모두 뺀다
    [Fact]
    [Trait("Scenario", "RPC-001/S-49")]
    public void HandleReport_ProtectionRemoved_DropsProcessFromEverySet()
    {
        _tracker.DocumentWritten(Doc7);
        _tracker.HandleReport(RpcEvents.Updated(Lsass, Doc7));
        _tracker.HandleReport(RpcEvents.Rejected(Spooler, Doc7, "거부"));

        _tracker.HandleReport(RpcEvents.Removed(Spooler));

        Assert.Empty(_tracker.Rejected);
        Assert.Equal([Lsass], _tracker.Applied);
        Assert.Null(Reason);
    }

    // Scenario: RPC-001/S-50 적용 보고 없음 판단은 세 집합 어디에도 없는 injected 프로세스를 돌려준다
    [Theory]
    [Trait("Scenario", "RPC-001/S-50")]
    [InlineData("lsass.exe:712,spoolsv.exe:2048,dns.exe:3000", "dns.exe:3000")]
    [InlineData("LSASS.EXE:712", "")]
    [InlineData("lsass.exe:713", "lsass.exe:713")]
    [InlineData("other.exe:712", "other.exe:712")]
    [InlineData("", "")]
    public void FindMissing_InjectedList_ReturnsProcessesInNoSet(string injected, string missing)
    {
        _tracker.DocumentWritten(Doc7);
        _tracker.HandleReport(RpcEvents.Updated(Lsass, Doc7));
        _tracker.HandleReport(RpcEvents.Rejected(Spooler, Doc7, "거부"));

        var result = _tracker.FindMissing(Parse(injected));

        Assert.Equal(Parse(missing), result);
    }

    // Scenario: RPC-001/S-51 여러 경우가 함께 있으면 표의 위 행 사유 하나만 보인다
    [Theory]
    [Trait("Scenario", "RPC-001/S-51")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Reason_SeveralCasesAtOnce_ShowsOnlyTheHighestRow(int row)
    {
        _tracker.DocumentWritten(Doc7);
        var a = new RpcProcess("a.exe", 11);
        var b = new RpcProcess("b.exe", 12);
        var c = new RpcProcess("c.exe", 13);
        var unnamed = new RpcProcess(string.Empty, 14);

        switch (row)
        {
            case 1:
                _tracker.HandleReport(RpcEvents.Rejected(a, Doc7, "r"));
                _tracker.WriteFailed(@"객체 소유자가 허용되지 않습니다 (Global\PurplexRpcRules)");
                break;
            case 2:
                _tracker.HandleReport(RpcEvents.Rejected(a, Doc7, "r"));
                _tracker.HandleReport(RpcEvents.Updated(b, Doc7 with { RuleCount = 9 }));
                _tracker.UpdateMissing([a, b, c]);
                break;
            case 3:
                _tracker.HandleReport(RpcEvents.Updated(b, Doc7 with { RuleCount = 9 }));
                _tracker.UpdateMissing([b, c]);
                break;
            case 4:
                _tracker.UpdateMissing([c, unnamed]);
                break;
            default:
                _tracker.HandleReport(RpcEvents.Updated(a, Doc7));
                _tracker.UpdateMissing([a]);
                break;
        }

        Assert.Equal(ExpectedReason(row), Reason);
    }

    // Scenario: RPC-001/S-52 LDAP과 RPC 사유는 정해진 순서로 이어지고 서로를 끄지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-52")]
    public void Reasons_LdapAndRpcTogether_AreOrderedAndRpcWriteDoesNotClearLdap()
    {
        _reasons.Set(StatusReasonSlot.RulesFileInvalid, "LDAP rules file invalid: a");
        _reasons.Set(StatusReasonSlot.RulesNotApplied, "LDAP rules not applied by hook: b");
        _reasons.Set(StatusReasonSlot.RpcRulesFileInvalid, "RPC rules file invalid: c");
        _tracker.DocumentWritten(Doc7);

        _tracker.HandleReport(RpcEvents.Rejected(Spooler, Doc7, "d"));

        Assert.Equal(
            [
                "LDAP rules file invalid: a",
                "LDAP rules not applied by hook: b",
                "RPC rules file invalid: c",
                $"{Prefix}DLL이 거부함 (일련번호 7, 해시 {Hash7}, 프로세스 spoolsv.exe(2048)): d",
            ],
            _reasons.Current);
        _tracker.DocumentWritten(new RpcPublishedDocument(8, "00c1a2b3d4e5f608", 2));
        Assert.Equal(
            ["LDAP rules file invalid: a", "LDAP rules not applied by hook: b", "RPC rules file invalid: c"],
            _reasons.Current);
    }

    private static string? ExpectedReason(int row) => row switch
    {
        1 => Prefix + @"객체 소유자가 허용되지 않습니다 (Global\PurplexRpcRules)",
        2 => $"{Prefix}DLL이 거부함 (일련번호 7, 해시 {Hash7}, 프로세스 a.exe(11)): r",
        3 => $"{Prefix}해시 불일치 (일련번호 7, 프로세스 b.exe(12))",
        4 => $"{Prefix}적용 보고 없음 (일련번호 7, 프로세스 c.exe(13), ?(14))",
        _ => null,
    };

    private static List<RpcProcess> Parse(string text) => text.Length == 0
        ? []
        : text.Split(',').Select(item => item.Split(':')).Select(parts => new RpcProcess(parts[0], long.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture))).ToList();
}
