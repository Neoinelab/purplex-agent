using System.Security.Principal;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Integration.Tests.Support;

/// <summary>실행마다 겹치지 않는 시험용 이름과 권한을 만든다. 앞머리는 설정 파일의 ldapChannels.* 값이다(BR-98).</summary>
internal sealed class ChannelFixture
{
    public ChannelFixture()
    {
        var objectPrefix = IntegrationValues.Require("ldapChannels.objectPrefix");
        var pipePrefix = IntegrationValues.Require("ldapChannels.pipePrefix");
        var suffix = Guid.NewGuid().ToString("N");
        Names = new ChannelNames(
            $"{objectPrefix}{suffix}Rules",
            $"{objectPrefix}{suffix}Changed",
            $@"\\.\pipe\{pipePrefix}-{suffix}");
        ShortPipeName = $"{pipePrefix}-{suffix}";
    }

    public static SecurityIdentifier CurrentUser { get; } = WindowsIdentity.GetCurrent().User!;

    public static SecurityIdentifier System { get; } = new(WellKnownSidType.LocalSystemSid, null);

    public static SecurityIdentifier Administrators { get; } = new(WellKnownSidType.BuiltinAdministratorsSid, null);

    public static SecurityIdentifier Everyone { get; } = new(WellKnownSidType.WorldSid, null);

    public ChannelNames Names { get; }

    /// <summary>NamedPipeClientStream에 넘기는 짧은 이름.</summary>
    public string ShortPipeName { get; }

    /// <summary>시험 프로필: 현재 계정이 전체 권한을 갖고, 관리자로 실행해 소유자가 Administrators가 돼도 허용한다.</summary>
    public ChannelProfile TestProfile() => new(Names, new ChannelAccessPolicy([CurrentUser], [CurrentUser, Administrators]));

    /// <summary>운영 프로필 권한(SYSTEM 전체 권한 하나)을 쓰되 이름만 시험용이고 소유자는 현재 계정을 허용한다.</summary>
    public ChannelProfile ProductionAclProfile() =>
        new(Names, ChannelProfiles.LdapProduction.Access with { AllowedOwners = [CurrentUser, Administrators] });

    public ChannelProfile WithAccess(ChannelAccessPolicy access) => new(Names, access);
}
