namespace Purplex.Agent.Core.Enrichment;

/// <summary>로컬 DC의 AD 조회 포트(PIPE-001 BR-51). Infrastructure가 LDAP으로 구현한다. 객체가 없으면 DirectoryAnswer.Missing을 돌려준다.</summary>
public interface IDirectoryLookup
{
    Task<DirectoryAnswer> LookAsync(DirectoryQuery query, CancellationToken cancellationToken);
}

/// <summary>LDAP 결과 오류. Infrastructure가 LDAP 예외를 이 형식으로 바꿔 L513 원인 "LDAP &lt;결과 이름&gt;"을 만들게 한다.</summary>
public sealed class DirectoryLookupException : Exception
{
    public DirectoryLookupException()
        : this(string.Empty)
    {
    }

    public DirectoryLookupException(string resultName)
        : base(resultName)
    {
        ResultName = resultName;
    }

    public DirectoryLookupException(string resultName, Exception innerException)
        : base(resultName, innerException)
    {
        ResultName = resultName;
    }

    public string ResultName { get; }
}
