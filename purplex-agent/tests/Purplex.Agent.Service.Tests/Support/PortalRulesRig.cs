using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.SharedMemory;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Core.Tests.Portal.Rules;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>규칙 배포 시험이 정하는 환경. 파일 글자는 호스트를 시작하기 전에 규칙 폴더에 쓴다.</summary>
public sealed record PortalRulesOptions
{
    public string Mode { get; init; } = "Both";

    public bool IsService { get; init; } = true;

    public string Account { get; init; } = "SYSTEM";

    public string? LdapFile { get; init; }

    public byte[]? LdapFileBytes { get; init; }

    public string? RpcFile { get; init; }

    public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();

    public DateTimeOffset? StartAt { get; init; }

    /// <summary>참이면 시작 때 쓴 LDAP 문서를 DLL이 확인한 것으로 한다(시나리오의 "L0이 마지막 적용 문서이다").</summary>
    public bool ConfirmStartup { get; init; } = true;

    /// <summary>참이면 시작한 뒤 LDAP DLL이 파이프에 연결된 것으로 한다.</summary>
    public bool DllConnected { get; init; } = true;

    /// <summary>값이 있으면 LDAP 규칙 쓰기를 가짜 대신 실제 조립(장부 기록을 포함)으로 하되 이 프로필의 공유 메모리 이름을 쓴다. 시험용 이름이다.</summary>
    public ChannelProfile? LdapMemory { get; init; }

    /// <summary>값이 있으면 RPC 규칙 쓰기도 실제 조립으로 하고 이 프로필의 공유 메모리 이름을 쓴다.</summary>
    public ChannelProfile? RpcMemory { get; init; }
}

/// <summary>
/// 포털 시험 도구(<see cref="PortalRig"/>) 위에 PORTAL-002의 Fake를 얹은 도구: 실제 purplex-rules.dll, 실제 규칙 파일(임시 폴더), 실제 적용 추적기,
/// 가짜 LDAP·RPC 공유 메모리, 가짜 DLL 보고 공급자, 메모리 REST 원천, 가짜 내장 필터 처리. 주기 처리는 가짜 시계 위에서 실제로 돈다.
/// 기대하는 조립은 tests-002.md에 있다.
/// </summary>
public sealed class PortalRulesRig : IDisposable
{
    private readonly PortalRulesOptions _options;
    private readonly PortalRig _rig;
    private RecordingHookSink? _sink;

    public PortalRulesRig(PortalRulesOptions? options = null)
    {
        _options = options ?? new PortalRulesOptions();
        _rig = new PortalRig(new PortalRigOptions
        {
            Mode = _options.Mode,
            IsService = _options.IsService,
            Account = _options.Account,
            RealLoops = true,
            RealRules = true,
            Settings = _options.Settings,
            StartAt = _options.StartAt,
            Customize = Register,
        });
        Ldap = new FakeLdapMemory(_rig.Order);
        Dll = new FakeDllReports(() => _rig.Host.Host.Services, _rig.Clock);
        Dll.Attach(Ldap);
        Export = new MemoryRuleExport(_rig.Clock, _rig.Order);
        Filters = new FakePlatformFilterReprocessor(_rig.Order);
        WriteInitialFiles();
    }

    public PortalRig Portal => _rig;

    public FakeLdapMemory Ldap { get; }

    public FakeDllReports Dll { get; }

    public MemoryRuleExport Export { get; }

    public FakePlatformFilterReprocessor Filters { get; }

    public FailingRuleFileSystem Disk { get; } = new();

    public string LdapPath => _rig.Host.LdapRulesPath;

    public string RpcPath => _rig.Host.RpcRulesPath;

    public FakeRpcWriter RpcMemory => _rig.Host.RpcWriter;

    public IReadOnlyList<LdapPublication> Published => _sink?.Published ?? [];

    public T Get<T>()
        where T : notnull => _rig.Get<T>();

    /// <summary>호스트를 만들되 시작하지 않는다.</summary>
    public void Build() => _rig.Build();

    /// <summary>시작하고 첫 포털 연결과 LDAP·RPC 시작 경로가 끝나기를 기다린 뒤, 선택에 따라 DLL 연결과 시작 문서 확인을 한다.</summary>
    public async Task StartAsync()
    {
        _rig.Build();
        await _rig.StartAsync();
        Assert.True(_rig.WaitForConnection(), "첫 연결과 register가 오지 않았습니다");
        WaitForStartPaths();
    }

    /// <summary>시작만 하고 아무것도 기다리지 않는다(선적재처럼 포털 연결 전의 동작을 보는 시험용).</summary>
    public async Task StartWithoutWaitingAsync()
    {
        _rig.Build();
        await _rig.StartAsync();
    }

    /// <summary>켜진 LDAP·RPC 시작 경로가 끝나고 주기 처리 타이머가 가짜 시계에 자리 잡기를 기다린 뒤 <see cref="StartAsync"/>의 뒷일을 한다.</summary>
    public void WaitForStartPaths()
    {
        var host = _rig.Host;
        var reached = StartPathRig.WaitUntil(() =>
            (!host.LdapAllowed || _rig.Order.CountOf("LDAP 파이프 시작") > 0) && (!host.RpcAllowed || _rig.Order.CountOf("RPC 파이프 시작") > 0));
        Assert.True(reached, "시작 경로가 끝나지 않았습니다: " + string.Join(", ", _rig.Order.Calls) + " / 오류: " + string.Join(" | ", _rig.Host.Log.Errors));
        var last = -1;
        for (var stable = 0; stable < 4; stable++)
        {
            Thread.Sleep(40);
            stable = _rig.Clock.ActiveTimerCount == last ? stable : -1;
            last = _rig.Clock.ActiveTimerCount;
        }

        AfterStart();
    }

    /// <summary>선적재 시험용 시작: 호스트를 만들고 LDAP DLL을 연결한 뒤 정한 답을 하게 하고 시작한다. 아무것도 기다리지 않는다.</summary>
    public async Task StartForPreloadAsync(params DllReply[] script)
    {
        _rig.Build();
        if (_rig.Host.LdapAllowed)
        {
            Dll.Connect();
            if (script.Length > 0)
            {
                Dll.Script(script);
            }
        }

        await _rig.StartAsync();
    }

    public void WaitForPortal() => Assert.True(_rig.WaitForConnection(), "첫 연결과 register가 오지 않았습니다");

    /// <summary>포털이 메시지를 보낸다.</summary>
    public void Send(string text) => _rig.Portal.Latest!.Inject(text);

    public void PushLdap(string document) => Send(PortalRuleSamples.LdapPush(document));

    public void PushRpc(string document) => Send(PortalRuleSamples.RpcPush(document));

    /// <summary>에이전트가 지금까지 포털로 보낸 해당 종류의 응답(연결이 여러 번이어도 모두).</summary>
    public IReadOnlyList<string> Sent(string messageType) =>
        _rig.Portal.Connections.SelectMany(connection => connection.Sent).Where(text => PortalProbe.Type(text) == messageType).ToList();

    public bool WaitForResponses(string messageType, int count) => PortalRig.WaitUntil(() => Sent(messageType).Count >= count);

    /// <summary>응답이 더 오지 않는지 잠깐 기다려 본다. 응답 수를 돌려준다.</summary>
    public int SettledCount(string messageType)
    {
        Thread.Sleep(150);
        return Sent(messageType).Count;
    }

    public JsonElement HeaderOf(string messageType, int index = 0) => PortalProbe.Payload(Sent(messageType)[index]).GetProperty("header");

    public string MessageOf(string messageType, int index = 0) => HeaderOf(messageType, index).GetProperty("message").GetString()!;

    public bool SuccessOf(string messageType, int index = 0) => HeaderOf(messageType, index).GetProperty("success").GetBoolean();

    public string[] ValidationErrorsOf(string messageType, int index = 0) =>
        PortalProbe.Payload(Sent(messageType)[index]).GetProperty("validation_errors").EnumerateArray().Select(e => e.GetString()!).ToArray();

    public void Advance(double seconds) => _rig.AdvanceSeconds(seconds);

    public byte[] LdapBytes() => ReadWhenFree(LdapPath);

    public byte[] RpcBytes() => ReadWhenFree(RpcPath);

    /// <summary>에이전트가 파일을 바꾸는 순간(이름 바꾸기·쓰기)에는 열기가 잠깐 실패하므로, 풀릴 때까지 짧게 다시 읽는다.</summary>
    private static byte[] ReadWhenFree(string path)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return File.ReadAllBytes(path);
            }
            catch (IOException) when (attempt < 100)
            {
                Thread.Sleep(10);
            }
        }
    }

    public static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);

    public void Dispose() => _rig.Dispose();

    private void AfterStart()
    {
        if (!_options.DllConnected || !_rig.Host.LdapAllowed)
        {
            return;
        }

        Dll.Connect();
        if (_options.ConfirmStartup && _rig.Get<ApplyTracker>().Pending is not null)
        {
            Dll.ConfirmPending();
        }
    }

    private void Register(IServiceCollection services)
    {
        if (_options.LdapMemory is { } ldapMemory)
        {
            RegisterRealMemory(services, ldapMemory, _options.RpcMemory);
        }
        else
        {
            services.AddSingleton<ISharedRuleWriter>(Ldap);
            services.AddSingleton<IApplyEffects>(provider => new ApplyEffects(
                Ldap, provider.GetRequiredService<RulesetHashWatch>(), provider.GetRequiredService<ApplyFileTargets>()));
        }

        services.AddSingleton<ISidResolver>(new EmptySidResolver());
        services.AddSingleton<IRuleFileSystem>(Disk);
        services.AddSingleton<IHookDocumentSink>(provider => _sink = new RecordingHookSink(provider.GetRequiredService<ApplyTracker>()));
        services.AddSingleton<IRuleExportSource>(Export);
        services.AddSingleton<IPlatformFilterReprocessor>(Filters);
    }

    // 운영 조립이 만든 쓰기 경로를 그대로 쓰고 공유 메모리 이름만 시험용으로 바꾼다. RPC는 호스트 Fake가 덮은 LDAP 적용 효과와 RPC 적용기를 운영 등록으로 되돌린다.
    private static void RegisterRealMemory(IServiceCollection services, ChannelProfile ldap, ChannelProfile? rpc)
    {
        services.AddSingleton(ldap);
        services.Add(services.First(descriptor => descriptor.ServiceType == typeof(IApplyEffects)));
        if (rpc is null)
        {
            return;
        }

        var production = services.First(descriptor => descriptor.ServiceType == typeof(RpcRuleApplier));
        services.AddKeyedSingleton("rpc", (provider, _) => new LazySharedRuleWriter(
            rpc, SharedRuleSlotSettings.ForRpc(provider.GetRequiredService<AgentSettings>())));
        services.Add(production);
    }

    private void WriteInitialFiles()
    {
        if (_options.LdapFileBytes is { } bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LdapPath)!);
            File.WriteAllBytes(LdapPath, bytes);
        }
        else if (_options.LdapFile is { } ldap)
        {
            StartPathRig.WriteFile(LdapPath, ldap);
        }

        if (_options.RpcFile is { } rpc)
        {
            StartPathRig.WriteFile(RpcPath, rpc);
        }
    }
}
