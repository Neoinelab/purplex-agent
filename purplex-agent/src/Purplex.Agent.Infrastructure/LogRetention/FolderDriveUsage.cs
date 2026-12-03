using Purplex.Agent.Core.LogRetention;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Infrastructure.Portal;

namespace Purplex.Agent.Infrastructure.LogRetention;

/// <summary>폴더가 있는 드라이브의 용량. 포털 로그 수준 변경과 같은 읽기를 쓴다(LOG-001 BR-21).</summary>
public sealed class FolderDriveUsage : IFolderDriveUsage
{
    public DiskSpace Read(string folder) => DriveSpaceReader.Of(folder);
}
