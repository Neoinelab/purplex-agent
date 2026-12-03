using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Infrastructure.InstallSetup;

/// <summary>
/// setup이 쓰는 파일 동작. 반쯤 쓴 파일을 읽는 쪽이 보지 않게 임시 파일 뒤 이름 바꾸기로 대체한다.
/// 보호 파일은 권한 요청을 내용 쓰기보다 먼저 보내, 권한이 넓은 순간이 없게 한다(BR-24).
/// </summary>
public sealed class SetupFileSystem : ISetupFiles
{
    private readonly ISetupSecurity _security;

    public SetupFileSystem(ISetupSecurity security)
    {
        _security = security;
    }

    public void EnsureDirectory(string path) => Directory.CreateDirectory(path);

    public void ReplaceFile(string path, byte[] content)
    {
        var temp = TempPath(path);
        try
        {
            File.WriteAllBytes(temp, content);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            DeleteQuietly(temp);
        }
    }

    public bool CreateIfAbsent(string path, byte[] content)
    {
        if (File.Exists(path) || Directory.Exists(path))
        {
            return false;
        }

        try
        {
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            WriteOrRemove(stream, path, content);
            return true;
        }
        catch (IOException) when (File.Exists(path))
        {
            // 확인한 뒤 다른 쪽이 먼저 만든 경우다. 그 파일은 덮어쓰지 않는다.
            return false;
        }
    }

    public void ReplaceProtectedFile(string path, byte[] content)
    {
        var temp = TempPath(path);
        try
        {
            using (new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
            }

            _security.Apply(SetupAclRequests.ForProtectedFile(temp));
            File.WriteAllBytes(temp, content);
            File.SetAttributes(temp, File.GetAttributes(temp) | FileAttributes.Hidden);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            DeleteQuietly(temp);
        }
    }

    private static string TempPath(string path) => $"{path}.{Guid.NewGuid():N}.tmp";

    // 쓰다 실패하면 빈 규칙 파일이 남아 "이미 있는 파일"로 보이지 않게 지운다.
    private static void WriteOrRemove(FileStream stream, string path, byte[] content)
    {
        try
        {
            stream.Write(content);
            stream.Flush();
        }
        catch
        {
            stream.Dispose();
            DeleteQuietly(path);
            throw;
        }
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _ = exception;
        }
    }
}
