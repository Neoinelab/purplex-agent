using System.Text;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// 시작 때 읽는 규칙 파일, .bak, 마지막 적용 규칙의 대역. 상태 글자가 "없음"이면 null, "읽기 실패"이면 IOException("읽기 실패 흉내"),
/// 그 밖은 그 글자를 내용으로 돌려준다. 읽은 횟수를 센다.
/// </summary>
public sealed class ScriptedStartupFiles : IStartupRuleFiles
{
    private string _file;
    private string _backup;
    private string _lastApplied = "없음";

    public ScriptedStartupFiles(string file, string backup = "없음")
    {
        _file = file;
        _backup = backup;
    }

    /// <summary>값이 있으면 규칙 파일을 읽을 때 "규칙 파일 읽기"를 기록한다.</summary>
    public CallOrder? Order { get; set; }

    public int RulesFileReads { get; private set; }

    public int BackupReads { get; private set; }

    public void ChangeRulesFile(string state) => _file = state;

    public void SetBackup(string state) => _backup = state;

    public void SetLastApplied(string state) => _lastApplied = state;

    public RuleFileContent? ReadRulesFile()
    {
        RulesFileReads++;
        Order?.Add("규칙 파일 읽기");
        return Content(_file);
    }

    public RuleFileContent? ReadBackup()
    {
        BackupReads++;
        return Content(_backup);
    }

    public RuleFileContent? ReadLastApplied() => Content(_lastApplied);

    private static RuleFileContent? Content(string state) => state switch
    {
        "없음" => null,
        "읽기 실패" => throw new IOException("읽기 실패 흉내"),
        _ => new RuleFileContent(Encoding.UTF8.GetBytes(state), new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero)),
    };
}
