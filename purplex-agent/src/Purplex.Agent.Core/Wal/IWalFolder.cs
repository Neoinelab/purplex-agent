using System.Diagnostics.CodeAnalysis;

namespace Purplex.Agent.Core.Wal;

/// <summary>WAL 폴더 하나의 파일 입출력. Infrastructure가 구현한다. 파일 이름만 다루고 형식은 모른다.</summary>
public interface IWalFolder
{
    string Path { get; }

    /// <summary>폴더 안 파일 이름들. 폴더가 없으면 null.</summary>
    IReadOnlyList<string>? ListFiles();

    /// <summary>폴더를 만든다. 새 폴더는 SYSTEM·Administrators만 모든 권한, 상속 끊음(BR-11).</summary>
    void Create();

    /// <summary>읽기용으로 연다. 쓰는 중인 세그먼트도 읽을 수 있고, 연 동안에도 지울 수 있어야 한다.</summary>
    Stream OpenRead(string name);

    /// <summary>새 파일을 만든다. 이미 있으면 실패한다.</summary>
    [SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "PIPE-001 테스트 계약이 정한 이름이다. 새 파일 만들기라는 뜻이다.")]
    IWalFileWriter CreateNew(string name);

    /// <summary>임시 파일에 쓰고 내려 쓴 뒤 이름을 바꿔 통째로 바꾼다(BR-29).</summary>
    void Replace(string name, ReadOnlySpan<byte> content);

    void Delete(string name);
}

/// <summary>덧붙이기 전용 파일 하나.</summary>
public interface IWalFileWriter : IDisposable
{
    long Length { get; }

    void Append(ReadOnlySpan<byte> bytes);

    /// <summary>디스크까지 내려 쓴다. 끝나야 "썼음"이다(BR-12).</summary>
    void Flush();

    /// <summary>실패한 시도 전 길이로 되돌린다(BR-13).</summary>
    void SetLength(long length);
}
