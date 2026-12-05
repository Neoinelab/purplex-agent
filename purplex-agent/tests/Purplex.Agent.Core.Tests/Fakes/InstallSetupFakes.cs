using System.Text;
using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>권한 요청 하나와, 요청을 받은 순간 그 경로의 파일 크기(없으면 -1)다.</summary>
public sealed record AclCall(SetupAclRequest Request, long LengthAtRequest);

/// <summary>
/// 가짜 권한·폴더 상태 포트(INS-002 4.1절 <see cref="ISetupSecurity"/>). 요청을 기록만 한다.
/// <see cref="RealFolders"/>가 참이면 상태를 실제 파일 시스템에서 읽고(소유자는 Administrators), 폴더 만들기 요청이면 실제로 폴더를 만든다.
/// Service.Tests와 Integration.Tests도 링크해서 쓴다.
/// </summary>
public sealed class FakeSetupSecurity : ISetupSecurity
{
    private readonly Dictionary<string, SetupFolderState> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _applyFailures = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<AclCall> _calls = [];

    public bool RealFolders { get; init; }

    public IReadOnlyList<AclCall> Calls => _calls;

    public IReadOnlyList<SetupAclRequest> Requests => _calls.Select(call => call.Request).ToList();

    public IEnumerable<SetupAclRequest> RequestsFor(string path) =>
        Requests.Where(request => string.Equals(request.Path, path, StringComparison.OrdinalIgnoreCase));

    public void SetState(string path, SetupFolderKind kind, SetupOwner owner = SetupOwner.Administrators) =>
        _states[path] = new SetupFolderState(kind, owner);

    /// <summary>이 경로에 권한을 거는 요청이 오면 메시지가 <paramref name="message"/>인 IOException을 던진다.</summary>
    public void FailApply(string path, string message) => _applyFailures[path] = message;

    public SetupFolderState Inspect(string path)
    {
        if (_states.TryGetValue(path, out var state))
        {
            return state;
        }

        if (RealFolders)
        {
            var kind = Directory.Exists(path) ? SetupFolderKind.Directory : File.Exists(path) ? SetupFolderKind.File : SetupFolderKind.Missing;
            return new SetupFolderState(kind, SetupOwner.Administrators);
        }

        return new SetupFolderState(SetupFolderKind.Missing, SetupOwner.Administrators);
    }

    public void Apply(SetupAclRequest request)
    {
        var length = File.Exists(request.Path) ? new FileInfo(request.Path).Length : -1;
        _calls.Add(new AclCall(request, length));
        if (_applyFailures.TryGetValue(request.Path, out var message))
        {
            throw new IOException(message);
        }

        if (RealFolders && request.CreateFolder)
        {
            Directory.CreateDirectory(request.Path);
        }
    }
}

/// <summary>메모리 위의 가짜 파일 쓰기 포트(<see cref="ISetupFiles"/>). 실패는 경로마다 메시지를 정해 IOException으로 낸다.</summary>
public sealed class MemorySetupFiles : ISetupFiles
{
    private readonly Dictionary<string, string> _failures = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, byte[]> Files { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> Directories { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> ProtectedWrites { get; } = [];

    /// <summary>이 경로에 대한 어떤 동작이든 메시지가 <paramref name="message"/>인 IOException으로 실패한다.</summary>
    public void FailOn(string path, string message) => _failures[path] = message;

    public string TextOf(string path) => new UTF8Encoding(false).GetString(Files[path]);

    public void EnsureDirectory(string path)
    {
        ThrowIfScripted(path);
        Directories.Add(path);
    }

    public void ReplaceFile(string path, byte[] content)
    {
        ThrowIfScripted(path);
        Files[path] = content;
    }

    public bool CreateIfAbsent(string path, byte[] content)
    {
        ThrowIfScripted(path);
        if (Files.ContainsKey(path) || Directories.Contains(path))
        {
            return false;
        }

        Files[path] = content;
        return true;
    }

    public void ReplaceProtectedFile(string path, byte[] content)
    {
        ThrowIfScripted(path);
        Files[path] = content;
        ProtectedWrites.Add(path);
    }

    private void ThrowIfScripted(string path)
    {
        if (_failures.TryGetValue(path, out var message))
        {
            throw new IOException(message);
        }
    }
}

/// <summary>다른 <see cref="ISetupFiles"/>를 감싸고, 경로가 접두어로 시작하는 동작은 IOException으로 실패시킨다.</summary>
public sealed class FailingSetupFiles : ISetupFiles
{
    private readonly ISetupFiles _inner;
    private readonly string _prefix;
    private readonly string _message;

    public FailingSetupFiles(ISetupFiles inner, string pathPrefix, string message)
    {
        _inner = inner;
        _prefix = pathPrefix;
        _message = message;
    }

    public void EnsureDirectory(string path) => Guard(path, () => _inner.EnsureDirectory(path));

    public void ReplaceFile(string path, byte[] content) => Guard(path, () => _inner.ReplaceFile(path, content));

    public bool CreateIfAbsent(string path, byte[] content)
    {
        var created = false;
        Guard(path, () => created = _inner.CreateIfAbsent(path, content));
        return created;
    }

    public void ReplaceProtectedFile(string path, byte[] content) => Guard(path, () => _inner.ReplaceProtectedFile(path, content));

    private void Guard(string path, Action action)
    {
        if (path.StartsWith(_prefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException(_message);
        }

        action();
    }
}

/// <summary>DPAPI 암호화 호출 하나다.</summary>
public sealed record ProtectCall(byte[] Data, byte[] Entropy, SetupProtectionScope Scope);

/// <summary>가짜 DPAPI. 받은 값을 기록하고 호출 순번마다 정해진 바이트 <c>[0xD0, 순번]</c>(순번은 1부터)을 돌려준다.</summary>
public sealed class FakeMachineProtector : IMachineDataProtector
{
    public List<ProtectCall> Calls { get; } = [];

    public static byte[] ResultOfCall(int number) => [0xD0, (byte)number];

    public byte[] Protect(byte[] data, byte[] entropy, SetupProtectionScope scope)
    {
        Calls.Add(new ProtectCall(data.ToArray(), entropy.ToArray(), scope));
        return ResultOfCall(Calls.Count);
    }
}

/// <summary>
/// 가짜 설치 입력값 레지스트리(INS-003 <c>IInstallSettingsStore</c>). 이름=값 표 하나이고, 읽기·쓰기 실패를 정할 수 있다.
/// </summary>
public sealed class FakeInstallSettings : IInstallSettingsStore
{
    public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

    public bool KeyExists { get; private set; } = true;

    public Exception? ReadFailure { get; set; }

    public Exception? WriteFailure { get; set; }

    public IReadOnlyDictionary<string, string> Read() =>
        ReadFailure is null ? new Dictionary<string, string>(Values, StringComparer.Ordinal) : throw ReadFailure;

    public void Write(string name, string value)
    {
        ThrowIfWriteFails();
        KeyExists = true;
        Values[name] = value;
    }

    public void Delete(string name)
    {
        ThrowIfWriteFails();
        Values.Remove(name);
    }

    public void DeleteKey()
    {
        ThrowIfWriteFails();
        KeyExists = false;
        Values.Clear();
    }

    private void ThrowIfWriteFails()
    {
        if (WriteFailure is not null)
        {
            throw WriteFailure;
        }
    }
}

/// <summary>가짜 서비스 환경 값 쓰기(INS-003 <c>IServiceEnvironment</c>). 받은 다중 문자열을 기록한다.</summary>
public sealed class FakeServiceEnvironment : IServiceEnvironment
{
    public List<IReadOnlyList<string>> Writes { get; } = [];

    public Exception? Failure { get; set; }

    public void Replace(IReadOnlyList<string> entries)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        Writes.Add(entries.ToList());
    }
}

/// <summary>가짜 함수 주소 계산 포트. 정해진 결과를 돌려주거나 끝나지 않는다.</summary>
public sealed class FakeSetupOffsets : ISetupOffsets
{
    private readonly TaskCompletionSource<SetupOffsetsResult> _never = new();
    private SetupOffsetsResult? _result;

    public int Calls { get; private set; }

    public void Returns(IReadOnlyList<string> lines, int exitCode) => _result = new SetupOffsetsResult(lines, exitCode);

    public void NeverCompletes() => _result = null;

    public Task<SetupOffsetsResult> RunAsync(CancellationToken cancellationToken)
    {
        Calls++;
        return _result is { } result ? Task.FromResult(result) : _never.Task;
    }
}
