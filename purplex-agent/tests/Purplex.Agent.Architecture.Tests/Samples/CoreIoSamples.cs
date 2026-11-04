using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;

// S-13·S-14 표본: Core 대역. 위반 표본은 타입 하나가 금지 API 하나만 쓰게 해서 키가 하나씩 나오게 한다.
namespace Purplex.Agent.Architecture.Tests.Samples.CoreIo;

internal static class FileUser
{
    public static string Read(string path) => File.ReadAllText(path);
}

internal static class EnvUser
{
    public static string? Read() => Environment.GetEnvironmentVariable("PURPLEX_SAMPLE");
}

internal static class ClockUser
{
    public static DateTime Now() => DateTime.UtcNow;
}

internal static class HttpUser
{
    public static HttpClient Make() => new();
}

internal static class PathReader
{
    public static StreamReader Open() => new("a.txt");
}

internal static class LambdaUser
{
    public static bool Check(string path)
    {
        Func<string, bool> exists = static p => Directory.Exists(p);
        return exists(path);
    }
}

internal static class AsyncUser
{
    public static async Task<string> ReadAsync(string path) => await File.ReadAllTextAsync(path);
}

internal static partial class NativeMethods
{
    [DllImport("purplex-sample.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static extern int Ping();
}

/// <summary>순수 API와 주입받은 시계만 쓴다(S-14).</summary>
internal sealed class PureUser
{
    private readonly TimeProvider _clock;

    public PureUser(TimeProvider clock)
    {
        _clock = clock;
    }

    public string Describe(Stream stream, string folder)
    {
        using var reader = new StreamReader(stream);
        var path = Path.Combine(folder, "a.txt");
        var address = IPAddress.Parse("127.0.0.1");
        return path + Environment.NewLine + address + _clock.GetUtcNow().ToString("O", null) + reader.ReadLine();
    }
}
