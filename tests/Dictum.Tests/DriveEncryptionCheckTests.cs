using System.Diagnostics;
using Dictum.Meetings;
using Dictum.Platform;
using Dictum.UI.Views.Meetings;
using Run = Dictum.Meetings.DriveEncryptionCheck.ToolRun;

namespace Dictum.Tests;

/// <summary>
/// Settings > Meetings' drive-encryption check on a Mac (DriveEncryptionCheck.FileVault) and the warning's words on each platform.
/// The rule under test: "encrypted" only when diskutil positively says so for the volume that holds the folder; every other outcome
/// is false (positively not encrypted) or unknown, and both keep the warning visible.
/// </summary>
public sealed class DriveEncryptionCheckTests
{
    // Real `diskutil info -plist` output from a Mac (each file's first comment gives the command, macOS version and date; UUIDs zeroed).
    private static string Sample(string name) =>
        File.ReadAllText(Path.Combine(FixBatchDownloadTests.RepoRoot(), "tests", "Dictum.Tests", "Fixtures", "MacDiskutil", name + ".plist"));

    private static Run Ok(string output) => new(0, output, "");

    // stat's two lines for a folder on disk3s5 that is not the mount folder.
    private const string StatOk = "disk3s5 16777234:31611210\ndisk3s5 16777234:17001\n";

    [Theory]
    [InlineData("data-volume", "disk3s5", true)]          // the startup disk's Data volume, FileVault on
    [InlineData("external-encrypted", "disk9s1", true)]   // an encrypted external USB SSD
    [InlineData("external-unencrypted", "disk8s3", false)] // an unencrypted external SSD volume
    [InlineData("system-snapshot", "disk3s1s1", null)]    // the sealed system snapshot: Encryption true, EncryptionThisVolumeProper false
    public void Real_diskutil_output_maps_to_the_volumes_actual_state(string sample, string device, bool? expected) =>
        Assert.Equal(expected, DriveEncryptionCheck.Status(device, Ok(Sample(sample))));

    [Fact]
    public void A_record_for_another_device_is_unknown() =>
        Assert.Null(DriveEncryptionCheck.Status("disk9s1", Ok(Sample("data-volume"))));

    private static string Plist(params (string Key, string Value)[] entries) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
        "<plist version=\"1.0\">\n<dict>\n" + string.Concat(entries.Select(e => $"\t<key>{e.Key}</key>\n\t{e.Value}\n")) + "</dict>\n</plist>\n";

    private static readonly (string, string)[] Volume =
        [("DeviceIdentifier", "<string>disk4s1</string>"), ("FilesystemType", "<string>apfs</string>"), ("MountPoint", "<string>/Volumes/Work</string>")];

    private static bool? Synthetic(params (string, string)[] flags) => DriveEncryptionCheck.Status("disk4s1", Ok(Plist([.. Volume, .. flags])));

    private static readonly (string, string) FileVaultOn = ("FileVault", "<true/>"), EncryptionOn = ("Encryption", "<true/>"),
        ProperOn = ("EncryptionThisVolumeProper", "<true/>");

    [Fact]
    public void All_three_flags_true_is_encrypted() => Assert.Equal(true, Synthetic(FileVaultOn, EncryptionOn, ProperOn));

    [Fact]
    public void FileVault_and_Encryption_false_is_not_encrypted() =>
        Assert.Equal(false, Synthetic(("FileVault", "<false/>"), ("Encryption", "<false/>"), ("EncryptionThisVolumeProper", "<false/>")));

    /// <summary>The honesty rule: a missing key is never read as encrypted.</summary>
    [Fact]
    public void A_missing_key_is_unknown_never_encrypted()
    {
        Assert.Null(Synthetic(EncryptionOn, ProperOn));   // no FileVault
        Assert.Null(Synthetic(FileVaultOn, ProperOn));    // no Encryption
        Assert.Null(Synthetic(FileVaultOn, EncryptionOn)); // no EncryptionThisVolumeProper (also: a macOS that does not report it)
        Assert.Null(Synthetic());
    }

    [Fact]
    public void Mixed_or_odd_values_are_unknown()
    {
        Assert.Null(Synthetic(("FileVault", "<false/>"), EncryptionOn, ProperOn));
        Assert.Null(Synthetic(FileVaultOn, EncryptionOn, ("EncryptionThisVolumeProper", "<false/>")));
        Assert.Null(Synthetic(("FileVault", "<string>true</string>"), EncryptionOn, ProperOn));
        Assert.Null(Synthetic(FileVaultOn, EncryptionOn, ProperOn, ("Error", "<true/>")));
        Assert.Null(Synthetic(FileVaultOn, FileVaultOn, EncryptionOn, ProperOn)); // a repeated key
        Assert.Null(DriveEncryptionCheck.Status("disk4s1", Ok(Plist(("DeviceIdentifier", "<string>disk4s1</string>"), ("FilesystemType", "<string>hfs</string>"),
            ("MountPoint", "<string>/Volumes/Old</string>"), FileVaultOn, EncryptionOn, ProperOn)))); // not APFS
        Assert.Null(DriveEncryptionCheck.Status("disk4s1", Ok(Plist(("DeviceIdentifier", "<string>disk4s1</string>"), ("FilesystemType", "<string>apfs</string>"),
            FileVaultOn, EncryptionOn, ProperOn)))); // not mounted
        Assert.Null(DriveEncryptionCheck.Status("disk4s1", Ok(Plist([.. Volume, FileVaultOn, EncryptionOn, ProperOn])
            .Replace("</dict>", "\t<key>Stray</key>\n</dict>")))); // a key with no value
    }

    [Fact]
    public void Failed_runs_and_unreadable_output_are_unknown()
    {
        var encrypted = Plist([.. Volume, FileVaultOn, EncryptionOn, ProperOn]);
        Assert.Equal(true, DriveEncryptionCheck.Status("disk4s1", Ok(encrypted)));
        Assert.Null(DriveEncryptionCheck.Status("disk4s1", new Run(1, encrypted, "")));  // non-zero exit
        Assert.Null(DriveEncryptionCheck.Status("disk4s1", null));                       // timed out or did not start
        Assert.Null(DriveEncryptionCheck.Status("disk4s1", Ok("")));                     // empty output
        Assert.Null(DriveEncryptionCheck.Status("disk4s1", Ok(encrypted[..^30])));       // cut off
        Assert.Null(DriveEncryptionCheck.Status("disk4s1", Ok("FileVault: Yes\nEncrypted: Yes\n"))); // human text, not a plist
        Assert.Null(DriveEncryptionCheck.Status("disk4s1", Ok("<plist><array/></plist>")));
        // diskutil's own error record (as printed for a path that is not a mount point, exit 1).
        Assert.Null(DriveEncryptionCheck.Status("disk4s1", new Run(1, Plist(("Error", "<true/>"), ("ErrorMessage", "<string>Could not find disk</string>"),
            ("ExitCode", "<integer>1</integer>")), "")));
    }

    [Fact]
    public void Only_a_clean_device_name_from_stat_is_used()
    {
        // Two lines, "name device:inode": the folder's, then the mount folder's (/Volumes).
        const string mounts = "disk3s5 16777234:17001\n";
        Assert.Equal("disk3s5", DriveEncryptionCheck.Device(Ok("disk3s5 16777234:31611210\n" + mounts)));
        Assert.Equal("disk3s1s1", DriveEncryptionCheck.Device(Ok("disk3s1s1 16777233:2\n" + mounts)));
        Assert.Equal("disk9s1", DriveEncryptionCheck.Device(Ok("disk9s1 16777240:17001\n" + mounts))); // the same inode on another device is another folder
        Assert.Null(DriveEncryptionCheck.Device(Ok(mounts + mounts)));                         // the folder is the mount folder, however the path spelled it
        Assert.Null(DriveEncryptionCheck.Device(Ok("??? 400858973:336\n" + mounts)));          // what stat prints for an automounted or network volume
        Assert.Null(DriveEncryptionCheck.Device(Ok("disk3s5 extra 16777234:31611210\n" + mounts)));
        Assert.Null(DriveEncryptionCheck.Device(Ok("disk3s5 16777234:31611210\n")));           // no line for the mount folder
        Assert.Null(DriveEncryptionCheck.Device(Ok("disk3s5\n" + mounts)));                    // no identity for the folder
        Assert.Null(DriveEncryptionCheck.Device(Ok("disk3s5 16777234:31611210\n" + mounts + mounts)));
        Assert.Null(DriveEncryptionCheck.Device(Ok("")));
        Assert.Null(DriveEncryptionCheck.Device(new Run(1, "disk3s5 16777234:31611210\n" + mounts, "stat: No such file or directory")));
        Assert.Null(DriveEncryptionCheck.Device(new Run(0, "disk3s5 16777234:31611210\n" + mounts, "warning")));
        Assert.Null(DriveEncryptionCheck.Device(null));
    }

    [Fact]
    public async Task The_check_asks_stat_then_diskutil_for_the_folders_own_volume()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dictum-drive-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var calls = new List<(string File, string[] Arguments)>();
            Task<Run?> Fake(ProcessStartInfo start)
            {
                calls.Add((start.FileName, start.ArgumentList.ToArray()));
                return Task.FromResult<Run?>(calls.Count == 1 ? Ok(StatOk) : Ok(Sample("data-volume")));
            }
            // A folder not created yet is checked on its nearest existing ancestor's volume.
            Assert.Equal(true, await DriveEncryptionCheck.FileVault(Path.Combine(folder, "meetings", "new"), Fake));
            Assert.Equal("/usr/bin/stat", calls[0].File);
            Assert.Equal(["-L", "-f", "%Sd %d:%i", "--", new DirectoryInfo(folder).FullName, "/Volumes"], calls[0].Arguments);
            Assert.Equal("/usr/sbin/diskutil", calls[1].File);
            Assert.Equal(["info", "-plist", "disk3s5"], calls[1].Arguments);

            Assert.Null(await DriveEncryptionCheck.FileVault(folder, _ => Task.FromResult<Run?>(null))); // stat timed out
            var second = 0;
            Assert.Null(await DriveEncryptionCheck.FileVault(folder, _ => Task.FromResult<Run?>(second++ == 0 ? Ok(StatOk) : null))); // diskutil timed out
            Assert.Null(await DriveEncryptionCheck.FileVault(folder, _ => throw new InvalidOperationException("synthetic"))); // the runner throws
        }
        finally { Directory.Delete(folder, true); }
    }

    /// <summary>The real tools on this Mac: a definite or unknown answer, never an exception, for the startup disk and the temp folder.</summary>
    [Fact]
    public async Task The_real_check_answers_without_throwing_on_a_mac()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "The FileVault check runs only on macOS.");
        foreach (var real in new[] { "/", Path.GetTempPath() })
            TestContext.Current.SendDiagnosticMessage($"{real}: {(await DriveEncryptionCheck.Status(real))?.ToString() ?? "unknown"}");
        // A folder on a drive that is not plugged in: never answered for the startup disk that holds /Volumes.
        var drive = "dictum-no-such-drive-" + Guid.NewGuid().ToString("N");
        Assert.Null(await DriveEncryptionCheck.Status($"/Volumes/{drive}/meetings"));
        // The same for any other way of reaching /Volumes: by its other path, and through a link to it.
        Assert.Null(await DriveEncryptionCheck.Status($"/System/Volumes/Data/Volumes/{drive}/meetings"));
        var folder = Path.Combine(Path.GetTempPath(), "dictum-drive-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(folder, "drives"), "/Volumes");
            Assert.Null(await DriveEncryptionCheck.Status(Path.Combine(folder, "drives", drive, "meetings")));
        }
        finally { Directory.Delete(folder, true); }
    }

    /// <summary>
    /// A folder that does not exist yet is not answered for its nearest existing ancestor when a missing part of the path is where
    /// another volume goes. Here: a link whose target is missing, which never reaches stat. (An unmounted drive under /Volumes is
    /// recognised from stat's answer: Only_a_clean_device_name_from_stat_is_used, and the real tools in the test above.)
    /// </summary>
    [Fact]
    public async Task A_folder_on_a_volume_that_is_not_there_is_unknown()
    {
        var calls = 0;
        Task<Run?> Encrypted(ProcessStartInfo start) => Task.FromResult<Run?>(calls++ % 2 == 0 ? Ok(StatOk) : Ok(Sample("data-volume")));
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Links and /Volumes as on a Mac.");
        var folder = Path.Combine(Path.GetTempPath(), "dictum-drive-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var link = Path.Combine(folder, "drive");
            Directory.CreateSymbolicLink(link, Path.Combine(folder, "missing-target"));
            Assert.Null(await DriveEncryptionCheck.FileVault(Path.Combine(link, "meetings"), Encrypted));
            Assert.Equal(0, calls);
            // The same runner does answer for a folder with nothing missing but itself.
            Assert.Equal(true, await DriveEncryptionCheck.FileVault(Path.Combine(folder, "meetings"), Encrypted));
        }
        finally { Directory.Delete(folder, true); }
    }

    /// <summary>Windows: the approved warning, byte for byte, as before the platform sentence existed.</summary>
    [Fact]
    public void Windows_shows_the_approved_drive_warning_unchanged()
    {
        Assert.Null(PlatformWords.Windows.DriveEncryptionCheck);
        Assert.Equal("Dictum has not confirmed that this drive has whole-drive encryption. Dictum encrypts saved meeting content, but other files may be readable if someone takes the drive. Check the drive’s encryption settings in Windows.",
            MeetingsText.DriveWarning(PlatformWords.Windows));
        Assert.Same(MeetingsText.APPROVED_DriveWarning, MeetingsText.DriveWarning(PlatformWords.Windows));
        Assert.EndsWith(" " + MeetingsText.DriveWarningWindowsCheck, MeetingsText.APPROVED_DriveWarning, StringComparison.Ordinal);
    }

    /// <summary>The Mac: the approved warning with the Mac last sentence (APPROVED by the owner 10/12/2026 00:22 AEDT) in place of the Windows one.</summary>
    [Fact]
    public void A_mac_is_not_sent_to_windows_for_the_drive_settings()
    {
        Assert.Equal("Dictum has not confirmed that this drive has whole-drive encryption. Dictum encrypts saved meeting content, but other files may be readable if someone takes the drive. Check the drive’s encryption settings in macOS.",
            MeetingsText.DriveWarning(PlatformWords.Mac));
        Assert.DoesNotContain("Windows", MeetingsText.DriveWarning(PlatformWords.Mac), StringComparison.Ordinal);
    }
}
