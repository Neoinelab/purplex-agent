using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Offsets;

namespace Purplex.Agent.Core.Startup;

/// <summary>
/// LSASS에 올라간 ntdsai.dll의 빌드를 함수 위치를 계산한 파일의 빌드와 비교한다(LDAP-002 BR-100, BR-101).
/// 업데이트를 설치하고 재부팅하지 않은 서버에서는 둘이 다르고, 그대로 후킹하면 LSASS가 죽는다.
/// </summary>
public sealed class NtdsaiBuildCheck : ILoadedBuildCheck
{
    private const int BadImageFormat = 193;

    private readonly IHookOffsetsSource _offsets;
    private readonly ILoadedImageReader _loaded;
    private readonly IAgentLog _log;

    public NtdsaiBuildCheck(IHookOffsetsSource offsets, ILoadedImageReader loaded, IAgentLog log)
    {
        _offsets = offsets;
        _loaded = loaded;
        _log = log;
    }

    public AttemptResult? FindProblem(int processId)
    {
        if (_offsets.Find()?.Build is not { } onDisk)
        {
            return AttemptResult.Failure(AttemptSteps.ReadBuild, 0);
        }

        var header = _loaded.ReadHeader(processId);
        if (header.Bytes is null)
        {
            return AttemptResult.Failure(AttemptSteps.ReadBuild, header.ErrorCode);
        }

        if (PeImageReader.ReadBuild(header.Bytes) is not { } inMemory)
        {
            return AttemptResult.Failure(AttemptSteps.ReadBuild, BadImageFormat);
        }

        if (inMemory == onDisk)
        {
            return null;
        }

        _log.Warning($"LSASS에 올라간 ntdsai.dll과 디스크의 ntdsai.dll이 다른 빌드입니다 (LSASS {inMemory}, 디스크 {onDisk}). 서버를 재부팅해야 합니다");
        return AttemptResult.Failure(AttemptSteps.CompareBuild, 0);
    }
}
