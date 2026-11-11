using System.Globalization;
using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Probing;

/// <summary>프로세스 정보 포트로 프로세스 전체를 한 번 훑어 분류한다(RPC-002 3.1·3.2절). 판단만 하고 다른 프로세스에 쓰지 않는다.</summary>
public sealed class InjectionScanner
{
    private const int IdleProcessId = 0;
    private const int SystemProcessId = 4;

    private readonly IProcessInfoPort _port;
    private readonly ScanTarget _target;

    public InjectionScanner(IProcessInfoPort port, ScanTarget target)
    {
        _port = port;
        _target = target;
    }

    /// <summary>
    /// 이 경계가 조사 한 번의 경계이므로 어댑터의 예외를 모두 실패 결과로 바꾼다(BR-13).
    /// 취소는 실패가 아니라서 그대로 던진다(BR-12).
    /// </summary>
    public ScanResult Scan(CancellationToken cancellationToken)
    {
        try
        {
            var listing = _port.ListProcesses(cancellationToken);
            return listing.Entries is null
                ? ScanResult.Failure($"프로세스 목록을 읽지 못했습니다 (오류 {listing.ErrorCode.ToString(CultureInfo.InvariantCulture)})")
                : ScanResult.Success(Classify(listing.Entries, cancellationToken));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            // 예외 메시지에는 경로나 계정 이름이 들어갈 수 있어 형식 이름만 쓴다(BR-7).
            return ScanResult.Failure($"조사 중 예외 ({exception.GetType().Name})");
        }
    }

    private List<ClassifiedProcess> Classify(IReadOnlyList<ProcessEntry> entries, CancellationToken cancellationToken)
    {
        var found = new List<ClassifiedProcess>();
        foreach (var entry in entries.Where(IsCandidate))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var detail = _port.ReadDetail(entry.ProcessId, cancellationToken);
            if (!detail.Exists || IsSelfImage(detail))
            {
                continue;
            }

            if (ProcessClassifier.Classify(detail, _target.OurDllName) is { } kind)
            {
                found.Add(new ClassifiedProcess(kind, new RpcProcess(entry.ImageName, entry.ProcessId)));
            }
        }

        return found;
    }

    private bool IsCandidate(ProcessEntry entry) =>
        entry.ProcessId is not (IdleProcessId or SystemProcessId) && entry.ProcessId != _target.SelfProcessId;

    // 에이전트는 자기에게 주입하지 않으므로, 경로가 같은 프로세스를 빼지 않으면 실행 중인 서비스가 missing으로 센다(BR-2).
    private bool IsSelfImage(ProcessDetail detail) =>
        _target.SelfImagePath is { } self && detail.ImagePath is { } path && string.Equals(self, path, StringComparison.OrdinalIgnoreCase);
}
