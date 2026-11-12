using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Service.Tests.Fakes;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// 호스트 조립 시험이 Windows 내장 RPC 필터의 OS 경계(필터 엔진, 감사 정책, 파일 감시)를 Fake로 바꿔 끼우는 묶음.
/// 이것을 끼우지 않으면 서비스 모드 호스트를 시작하는 시험이 개발 PC의 실제 Windows 필터 엔진을 연다(RPC-005 BR-50).
/// 규칙 파일 읽기(<c>IPlatformFilterFile</c>)는 시험용 임시 폴더의 파일만 읽으므로 실제 구현을 그대로 둔다.
/// </summary>
public sealed class PlatformFilterFakes
{
    public FakePlatformFilterEngine Engine { get; } = new();

    public FakeAuditPolicyReader Audit { get; } = new();

    public FakePlatformFilterWatcher Watcher { get; } = new();

    public void Register(IServiceCollection services)
    {
        services.AddSingleton<IPlatformFilterEngine>(Engine);
        services.AddSingleton<IAuditPolicyReader>(Audit);
        services.AddSingleton<IPlatformFilterWatcher>(Watcher);
    }
}
