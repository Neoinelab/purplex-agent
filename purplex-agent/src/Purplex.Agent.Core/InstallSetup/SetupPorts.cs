namespace Purplex.Agent.Core.InstallSetup;

/// <summary>setup 러너가 쓰는 포트 4개를 묶은 불변 record다(포트가 4개라 A11의 역할별 record 규칙을 따름).</summary>
public sealed record SetupPorts
{
    public required ISetupFiles Files { get; init; }

    public required ISetupSecurity Security { get; init; }

    public required IMachineDataProtector Protector { get; init; }

    public required ISetupOffsets Offsets { get; init; }
}
