using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// 표시 파일 포트 대역. 계약: <c>ICrashMarkerFile</c>(Core.Startup)은 <c>string Path</c>, <c>MarkerFileRead Read()</c>(읽지 못하면 IOException),
/// <c>void Write(byte[] bytes)</c>(IOException), <c>void Delete()</c>(IOException, 파일이 없으면 아무 일 없음)를 가진다.
/// <c>MarkerFileRead(byte[]? Bytes, bool OwnerAllowed)</c>는 파일이 없으면 Bytes가 null이다.
/// </summary>
public sealed class FakeCrashMarkerFile : ICrashMarkerFile
{
    private byte[]? _bytes;

    /// <summary>스펙이 말하는 P.</summary>
    public string Path => @"C:\ProgramData\PurpleXAgent\ldap-start-marker.json";

    /// <summary>파일이 있으면 그 연속 시작 수(없으면 null). 쓰기와 지우기가 이 값을 바꾼다.</summary>
    public int? Value => _bytes is null ? null : JsonDocument.Parse(_bytes).RootElement.GetProperty("consecutiveStarts").GetInt32();

    public bool OwnerAllowed { get; set; } = true;

    /// <summary>값이 있으면 쓰기가 이 이유로 실패한다.</summary>
    public string? WriteFailure { get; set; }

    /// <summary>앞에서부터 이 횟수만큼 지우기가 실패한다.</summary>
    public int DeleteFailuresLeft { get; set; }

    public List<int> Writes { get; } = [];

    public int DeleteCalls { get; private set; }

    /// <summary>LDAP-004: <c>Read()</c>를 부른 횟수. 보호 프로세스일 때 표시를 읽지도 않는지 본다.</summary>
    public int ReadCalls { get; private set; }

    public static FakeCrashMarkerFile WithValue(int? value)
    {
        var marker = new FakeCrashMarkerFile();
        if (value is { } starts)
        {
            marker.SetRaw($"{{\"schemaVersion\":1,\"consecutiveStarts\":{starts},\"lastStartAt\":\"2026-11-09T01:02:03.123Z\"}}");
        }

        return marker;
    }

    public void SetRaw(string text) => _bytes = Encoding.UTF8.GetBytes(text);

    public MarkerFileRead Read()
    {
        ReadCalls++;
        return new(_bytes, OwnerAllowed);
    }

    public void Write(byte[] bytes)
    {
        if (WriteFailure is not null)
        {
            throw new IOException(WriteFailure);
        }

        _bytes = bytes;
        Writes.Add(JsonDocument.Parse(bytes).RootElement.GetProperty("consecutiveStarts").GetInt32());
    }

    public void Delete()
    {
        DeleteCalls++;
        if (DeleteFailuresLeft > 0)
        {
            DeleteFailuresLeft--;
            throw new IOException("지우기 실패 흉내");
        }

        _bytes = null;
    }
}
