using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Dictum.Meetings;

/// <summary>
/// Whether the volume that holds a folder has whole-drive encryption, for Settings > Meetings' drive warning (MeetingsHost.DriveEncrypted):
/// true only when the system positively says so for that volume; false when it positively says it is not; null (unknown) for everything
/// else. The page shows the warning unless the answer is true, so unknown is never treated as encrypted.
/// </summary>
internal static partial class DriveEncryptionCheck
{
    /// <summary>One finished run of a system tool. A run that did not start or did not finish in time is null instead.</summary>
    internal readonly record struct ToolRun(int ExitCode, string Output, string Errors);

    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);
    /// <summary>Where macOS mounts other volumes: a missing name directly beneath it is a drive that is not mounted.</summary>
    private const string MountRoot = "/Volumes";

    public static Task<bool?> Status(string folder) =>
        OperatingSystem.IsWindows() ? BitLocker(folder) : OperatingSystem.IsMacOS() ? FileVault(folder, Run) : Task.FromResult<bool?>(null);

    // simplification: a non-admin process may not read BitLocker reliably, and a Mac answers only for an APFS volume whose diskutil
    // record says FileVault, Encryption and EncryptionThisVolumeProper are all true; unknown is never treated as encrypted and keeps the
    // warning visible (dismissible). Retire when the check moves behind a platform seam (IPlatform) with native calls instead of tools.
    private static async Task<bool?> BitLocker(string folder)
    {
        try
        {
            var drive = Path.GetPathRoot(Path.GetFullPath(folder));
            if (drive is null || drive.Length != 3 || drive[1] != ':') return null;
            // A mounted folder or redirected ancestor may belong to a different volume from its drive letter.
            for (var ancestor = new DirectoryInfo(Path.GetFullPath(folder)); ancestor is not null; ancestor = ancestor.Parent)
                if (ancestor.Exists && (ancestor.Attributes & FileAttributes.ReparsePoint) != 0) return null;
            var start = new ProcessStartInfo("powershell.exe") { CreateNoWindow = true };
            start.ArgumentList.Add("-NoProfile");
            start.ArgumentList.Add("-NonInteractive");
            start.ArgumentList.Add("-Command");
            start.ArgumentList.Add($"$ErrorActionPreference='Stop'; (Get-BitLockerVolume -MountPoint '{drive[..2]}').VolumeStatus.ToString()");
            if (await Run(start) is not { ExitCode: 0, Errors.Length: 0 } run) return null;
            return run.Output.Trim() switch { "FullyDecrypted" => false, "FullyEncrypted" => true, _ => null };
        }
        catch { return null; }
    }

    /// <summary>
    /// The Mac check: the device of the volume that actually holds the folder (stat follows firmlinks and mounts, so a folder on a
    /// mounted external drive names that drive; a folder on a drive that is not mounted is unknown), then that device's diskutil
    /// record. No root, no shell, absolute tool paths, each run under the deadline. <paramref name="run"/> is the tool runner (a
    /// test seam).
    /// </summary>
    internal static async Task<bool?> FileVault(string folder, Func<ProcessStartInfo, Task<ToolRun?>> run)
    {
        try
        {
            // The folder may not exist yet: its nearest existing ancestor names the volume it would be created on, except where a
            // missing part of the path is where another volume goes. A link whose target is missing, or a name directly under the
            // folder macOS mounts drives in (a drive that is not plugged in), would otherwise be answered for the startup disk: both
            // are unknown. That folder is recognised by what it is, not how the path spells it (stat's second operand; Device).
            var existing = new DirectoryInfo(Path.GetFullPath(folder));
            while (existing is not null && !existing.Exists)
            {
                if (existing.LinkTarget is not null) return null;
                existing = existing.Parent;
            }
            if (existing is null) return null;
            var stat = new ProcessStartInfo("/usr/bin/stat");
            foreach (var argument in new[] { "-L", "-f", "%Sd %d:%i", "--", existing.FullName, MountRoot }) stat.ArgumentList.Add(argument);
            if (Device(await run(stat)) is not { } device) return null;
            var diskutil = new ProcessStartInfo("/usr/sbin/diskutil");
            foreach (var argument in new[] { "info", "-plist", device }) diskutil.ArgumentList.Add(argument);
            return Status(device, await run(diskutil));
        }
        catch { return null; }
    }

    /// <summary>
    /// The device name stat printed for the folder ("disk3s5"), from its two lines "name device:inode": the folder's, then the mount
    /// folder's. Null for anything else: a name such as "???" (a network or automounted volume), or a folder that IS the mount folder
    /// (the same device:inode under any spelling: /volumes, /System/Volumes/Data/Volumes, a link to it).
    /// </summary>
    internal static string? Device(ToolRun? stat)
    {
        if (stat is not { ExitCode: 0, Errors.Length: 0 } run) return null;
        var lines = run.Output.TrimEnd('\n').Split('\n');
        if (lines.Length != 2 || StatLine().Match(lines[0]) is not { Success: true } folder
            || StatLine().Match(lines[1]) is not { Success: true } mounts) return null;
        return folder.Groups[2].Value != mounts.Groups[2].Value && DeviceName().IsMatch(folder.Groups[1].Value)
            ? folder.Groups[1].Value : null;
    }

    /// <summary>
    /// The answer in <c>diskutil info -plist {device}</c>'s output, read as a property list: true only when the record is for that device,
    /// is APFS, and FileVault, Encryption and EncryptionThisVolumeProper are all true (the sealed system snapshot says Encryption true
    /// but EncryptionThisVolumeProper false, so it is unknown); false only when FileVault and Encryption are both false; otherwise null.
    /// </summary>
    internal static bool? Status(string device, ToolRun? diskutil)
    {
        if (diskutil is not { ExitCode: 0 } run || run.Output.Length == 0) return null;
        try
        {
            using var reader = XmlReader.Create(new StringReader(run.Output),
                new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
            var root = XDocument.Load(reader).Root;
            if (root is not { Name.LocalName: "plist" } || root.Elements().SingleOrDefault() is not { Name.LocalName: "dict" } dict) return null;
            var values = new Dictionary<string, XElement>(StringComparer.Ordinal);
            var children = dict.Elements().ToArray();
            if (children.Length % 2 != 0) return null;
            for (var i = 0; i < children.Length; i += 2)
                if (children[i].Name.LocalName != "key" || !values.TryAdd(children[i].Value, children[i + 1])) return null;
            string? Text(string key) => values.TryGetValue(key, out var value) && value.Name.LocalName == "string" ? value.Value : null;
            bool? Flag(string key) => values.TryGetValue(key, out var value) ? value.Name.LocalName switch { "true" => true, "false" => false, _ => null } : null;
            if (Flag("Error") is not (null or false) || Text("DeviceIdentifier") != device || Text("FilesystemType") != "apfs"
                || string.IsNullOrEmpty(Text("MountPoint"))) return null;
            if (Flag("FileVault") == true && Flag("Encryption") == true && Flag("EncryptionThisVolumeProper") == true) return true;
            if (Flag("FileVault") == false && Flag("Encryption") == false) return false;
            return null;
        }
        catch { return null; } // malformed or unexpected output: unknown
    }

    /// <summary>Runs a system tool without a shell or a window; null when it does not start or does not finish within the deadline.</summary>
    internal static async Task<ToolRun?> Run(ProcessStartInfo start)
    {
        start.UseShellExecute = false;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        using var process = Process.Start(start);
        if (process is null) return null;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using var deadline = new CancellationTokenSource(Deadline);
        try { await process.WaitForExitAsync(deadline.Token); }
        catch (OperationCanceledException) { process.Kill(true); return null; }
        return new ToolRun(process.ExitCode, await output, await errors);
    }

    [GeneratedRegex(@"^(\S+) ([0-9]+:[0-9]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex StatLine();

    [GeneratedRegex(@"^disk[0-9]+(s[0-9]+)+$", RegexOptions.CultureInvariant)]
    private static partial Regex DeviceName();
}
