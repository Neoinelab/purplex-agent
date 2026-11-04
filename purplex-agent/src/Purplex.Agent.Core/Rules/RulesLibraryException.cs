namespace Purplex.Agent.Core.Rules;

/// <summary>purplex-rules.dll을 쓸 수 없을 때의 오류. Message가 그대로 운영자에게 보인다.</summary>
public sealed class RulesLibraryException : Exception
{
    public RulesLibraryException()
    {
    }

    public RulesLibraryException(string message)
        : base(message)
    {
    }

    public RulesLibraryException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
