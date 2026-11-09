using System.Collections;
using System.Security.Principal;
using Microsoft.Extensions.Hosting.WindowsServices;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>실제 프로세스에서 ExecutionEnvironment를 한 번 캡처한다. 이 파일만 OS 전역을 읽는다.</summary>
public static class ProcessEnvironment
{
    private const string ProgramDataFolderName = "PurpleXAgent";

    public static ExecutionEnvironment Capture()
    {
        var variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            variables[(string)entry.Key] = entry.Value as string ?? string.Empty;
        }

        return new ExecutionEnvironment
        {
            EnvironmentVariables = variables,
            ApplicationDirectory = AppContext.BaseDirectory,
            MachineName = Environment.MachineName,
            ProgramDataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), ProgramDataFolderName),
            IsService = WindowsServiceHelpers.IsWindowsService(),
            AccountName = CurrentAccountName(),
        };
    }

    private static string CurrentAccountName()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.User?.IsWellKnown(WellKnownSidType.LocalSystemSid) == true ? "SYSTEM" : identity.Name;
    }
}
