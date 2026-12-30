namespace Purplex.Agent.Core.Rules;

/// <summary>시작 때 규칙 파일, .bak, 마지막 적용 규칙을 읽는 포트. 없으면 null, 읽지 못하면 IOException.</summary>
public interface IStartupRuleFiles
{
    RuleFileContent? ReadRulesFile();

    RuleFileContent? ReadBackup();

    /// <summary>DLL이 마지막으로 적용을 확인한 규칙. 계정 이름은 SID로 바뀌어 있다.</summary>
    RuleFileContent? ReadLastApplied();
}
