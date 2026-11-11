namespace Purplex.Agent.Core.Events;

/// <summary>한 연결의 줄 받는 곳. 연결 PID를 기억해 줄마다 확인하고, 경고는 연결마다 한 번만 남기게 한다(RPC-001 BR-31).</summary>
internal sealed class RpcConnectionSink : IRpcLineSink
{
    private readonly RpcEventIntake _intake;
    private readonly uint _connectionProcessId;

    public RpcConnectionSink(RpcEventIntake intake, uint connectionProcessId)
    {
        _intake = intake;
        _connectionProcessId = connectionProcessId;
    }

    public bool MismatchWarned { get; set; }

    public void Accept(ReadOnlySpan<byte> line) => _intake.Take(line, this, _connectionProcessId);
}
