using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Service.Tests.Fakes;

/// <summary>
/// 감사 정책 "RPC Events" 대역. 성공·실패 값과 읽기 실패를 테스트가 정하고 읽은 횟수를 센다.
/// 포트(<see cref="IAuditPolicyReader"/>)에는 쓰기 멤버가 없어서 쓰기는 늘 0회다(RPC-005 BR-35).
/// </summary>
public sealed class FakeAuditPolicyReader : IAuditPolicyReader
{
    public bool SuccessEnabled { get; set; }

    public bool FailureEnabled { get; set; }

    /// <summary>0이 아니면 읽기가 이 오류로 실패한다.</summary>
    public uint ReadFailureCode { get; set; }

    public int Reads { get; private set; }

    public int Writes { get; }

    public AuditPolicyReading ReadRpcEvents()
    {
        Reads++;
        return new AuditPolicyReading(ReadFailureCode, SuccessEnabled, FailureEnabled);
    }
}

/// <summary>파일 감시 대역. 시작한 뒤에만 <see cref="Raise"/>가 변경 알림을 전한다(진짜 감시가 시작 전 변경을 못 보는 것과 같다).</summary>
public sealed class FakePlatformFilterWatcher : IPlatformFilterWatcher
{
    public event EventHandler? Changed;

    public bool Started { get; private set; }

    /// <summary>값이 있으면 <see cref="Start"/>가 이 글자의 IOException을 던진다.</summary>
    public string? Failure { get; set; }

    public void Start()
    {
        if (Failure is not null)
        {
            throw new IOException(Failure);
        }

        Started = true;
    }

    public void Raise()
    {
        if (Started)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
