using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>데이터 폴더를 확인하고 쓰고 지우는 포트.</summary>
public sealed record UninstallDataPorts
{
    public required ISetupSecurity Security { get; init; }

    public required ISetupFiles Files { get; init; }

    public required IUninstallFiles Entries { get; init; }
}

/// <summary>컴퓨터에 남은 서비스와 등록 정보를 다루는 포트.</summary>
public sealed record UninstallMachinePorts
{
    public required IAgentServiceProbe Service { get; init; }

    public required IInstallSettingsStore Settings { get; init; }

    public required IEventSourceRegistry EventSources { get; init; }
}

/// <summary>보호 기능을 거두는 포트.</summary>
public sealed record UninstallProtectionPorts
{
    public required IUnloadTrigger Unload { get; init; }

    public required ILsassModuleList Modules { get; init; }

    public required IPlatformFilterEngine Filters { get; init; }
}

/// <summary>uninstall 러너가 쓰는 포트를 역할별로 묶은 불변 record다.</summary>
public sealed record UninstallPorts
{
    public required IRunningAccount Account { get; init; }

    public required UninstallDataPorts Data { get; init; }

    public required UninstallMachinePorts Machine { get; init; }

    public required UninstallProtectionPorts Protection { get; init; }
}
