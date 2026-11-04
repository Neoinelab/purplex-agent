using System.Runtime.InteropServices;

// S-19 표본: P/Invoke 선언 위치. 타입마다 Ping 하나만 두어 키가 타입별로 나오게 한다.
namespace Purplex.Agent.Architecture.Tests.Samples.NativeDeclaration;

internal static class NativeMethods
{
    [DllImport("purplex-sample.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static extern int Ping();
}

internal static class SampleNativeMethods
{
    [DllImport("purplex-sample.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static extern int Ping();

    internal static class Inner
    {
        [DllImport("purplex-sample.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int Ping();
    }
}

internal static partial class GeneratedNativeMethods
{
    [LibraryImport("purplex-sample.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial int Ping();
}

internal static class NativeMethodsHelper
{
    [DllImport("purplex-sample.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static extern int Ping();
}

internal static class DirectWrapper
{
    [DllImport("purplex-sample.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static extern int Ping();
}

internal static partial class GeneratedWrapper
{
    [LibraryImport("purplex-sample.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial int Ping();
}
