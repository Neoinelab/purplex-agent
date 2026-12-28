using Purplex.Agent.Core.Offsets;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// ntdsai.dll 읽기 포트 대역. 계약: <c>INtdsaiFile</c>이 <c>string Path</c>와 <c>byte[] ReadAllBytes()</c>를 가진다.
/// 읽지 못하면 IOException 또는 UnauthorizedAccessException을 던진다.
/// </summary>
public sealed class FakeNtdsaiFile : INtdsaiFile
{
    private readonly byte[]? _bytes;
    private readonly Exception? _failure;

    /// <summary>두 번째 읽기부터 돌려줄 결과. 계산하는 동안 파일이 바뀐 상황을 흉내 낸다.</summary>
    public FakeNtdsaiFile? Later { get; init; }

    public int Reads { get; private set; }

    private FakeNtdsaiFile(byte[]? bytes, Exception? failure)
    {
        _bytes = bytes;
        _failure = failure;
    }

    public string Path => @"C:\TestSystem\ntdsai.dll";

    public static FakeNtdsaiFile Containing(byte[] bytes) => new(bytes, null);

    public static FakeNtdsaiFile Replaced(byte[] bytes, FakeNtdsaiFile later) => new(bytes, null) { Later = later };

    public static FakeNtdsaiFile Failing(Exception failure) => new(null, failure);

    public byte[] ReadAllBytes()
    {
        Reads++;
        if (Reads > 1 && Later is not null)
        {
            return Later.ReadAllBytes();
        }

        return _failure is null ? _bytes! : throw _failure;
    }
}
