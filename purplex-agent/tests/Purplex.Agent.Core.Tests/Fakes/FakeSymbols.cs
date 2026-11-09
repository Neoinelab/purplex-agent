using Purplex.Agent.Core.Offsets;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// 심볼 포트 대역. 정해 둔 이름만 위치를 돌려주고, 세션을 연 횟수와 받은 경로, 찾아 본 이름을 기록한다.
/// 포트 계약: <c>ISymbolSource.Open(SymbolSessionRequest(string SearchPath, string ImagePath))</c>가 <c>ISymbolSession</c>
/// (<c>uint? Find(string decoratedName)</c>, <c>IDisposable</c>)을 돌려준다.
/// </summary>
public sealed class FakeSymbols : ISymbolSource
{
    private readonly object _gate = new();
    private readonly List<SymbolSessionRequest> _opened = [];
    private readonly List<string> _requested = [];

    /// <summary>장식된 이름 -> 위치. 여기 없는 이름은 찾지 못한 것이다.</summary>
    public Dictionary<string, uint> Known { get; } = new(StringComparer.Ordinal);

    public IReadOnlyList<SymbolSessionRequest> Opened
    {
        get
        {
            lock (_gate)
            {
                return [.. _opened];
            }
        }
    }

    public IReadOnlyList<string> Requested
    {
        get
        {
            lock (_gate)
            {
                return [.. _requested];
            }
        }
    }

    public ISymbolSession Open(SymbolSessionRequest request)
    {
        lock (_gate)
        {
            _opened.Add(request);
        }

        return new Session(this);
    }

    private uint? Lookup(string name)
    {
        lock (_gate)
        {
            _requested.Add(name);
        }

        return Known.TryGetValue(name, out var position) ? position : null;
    }

    private sealed class Session : ISymbolSession
    {
        private readonly FakeSymbols _owner;

        public Session(FakeSymbols owner)
        {
            _owner = owner;
        }

        public uint? Find(string decoratedName) => _owner.Lookup(decoratedName);

        public void Dispose()
        {
        }
    }
}
