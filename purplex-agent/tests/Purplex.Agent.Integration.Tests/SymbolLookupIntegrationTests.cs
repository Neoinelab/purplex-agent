using System.Runtime.InteropServices;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Injection.Symbols;
using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Integration.Tests;

public sealed class SymbolLookupIntegrationTests
{
    [Fact]
    [Trait("Scenario", "LDAP-002/S-18")]
    public void Read_SystemImageExport_EqualsLoaderAddress()
    {
        var path = Path.Combine(Environment.SystemDirectory, "kernel32.dll");
        var image = new PeImageReader().Read(File.ReadAllBytes(path));
        var module = NativeLibrary.Load(path);
        try
        {
            var address = NativeLibrary.GetExport(module, "LoadLibraryW");

            Assert.Equal(checked((uint)(address.ToInt64() - module.ToInt64())), image.Exports["LoadLibraryW"]);
        }
        finally
        {
            NativeLibrary.Free(module);
        }
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-19")]
    public void Find_RealPdb_ReturnsExecutablePosition()
    {
        var imagePath = IntegrationValues.Require("symbols.imagePath");
        var name = IntegrationValues.Require("symbols.knownName");
        var searchPath = IntegrationValues.Require("symbols.searchPath");
        var log = new ListAgentLog();
        var source = CreateSource(log);
        using var session = source.Open(new SymbolSessionRequest(searchPath, imagePath));

        var position = session.Find(name);

        Assert.True(position.HasValue, string.Join("; ", log.All));
        Assert.True(new PeImageReader().Read(File.ReadAllBytes(imagePath)).IsUsablePosition(position.GetValueOrDefault()));
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-20")]
    public void Find_EmptyOfflineCache_DoesNotDownloadOrResolve()
    {
        var imagePath = IntegrationValues.Require("symbols.imagePath");
        var name = IntegrationValues.Require("symbols.knownName");
        var source = CreateSource();
        using var folder = new TempFolder();
        using var session = source.Open(new SymbolSessionRequest("srv*" + folder.Root, imagePath));

        var position = session.Find(name);

        Assert.Null(position);
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.pdb", SearchOption.AllDirectories));
    }

    private static SymbolWorkerSource CreateSource(ListAgentLog? log = null)
    {
        var server = IntegrationValues.Require("symbols.symsrvPath");
        Assert.True(File.Exists(server), $"symsrv.dll이 없습니다 ({server})");
        log ??= new ListAgentLog();
        return new SymbolWorkerSource(new WindowsSymbolSource(Path.GetDirectoryName(server)!, log), TimeProvider.System, log);
    }
}
