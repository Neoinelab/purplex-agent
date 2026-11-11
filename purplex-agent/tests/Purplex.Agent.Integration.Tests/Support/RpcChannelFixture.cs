using System.Security.Principal;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Integration.Tests.Support;

/// <summary>실행마다 겹치지 않는 RPC 시험 이름과 권한. 앞머리는 LDAP 때와 같은 ldapChannels.* 설정 값이고 뒤에 GUID와 Rpc를 붙인다(RPC-001 BR-65).</summary>
internal sealed class RpcChannelFixture
{
    public RpcChannelFixture()
    {
        var objectPrefix = IntegrationValues.Require("ldapChannels.objectPrefix");
        var pipePrefix = IntegrationValues.Require("ldapChannels.pipePrefix");
        var suffix = Guid.NewGuid().ToString("N");
        Names = new ChannelNames(
            $"{objectPrefix}{suffix}RpcRules",
            $"{objectPrefix}{suffix}RpcChanged",
            $@"\\.\pipe\{pipePrefix}-{suffix}-Rpc");
        ShortPipeName = $"{pipePrefix}-{suffix}-Rpc";
    }

    public static SecurityIdentifier CurrentUser { get; } = WindowsIdentity.GetCurrent().User!;

    public static SecurityIdentifier System { get; } = new(WellKnownSidType.LocalSystemSid, null);

    public static SecurityIdentifier Administrators { get; } = new(WellKnownSidType.BuiltinAdministratorsSid, null);

    public ChannelNames Names { get; }

    public string ShortPipeName { get; }

    /// <summary>운영 프로필 권한을 쓰되 이름만 시험용이고 소유자는 현재 계정을 허용한다.</summary>
    public ChannelProfile ProductionAclProfile() =>
        new(Names, ChannelProfiles.RpcProduction.Access with { AllowedOwners = [CurrentUser, Administrators] });

    /// <summary>현재 계정을 읽기 주체로 두는 시험 프로필. 쓰는 주체는 SYSTEM이라 현재 계정은 읽기 권한 값만 갖는다.</summary>
    public ChannelProfile ReaderProfile() => new(
        Names,
        new ChannelAccessPolicy([System], [CurrentUser, Administrators])
        {
            Readers = [new ChannelReader(CurrentUser, 0x00020004, 0x00120000, 0x00120082)],
        });

    /// <summary>현재 계정이 전체 권한을 갖는 시험 프로필. 파이프 서버 인스턴스를 여러 개 만들 수 있다.</summary>
    public ChannelProfile OwnerProfile() => new(Names, new ChannelAccessPolicy([CurrentUser], [CurrentUser, Administrators]));
}
