using System.Text;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>파일 끝에서부터 블록 단위로 읽어 빈 줄이 아닌 마지막 N줄을 모은다. 파일 전체를 메모리에 올리지 않는다(PORTAL-003 BR-20).</summary>
internal static class TailWindow
{
    private const int BlockBytes = 64 * 1024;

    public static IReadOnlyList<string> Read(FileStream stream, long length, int maxLines)
    {
        var position = length;
        var collected = Array.Empty<byte>();
        while (true)
        {
            var take = (int)Math.Min(BlockBytes, position);
            position -= take;
            var block = new byte[take];
            stream.Seek(position, SeekOrigin.Begin);
            stream.ReadExactly(block);
            collected = [.. block, .. collected];
            var lines = Lines(collected, dropFirstPartial: position > 0);
            if (lines.Count >= maxLines || position == 0)
            {
                return [.. lines.Skip(Math.Max(0, lines.Count - maxLines))];
            }
        }
    }

    // 블록 경계에서 잘린 첫 줄은 온전하지 않으므로 더 읽기 전에는 버린다. 맨 앞까지 읽었다면 그대로 쓴다.
    private static List<string> Lines(byte[] bytes, bool dropFirstPartial)
    {
        var parts = Encoding.UTF8.GetString(bytes).Split('\n');
        var complete = dropFirstPartial ? parts.Skip(1) : parts;
        return [.. complete.Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0)];
    }
}
