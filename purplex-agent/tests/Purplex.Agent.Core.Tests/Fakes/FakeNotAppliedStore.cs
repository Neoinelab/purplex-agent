using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// 미적용 기록 저장소 대역(PORTAL-004 BR-29~BR-31). 계약(Core.Applying): <c>INotAppliedStore</c>는
/// <c>NotAppliedRecord? Load()</c>, <c>void Save(NotAppliedRecord record)</c>, <c>void Clear()</c>를 가진다.
/// </summary>
public sealed class FakeNotAppliedStore : INotAppliedStore
{
    public FakeNotAppliedStore(NotAppliedRecord? stored = null) => Stored = stored;

    /// <summary>지금 저장돼 있는 기록. 없으면 null이다.</summary>
    public NotAppliedRecord? Stored { get; private set; }

    public NotAppliedRecord? Load() => Stored;

    public void Save(NotAppliedRecord record) => Stored = record;

    public void Clear() => Stored = null;
}
