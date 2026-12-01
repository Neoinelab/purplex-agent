using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Wal;
using Purplex.Agent.Core.Tests.Contracts;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// WAL 시험이 쓰는 값과 바이트(PIPE-001 4.2~4.4절). 세그먼트 파일은 제품 읽기와 따로, 스펙 표대로 이 코드가 직접 풀어 읽는다.
/// Service.Tests도 링크해서 쓴다.
/// </summary>
public static class WalSamples
{
    public const string MessageId = "3f2b8c1e-6a4d-4f0b-9c2e-7d1a5b6e8f90";
    public const int HeaderBytes = 16;

    /// <summary>message_id가 붙은 LDAP 검색 이벤트. Dn으로 서로 구별한다.</summary>
    public static NormalizedEvent Ldap(string dn, string? messageId = null) =>
        LdapEvents.Normalized(dn) with { MessageId = messageId ?? IdFor(dn) };

    /// <summary>message_id가 붙은 RPC 호출 이벤트. Endpoint로 서로 구별한다.</summary>
    public static NormalizedEvent Rpc(string endpoint, string? messageId = null)
    {
        var entry = new RpcEventEntry { Operation = "call", Endpoint = endpoint, Action = "Allowed", ProcessId = 712, Timestamp = 1700000000000 };
        return EventNormalizer.Normalize(entry, "agent-1") with { MessageId = messageId ?? IdFor(endpoint) };
    }

    /// <summary>글자에서 정해지는 UUID 버전 4 모양의 값. 같은 글자는 늘 같은 값이다.</summary>
    public static string IdFor(string seed)
    {
        var hash = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        hash[6] = (byte)((hash[6] & 0x0f) | 0x40);
        hash[8] = (byte)((hash[8] & 0x3f) | 0x80);
        return new Guid(Convert.ToHexString(hash, 0, 16)).ToString("D");
    }

    /// <summary>시험이 이벤트를 구별하는 글자: LDAP은 Dn, RPC는 Endpoint.</summary>
    public static string NameOf(NormalizedEvent item) => item.Origin == EventOrigin.Rpc ? item.RpcSource!.Endpoint : item.Source.Dn;

    /// <summary>이벤트의 레코드들(이벤트 일련번호 serial).</summary>
    public static byte[][] Records(NormalizedEvent item, long serial, int maxRecordBytes = 500) =>
        [.. WalRecords.Split(WalDocument.Write(item), serial, maxRecordBytes)!];

    /// <summary>세그먼트 파일 바이트: 머리말 뒤에 레코드를 이어 붙인다.</summary>
    public static byte[] Segment(long number, params byte[][] records) =>
        [.. WalSegmentHeader.Build(number), .. records.SelectMany(record => record)];

    /// <summary>이벤트 하나씩 일련번호 1부터 매겨 쓴 세그먼트 파일 바이트.</summary>
    public static byte[] SegmentOf(long number, params NormalizedEvent[] items) =>
        Segment(number, [.. items.SelectMany((item, index) => Records(item, index + 1))]);

    public static string SegmentName(long number) => $"segment-{number.ToString("D8", CultureInfo.InvariantCulture)}.wal";

    public static string SegmentPath(string folder, long number) => System.IO.Path.Combine(folder, SegmentName(number));

    public static string WriteSegment(string folder, long number, byte[] bytes)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, SegmentName(number));
        File.WriteAllBytes(path, bytes);
        return path;
    }

    /// <summary>contracts/event-wal/ 의 .hex 파일을 바이트로 읽는다(줄바꿈 무시).</summary>
    public static byte[] Hex(string name) => Convert.FromHexString(ContractSamples.ReadText($"event-wal/{name}").Replace("\n", string.Empty, StringComparison.Ordinal));

    /// <summary>폴더 안 모든 세그먼트의 WAL 문서를 스펙 4.3절 표대로 풀어 읽는다(조각을 일련번호로 이어 붙임).</summary>
    public static IReadOnlyList<JsonElement> Documents(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var result = new List<JsonElement>();
        foreach (var path in Directory.GetFiles(folder, "segment-*.wal").Order(StringComparer.Ordinal))
        {
            result.AddRange(DocumentsIn(File.ReadAllBytes(path)));
        }

        return result;
    }

    public static IReadOnlyList<JsonElement> DocumentsIn(byte[] segment)
    {
        var result = new List<JsonElement>();
        var pending = new List<byte>();
        for (var offset = HeaderBytes; offset + 24 <= segment.Length;)
        {
            var length = BinaryPrimitives.ReadUInt16LittleEndian(segment.AsSpan(offset + 4));
            var index = BinaryPrimitives.ReadUInt16LittleEndian(segment.AsSpan(offset + 6));
            var count = BinaryPrimitives.ReadUInt16LittleEndian(segment.AsSpan(offset + 8));
            pending.AddRange(segment.AsSpan(offset + 20, length).ToArray());
            if (index == count - 1)
            {
                result.Add(JsonDocument.Parse(pending.ToArray()).RootElement.Clone());
                pending.Clear();
            }

            offset += 24 + length;
        }

        return result;
    }

    /// <summary>문서들의 entry 안 Dn(LDAP) 또는 Endpoint(RPC).</summary>
    public static IReadOnlyList<string> NamesIn(IEnumerable<JsonElement> documents) =>
        [.. documents.Select(document => document.GetProperty("channel").GetString() == "rpc"
            ? document.GetProperty("entry").GetProperty("Endpoint").GetString()!
            : document.GetProperty("entry").GetProperty("Dn").GetString()!)];
}
