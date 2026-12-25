using System.Security.Cryptography;
using System.Text.Json;
using Dictum.Platform;
using Dictum.Storage;

namespace Dictum.Meetings.Store;

/// <summary>
/// What "Remove Dictum completely" needs to know about Meetings beyond the app's own folders: the folder chosen in Settings
/// (meetings.folder; null: none) and this account's meetings key, which tells its own meetings there from someone else's.
/// </summary>
/// <param name="OwnerKey">Null when there is none: then no meeting in a chosen folder is deleted.</param>
public sealed record MeetingsToRemove(string? ChosenFolder, byte[]? OwnerKey);

/// <summary>What a removal found in one meetings folder, for the warning that says what goes.</summary>
/// <param name="LeftAlone">What a chosen folder holds under a meeting's name that this account's key does not open: never deleted.</param>
/// <param name="Unreadable">Meetings in a chosen folder whose metadata cannot be read now, so whose they are is unknown: not deleted.</param>
/// <param name="Unreachable">The folder is missing or cannot be read, so nothing in it is deleted.</param>
public sealed record MeetingFolder(string Path, int Meetings, long Bytes, int LeftAlone = 0, int Unreadable = 0, bool Unreachable = false);

/// <summary>
/// Which folders are saved meetings a full removal may delete (SPEC §17). In Dictum's own data folder every meeting is. In a folder
/// others may use too (one the user chose, or that Dictum's own is a link to), only a meeting whose key wrap this account's key opens
/// is; everything else there, a damaged meeting included, is left alone and counted.
/// </summary>
internal static class MeetingRemoval
{
    /// <summary>The <see cref="Storage.OwnedLocation"/> pattern that stands for the meeting folders <see cref="Find"/> picks out.</summary>
    internal const string Pattern = "saved meetings";

    private const string Staging = ".import-";
    private const string Index = "index.json";
    private const string Metadata = "meta.json";

    /// <summary>The folders to delete (meetings, imports a crash cut short, and links to either), how many are meetings, and how many stay.</summary>
    internal static (List<DirectoryInfo> Folders, int Meetings, int LeftAlone, int Unreadable) Find(string folder, bool shared, byte[]? ownerKey)
    {
        var folders = new List<DirectoryInfo>();
        int meetings = 0, leftAlone = 0, unreadable = 0;
        foreach (var directory in new DirectoryInfo(folder).EnumerateDirectories("*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false }))
        {
            var staged = directory.Name.StartsWith(Staging, StringComparison.Ordinal);
            var id = staged ? directory.Name[Staging.Length..] : directory.Name;
            if (!IsHexId(id)) continue; // not a folder Dictum made
            var link = PathRegistry.IsLink(directory);
            if (shared)
            {
                var own = link ? false : Opens(directory.FullName, id, ownerKey);
                if (own is null) unreadable++;
                else if (own is false) leftAlone++;
                if (own is not true) continue;
            }
            folders.Add(directory);
            if (!staged && !link) meetings++; // of a link only the link goes, so it is not said to be a deleted meeting
        }
        return (folders, meetings, leftAlone, unreadable);
    }

    /// <summary>The list of titles the store keeps beside the meetings, and any copy of it a crash left half written.</summary>
    internal static IEnumerable<FileInfo> IndexFiles(string folder) =>
        new DirectoryInfo(folder).EnumerateFiles(Index + "*").Where(f => f.Name == Index
            || f.Name.StartsWith(Index + ".", StringComparison.Ordinal) && IsTemporary(f.Name) && IsHexId(f.Name[(Index.Length + 1)..^".tmp".Length])); // AtomicFile's name

    /// <summary>
    /// Zero-fills what <see cref="FileMeetingStore.Delete"/> zero-fills before a meeting goes, and the index: the files that hold a
    /// title in plain text or a key wrap, and half-written copies. Never through a link: that would blank the file it points to.
    /// </summary>
    internal static void ScrubPlain(string path)
    {
        var name = Path.GetFileName(path);
        if ((name is Metadata or Index || IsTemporary(name)) && !PathRegistry.IsLink(new FileInfo(path))) FileMeetingStore.Scrub(path);
    }

    /// <summary>The stored meetings key, or null when there is none (or no key in the entry). Never makes one, unlike <see cref="MeetingKeyring.OwnerKey"/>.</summary>
    /// <exception cref="CredentialStoreException">The system refused to read it: there may be one.</exception>
    internal static byte[]? ExistingKey(ICredentialStore credentials)
    {
        try
        {
            if (!credentials.Available || credentials.Read(MeetingKeyring.Variable, MeetingKeyring.Owner) is not { } encoded) return null;
            var key = Convert.FromBase64String(encoded);
            return key.Length == 32 ? key : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static bool IsHexId(string id) => id.Length == 32 && id.All(char.IsAsciiHexDigitLower);

    private static bool IsTemporary(string name) => name.EndsWith(".tmp", StringComparison.Ordinal);

    /// <summary>
    /// True only when <paramref name="ownerKey"/> opens this meeting's key wrap, as the store itself would (FileMeetingStore.WithKey);
    /// null when its metadata is there but cannot be read now (a sync program holds it, or it is kept online), so nobody can tell.
    /// </summary>
    private static bool? Opens(string directory, string id, byte[]? ownerKey)
    {
        if (ownerKey is null) return false;
        try
        {
            var meta = JsonSerializer.Deserialize<MeetingMeta>(File.ReadAllBytes(Path.Combine(directory, Metadata)));
            if (meta?.Id.Value != id || meta.Wraps is not { Count: 1 } wraps || wraps[0] is not { RecipientId: MeetingKeyring.Owner, WrappedKey: not null } wrap) return false;
            CryptographicOperations.ZeroMemory(MeetingCrypto.Unwrap(wrap, ownerKey));
            return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or JsonException or CryptographicException or ArgumentException)
        {
            return false; // not provably this account's: kept
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
