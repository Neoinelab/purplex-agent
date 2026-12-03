using System.Security.AccessControl;
using System.Security.Principal;
using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Infrastructure.InstallSetup;

/// <summary>
/// 폴더 상태 조회와 권한 걸기의 Windows 구현. 보호된 DACL(상속 끊음)에 SYSTEM·Administrators만 두고 소유자를 맞춘다.
/// 새 폴더는 권한을 가진 채로 만들어 기본 권한이 잠깐이라도 걸리지 않게 한다.
/// </summary>
public sealed class WindowsSetupSecurity : ISetupSecurity
{
    private static readonly SecurityIdentifier System = new(WellKnownSidType.LocalSystemSid, null);
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);

    public SetupFolderState Inspect(string path)
    {
        FileAttributes attributes;
        try
        {
            attributes = File.GetAttributes(path);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new SetupFolderState(SetupFolderKind.Missing, SetupOwner.Administrators);
        }

        if (attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return new SetupFolderState(SetupFolderKind.ReparsePoint, SetupOwner.Administrators);
        }

        if (!attributes.HasFlag(FileAttributes.Directory))
        {
            return new SetupFolderState(SetupFolderKind.File, SetupOwner.Administrators);
        }

        return new SetupFolderState(SetupFolderKind.Directory, OwnerOf(new DirectoryInfo(path)));
    }

    public void Apply(SetupAclRequest request)
    {
        if (request.CreateFolder && !Directory.Exists(request.Path))
        {
            Build<DirectorySecurity>(request).CreateDirectory(request.Path);
            return;
        }

        if (File.Exists(request.Path))
        {
            new FileInfo(request.Path).SetAccessControl(Build<FileSecurity>(request));
            return;
        }

        new DirectoryInfo(request.Path).SetAccessControl(Build<DirectorySecurity>(request));
    }

    private static SetupOwner OwnerOf(DirectoryInfo directory)
    {
        var owner = directory.GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
        if (owner is not null && owner.Equals(System))
        {
            return SetupOwner.System;
        }

        return owner is not null && owner.Equals(Administrators) ? SetupOwner.Administrators : SetupOwner.Other;
    }

    private static T Build<T>(SetupAclRequest request)
        where T : FileSystemSecurity, new()
    {
        var security = new T();
        security.SetAccessRuleProtection(isProtected: request.Protected, preserveInheritance: false);
        var inheritance = request.InheritToChildren
            ? InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit
            : InheritanceFlags.None;
        foreach (var account in request.FullControl)
        {
            security.AddAccessRule(new FileSystemAccessRule(
                Sid(account), FileSystemRights.FullControl, inheritance, PropagationFlags.None, AccessControlType.Allow));
        }

        if (request.Owner is { } owner)
        {
            security.SetOwner(Sid(owner));
        }

        return security;
    }

    private static SecurityIdentifier Sid(SetupAccount account) =>
        account == SetupAccount.System ? System : Administrators;
}
