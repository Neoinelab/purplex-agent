namespace Purplex.Agent.Core.Rules;

/// <summary>시작 때 규칙 파일과 .bak을 읽는 포트. 없으면 null, 읽지 못하면 IOException.</summary>
public interface IStartupRuleFiles
{
    RuleFileContent? ReadRulesFile();

    RuleFileContent? ReadBackup();
}
