using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.InstallSetup;
using Purplex.Agent.Infrastructure.Portal;
using Purplex.Agent.Integration.Tests.Portal;
using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Integration.Tests.InstallSetup;

/// <summary>
/// 실제 DPAPI와 실제 폴더 권한을 한 번씩 본다(INS-002 BR-22~BR-24, BR-27, BR-35, BR-36). 모두 임시 폴더만 쓴다.
/// 계약: <c>Infrastructure.InstallSetup</c>의 <c>DpapiMachineProtector</c>(<c>IMachineDataProtector</c>), <c>WindowsSetupSecurity</c>(<c>ISetupSecurity</c>),
/// <c>SetupFileSystem(ISetupSecurity)</c>(<c>ISetupFiles</c>)는 public이고 인수 없는 생성자(또는 위 생성자)를 가진다.
/// Core의 <c>PortalTokenFileWriter(IMachineDataProtector, ISetupFiles).Write(경로, 토큰)</c>이 setup의 토큰 쓰기다.
/// 설정 값 install.aclTests는 관리자 권한 셸에서만 true로 둔다.
/// </summary>
public sealed class InstallSetupIntegrationTests
{
    private static readonly SecurityIdentifier SystemSid = new(WellKnownSidType.LocalSystemSid, null);
    private static readonly SecurityIdentifier AdministratorsSid = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier UsersSid = new(WellKnownSidType.BuiltinUsersSid, null);

    private static void RequireAclTests()
    {
        var value = IntegrationValues.Require("install.aclTests");
        if (!string.Equals(value, "true", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("[integration-skip] install.aclTests가 true가 아닙니다");
        }
    }

    // Scenario: INS-002/S-24 setup의 토큰 쓰기로 만든 파일을 에이전트의 토큰 읽기가 같은 토큰으로 푼다
    [Fact]
    [Trait("Scenario", "INS-002/S-24")]
    public void TokenWriter_WrittenFile_IsDecryptedByAgentTokenReader()
    {
        PortalIntegrationSupport.RequireDpapi();
        using var folder = new TempFolder();
        var path = folder.PathOf(".portal-token");
        // 권한 걸기는 가짜로 둔다. 이 시험은 암호화 형식만 본다.
        var writer = new PortalTokenFileWriter(new DpapiMachineProtector(), new SetupFileSystem(new FakeSetupSecurity()));

        writer.Write(path, SetupSamples.Token);
        var read = new DpapiPortalTokenFile(path).Read();

        Assert.Equal(PortalTokenFileState.Decrypted, read.State);
        Assert.Equal(SetupSamples.Token, PortalTokenParser.Parse(read.Text!)?.Reveal());
        Assert.True(File.GetAttributes(path).HasFlag(FileAttributes.Hidden));
    }

    // Scenario: INS-002/S-25 데이터 폴더 권한은 상속을 끊고 SYSTEM과 Administrators만 남는다
    [Fact]
    [Trait("Scenario", "INS-002/S-25")]
    public void WindowsSetupSecurity_Apply_ProtectsFolderWithTwoAccountsAndAdministratorsOwner()
    {
        RequireAclTests();
        using var folder = new TempFolder();
        var target = folder.CreateDirectory("data");
        var directory = new DirectoryInfo(target);
        var open = directory.GetAccessControl();
        open.AddAccessRule(new FileSystemAccessRule(
            UsersSid, FileSystemRights.Modify, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        directory.SetAccessControl(open);
        var child = Path.Combine(target, "F.txt");
        File.WriteAllText(child, "x");

        new WindowsSetupSecurity().Apply(new SetupAclRequest
        {
            Path = target,
            CreateFolder = false,
            Protected = true,
            FullControl = [SetupAccount.System, SetupAccount.Administrators],
            InheritToChildren = true,
            Owner = SetupAccount.Administrators,
        });

        var security = new DirectoryInfo(target).GetAccessControl();
        Assert.True(security.AreAccessRulesProtected);
        var rules = security.GetAccessRules(true, false, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();
        Assert.Equal(2, rules.Count);
        Assert.Equal([SystemSid, AdministratorsSid], rules.Select(rule => (SecurityIdentifier)rule.IdentityReference).OrderBy(sid => sid.Value, StringComparer.Ordinal));
        Assert.All(rules, rule =>
        {
            Assert.Equal(FileSystemRights.FullControl, rule.FileSystemRights);
            Assert.Equal(InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, rule.InheritanceFlags);
        });
        Assert.Equal(AdministratorsSid, security.GetOwner(typeof(SecurityIdentifier)));
        var childRules = new FileInfo(child).GetAccessControl().GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>();
        Assert.DoesNotContain(childRules, rule => rule.IdentityReference.Equals(UsersSid));
    }

    // Scenario: INS-002/S-26 실제 연결 지점은 연결 지점으로 알아보고 대상 폴더의 권한을 바꾸지 않는다
    [Fact]
    [Trait("Scenario", "INS-002/S-26")]
    public async Task SymbolCacheStep_RealJunction_WarnsAndLeavesTargetAclUntouched()
    {
        RequireAclTests();
        using var folder = new TempFolder();
        var target = folder.CreateDirectory("T");
        var junction = folder.PathOf("J");
        MakeJunction(junction, target);
        var before = new DirectoryInfo(target).GetAccessControl().GetSecurityDescriptorSddlForm(AccessControlSections.Access | AccessControlSections.Owner);
        var paths = new SetupPaths
        {
            ProgramDataDirectory = folder.PathOf("data"),
            InstallDirectory = folder.CreateDirectory("app"),
            SymbolCacheDirectory = junction,
        };
        var security = new WindowsSetupSecurity();
        var ports = new SetupPorts
        {
            Files = new SetupFileSystem(security),
            Security = security,
            Protector = new FakeMachineProtector(),
            Offsets = new FakeSetupOffsets(),
            Settings = new FakeInstallSettings(),
            ServiceEnvironment = new FakeServiceEnvironment(),
        };

        var outcome = await new SetupRunner(paths, ports, TimeProvider.System).RunAsync(SetupSamples.Defaults(), CancellationToken.None);

        try
        {
            Assert.Contains("경고: 심볼 캐시 폴더 (연결 지점입니다)", outcome.Lines);
            var after = new DirectoryInfo(target).GetAccessControl().GetSecurityDescriptorSddlForm(AccessControlSections.Access | AccessControlSections.Owner);
            Assert.Equal(before, after);
        }
        finally
        {
            Directory.Delete(junction);
        }
    }

    private static void MakeJunction(string junction, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{junction}\" \"{target}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }
}
