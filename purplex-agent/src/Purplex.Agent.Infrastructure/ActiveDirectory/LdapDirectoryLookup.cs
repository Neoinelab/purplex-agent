using System.DirectoryServices.Protocols;
using System.Net;
using Purplex.Agent.Core.Enrichment;

namespace Purplex.Agent.Infrastructure.ActiveDirectory;

/// <summary>
/// 로컬 DC에 LDAP으로 객체 종류와 바로 아래 객체 수를 묻는다(PIPE-001 BR-50~BR-52).
/// 서비스 계정의 Negotiate 인증에 서명·암호화를 켠다. 시간 상한 판단은 Core(DirectoryEnricher)가 하고,
/// 여기서는 같은 상한으로 요청을 끊어 끝나지 않은 요청이 쌓이지 않게만 한다.
/// noSuchObject는 <see cref="DirectoryAnswer.Missing"/>, 그 밖의 LDAP 결과 오류는 <see cref="DirectoryLookupException"/>으로 바꾼다.
/// </summary>
public sealed class LdapDirectoryLookup : IDirectoryLookup, IDisposable
{
    private const int LdapPort = 389;
    private const int ChildLimit = 1000;
    private const string AnyObject = "(objectClass=*)";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMilliseconds(1000);
    private const string ClassAttribute = "objectClass";

    // 하위 개수만 세므로 속성 값을 받지 않는다(RFC 4511의 "속성 없음" 표시).
    private const string NoAttributes = "1.1";

    private readonly string _host;
    private readonly object _gate = new();
    private LdapConnection? _connection;

    public LdapDirectoryLookup(string host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        _host = host;
    }

    public async Task<DirectoryAnswer> LookAsync(DirectoryQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var connection = Connection();
        try
        {
            var classes = await ReadClassesAsync(connection, query.Dn, cancellationToken).ConfigureAwait(false);
            if (classes is null)
            {
                return DirectoryAnswer.Missing;
            }

            var children = query.CountChildren ? await CountChildrenAsync(connection, query.Dn, cancellationToken).ConfigureAwait(false) : 0;
            return new DirectoryAnswer(true, classes, children);
        }
        catch (DirectoryOperationException exception) when (exception.Response?.ResultCode == ResultCode.NoSuchObject)
        {
            return DirectoryAnswer.Missing;
        }
        catch (DirectoryOperationException exception) when (exception.Response is not null)
        {
            throw new DirectoryLookupException(ResultName(exception.Response.ResultCode), exception);
        }
        catch (Exception exception) when (exception is LdapException or DirectoryException or OperationCanceledException)
        {
            // 연결이 끊겼거나 요청을 끊었을 수 있으므로 다음 조회는 새 연결로 한다.
            Reset(connection);
            throw;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _connection?.Dispose();
            _connection = null;
        }
    }

    private static async Task<IReadOnlyList<string>?> ReadClassesAsync(LdapConnection connection, string dn, CancellationToken cancellationToken)
    {
        var request = new SearchRequest(dn, AnyObject, SearchScope.Base, ClassAttribute);
        var response = await SendAsync(connection, request, cancellationToken).ConfigureAwait(false);
        if (response.Entries.Count == 0)
        {
            return null;
        }

        var values = response.Entries[0].Attributes[ClassAttribute]?.GetValues(typeof(string));
        return values is null ? [] : [.. values.Cast<string>()];
    }

    private static async Task<int> CountChildrenAsync(LdapConnection connection, string dn, CancellationToken cancellationToken)
    {
        var request = new SearchRequest(dn, AnyObject, SearchScope.OneLevel, NoAttributes) { SizeLimit = ChildLimit };
        try
        {
            var response = await SendAsync(connection, request, cancellationToken).ConfigureAwait(false);
            return response.Entries.Count;
        }
        catch (DirectoryOperationException exception) when (exception.Response?.ResultCode == ResultCode.SizeLimitExceeded)
        {
            // 1000개에서 끊겼다는 뜻이다. 1000은 "1000개 이상"으로 읽는다(BR-50).
            return ChildLimit;
        }
    }

    private static async Task<SearchResponse> SendAsync(LdapConnection connection, SearchRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        request.TimeLimit = RequestTimeout;
        var pending = connection.BeginSendRequest(request, RequestTimeout, PartialResultProcessing.NoPartialResultSupport, null, null);
        using (cancellationToken.Register(() => connection.Abort(pending)))
        {
            var response = await Task.Factory.FromAsync(pending, connection.EndSendRequest).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return (SearchResponse)response;
        }
    }

    private static string ResultName(ResultCode code)
    {
        // L513 원인은 RFC 4511의 결과 이름 모양(예 insufficientAccessRights)이다.
        var name = code.ToString();
        return name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];
    }

    private LdapConnection Connection()
    {
        lock (_gate)
        {
            return _connection ??= Open();
        }
    }

    private LdapConnection Open()
    {
        var connection = new LdapConnection(new LdapDirectoryIdentifier(_host, LdapPort), CredentialCache.DefaultNetworkCredentials, AuthType.Negotiate)
        {
            Timeout = RequestTimeout,
            AutoBind = true,
        };
        connection.SessionOptions.ProtocolVersion = 3;
        connection.SessionOptions.Signing = true;
        connection.SessionOptions.Sealing = true;
        connection.SessionOptions.ReferralChasing = ReferralChasingOptions.None;
        return connection;
    }

    private void Reset(LdapConnection broken)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_connection, broken))
            {
                _connection = null;
                broken.Dispose();
            }
        }
    }
}
