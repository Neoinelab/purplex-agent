using Purplex.Agent.Core.Offsets;

namespace Purplex.Agent.Injection.Symbols;

/// <summary>코드를 실행하지 않고 현재 시스템 DLL의 파일 바이트만 읽는다.</summary>
public sealed class SystemDirectoryImage : INtdsaiFile
{
    public string Path => System.IO.Path.Combine(Environment.SystemDirectory, "ntdsai.dll");

    public byte[] ReadAllBytes() => File.ReadAllBytes(Path);
}
