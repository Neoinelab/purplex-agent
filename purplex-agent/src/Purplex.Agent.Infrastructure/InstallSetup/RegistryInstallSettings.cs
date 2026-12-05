using Microsoft.Win32;
using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Infrastructure.InstallSetup;

/// <summary>설치 입력값의 레지스트리 저장소. 64비트 보기의 문자열(REG_SZ) 값만 다룬다(INS-003 BR-43·BR-44).</summary>
public sealed class RegistryInstallSettings : IInstallSettingsStore
{
    private readonly RegistryHive _hive;
    private readonly string _keyPath;

    public RegistryInstallSettings(RegistryHive hive, string keyPath)
    {
        _hive = hive;
        _keyPath = keyPath;
    }

    public IReadOnlyDictionary<string, string> Read()
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var root = OpenRoot();
        using var key = root.OpenSubKey(_keyPath);
        if (key is null)
        {
            return values;
        }

        foreach (var name in key.GetValueNames())
        {
            if (key.GetValueKind(name) == RegistryValueKind.String && key.GetValue(name) is string text)
            {
                values[name] = text;
            }
        }

        return values;
    }

    public void Write(string name, string value)
    {
        using var root = OpenRoot();
        using var key = root.CreateSubKey(_keyPath, writable: true);
        key.SetValue(name, value, RegistryValueKind.String);
    }

    public void Delete(string name)
    {
        using var root = OpenRoot();
        using var key = root.OpenSubKey(_keyPath, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }

    public void DeleteKey()
    {
        using var root = OpenRoot();
        root.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);
        DeleteParentIfEmpty(root);
    }

    // 부모는 제품 키다. 다른 것이 남아 있으면 두고, 비었을 때만 지워 흔적을 남기지 않는다.
    private void DeleteParentIfEmpty(RegistryKey root)
    {
        var separator = _keyPath.LastIndexOf('\\');
        if (separator <= 0)
        {
            return;
        }

        var parentPath = _keyPath[..separator];
        using (var parent = root.OpenSubKey(parentPath))
        {
            if (parent is null || parent.SubKeyCount > 0 || parent.ValueCount > 0)
            {
                return;
            }
        }

        root.DeleteSubKey(parentPath, throwOnMissingSubKey: false);
    }

    private RegistryKey OpenRoot() => RegistryKey.OpenBaseKey(_hive, RegistryView.Registry64);
}
