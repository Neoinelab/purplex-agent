namespace Purplex.Agent.Core.Offsets;

/// <summary>PE 파일에서 읽은 export 표와 위치 확인에 쓰는 크기 정보. 읽지 못한 파일은 <see cref="Unreadable"/>이다.</summary>
public sealed class PeImage
{
    public PeImage(IReadOnlyDictionary<string, uint> exports, uint imageSize, IReadOnlyList<PeRange> executableRanges)
    {
        Exports = exports;
        ImageSize = imageSize;
        ExecutableRanges = executableRanges;
    }

    public static PeImage Unreadable { get; } = new(new Dictionary<string, uint>(), 0, []);

    public IReadOnlyDictionary<string, uint> Exports { get; }

    public uint ImageSize { get; }

    public IReadOnlyList<PeRange> ExecutableRanges { get; }

    public ImageBuild? Build { get; init; }

    public bool IsReadable => ImageSize > 0;

    /// <summary>위치가 1 이상이고 이미지 크기 안이며 실행 가능한 섹션 안인가(BR-10).</summary>
    public bool IsUsablePosition(uint position) =>
        position >= 1 && position < ImageSize && ExecutableRanges.Any(range => range.Contains(position));
}

/// <summary>섹션 하나의 RVA 범위. 끝은 포함하지 않는다.</summary>
public readonly record struct PeRange(uint Start, uint End)
{
    public bool Contains(uint position) => position >= Start && position < End;
}
