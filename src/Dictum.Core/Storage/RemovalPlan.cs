using Dictum.Meetings.Store;
using Dictum.Meetings.Summaries;
using Dictum.Platform;
using Dictum.Settings;
using Dictum.Transcribe;

namespace Dictum.Storage;

/// <summary>What a deletion in Settings → Storage covers (SPEC §17).</summary>
public enum RemovalScope
{
    CalibrationRecordings,
    Logs,

    /// <summary>
    /// "Delete all app data": models, recordings, logs, the verified record, the voice print; settings and personal files kept; never .env. A
    /// chosen models folder outside the user's profile is left alone (<see cref="DataCategory.SharedModels"/>).
    /// </summary>
    AllData,

    /// <summary>"Delete all app data" with "including settings" ticked: also settings.json and the personal files; still never .env.</summary>
    AllDataIncludingSettings,

    /// <summary>"Remove Dictum completely": everything, .env and the platform's items included.</summary>
    Everything,
}

/// <summary>One file or folder a deletion removes, with its size read from the file system (a folder: removed if empty).</summary>
/// <param name="IsLink">A junction or symbolic link: removed as a link, never followed, so its target is never touched.</param>
public sealed record RemovalItem(string Path, long Bytes, DataCategory Category, bool IsFolder, bool IsLink = false);

/// <summary>What happened: bytes freed and what could not be removed (in use, access denied).</summary>
public sealed record RemovalResult(long FreedBytes, IReadOnlyList<string> Failures);

/// <summary>
/// The list a deletion shows before it asks and then removes, built from <see cref="PathRegistry"/> and what is on disk
/// (sizes from the file system, not from a stored count). Files the app does not own (an unknown file in the models
/// folder, a note the user left in the settings folder) are never in it, so their folder stays.
/// </summary>
public sealed class RemovalPlan
{
    internal const string FolderNotEmpty = "some of this meeting could not be deleted"; // APPROVED by the owner 25/12/2026 14:21 AEDT: do not reword.
    internal const string FolderGone = "this folder was disconnected before all its meetings were deleted; those left can no longer be opened"; // APPROVED by the owner 25/12/2026 14:21 AEDT: do not reword.

    private RemovalPlan(IReadOnlyList<RemovalItem> items, IReadOnlyList<MeetingFolder> meetingFolders) => (Items, MeetingFolders) = (items, meetingFolders);

    public IReadOnlyList<RemovalItem> Items { get; }

    /// <summary>Each folder looked in for saved meetings and what was found; their files are in <see cref="Items"/> like any other.</summary>
    public IReadOnlyList<MeetingFolder> MeetingFolders { get; }

    public long TotalBytes => Items.Sum(i => i.Bytes);

    public static IReadOnlyList<DataCategory> CategoriesFor(RemovalScope scope) => scope switch
    {
        RemovalScope.CalibrationRecordings => [DataCategory.CalibrationRecordings],
        RemovalScope.Logs => [DataCategory.Logs],
        RemovalScope.AllData => [DataCategory.Models, DataCategory.ModelVerification, DataCategory.CalibrationRecordings, DataCategory.Logs, DataCategory.VoicePrint],
        RemovalScope.AllDataIncludingSettings =>
            [DataCategory.Models, DataCategory.ModelVerification, DataCategory.CalibrationRecordings, DataCategory.Logs, DataCategory.VoicePrint,
             DataCategory.Settings, DataCategory.PersonalFiles],
        _ => Enum.GetValues<DataCategory>(),
    };

    /// <param name="platform">The platform's own items (shortcut, startup entry, program files and folder); only "Everything" uses them.</param>
    /// <param name="legacy">The earlier build's folders: "Everything" deletes whatever the migration left in them (SPEC §21).</param>
    /// <param name="meetings">The chosen meetings folder and the key that tells this account's meetings in it; only "Everything" uses it.</param>
    public static RemovalPlan Build(AppPaths paths, AppSettings settings, RemovalScope scope, IReadOnlyList<OwnedLocation>? platform = null,
        LegacyFolders? legacy = null, MeetingsToRemove? meetings = null)
    {
        var categories = CategoriesFor(scope).ToHashSet();
        var items = new List<RemovalItem>();
        var meetingFolders = new List<MeetingFolder>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(RemovalItem item)
        {
            if (seen.Add(item.Path)) items.Add(item);
        }
        foreach (var location in PathRegistry.Locations(paths, settings).Where(l => categories.Contains(l.Category)))
        {
            if (location.Category == DataCategory.AppFolder)
            {
                // Inside a linked folder of the settings folder it is not Dictum's, even when empty.
                if (location.Path == SummaryTemplates.CustomFolder(paths.ConfigDir) && PathRegistry.LeadsElsewhere(Path.GetDirectoryName(location.Path)!, paths.ConfigDir)) continue;
                if (scope == RemovalScope.Everything && Directory.Exists(location.Path)) Add(new RemovalItem(location.Path, 0, location.Category, true));
                continue;
            }
            if (location.Pattern is null)
            {
                if (File.Exists(location.Path)) Add(new RemovalItem(location.Path, new FileInfo(location.Path).Length, location.Category, false));
                continue;
            }
            if (!Directory.Exists(location.Path))
            {
                // A link to a drive that is not connected: the meetings behind it are not deleted, which the warning must say.
                if (location.Pattern == MeetingRemoval.Pattern && new DirectoryInfo(location.Path).LinkTarget is not null)
                    meetingFolders.Add(new MeetingFolder(location.Path, 0, 0, Unreachable: true));
                continue;
            }
            if (location.Pattern == MeetingRemoval.Pattern)
            {
                meetingFolders.Add(AddMeetings(location.Path, PathRegistry.LeadsElsewhere(location.Path, paths.LocalDir), meetings?.OwnerKey, Add));
                continue;
            }
            // Dictum never saves or reads a summary type through a link (SummaryTemplates.CustomPath, LoadOne), so files behind one are not its own.
            if (location.Pattern is SummaryTemplates.CustomPattern or SummaryTemplates.OverridesPattern && PathRegistry.LeadsElsewhere(location.Path, paths.ConfigDir)) continue;
            if (location.Pattern == Meetings.Voice.VoiceEnrolment.TemporaryPattern)
            {
                // Folders, not files: each leftover recording folder with everything in it (links removed as links, never followed).
                foreach (var folder in new DirectoryInfo(location.Path).EnumerateDirectories(location.Pattern)) AddTree(folder, Add, location.Category);
                continue;
            }
            foreach (var file in new DirectoryInfo(location.Path).EnumerateFiles().Where(f => Matches(location.Pattern, f.Name)))
            {
                // The backstop (lens, 17/10/2026): a model file that is in the bundled folder under another name is never listed.
                if (location.Category is DataCategory.Models or DataCategory.SharedModels && paths.IsBundled(file.FullName)) continue;
                var link = PathRegistry.IsLink(file);
                Add(new RemovalItem(file.FullName, link ? 0 : file.Length, location.Category, false, link));
            }
        }
        if (scope == RemovalScope.Everything && meetings?.ChosenFolder is { } chosen
            && !PathRegistry.SameFolder(chosen, paths.DefaultMeetingsDir))
        {
            meetingFolders.Add(AddMeetings(chosen, shared: true, meetings.OwnerKey, Add));
        }
        if (scope == RemovalScope.Everything && platform is not null)
        {
            foreach (var location in platform) Add(new RemovalItem(location.Path, FolderBytes(location), location.Category, location.IsFolder));
        }
        if (scope == RemovalScope.Everything && legacy is not null)
        {
            // Whatever the migration left behind in Dictate's own folders (a same-named .env it skipped, a file it could not move):
            // every file and folder in them, which only the earlier build and the migration ever wrote.
            // Junctions and symbolic links inside them are removed as links and never followed (lens probe, 16/10/2026: a
            // junction to another drive had that drive's file listed and deleted).
            foreach (var root in new[] { legacy.ConfigDir, legacy.LocalDir }.Where(Directory.Exists))
            {
                AddTree(new DirectoryInfo(root), Add, DataCategory.EarlierBuild);
            }
        }
        // Meetings first: stopped half way, a second try still has settings.json, which says where they are. Then files before the
        // folders that hold them; an app folder after the folders inside it. Longest first also leaves each meta.json, which proves
        // whose the meeting is, until the rest of that meeting has gone.
        return new RemovalPlan([.. items.OrderBy(i => i.Category != DataCategory.Meetings).ThenBy(i => i.IsFolder).ThenByDescending(i => i.Path.Length)], meetingFolders);
    }

    /// <summary>Lists the meetings <see cref="MeetingRemoval.Find"/> picks out of one folder; all of them or, when it cannot be read, none.</summary>
    private static MeetingFolder AddMeetings(string folder, bool shared, byte[]? ownerKey, Action<RemovalItem> add)
    {
        try
        {
            var items = new List<RemovalItem>();
            var (folders, meetings, leftAlone, unreadable) = MeetingRemoval.Find(folder, shared, ownerKey);
            foreach (var meeting in folders) AddTree(meeting, items.Add, DataCategory.Meetings);
            // Saving a meeting writes index.json, so beside one it is Dictum's; in a shared folder without one it may be the user's own file.
            if (!shared || meetings > 0)
                foreach (var index in MeetingRemoval.IndexFiles(folder))
                {
                    var link = PathRegistry.IsLink(index);
                    items.Add(new RemovalItem(index.FullName, link ? 0 : index.Length, DataCategory.Meetings, false, link));
                }
            items.ForEach(add);
            return new MeetingFolder(folder, meetings, items.Sum(i => i.Bytes), leftAlone, unreadable);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new MeetingFolder(folder, 0, 0, Unreachable: true);
        }
    }

    /// <summary>A folder and everything in it; one that is a junction or symbolic link is listed as the link alone.</summary>
    private static void AddTree(DirectoryInfo folder, Action<RemovalItem> add, DataCategory category)
    {
        var link = PathRegistry.IsLink(folder);
        if (!link) Walk(folder, add, category);
        add(new RemovalItem(folder.FullName, 0, category, true, link));
    }

    /// <summary>Every file and folder under <paramref name="dir"/>, without entering any junction or symbolic link (those are listed as links).</summary>
    private static void Walk(DirectoryInfo dir, Action<RemovalItem> add, DataCategory category)
    {
        foreach (var entry in dir.EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = false, AttributesToSkip = 0, IgnoreInaccessible = true }))
        {
            var link = PathRegistry.IsLink(entry);
            if (entry is DirectoryInfo sub)
            {
                if (!link) Walk(sub, add, category);
                add(new RemovalItem(sub.FullName, 0, category, true, link));
            }
            else
            {
                add(new RemovalItem(entry.FullName, link ? 0 : ((FileInfo)entry).Length, category, false, link));
            }
        }
    }

    /// <summary>A platform item's size: a file's length; folders and registry entries count 0 (their files are listed on their own).</summary>
    private static long FolderBytes(OwnedLocation location) => !location.IsFolder && File.Exists(location.Path) ? new FileInfo(location.Path).Length : 0;

    private static bool Matches(string pattern, string name) => pattern switch
    {
        // The voice activity model is not in a catalogue, so the model lists never show it; Remove Dictum completely still removes it.
        ModelFiles.Pattern => ModelFiles.IsModelFile(name) || string.Equals(name.EndsWith(".part", StringComparison.OrdinalIgnoreCase) ? name[..^5] : name, SileroVoiceGate.FileName, StringComparison.OrdinalIgnoreCase)
            || Meetings.Speakers.SpeakerModels.FindByFile(name.EndsWith(".part", StringComparison.OrdinalIgnoreCase) ? name[..^5] : name) is not null,
        "*.log" => name.EndsWith(".log", StringComparison.OrdinalIgnoreCase),
        SummaryTemplates.CustomPattern => SummaryTemplates.IsCustomFile(name),
        SummaryTemplates.OverridesPattern => SummaryTemplates.IsOverrideFile(name),
        "clip-*" => name.StartsWith("clip-", StringComparison.OrdinalIgnoreCase),
        _ => string.Equals(pattern, name, StringComparison.OrdinalIgnoreCase),
    };

    /// <summary>
    /// Deletes the files, then each listed folder that is now empty. Platform items (shortcut, startup entry, program
    /// folder) are skipped here: <see cref="Platform.IRemovalSteps"/> removes those.
    /// </summary>
    public RemovalResult Execute()
    {
        long freed = 0;
        var failures = new List<string>();
        foreach (var item in Items.Where(i => i.Category is not (DataCategory.Shortcut or DataCategory.StartupEntry or DataCategory.ProgramFolder or DataCategory.ProgramFile)))
        {
            try
            {
                var meetings = item.Category != DataCategory.Meetings ? null
                    : MeetingFolders.Where(f => PathRegistry.IsInside(item.Path, f.Path)).MaxBy(f => f.Path.Length);
                // A meeting's folder swapped for a link since the list was made: what is behind it was never listed. The folder's own turn reports it.
                if (meetings is not null && PathRegistry.LeadsElsewhere(Path.GetDirectoryName(item.Path)!, meetings.Path)) continue;
                if (item.IsLink)
                {
                    // The link itself: RemoveDirectory / DeleteFile on a reparse point never touch what it points to.
                    if (item.IsFolder && Directory.Exists(item.Path)) Directory.Delete(item.Path);
                    else if (!item.IsFolder && File.Exists(item.Path)) File.Delete(item.Path);
                    continue;
                }
                if (item.IsFolder)
                {
                    if (!Directory.Exists(item.Path)) continue;
                    if (!Directory.EnumerateFileSystemEntries(item.Path).Any()) Directory.Delete(item.Path);
                    else if (item.Category == DataCategory.Meetings) failures.Add($"{item.Path}: {FolderNotEmpty}"); // part of a meeting is left: never silent
                    continue;
                }
                if (!File.Exists(item.Path))
                {
                    if (meetings is not null && !failures.Contains($"{meetings.Path}: {FolderGone}") && IsGone(meetings.Path)) failures.Add($"{meetings.Path}: {FolderGone}");
                    continue;
                }
                if (item.Category == DataCategory.Meetings)
                {
                    ClearReadOnly(item.Path);
                    MeetingRemoval.ScrubPlain(item.Path);
                }
                File.Delete(item.Path);
                freed += item.Bytes;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failures.Add($"{item.Path}: {ex.Message}");
            }
        }
        return new RemovalResult(freed, failures);
    }

    /// <summary>True when a folder can no longer be opened. Not Directory.Exists: on Windows that is true for a link whose target has gone (CI, 25/12/2026).</summary>
    private static bool IsGone(string folder)
    {
        try
        {
            using var entries = Directory.EnumerateFileSystemEntries(folder).GetEnumerator();
            entries.MoveNext();
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    /// <summary>
    /// A read-only file can be neither zero-filled nor, on Windows, deleted. When the system refuses the change, the steps after it say so.
    /// A link put there since the list was made is left as it is: the change would reach the file it points to.
    /// </summary>
    private static void ClearReadOnly(string path)
    {
        try
        {
            if (new FileInfo(path) is { IsReadOnly: true } file && !PathRegistry.IsLink(file)) file.IsReadOnly = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
