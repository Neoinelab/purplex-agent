using Microsoft.Win32;
using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Infrastructure.InstallSetup;

/// <summary>서비스 키의 다중 문자열 <c>Environment</c> 값을 통째로 바꾼다(INS-003 BR-45).</summary>
public sealed class RegistryServiceEnvironment : IServiceEnvironment
{
    private const string ValueName = "Environment";

    private readonly RegistryHive _hive;
    private readonly string _serviceKeyPath;

    public RegistryServiceEnvironment(RegistryHive hive, string serviceKeyPath)
    {
        _hive = hive;
        _serviceKeyPath = serviceKeyPath;
    }

    public void Replace(IReadOnlyList<string> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        using var root = RegistryKey.OpenBaseKey(_hive, RegistryView.Registry64);

        // 키를 만들면 SCM이 모르는 반쪽짜리 서비스 키가 남는다.
        using var key = root.OpenSubKey(_serviceKeyPath, writable: true)
            ?? throw new InvalidOperationException("서비스 키가 없습니다");
        key.SetValue(ValueName, entries.ToArray(), RegistryValueKind.MultiString);
    }
}
