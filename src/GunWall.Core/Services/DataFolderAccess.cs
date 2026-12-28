using System.IO;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace GunWall.Services;

/// <summary>
/// Who may use GunWall's data folder (0.99.200).
///
/// The folder belongs to Windows and administrators; other users may read it.
/// 0.99.199's installer meant to set exactly that with icacls, but applied the
/// folder-style grant to every FILE as well: on a file those flags are refused,
/// and the files were left with their inherited permissions removed and nothing
/// in their place - "Access to the path ...rules.json is denied" even for an
/// administrator (reported 2026-10-10). The rules file was untouched but
/// unreadable, so GunWall started with no rules.
///
/// <see cref="EnsureUsable"/> runs at every start, before anything reads the
/// folder: if the profile cannot be opened it rewrites the folder's permissions
/// and lets every file and subfolder inherit them again. Administrators own the
/// files, and an owner may always rewrite permissions, so this repairs itself.
/// </summary>
[SupportedOSPlatform("windows")]
public static class DataFolderAccess
{
    /// <summary>True if the folder and its profile can be used (after a repair if
    /// one was needed).</summary>
    public static bool EnsureUsable(string dir, Action<string> log)
    {
        if (!Directory.Exists(dir)) return true;
        if (Usable(dir)) return true;
        log($"Data folder: {dir} cannot be read or written - repairing its permissions.");
        try
        {
            Repair(dir);
        }
        catch (Exception ex)
        {
            log($"Data folder: permission repair failed ({ex.GetType().Name}: {ex.Message}).");
            return false;
        }
        bool ok = Usable(dir);
        log(ok ? "Data folder: permissions repaired - SYSTEM and Administrators full control, Users read; every file inherits."
               : "Data folder: still not usable after the repair.");
        return ok;
    }

    /// <summary>Can a file be created there, and can the profile be opened for
    /// reading and writing?</summary>
    private static bool Usable(string dir)
    {
        try
        {
            string probe = Path.Combine(dir, ".access-check");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            string rules = Path.Combine(dir, "rules.json");
            if (File.Exists(rules))
                using (new FileStream(rules, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) { }
            string log = Path.Combine(dir, "diagnostics.log");
            if (File.Exists(log))
                using (new FileStream(log, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) { }
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return true; }   // in use is not a permission problem
    }

    /// <summary><see cref="Claim"/> for this copy's data folder, before anything reads it. Not for a
    /// portable copy: whoever can write beside GunWall.exe can replace GunWall.exe.</summary>
    public static void ClaimDataFolder(Action<string> log)
    {
        if (Elevation.IsElevated && !ProfilePaths.IsPortable) Claim(ProfilePaths.DataFolder, log);
    }

    /// <summary>
    /// Makes the data folder GunWall's own (0.99.276). Any program may create folders and files
    /// under ProgramData, so before the first start one could leave a profile there that allows
    /// it. While the folder is open to others, what administrators or SYSTEM did not make is set
    /// aside under a name nothing reads, and the folder is closed. Once closed it is left alone:
    /// what is in it was put there with administrator rights. Throws when a file is held open.
    /// </summary>
    /// <param name="ours">Who made it: <see cref="OwnedByAdmins"/>, or the bench's answer.</param>
    public static void Claim(string dir, Action<string> log, Func<string, bool>? ours = null)
    {
        ours ??= OwnedByAdmins;
        var root = Directory.CreateDirectory(dir);
        if (ours(dir) && OnlyReadByOthers(root)) return;
        string aside = $".not-trusted-{DateTime.Now:yyyyMMdd-HHmmss}";
        try
        {
            if (root.LinkTarget != null && !ours(dir)) throw new UnauthorizedAccessException("it is a link to another folder");
            SetAside(root, aside, log, ours);
            if (!ours(dir))   // an owner can always open a folder again
            {
                var ds = new DirectorySecurity();
                ds.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
                root.SetAccessControl(ds);
            }
            Repair(dir);
            SetAside(root, aside, log, ours);   // what came in before it was closed
        }
        // ERROR_ACCESS_DENIED (winerror.h): a folder that may not be moved says it as an IOException.
        catch (Exception ex) when (ex is not IOException || (ex.HResult & 0xFFFF) == 5)
        {
            Directory.Move(dir, dir + aside);
            log($"Data folder: {dir} was not made by an administrator and could not be taken over ({ex.Message}) - kept as {dir + aside}, not used.");
            Directory.CreateDirectory(dir);
            Repair(dir);
        }
    }

    private static void SetAside(DirectoryInfo dir, string aside, Action<string> log, Func<string, bool> ours)
    {
        foreach (var e in dir.GetFileSystemInfos())
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(e.Name, @"\.not-trusted-\d{8}-\d{6}$")) continue;   // the end of the name: *.json is read
            if (ours(e.FullName))
            {
                if (e is DirectoryInfo sub && sub.LinkTarget == null) SetAside(sub, aside, log, ours);
                continue;
            }
            if (e.LinkTarget != null) e.Delete();   // the link, not what it points to
            else if (e is DirectoryInfo) Directory.Move(e.FullName, e.FullName + aside);
            else File.Move(e.FullName, e.FullName + aside);
            log($"Data folder: {e.FullName} was not made by an administrator - {(e.LinkTarget != null ? "a link, removed" : $"kept as {e.Name}{aside}, not used")}.");
        }
    }

    /// <summary>Nobody but SYSTEM and administrators may do more than read.</summary>
    private static bool OnlyReadByOthers(DirectoryInfo dir) =>
        dir.GetAccessControl().GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().All(r =>
            r.AccessControlType == AccessControlType.Deny || IsAdmins((SecurityIdentifier)r.IdentityReference)
            || (r.FileSystemRights & ~(FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize)) == 0);

    private static bool IsAdmins(SecurityIdentifier? who) =>
        who != null && (who.IsWellKnown(WellKnownSidType.LocalSystemSid) || who.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid));

    /// <summary>Made by SYSTEM or an administrator: another program cannot give a file away to
    /// them. False when that cannot be read.</summary>
    public static bool OwnedByAdmins(string path)
    {
        try { return IsAdmins(new FileInfo(path).GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier); }
        catch { return false; }
    }

    /// <summary>The folder: protected, SYSTEM and Administrators full, Users read,
    /// all inherited by contents. Everything inside: explicit entries removed and
    /// inheritance switched back on, so it takes exactly the folder's rules.</summary>
    public static void Repair(string dir)
    {
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
        const InheritanceFlags both = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

        var ds = new DirectorySecurity();
        ds.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        ds.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, both, PropagationFlags.None, AccessControlType.Allow));
        ds.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, both, PropagationFlags.None, AccessControlType.Allow));
        ds.AddAccessRule(new FileSystemAccessRule(users, FileSystemRights.ReadAndExecute, both, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(dir).SetAccessControl(ds);

        // Not through links (0.99.276): the folder one points to is not GunWall's.
        var all = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };
        foreach (var sub in Directory.EnumerateDirectories(dir, "*", all))
        {
            var s = new DirectorySecurity();
            s.SetAccessRuleProtection(isProtected: false, preserveInheritance: false);
            try { new DirectoryInfo(sub).SetAccessControl(s); } catch { }
        }
        foreach (var file in Directory.EnumerateFiles(dir, "*", all))
        {
            var f = new FileSecurity();
            f.SetAccessRuleProtection(isProtected: false, preserveInheritance: false);
            try { new FileInfo(file).SetAccessControl(f); } catch { }
        }
        // The one folder that other users may not read (0.99.258).
        string history = Path.Combine(dir, ConnectionHistory.FolderName);
        if (Directory.Exists(history)) LockPrivate(history);
    }

    /// <summary>SYSTEM and administrators only, for a folder and all it holds.</summary>
    public static void LockPrivate(string dir)
    {
        const InheritanceFlags both = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        var ds = new DirectorySecurity();
        ds.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var who in new[] { WellKnownSidType.LocalSystemSid, WellKnownSidType.BuiltinAdministratorsSid })
            ds.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(who, null), FileSystemRights.FullControl,
                                                      both, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(dir).SetAccessControl(ds);
    }
}
