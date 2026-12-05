namespace Purplex.Agent.Core.InstallSetup;

/// <summary>setup 러너가 쓰는 포트를 묶은 불변 record다.</summary>
public sealed record SetupPorts
{
    public required ISetupFiles Files { get; init; }

    public required ISetupSecurity Security { get; init; }

    public required IMachineDataProtector Protector { get; init; }

    public required ISetupOffsets Offsets { get; init; }

    public required IInstallSettingsStore Settings { get; init; }

    public required IServiceEnvironment ServiceEnvironment { get; init; }
}
