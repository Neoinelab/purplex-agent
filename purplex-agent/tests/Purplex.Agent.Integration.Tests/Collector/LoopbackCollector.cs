using System.Net;
using System.Security.Cryptography.X509Certificates;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Purplex.Agent.Grpc;

namespace Purplex.Agent.Integration.Tests.Collector;

/// <summary>루프백 모의 Collector가 받은 것. 스트림마다 메시지 목록, 연결 수, 클라이언트 인증서, 목록 묻기 경로를 모은다.</summary>
internal sealed class LoopbackCollectorRecord
{
    private readonly object _gate = new();
    private readonly List<List<LdapEvent>> _ldapStreams = [];
    private readonly List<List<RpcEvent>> _rpcStreams = [];
    private readonly List<string> _unaryPaths = [];
    private int _connections;
    private int _clientCertificates;

    public IReadOnlyList<(string NodeId, string Ip, int GrpcPort)> Members { get; init; } = [];

    public int Connections => Volatile.Read(ref _connections);

    public int ClientCertificates => Volatile.Read(ref _clientCertificates);

    public IReadOnlyList<IReadOnlyList<LdapEvent>> LdapStreams
    {
        get { lock (_gate) { return [.. _ldapStreams.Select(stream => (IReadOnlyList<LdapEvent>)[.. stream])]; } }
    }

    public IReadOnlyList<IReadOnlyList<RpcEvent>> RpcStreams
    {
        get { lock (_gate) { return [.. _rpcStreams.Select(stream => (IReadOnlyList<RpcEvent>)[.. stream])]; } }
    }

    public IReadOnlyList<string> UnaryPaths
    {
        get { lock (_gate) { return [.. _unaryPaths]; } }
    }

    public void Connected() => Interlocked.Increment(ref _connections);

    public void SawClientCertificate(X509Certificate2? certificate)
    {
        if (certificate is not null)
        {
            Interlocked.Increment(ref _clientCertificates);
        }
    }

    public List<LdapEvent> NewLdapStream() => Add(_ldapStreams);

    public List<RpcEvent> NewRpcStream() => Add(_rpcStreams);

    public void Append<T>(List<T> stream, T message)
    {
        lock (_gate)
        {
            stream.Add(message);
        }
    }

    public void Asked(string path)
    {
        lock (_gate)
        {
            _unaryPaths.Add(path);
        }
    }

    private List<T> Add<T>(List<List<T>> streams)
    {
        var stream = new List<T>();
        lock (_gate)
        {
            streams.Add(stream);
        }

        return stream;
    }
}

/// <summary>
/// 루프백 모의 Collector(COLL-001 BR-80). 127.0.0.1의 빈 포트에 HTTP/2 gRPC 서버를 열고, 시험 프로젝트가 같은 proto로 만든 서버 코드로 세 호출을 받는다.
/// 서버 인증서를 주면 TLS로 열고 클라이언트 인증서를 요구한다. 관리자 권한이 필요 없고 시험이 끝나면 닫는다.
/// </summary>
internal sealed class LoopbackCollector : IAsyncDisposable
{
    private readonly WebApplication _app;

    private LoopbackCollector(WebApplication app, LoopbackCollectorRecord record, string address)
    {
        _app = app;
        Record = record;
        Address = address;
    }

    public LoopbackCollectorRecord Record { get; }

    public string Address { get; }

    public int Port => new Uri(Address).Port;

    public static async Task<LoopbackCollector> StartAsync(LoopbackCollectorRecord record, X509Certificate2? serverCertificate = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddGrpc();
        builder.Services.AddSingleton(record);
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0, listen =>
        {
            listen.Protocols = HttpProtocols.Http2;
            listen.Use(next => async connection =>
            {
                record.Connected();
                await next(connection);
            });
            if (serverCertificate is not null)
            {
                listen.UseHttps(https =>
                {
                    https.ServerCertificate = serverCertificate;
                    https.ClientCertificateMode = ClientCertificateMode.RequireCertificate;
                    https.AllowAnyClientCertificate();
                });
            }
        }));
        var app = builder.Build();
        app.MapGrpcService<LdapIngest>();
        app.MapGrpcService<RpcIngest>();
        app.MapGrpcService<Members>();
        await app.StartAsync();
        var bound = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
        var scheme = serverCertificate is null ? "http" : "https";
        return new LoopbackCollector(app, record, $"{scheme}://127.0.0.1:{bound.Port}");
    }

    public async ValueTask DisposeAsync()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _app.StopAsync(limit.Token);
        await _app.DisposeAsync();
    }

    private sealed class LdapIngest(LoopbackCollectorRecord record) : LdapEventCollector.LdapEventCollectorBase
    {
        public override async Task<IngestSummary> IngestEvents(IAsyncStreamReader<LdapEvent> requestStream, ServerCallContext context)
        {
            record.SawClientCertificate(context.GetHttpContext().Connection.ClientCertificate);
            var stream = record.NewLdapStream();
            await foreach (var message in requestStream.ReadAllAsync(context.CancellationToken))
            {
                record.Append(stream, message);
            }

            return new IngestSummary { AcceptedCount = stream.Count };
        }
    }

    private sealed class RpcIngest(LoopbackCollectorRecord record) : RpcEventCollector.RpcEventCollectorBase
    {
        public override async Task<IngestSummary> IngestRpcEvents(IAsyncStreamReader<RpcEvent> requestStream, ServerCallContext context)
        {
            record.SawClientCertificate(context.GetHttpContext().Connection.ClientCertificate);
            var stream = record.NewRpcStream();
            await foreach (var message in requestStream.ReadAllAsync(context.CancellationToken))
            {
                record.Append(stream, message);
            }

            return new IngestSummary { AcceptedCount = stream.Count };
        }
    }

    private sealed class Members(LoopbackCollectorRecord record) : AgentClusterService.AgentClusterServiceBase
    {
        public override Task<ClusterMembersReply> GetClusterMembers(ClusterMembersRequest request, ServerCallContext context)
        {
            record.Asked(context.Method);
            var reply = new ClusterMembersReply();
            foreach (var (nodeId, ip, port) in record.Members)
            {
                reply.Members.Add(new CollectorMember { NodeId = nodeId, Ip = ip, GrpcPort = port });
            }

            return Task.FromResult(reply);
        }
    }
}
