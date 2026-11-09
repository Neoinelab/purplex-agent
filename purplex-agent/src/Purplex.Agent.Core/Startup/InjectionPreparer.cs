using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Startup;

/// <summary>준비 결과. 실패한 단계 이름은 실행 순서대로다.</summary>
public sealed record PreparationResult(bool Succeeded, IReadOnlyList<string> FailedStages);

/// <summary>
/// 주입 전 준비(BR-27~30). 제거 신호, 첫 문서, 파이프 순서로 하고 한 단계가 실패해도 나머지를 계속한다.
/// 파일 감시와 이벤트 수신을 살려 두기 위해서다. 예상 못 한 예외는 삼키지 않고 시작 경로의 바깥 경계까지 올린다.
/// </summary>
public sealed class InjectionPreparer
{
    public const string SignalStage = "제거 신호";
    public const string DocumentStage = "규칙 문서";
    public const string PipeStage = "파이프";

    private readonly IUnloadSignal _signal;
    private readonly IHookDocumentSink _sink;
    private readonly IPipeStarter _pipe;

    public InjectionPreparer(IUnloadSignal signal, IHookDocumentSink sink, IPipeStarter pipe)
    {
        _signal = signal;
        _sink = sink;
        _pipe = pipe;
    }

    public async Task<PreparationResult> PrepareAsync(HookDocument? firstDocument, CancellationToken cancellationToken)
    {
        var failed = new List<string>();
        cancellationToken.ThrowIfCancellationRequested();
        if (_signal.PrepareCleared() is not null)
        {
            failed.Add(SignalStage);
        }

        cancellationToken.ThrowIfCancellationRequested();

        // 문서가 없으면 쓰지 않고 실패로 친다(BR-29).
        if (firstDocument is null || !_sink.Publish(firstDocument, ApplyOrigin.Startup).Succeeded)
        {
            failed.Add(DocumentStage);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!await _pipe.StartAsync(cancellationToken).ConfigureAwait(false))
        {
            failed.Add(PipeStage);
        }

        return new PreparationResult(failed.Count == 0, failed);
    }
}
