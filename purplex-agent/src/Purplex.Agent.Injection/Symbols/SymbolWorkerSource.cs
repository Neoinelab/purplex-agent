using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Offsets;

namespace Purplex.Agent.Injection.Symbols;

/// <summary>동기 네이티브 조회를 전용 배경 스레드로 보내고 전체 세션에 300초 상한을 건다.</summary>
public sealed class SymbolWorkerSource : ISymbolSource
{
    private readonly ISymbolSource _native;
    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;

    public SymbolWorkerSource(ISymbolSource native, TimeProvider clock, IAgentLog log)
    {
        _native = native;
        _clock = clock;
        _log = log;
    }

    public ISymbolSession Open(SymbolSessionRequest request) =>
        new WorkerSymbolSession(() => _native.Open(request), _clock, _log);
}
