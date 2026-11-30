using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>LDAP 공유 메모리에 쓴 문서 한 건. 일련번호는 첫 성공이 1이다.</summary>
public sealed record LdapMemoryWrite(ulong Sequence, byte[] Bytes);

/// <summary>LDAP 문서를 내보내는 입구(<see cref="IHookDocumentSink"/>)로 온 요청과 그 출처.</summary>
public sealed record LdapPublication(HookDocument Document, ApplyOrigin Origin);

/// <summary>
/// LDAP 공유 메모리 쓰기 대역(PORTAL-002 BR-48의 가짜 공유 메모리). 쓴 문서와 일련번호를 기록하고, <see cref="FailWith"/>가 있으면 그 글자로 실패한다.
/// 호출 순서 기록에는 "LDAP 문서 쓰기"를 적는다.
/// </summary>
public sealed class FakeLdapMemory : ISharedRuleWriter
{
    private readonly object _gate = new();
    private readonly CallOrder _order;
    private readonly List<LdapMemoryWrite> _writes = [];
    private ulong _sequence;

    public FakeLdapMemory(CallOrder order)
    {
        _order = order;
    }

    public event Action<LdapMemoryWrite>? Written;

    /// <summary>값이 있으면 쓰기가 이 글자로 실패한다.</summary>
    public string? FailWith { get; set; }

    public IReadOnlyList<LdapMemoryWrite> Writes
    {
        get
        {
            lock (_gate)
            {
                return [.. _writes];
            }
        }
    }

    public SharedRuleWriteResult Write(ReadOnlySpan<byte> document)
    {
        _order.Add("LDAP 문서 쓰기");
        LdapMemoryWrite write;
        lock (_gate)
        {
            if (FailWith is { } error)
            {
                return new SharedRuleWriteResult(false, 0, error);
            }

            write = new LdapMemoryWrite(++_sequence, document.ToArray());
            _writes.Add(write);
        }

        Written?.Invoke(write);
        return new SharedRuleWriteResult(true, write.Sequence, null);
    }
}

/// <summary>실제 적용 추적기 앞에서 문서 내보내기 요청과 출처를 기록하는 감싸개.</summary>
public sealed class RecordingHookSink : IHookDocumentSink
{
    private readonly object _gate = new();
    private readonly IHookDocumentSink _inner;
    private readonly List<LdapPublication> _published = [];

    public RecordingHookSink(IHookDocumentSink inner)
    {
        _inner = inner;
    }

    public IReadOnlyList<LdapPublication> Published
    {
        get
        {
            lock (_gate)
            {
                return [.. _published];
            }
        }
    }

    public SharedRuleWriteResult Publish(HookDocument document, ApplyOrigin origin)
    {
        lock (_gate)
        {
            _published.Add(new LdapPublication(document, origin));
        }

        return _inner.Publish(document, origin);
    }
}
