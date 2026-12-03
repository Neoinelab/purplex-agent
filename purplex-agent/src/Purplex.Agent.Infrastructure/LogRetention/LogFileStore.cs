using System.IO.Compression;
using Purplex.Agent.Core.LogRetention;

namespace Purplex.Agent.Infrastructure.LogRetention;

/// <summary>
/// 로그 폴더의 목록 읽기·gzip 압축·지우기(LOG-001 BR-13~BR-19). 실패 원인은 예외 형식 이름만 돌려주고 메시지·파일 내용은 밖으로 내지 않는다(BR-37).
/// </summary>
public sealed class LogFileStore : ILogFileStore
{
    private const int ChunkSize = 81_920;
    private const int SharingViolation = 32;
    private const int LockViolation = 33;
    private const int LowWordMask = 0xFFFF;

    private readonly Func<Stream, CancellationToken, Stream> _wrapOutput;

    public LogFileStore()
        : this((output, _) => output)
    {
    }

    /// <param name="wrapOutput">임시 압축 파일에 쓰는 스트림을 감싼다. 시험이 쓰기 실패·멈춤을 넣는 자리다.</param>
    public LogFileStore(Func<Stream, CancellationToken, Stream> wrapOutput)
    {
        ArgumentNullException.ThrowIfNull(wrapOutput);
        _wrapOutput = wrapOutput;
    }

    public IReadOnlyList<RetentionFileInfo> List(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        return [.. new DirectoryInfo(folder).EnumerateFiles().Select(file => new RetentionFileInfo(file.Name, file.Length))];
    }

    public StoreResult Compress(string path, CancellationToken stop)
    {
        var gz = path + ".gz";
        var temporary = gz + ".tmp";
        try
        {
            stop.ThrowIfCancellationRequested();
            WriteTemporary(path, temporary, stop);
            File.SetLastWriteTimeUtc(temporary, File.GetLastWriteTimeUtc(path));
            // 덮어쓰기는 한 번의 이름 바꾸기라서 옛 .gz가 중간 상태로 남지 않는다.
            File.Move(temporary, gz, overwrite: true);
            return StoreResult.Done(new FileInfo(gz).Length);
        }
        catch (OperationCanceledException)
        {
            DeleteQuietly(temporary);
            return StoreResult.Stopped();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            DeleteQuietly(temporary);
            return IsSharing(exception) ? StoreResult.InUse() : StoreResult.Failed(exception.GetType().Name);
        }
    }

    public StoreResult Remove(string path)
    {
        try
        {
            File.Delete(path);
            return StoreResult.Done();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return IsSharing(exception) ? StoreResult.InUse() : StoreResult.Failed(exception.GetType().Name);
        }
    }

    private static bool IsSharing(Exception exception) =>
        exception is IOException io && ((io.HResult & LowWordMask) is SharingViolation or LockViolation);

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 임시 파일을 못 지워도 다음 회차가 이름으로 찾아 지운다(BR-17).
        }
    }

    private void WriteTemporary(string source, string temporary, CancellationToken stop)
    {
        // 쓰기로 열린 파일을 읽지 않으려고 쓰기 공유를 허락하지 않는다(BR-18).
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, ChunkSize);
        using var raw = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, ChunkSize);
        using var output = _wrapOutput(raw, stop);
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            var buffer = new byte[ChunkSize];
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                stop.ThrowIfCancellationRequested();
                gzip.Write(buffer, 0, read);
            }
        }

        stop.ThrowIfCancellationRequested();
        output.Flush();
        raw.Flush(flushToDisk: true);
    }
}
