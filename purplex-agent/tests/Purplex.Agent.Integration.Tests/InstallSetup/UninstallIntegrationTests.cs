using System.Diagnostics;
using Microsoft.Win32;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.InstallSetup;
using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Integration.Tests.InstallSetup;

/// <summary>
/// 레지스트리, 파일 시스템의 연결 지점, 커널 이벤트를 실제 Windows에서 본다(INS-003 6장). 실제 HKLM, 실제 ProgramData, LSASS는 쓰지 않는다.
/// 계약: <c>Infrastructure.InstallSetup.RegistryInstallSettings(RegistryHive hive, string keyPath)</c>(<c>IInstallSettingsStore</c>, 64비트 보기),
/// <c>UninstallFileSystem</c>(<c>IUninstallFiles</c>), <c>Communication.Channels.UnloadSignalTrigger(string name)</c>(<c>IUnloadTrigger</c>).
/// 설정 값 install.registryTests와 install.aclTests는 true일 때만 시험한다.
/// </summary>
public sealed class UninstallIntegrationTests
{
    private static void RequireEnabled(string valueName)
    {
        if (!string.Equals(IntegrationValues.Require(valueName), "true", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"[integration-skip] {valueName}가 true가 아닙니다");
        }
    }

    // Scenario: INS-003/S-32 입력값 저장·읽기·지우기가 실제 레지스트리에서 왕복한다
    [Fact]
    [Trait("Scenario", "INS-003/S-32")]
    public void RegistryInstallSettings_TestKey_RoundTripsStringValues()
    {
        RequireEnabled("install.registryTests");
        // 시험 전용 HKCU 임시 키만 쓴다.
        var keyPath = @"Software\PurplexAgentTests\" + Guid.NewGuid().ToString("N");
        using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        try
        {
            var store = new RegistryInstallSettings(RegistryHive.CurrentUser, keyPath);
            store.Write("AGENT_ID", "dc01");

            store.Write("PROTECTION_MODE", "Both");
            store.Write("AGENT_PROFILE", "Dev");
            store.Delete("AGENT_ID");
            var read = store.Read();

            Assert.Equal(
                ["AGENT_PROFILE=Dev", "PROTECTION_MODE=Both"],
                read.Select(pair => $"{pair.Key}={pair.Value}").Order(StringComparer.Ordinal));
            using (var key = root.OpenSubKey(keyPath)!)
            {
                Assert.Equal(RegistryValueKind.String, key.GetValueKind("PROTECTION_MODE"));
                Assert.Equal(RegistryValueKind.String, key.GetValueKind("AGENT_PROFILE"));
            }

            store.DeleteKey();
            using var gone = root.OpenSubKey(keyPath);
            Assert.Null(gone);
        }
        finally
        {
            root.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false);
        }
    }

    // Scenario: INS-003/S-33 데이터 정리는 실제 정션을 따라가지 않고 숨김·읽기 전용 파일도 지운다
    [Fact]
    [Trait("Scenario", "INS-003/S-33")]
    public async Task Cleanup_RealJunction_IsRemovedWithoutTouchingItsTarget()
    {
        RequireEnabled("install.aclTests");
        using var rig = new UninstallRig();
        var target = Directory.CreateDirectory(rig.OutsidePath("X")).FullName;
        var inside = Path.Combine(target, "inside.txt");
        File.WriteAllText(inside, "keep");
        var junction = rig.DataPath("logs");
        MakeJunction(junction, target);
        rig.WriteData("a.json");
        File.SetAttributes(rig.DataPath("a.json"), FileAttributes.Hidden | FileAttributes.ReadOnly);
        try
        {
            await rig.CleanupAsync();

            Assert.False(Directory.Exists(junction));
            Assert.False(File.Exists(rig.DataPath("a.json")));
            Assert.Equal("keep", File.ReadAllText(inside));
        }
        finally
        {
            if (Directory.Exists(junction))
            {
                Directory.Delete(junction);
            }
        }
    }

    // Scenario: INS-003/S-34 빼기 신호는 열기만 하고 없으면 오류 2를 돌려준다
    [Fact]
    [Trait("Scenario", "INS-003/S-34")]
    public void UnloadSignalTrigger_OpensExistingEventOnly()
    {
        var prefix = IntegrationValues.Require("ldapChannels.objectPrefix");
        var existingName = prefix + "Unload" + Guid.NewGuid().ToString("N");
        var missingName = prefix + "Missing" + Guid.NewGuid().ToString("N");
        using var existing = new EventWaitHandle(false, EventResetMode.ManualReset, existingName);

        var opened = new UnloadSignalTrigger(existingName).OpenAndSet();
        var missing = new UnloadSignalTrigger(missingName).OpenAndSet();

        Assert.Equal(0u, opened);
        Assert.True(existing.WaitOne(0));
        Assert.Equal(2u, missing);
        Assert.False(EventWaitHandle.TryOpenExisting(missingName, out _));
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
