namespace Purplex.Agent.Core.Rules;

public interface IRuleFileReader
{
    /// <summary>규칙 파일을 읽는다. 없거나 읽지 못하면 IOException.</summary>
    RuleFileContent Read();
}
