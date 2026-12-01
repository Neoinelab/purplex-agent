using System.Security.AccessControl;
using Purplex.Agent.Core.Wal;
using Purplex.Agent.Infrastructure.Markers;

namespace Purplex.Agent.Infrastructure.Wal;

/// <summary>
/// WAL 폴더 하나의 파일 입출력(PIPE-001 BR-11·BR-29). 새 폴더만 허용 계정(<see cref="MarkerAccess"/>)에 전체 권한을 주고 상속을 끊는다.
/// 이미 있는 폴더의 권한은 건드리지 않는다. 파일은 다른 손잡이가 읽고 지울 수 있게 공유 모드로 연다.
/// </summary>
public sealed class WalFolderFiles : IWalFolder
{
    private const string TempSuffix = ".tmp";

    private readonly string _path;
    private readonly MarkerAccess _access;

    public WalFolderFiles(string path)
        : this(path, MarkerAccess.Production)
    {
    }

    public WalFolderFiles(string path, MarkerAccess access)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(access);
        _path = path;
        _access = access;
    }

    public string Path => _path;

    public IReadOnlyList<string>? ListFiles()
    {
        if (!Directory.Exists(_path))
        {
            return null;
        }

        return [.. Directory.EnumerateFiles(_path).Select(file => System.IO.Path.GetFileName(file))];
    }

    public void Create()
    {
        if (Directory.Exists(_path))
        {
            return;
        }

        var parent = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(_path));
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        new DirectoryInfo(_path).Create(NewFolderSecurity());
    }

    public Stream OpenRead(string name) =>
        new FileStream(PathOf(name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    public IWalFileWriter CreateNew(string name)
    {
        var path = PathOf(name);
        using (new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read | FileShare.Delete))
        {
            // 빈 파일만 만든다. 쓰기 손잡이는 덧붙일 때 연다(WalSegmentFileWriter).
        }

        return new WalSegmentFileWriter(path);
    }

    public void Replace(string name, ReadOnlySpan<byte> content)
    {
        var target = PathOf(name);
        var temp = target + TempSuffix;
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            stream.Write(content);
            stream.Flush(flushToDisk: true);
        }

        File.Move(temp, target, overwrite: true);
    }

    public void Delete(string name) => File.Delete(PathOf(name));

    private string PathOf(string name) => System.IO.Path.Combine(_path, name);

    private DirectorySecurity NewFolderSecurity()
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var account in _access.Accounts)
        {
            security.AddAccessRule(new FileSystemAccessRule(
                account,
                FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));
        }

        return security;
    }
}
