using System.Security;
using System.Security.AccessControl;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Infrastructure.Markers;

/// <summary>
/// 크래시 방지 표시 파일(BR-41). 같은 폴더의 임시 파일에 권한을 준 채 다 쓰고 이름을 바꿔, 읽는 쪽이 반쯤 쓴 파일을 보지 않게 한다.
/// 모든 실패는 <see cref="IOException"/>으로 바꿔 던진다.
/// </summary>
public sealed class CrashMarkerFile : ICrashMarkerFile
{
    private readonly string _path;
    private readonly MarkerAccess _access;

    public CrashMarkerFile(string path)
        : this(path, MarkerAccess.Production)
    {
    }

    public CrashMarkerFile(string path, MarkerAccess access)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(access);
        _path = path;
        _access = access;
    }

    public string Path => _path;

    public MarkerFileRead Read()
    {
        try
        {
            using var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var ownerAllowed = MarkerFileSecurity.IsOwnerAllowed(stream.GetAccessControl());
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return new MarkerFileRead(bytes, ownerAllowed);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new MarkerFileRead(null, true);
        }
        catch (Exception exception) when (IsConvertible(exception))
        {
            throw new IOException("표시 파일을 읽지 못했습니다.", exception);
        }
    }

    public void Write(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        var temp = TempPath();
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
            WriteTemp(temp, bytes);
            File.Move(temp, _path, overwrite: true);
        }
        catch (Exception exception) when (IsConvertible(exception))
        {
            TryDelete(temp);
            throw new IOException("표시 파일을 쓰지 못했습니다.", exception);
        }
        catch (IOException)
        {
            TryDelete(temp);
            throw;
        }
    }

    public void Delete()
    {
        try
        {
            File.Delete(_path);
        }
        catch (Exception exception) when (IsConvertible(exception))
        {
            throw new IOException("표시 파일을 지우지 못했습니다.", exception);
        }
    }

    private void WriteTemp(string temp, byte[] bytes)
    {
        var info = new FileInfo(temp);
        using var stream = info.Create(FileMode.CreateNew, FileSystemRights.Write | FileSystemRights.ReadPermissions, FileShare.None, 4096, FileOptions.WriteThrough, MarkerFileSecurity.CreateForNewFile(_access));
        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
    }

    private string TempPath()
    {
        var folder = System.IO.Path.GetDirectoryName(_path) ?? string.Empty;
        return System.IO.Path.Combine(folder, System.IO.Path.GetFileName(_path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (IsConvertible(exception) || exception is IOException)
        {
            // 임시 파일 정리 실패는 원래 오류를 가리지 않도록 무시한다. 이름이 매번 달라 다음 쓰기를 막지 않는다.
        }
    }

    private static bool IsConvertible(Exception exception) =>
        exception is UnauthorizedAccessException or SecurityException or InvalidOperationException or ArgumentException or NotSupportedException;
}
