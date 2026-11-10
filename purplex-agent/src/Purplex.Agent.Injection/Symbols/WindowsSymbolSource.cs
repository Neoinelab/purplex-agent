using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Offsets;

namespace Purplex.Agent.Injection.Symbols;

/// <summary>프로세스 전체에서 DbgHelp 세션을 한 번에 하나만 연다.</summary>
public sealed class WindowsSymbolSource : ISymbolSource
{
    private static readonly SemaphoreSlim SessionGate = new(1, 1);
    private readonly string _applicationDirectory;
    private readonly IAgentLog _log;

    public WindowsSymbolSource(string applicationDirectory, IAgentLog log)
    {
        _applicationDirectory = applicationDirectory;
        _log = log;
    }

    public ISymbolSession Open(SymbolSessionRequest request)
    {
        if (!SessionGate.Wait(TimeSpan.FromSeconds(300)))
        {
            throw new TimeoutException("이전 심볼 세션이 끝나지 않았습니다");
        }
        try
        {
            return new WindowsSymbolSession(request, Path.Combine(_applicationDirectory, "symsrv.dll"), _log);
        }
        catch
        {
            SessionGate.Release();
            throw;
        }
    }

    internal static void EndSession() => SessionGate.Release();
}
