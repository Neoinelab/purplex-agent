using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>INS-002 Core 시험이 가짜 포트 묶음을 만드는 도구. 포트 묶음의 필드는 <c>SetupPorts</c>의 Files·Security·Protector·Offsets·Settings·ServiceEnvironment다.</summary>
public static class SetupRigs
{
    public static SetupPorts Ports(
        ISetupFiles files,
        ISetupSecurity? security = null,
        FakeMachineProtector? protector = null) => new()
        {
            Files = files,
            Security = security ?? new FakeSetupSecurity(),
            Protector = protector ?? new FakeMachineProtector(),
            Offsets = new FakeSetupOffsets(),
            Settings = new FakeInstallSettings(),
            ServiceEnvironment = new FakeServiceEnvironment(),
        };
}
