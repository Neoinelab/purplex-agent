using System.Diagnostics.CodeAnalysis;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.LogRetention;

/// <summary>폴더 목록의 파일 하나. 이름은 경로 없는 이름이다.</summary>
public sealed record RetentionFileInfo(string Name, long Length);

public enum StoreOutcome
{
    Done,
    InUse,
    Failed,
    Stopped,
}

/// <summary>저장소 작업 결과. 실패 원인은 예외 형식 이름만 담는다(메시지는 로그에 넣지 않는다, BR-37).</summary>
public sealed record StoreResult
{
    private StoreResult()
    {
    }

    public StoreOutcome Outcome { get; private init; }

    public long CompressedLength { get; private init; }

    public string FailureType { get; private init; } = string.Empty;

    public static StoreResult Done(long compressedLength = 0) => new() { Outcome = StoreOutcome.Done, CompressedLength = compressedLength };

    public static StoreResult InUse() => new() { Outcome = StoreOutcome.InUse };

    public static StoreResult Failed(string exceptionTypeName) => new() { Outcome = StoreOutcome.Failed, FailureType = exceptionTypeName };

    public static StoreResult Stopped() => new() { Outcome = StoreOutcome.Stopped };
}

/// <summary>로그 폴더의 파일 읽기·압축·지우기 포트(Infrastructure가 구현, BR-13~BR-19).</summary>
[SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "LOG-001 테스트 계약이 정한 매개 변수 이름이다. 이 프로젝트는 C#만 쓴다.")]
public interface ILogFileStore
{
    /// <summary>폴더 바로 아래의 파일(.tmp 포함). 폴더가 없으면 빈 목록, 못 읽으면 IOException 또는 UnauthorizedAccessException.</summary>
    IReadOnlyList<RetentionFileInfo> List(string folder);

    /// <summary>X.gz.tmp에 쓰고 flush한 뒤 X.gz로 이름을 바꾸고 고친 시각을 원본과 같게 한다. 원본은 지우지 않는다. 실패나 멈춤이면 임시 파일을 지운다.</summary>
    StoreResult Compress(string path, CancellationToken stop);

    /// <summary>공유·잠금 위반(32·33)은 InUse, 그 밖의 실패는 Failed(예외 형식 이름).</summary>
    StoreResult Remove(string path);
}

/// <summary>폴더가 있는 드라이브의 전체·남은 용량 포트. 구하지 못하면 예외를 던진다.</summary>
public interface IFolderDriveUsage
{
    DiskSpace Read(string folder);
}

/// <summary>회차가 쓰는 디스크 포트 둘.</summary>
public sealed record RetentionDiskPorts(ILogFileStore Files, IFolderDriveUsage Drives);

/// <summary>정리 회차 설정. 보낸 이벤트 기록 폴더는 설정으로 바꿀 수 없어 호출하는 쪽이 정해 준다.</summary>
public sealed record RetentionOptions
{
    public required string MainLogPath { get; init; }

    public required string SentFolder { get; init; }

    public required RetentionPolicy Policy { get; init; }

    public required int ThresholdPercent { get; init; }
}

/// <summary>회차 결과. Stopped이면 멈춤 요청으로 중간에 끝난 회차다.</summary>
public sealed class RetentionRoundResult
{
    public int Compressed { get; init; }

    public int Deleted { get; init; }

    public int Skipped { get; init; }

    public int Failed { get; init; }

    public long ReducedBytes { get; init; }

    public bool Stopped { get; init; }
}
