using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Probing;

/// <summary>
/// 원래 주입할 수 없는 프로세스(보호, 32비트, 정보를 읽지 못함)의 경고를 프로세스마다 한 번만 남긴다(PORTAL-004 BR-41~BR-43).
/// 조사와 주입 작업이 함께 부르므로 잠금으로 지킨다.
/// </summary>
public sealed class UninjectableProcessWarnings
{
    private readonly object _gate = new();
    private readonly IAgentLog _log;
    private readonly List<ClassifiedProcess> _warned = [];

    public UninjectableProcessWarnings(IAgentLog log)
    {
        _log = log;
    }

    /// <summary>주입할 수 없는 분류가 아니면 아무것도 하지 않는다.</summary>
    public void Observe(ClassifiedProcess process)
    {
        ArgumentNullException.ThrowIfNull(process);
        var prefix = process.Class switch
        {
            ProcessClass.Protected => "RPC 보호 프로세스(PPL 또는 Microsoft 서명 DLL만 허용)라 DLL을 주입하지 않습니다: ",
            ProcessClass.Wow64 => "RPC 32비트 프로세스라 DLL을 주입하지 않습니다: ",
            ProcessClass.Unreadable => "RPC 프로세스 정보를 읽지 못해 주입 대상인지 알 수 없습니다: ",
            _ => null,
        };
        if (prefix is null)
        {
            return;
        }

        lock (_gate)
        {
            if (_warned.Any(known => SameProcess(known, process)))
            {
                return;
            }

            _warned.Add(process);
        }

        _log.Warning(prefix + RpcReasonTexts.Describe(process.Process));
    }

    /// <summary>성공한 조사 하나를 반영한다. 이번 조사에 없는 프로세스는 기억에서 빼서 기억이 끝없이 늘지 않게 한다.</summary>
    public void ObserveScan(ScanResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!result.Succeeded)
        {
            return;
        }

        var found = result.Uninjectable();
        lock (_gate)
        {
            _warned.RemoveAll(known => !found.Any(item => SameProcess(known, item)));
        }

        foreach (var item in found)
        {
            Observe(item);
        }
    }

    // PID와 생성 시각으로 구분하고, 한쪽이라도 생성 시각을 모르면 PID와 이름으로 구분한다.
    private static bool SameProcess(ClassifiedProcess known, ClassifiedProcess found) =>
        known.Process.ProcessId == found.Process.ProcessId
        && (known.CreationTime is { } first && found.CreationTime is { } second
            ? first == second
            : string.Equals(known.Process.Name, found.Process.Name, StringComparison.OrdinalIgnoreCase));
}
