using System.IO.Pipes;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>실제 named pipe 서버 인스턴스. RPC 인스턴스가 이어받아 연결 PID 묻기만 더한다.</summary>
public class NamedPipeEventListener : IEventPipeListener
{
    private readonly NamedPipeServerStream _stream;

    internal NamedPipeEventListener(NamedPipeServerStream stream)
    {
        _stream = stream;
    }

    public System.Runtime.InteropServices.SafeHandle Handle => _stream.SafePipeHandle;

    public Task WaitForConnectionAsync(CancellationToken cancellationToken) => _stream.WaitForConnectionAsync(cancellationToken);

    public async Task<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        await _stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);

    public void Disconnect() => _stream.Disconnect();

    public void Dispose()
    {
        _stream.Dispose();
        GC.SuppressFinalize(this);
    }
}
