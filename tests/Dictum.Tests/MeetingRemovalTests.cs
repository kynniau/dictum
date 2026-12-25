using System.Text.Json;
using Dictum.Meetings;
using Dictum.Meetings.Store;
using Dictum.Meetings.Summaries;
using Dictum.Platform;
using Dictum.Settings;
using Dictum.Storage;
using Dictum.UI.Views.Meetings;

namespace Dictum.Tests;

/// <summary>
/// "Remove Dictum completely" deletes saved meetings too (owner decision, 25/12/2026): before, the meetings, the summary types the user
/// made and three credential entries stayed behind while the screen said everything was deleted. Every folder here is a scratch one.
/// </summary>
public class MeetingRemovalTests
{
    private static MeetingId SaveMeeting(string root, ICredentialStore credentials)
    {
        using var fixture = new MeetingFixture(); // only its invented meeting: its own folder is never made
        return fixture.Populate(new FileMeetingStore(root, new MeetingsSettings(), new MeetingKeyring(credentials), engine => engine));
    }

    /// <summary>The scratch folders by their real names: a Mac's temporary folder is behind a link, and saving a summary type refuses one.</summary>
    private static Scratch LinkFree(string? settingsJson = null)
    {
        var scratch = new Scratch(settingsJson);
        scratch.Paths = new AppPaths(PathRegistry.FinalPath(scratch.Paths.ConfigDir), PathRegistry.FinalPath(scratch.Paths.LocalDir), PathRegistry.FinalPath(scratch.Paths.ExeDir));
        return scratch;
    }

    private static string DefaultFolder(AppPaths paths) => Path.Combine(paths.LocalDir, "meetings");

    private static string SettingsWith(string folder) => $$"""{ "hotkey": "F24", "meetings": { "enabled": true, "folder": {{JsonSerializer.Serialize(folder)}} } }""";

    private static void AnswerYesTwice(ScriptedDialogs dialogs)
    {
        dialogs.Answers.Enqueue(0);
        dialogs.ConfirmWord = true;
    }

    [Fact]
    public Task Remove_Dictum_completely_deletes_saved_meetings_summary_types_and_the_meetings_entries() => UiSession.Run(() =>
    {
        using var scratch = LinkFree("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        var folder = DefaultFolder(scratch.Paths);
        var id = SaveMeeting(folder, platform.FakeCredentials);
        var interrupted = Directory.CreateDirectory(Path.Combine(folder, ".import-" + MeetingId.New().Value)); // an import a crash cut short
        File.WriteAllText(Path.Combine(interrupted.FullName, "meta.json"), "{}");
        SummaryTemplates.Save(scratch.Paths.ConfigDir, new SummaryTemplate("my-type", "My type", "# Notes") { Instructions = "Short.", IsBuiltin = false });
        var host = shell.CreateMeetingsHost();
        host.EnableImports();
        host.DismissWarning();
        Assert.Equal(3, platform.FakeCredentials.Entries.Count);

        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());

        Assert.Contains(Path.Combine(folder, id.Value, "meta.json"), dialogs.Asked[0].Text); // listed before it is deleted
        Assert.Empty(platform.FakeCredentials.Entries);
        Assert.False(Directory.Exists(scratch.Paths.LocalDir));
        Assert.False(Directory.Exists(scratch.Paths.ConfigDir));
        Assert.Empty(dialogs.Told);
    });

    [Fact]
    public Task In_a_chosen_folder_only_this_accounts_meetings_go() => UiSession.Run(() =>
    {
        using var scratch = new Scratch();
        var chosen = Path.Combine(scratch.Root.FullName, "shared");
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(chosen));
        var (shell, platform, dialogs) = scratch.Shell();
        var mine = SaveMeeting(chosen, platform.FakeCredentials);
        var older = SaveMeeting(DefaultFolder(scratch.Paths), platform.FakeCredentials); // from before the folder was chosen
        var theirs = SaveMeeting(chosen, new FakeCredentialStore()); // another person's key
        var damaged = SaveMeeting(chosen, platform.FakeCredentials);
        File.WriteAllText(Path.Combine(chosen, damaged.Value, "meta.json"), "not json");
        var notes = Path.Combine(chosen, "notes.txt");
        File.WriteAllText(notes, "keep");
        var holiday = Directory.CreateDirectory(Path.Combine(chosen, "holiday"));
        File.WriteAllText(Path.Combine(holiday.FullName, "meta.json"), "keep");

        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());

        Assert.False(Directory.Exists(Path.Combine(chosen, mine.Value)));
        Assert.False(Directory.Exists(Path.Combine(DefaultFolder(scratch.Paths), older.Value)));
        Assert.False(File.Exists(Path.Combine(chosen, "index.json"))); // it holds the deleted meetings' titles
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(chosen, theirs.Value), "audio-*"));
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(chosen, damaged.Value), "audio-*"));
        Assert.Equal("keep", File.ReadAllText(notes));
        Assert.True(File.Exists(Path.Combine(holiday.FullName, "meta.json")));
        Assert.Contains("2 other items in " + chosen, dialogs.Asked[0].Text);
    });

    [Fact]
    public Task A_linked_meeting_folder_never_leads_the_removal_to_what_it_points_to() => UiSession.Run(() =>
    {
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        var elsewhere = Path.Combine(scratch.Root.FullName, "elsewhere");
        var target = SaveMeeting(elsewhere, platform.FakeCredentials);
        Directory.CreateDirectory(DefaultFolder(scratch.Paths));
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(DefaultFolder(scratch.Paths), target.Value), Path.Combine(elsewhere, target.Value));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("This account may not make symbolic links.");
        }
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        Assert.False(Directory.Exists(DefaultFolder(scratch.Paths))); // the link itself is gone
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(elsewhere, target.Value), "audio-*"));
    });

    [Fact]
    public Task An_index_json_in_a_chosen_folder_without_meetings_is_the_users_own() => UiSession.Run(() =>
    {
        using var scratch = new Scratch();
        var chosen = Directory.CreateDirectory(Path.Combine(scratch.Root.FullName, "website")).FullName;
        var index = Path.Combine(chosen, "index.json");
        File.WriteAllText(index, "keep");
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(chosen));
        var (shell, _, dialogs) = scratch.Shell();
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        Assert.Equal("keep", File.ReadAllText(index));
    });

    [Fact]
    public Task The_warnings_name_the_meetings_before_anything_is_deleted() => UiSession.Run(() =>
    {
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        var folder = DefaultFolder(scratch.Paths);
        SaveMeeting(folder, platform.FakeCredentials);
        SaveMeeting(folder, platform.FakeCredentials);
        dialogs.Answers.Enqueue(0); // Continue, then the word is not typed
        Assert.False(shell.RemoveEverything());
        Assert.Contains("2 saved meetings in " + folder, dialogs.Asked[0].Text);
        Assert.Contains("saved meetings", dialogs.Asked[1].Text);
        Assert.Equal(3, Directory.GetFileSystemEntries(folder).Length); // two meetings and the index
        Assert.Single(platform.FakeCredentials.Entries);
    });

    [Fact]
    public Task A_chosen_folder_that_cannot_be_opened_is_said_and_the_rest_still_goes() => UiSession.Run(() =>
    {
        using var scratch = new Scratch();
        var chosen = Path.Combine(scratch.Root.FullName, "unplugged");
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(chosen));
        var (shell, platform, dialogs) = scratch.Shell();
        SaveMeeting(DefaultFolder(scratch.Paths), platform.FakeCredentials);
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        Assert.Contains(chosen, dialogs.Asked[0].Text);
        Assert.Contains("cannot be opened", dialogs.Asked[0].Text);
        Assert.False(Directory.Exists(scratch.Paths.LocalDir));
    });

    [Fact]
    public Task A_meetings_entry_the_system_will_not_delete_is_reported_and_the_others_still_go() => UiSession.Run(() =>
    {
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        SaveMeeting(DefaultFolder(scratch.Paths), platform.FakeCredentials);
        shell.CreateMeetingsHost().EnableImports();
        platform.FakeCredentials.FailDeleteNumber = 1; // no API keys are stored, so the first delete is the meetings key
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        Assert.Equal(("DICTUM_MEETINGS_KEY", "owner"), Assert.Single(platform.FakeCredentials.Entries.Keys));
        Assert.Contains("meetings", Assert.Single(dialogs.Told));
        Assert.False(Directory.Exists(DefaultFolder(scratch.Paths)));
    });

    [Fact]
    public Task Metadata_and_the_index_are_zero_filled_before_they_are_deleted() => UiSession.Run(() =>
    {
        // As FileMeetingStore.Delete does: meta.json holds the title in plain text and the wrapped key.
        if (OperatingSystem.IsWindows()) Assert.Skip("The second name for the file is made with ln.");
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        var folder = DefaultFolder(scratch.Paths);
        var id = SaveMeeting(folder, platform.FakeCredentials);
        string[] secondNames = [Path.Combine(scratch.Root.FullName, "same-meta"), Path.Combine(scratch.Root.FullName, "same-index")];
        foreach (var (file, second) in new[] { Path.Combine(folder, id.Value, "meta.json"), Path.Combine(folder, "index.json") }.Zip(secondNames))
        {
            using (var ln = System.Diagnostics.Process.Start("/bin/ln", [file, second])) ln.WaitForExit();
            Assert.Contains("Invented meeting", File.ReadAllText(second));
        }
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        foreach (var second in secondNames)
        {
            var left = File.ReadAllBytes(second);
            Assert.NotEmpty(left);
            Assert.True(left.All(b => b == 0), $"{Path.GetFileName(second)} was deleted without being zero-filled");
        }
    });

    [Theory]
    [InlineData(RemovalScope.AllData)]
    [InlineData(RemovalScope.AllDataIncludingSettings)]
    public void Delete_all_app_data_leaves_meetings_alone(RemovalScope scope)
    {
        // Its question does not name meetings, so it must not delete them.
        using var scratch = LinkFree();
        var id = SaveMeeting(DefaultFolder(scratch.Paths), new FakeCredentialStore());
        SummaryTemplates.Save(scratch.Paths.ConfigDir, new SummaryTemplate("my-type", "My type", "# Notes") { IsBuiltin = false });
        RemovalPlan.Build(scratch.Paths, new AppSettings(), scope).Execute();
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(DefaultFolder(scratch.Paths), id.Value), "audio-*"));
        Assert.Contains(SummaryTemplates.Load(scratch.Paths.ConfigDir), t => t.Id == "my-type");
    }

    private static void LinkFolder(string link, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        try { Directory.CreateSymbolicLink(link, target); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Assert.Skip("This account may not make symbolic links."); }
    }

    [Fact]
    public Task When_the_meetings_folder_is_itself_a_link_other_peoples_meetings_behind_it_stay() => UiSession.Run(() =>
    {
        // Lens, 25/12/2026: the default folder was trusted whole, so a link to a shared folder had everyone's meetings deleted.
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        var shared = Directory.CreateDirectory(Path.Combine(scratch.Root.FullName, "shared")).FullName;
        LinkFolder(DefaultFolder(scratch.Paths), shared);
        var mine = SaveMeeting(shared, platform.FakeCredentials);
        var theirs = SaveMeeting(shared, new FakeCredentialStore());
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        Assert.False(Directory.Exists(Path.Combine(shared, mine.Value)));
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(shared, theirs.Value), "audio-*"));
        Assert.Contains("Invented meeting", File.ReadAllText(Path.Combine(shared, theirs.Value, "meta.json")));
    });

    [Theory]
    [InlineData("meetings")]
    [InlineData("meetings/summary-types")]
    public void A_linked_summary_types_folder_is_never_emptied(string linked)
    {
        using var scratch = LinkFree();
        var team = Directory.CreateDirectory(Path.Combine(scratch.Root.FullName, "team")).FullName;
        var types = linked == "meetings" ? Directory.CreateDirectory(Path.Combine(team, "summary-types")).FullName : team;
        File.WriteAllText(Path.Combine(types, "weekly.md"), "keep");
        LinkFolder(Path.Combine(scratch.Paths.ConfigDir, linked), team);
        RemovalPlan.Build(scratch.Paths, new AppSettings(), RemovalScope.Everything).Execute();
        Assert.Equal("keep", File.ReadAllText(Path.Combine(types, "weekly.md")));
    }

    [Fact]
    public Task A_linked_index_is_removed_without_touching_the_file_it_points_to() => UiSession.Run(() =>
    {
        // Lens, 25/12/2026: the zero-fill opened the link and blanked the user's own file.
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        var folder = DefaultFolder(scratch.Paths);
        SaveMeeting(folder, platform.FakeCredentials);
        var site = Path.Combine(scratch.Root.FullName, "site.json");
        File.WriteAllText(site, "keep");
        File.Delete(Path.Combine(folder, "index.json"));
        try { File.CreateSymbolicLink(Path.Combine(folder, "index.json"), site); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Assert.Skip("This account may not make symbolic links."); }
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        Assert.Equal("keep", File.ReadAllText(site));
        Assert.False(Directory.Exists(folder));
    });

    [Fact]
    public Task In_a_chosen_folder_only_the_stores_own_half_written_index_goes() => UiSession.Run(() =>
    {
        using var scratch = new Scratch();
        var chosen = Path.Combine(scratch.Root.FullName, "chosen");
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(chosen));
        var (shell, platform, dialogs) = scratch.Shell();
        SaveMeeting(chosen, platform.FakeCredentials);
        var own = Path.Combine(chosen, $"index.json.{Guid.NewGuid():N}.tmp"); // the name AtomicFile gives it
        File.WriteAllText(own, "[]");
        var theirs = Path.Combine(chosen, "index.json.old.tmp");
        File.WriteAllText(theirs, "keep");
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        Assert.False(File.Exists(own));
        Assert.Equal("keep", File.ReadAllText(theirs));
    });

    [Fact]
    public Task A_chosen_folder_that_refuses_access_is_said() => UiSession.Run(() =>
    {
        if (OperatingSystem.IsWindows()) { Assert.Skip("The folder is locked with Unix permissions."); return; }
        using var scratch = new Scratch();
        var chosen = Directory.CreateDirectory(Path.Combine(scratch.Root.FullName, "locked")).FullName;
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(chosen));
        var (shell, _, dialogs) = scratch.Shell();
        File.SetUnixFileMode(chosen, UnixFileMode.None);
        try
        {
            dialogs.Answers.Enqueue(1); // Cancel
            Assert.False(shell.RemoveEverything());
        }
        finally { File.SetUnixFileMode(chosen, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
        Assert.Contains("cannot be opened", dialogs.Asked[0].Text);
    });

    [Fact]
    public Task A_meetings_key_that_cannot_be_read_stops_the_removal_while_a_folder_is_chosen() => UiSession.Run(() =>
    {
        // Which meetings there are this account's cannot be told, and deleting the key would lock them for good.
        using var scratch = new Scratch();
        var chosen = Path.Combine(scratch.Root.FullName, "chosen");
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(chosen));
        var (shell, platform, dialogs) = scratch.Shell();
        SaveMeeting(chosen, platform.FakeCredentials);
        platform.FakeCredentials.ReadFails = new CredentialStoreException("CredRead failed: refused (5).");
        AnswerYesTwice(dialogs);
        Assert.False(shell.RemoveEverything());
        Assert.Empty(dialogs.Asked);
        Assert.Contains("nothing was deleted", Assert.Single(dialogs.Told));
        Assert.Single(platform.FakeCredentials.Entries);
        Assert.True(File.Exists(scratch.Paths.SettingsFile));
    });

    [Fact]
    public Task A_meetings_key_that_cannot_be_read_stops_the_removal_while_Dictums_own_folder_is_a_link() => UiSession.Run(() =>
    {
        // Fourth lens, 25/12/2026: a default folder moved elsewhere behind a link needs the key too; the removal went on and locked its meetings.
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        var moved = Directory.CreateDirectory(Path.Combine(scratch.Root.FullName, "moved")).FullName;
        LinkFolder(DefaultFolder(scratch.Paths), moved);
        var mine = SaveMeeting(moved, platform.FakeCredentials);
        platform.FakeCredentials.ReadFails = new CredentialStoreException("CredRead failed: refused (5).");
        AnswerYesTwice(dialogs);
        Assert.False(shell.RemoveEverything());
        Assert.Empty(dialogs.Asked);
        Assert.Equal(MeetingsText.APPROVED_RemovalKeyUnreadable, Assert.Single(dialogs.Told));
        Assert.Single(platform.FakeCredentials.Entries);
        Assert.True(Directory.Exists(Path.Combine(moved, mine.Value)));
    });

    [Fact]
    public Task A_meetings_key_that_cannot_be_read_does_not_stop_the_removal_when_the_chosen_folder_is_Dictums_own() => UiSession.Run(() =>
    {
        // Fifth lens, 25/12/2026: going back to Dictum's own folder writes its path in settings, and the removal was then refused.
        using var scratch = new Scratch();
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(DefaultFolder(scratch.Paths)));
        var (shell, platform, dialogs) = scratch.Shell();
        var mine = SaveMeeting(DefaultFolder(scratch.Paths), platform.FakeCredentials);
        platform.FakeCredentials.ReadFails = new CredentialStoreException("CredRead failed: refused (5).");
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        Assert.NotEmpty(dialogs.Asked);
        Assert.False(Directory.Exists(Path.Combine(DefaultFolder(scratch.Paths), mine.Value)));
    });

    [Fact]
    public Task A_settings_file_that_cannot_be_read_stops_the_removal() => UiSession.Run(() =>
    {
        // It may name a meetings folder, whose meetings would be locked for good without a word.
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        SaveMeeting(DefaultFolder(scratch.Paths), platform.FakeCredentials);
        File.WriteAllText(scratch.Paths.SettingsFile, "{ not json");
        AnswerYesTwice(dialogs);
        Assert.False(shell.RemoveEverything());
        Assert.Empty(dialogs.Asked);
        Assert.Contains("nothing was deleted", Assert.Single(dialogs.Told));
        Assert.Single(platform.FakeCredentials.Entries);
    });

    [Fact]
    public Task A_meeting_saved_while_the_warnings_are_open_stops_the_removal() => UiSession.Run(() =>
    {
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        SaveMeeting(DefaultFolder(scratch.Paths), platform.FakeCredentials);
        AnswerYesTwice(dialogs);
        dialogs.OnConfirm = () => SaveMeeting(DefaultFolder(scratch.Paths), platform.FakeCredentials);
        Assert.False(shell.RemoveEverything());
        Assert.Contains("nothing was deleted", Assert.Single(dialogs.Told));
        Assert.Equal(2, Directory.GetDirectories(DefaultFolder(scratch.Paths)).Length);
        Assert.Single(platform.FakeCredentials.Entries);

        dialogs.OnConfirm = null; // asked again, the new list has both
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        Assert.False(Directory.Exists(scratch.Paths.LocalDir));
    });

    [Fact]
    public Task A_drive_taken_away_while_the_warnings_are_open_stops_the_removal() => UiSession.Run(() =>
    {
        // Its meetings were listed to be deleted; going on would skip them without a word and delete the only key to them.
        using var scratch = new Scratch();
        var chosen = Path.Combine(scratch.Root.FullName, "drive");
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(chosen));
        var (shell, platform, dialogs) = scratch.Shell();
        SaveMeeting(chosen, platform.FakeCredentials);
        AnswerYesTwice(dialogs);
        dialogs.OnConfirm = () => Directory.Move(chosen, chosen + "-unplugged");
        Assert.False(shell.RemoveEverything());
        Assert.Contains("nothing was deleted", Assert.Single(dialogs.Told));
        Assert.Single(platform.FakeCredentials.Entries);
        Assert.True(File.Exists(scratch.Paths.SettingsFile));
    });

    [Fact]
    public Task A_meeting_folder_that_cannot_be_emptied_is_reported() => UiSession.Run(() =>
    {
        if (OperatingSystem.IsWindows()) { Assert.Skip("The folder is locked with Unix permissions."); return; }
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        var folder = Path.Combine(DefaultFolder(scratch.Paths), SaveMeeting(DefaultFolder(scratch.Paths), platform.FakeCredentials).Value);
        var locked = Directory.CreateDirectory(Path.Combine(folder, "inner")).FullName;
        File.WriteAllText(Path.Combine(locked, "file"), "x");
        File.SetUnixFileMode(locked, UnixFileMode.None);
        try
        {
            AnswerYesTwice(dialogs);
            Assert.True(shell.RemoveEverything());
        }
        finally { File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
        Assert.Contains(folder + ":", Assert.Single(dialogs.Told));
    });

    [Fact]
    public Task Links_and_interrupted_imports_are_not_called_deleted_meetings() => UiSession.Run(() =>
    {
        using var scratch = new Scratch();
        var chosen = Path.Combine(scratch.Root.FullName, "chosen");
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(chosen));
        var (shell, platform, dialogs) = scratch.Shell();
        SaveMeeting(chosen, platform.FakeCredentials);
        Directory.CreateDirectory(Path.Combine(chosen, ".import-" + MeetingId.New().Value)); // cut short before it had any metadata
        var elsewhere = Path.Combine(scratch.Root.FullName, "elsewhere");
        var target = SaveMeeting(elsewhere, platform.FakeCredentials);
        LinkFolder(Path.Combine(DefaultFolder(scratch.Paths), target.Value), Path.Combine(elsewhere, target.Value));
        dialogs.Answers.Enqueue(1); // Cancel
        Assert.False(shell.RemoveEverything());
        Assert.Contains("1 saved meeting in " + chosen, dialogs.Asked[0].Text);
        Assert.Contains("1 other item in " + chosen, dialogs.Asked[0].Text);
        Assert.DoesNotContain("1 saved meeting in " + DefaultFolder(scratch.Paths), dialogs.Asked[0].Text);
    });

    // Second lens, 25/12/2026: this account's own meetings could be left behind, locked for good, without a word. The tests below pin that.

    [Fact]
    public Task A_meeting_that_cannot_be_read_now_is_not_called_someone_elses() => UiSession.Run(() =>
    {
        if (OperatingSystem.IsWindows()) { Assert.Skip("The file is locked with Unix permissions."); return; }
        using var scratch = new Scratch();
        var chosen = Path.Combine(scratch.Root.FullName, "chosen");
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(chosen));
        var (shell, platform, dialogs) = scratch.Shell();
        var id = SaveMeeting(chosen, platform.FakeCredentials);
        File.SetUnixFileMode(Path.Combine(chosen, id.Value, "meta.json"), UnixFileMode.None); // as a sync program holding it, or a file kept online
        dialogs.Answers.Enqueue(1); // Cancel
        Assert.False(shell.RemoveEverything());
        Assert.Contains($"1 meeting in {chosen} cannot be read just now", dialogs.Asked[0].Text);
        Assert.DoesNotContain("1 other item", dialogs.Asked[0].Text);
    });

    [Fact]
    public Task A_meetings_folder_linked_to_a_missing_drive_is_said() => UiSession.Run(() =>
    {
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, _, dialogs) = scratch.Shell();
        LinkFolder(DefaultFolder(scratch.Paths), Path.Combine(scratch.Root.FullName, "unplugged"));
        dialogs.Answers.Enqueue(1); // Cancel
        Assert.False(shell.RemoveEverything());
        Assert.Contains($"The meetings folder {DefaultFolder(scratch.Paths)} cannot be opened", dialogs.Asked[0].Text);
    });

    [Fact]
    public Task The_meetings_key_goes_only_after_the_meetings() => UiSession.Run(() =>
    {
        // Stopped half way (a slow drive, a forced quit), a second try must still know which meetings are this account's.
        using var scratch = new Scratch();
        var chosen = Path.Combine(scratch.Root.FullName, "chosen");
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(chosen));
        var (shell, platform, dialogs) = scratch.Shell();
        var id = SaveMeeting(chosen, platform.FakeCredentials);
        var stillThere = new List<bool>();
        platform.FakeCredentials.OnDelete = () => stillThere.Add(Directory.Exists(Path.Combine(chosen, id.Value)));
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        Assert.NotEmpty(stillThere);
        Assert.DoesNotContain(true, stillThere);
    });

    [Fact]
    public void Meetings_go_before_the_settings_that_say_where_they_are_and_each_ones_metadata_last()
    {
        using var scratch = new Scratch();
        var chosen = Path.Combine(scratch.Root.FullName, "m"); // a short path: the order was by length alone
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(chosen));
        var credentials = new FakeCredentialStore();
        var id = SaveMeeting(chosen, credentials);
        var files = RemovalPlan.Build(scratch.Paths, new AppSettings(), RemovalScope.Everything, meetings: new(chosen, MeetingRemoval.ExistingKey(credentials)))
            .Items.Where(i => !i.IsFolder).Select(i => i.Path).ToList();
        Assert.True(files.IndexOf(scratch.Paths.SettingsFile) > files.IndexOf(Path.Combine(chosen, "index.json")));
        var meeting = files.Where(f => f.StartsWith(Path.Combine(chosen, id.Value), StringComparison.Ordinal)).ToList();
        Assert.Equal("meta.json", Path.GetFileName(meeting[^1])); // it holds the key wrap: without it, a second try would leave the rest
    }

    [Fact]
    public Task What_happens_to_meetings_is_said_before_the_long_list_of_files() => UiSession.Run(() =>
    {
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        SaveMeeting(DefaultFolder(scratch.Paths), platform.FakeCredentials);
        dialogs.Answers.Enqueue(1); // Cancel
        Assert.False(shell.RemoveEverything());
        var text = dialogs.Asked[0].Text;
        Assert.InRange(text.IndexOf("1 saved meeting in", StringComparison.Ordinal), 0, text.IndexOf('•'));
        Assert.InRange(text.IndexOf("can never be opened again", StringComparison.Ordinal), 0, text.IndexOf('•'));
    });

    [Fact]
    public void A_folder_that_goes_away_before_its_meetings_are_deleted_is_reported()
    {
        using var scratch = new Scratch();
        var chosen = Path.Combine(scratch.Root.FullName, "chosen");
        var credentials = new FakeCredentialStore();
        SaveMeeting(chosen, credentials);
        var plan = RemovalPlan.Build(scratch.Paths, new AppSettings(), RemovalScope.Everything, meetings: new(chosen, MeetingRemoval.ExistingKey(credentials)));
        Directory.Move(chosen, chosen + "-unplugged");
        Assert.StartsWith(chosen + ": ", Assert.Single(plan.Execute().Failures));
    }

    [Fact]
    public Task Read_only_meeting_files_go_too() => UiSession.Run(() =>
    {
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, platform, dialogs) = scratch.Shell();
        var folder = DefaultFolder(scratch.Paths);
        SaveMeeting(folder, platform.FakeCredentials);
        foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.ReadOnly);
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        Assert.Empty(dialogs.Told);
        Assert.False(Directory.Exists(folder));
    });

    [Fact]
    public void An_empty_folder_behind_a_link_stays()
    {
        using var scratch = LinkFree();
        var types = Directory.CreateDirectory(Path.Combine(scratch.Root.FullName, "team", "summary-types")).FullName;
        LinkFolder(Path.Combine(scratch.Paths.ConfigDir, "meetings"), Path.GetDirectoryName(types)!);
        RemovalPlan.Build(scratch.Paths, new AppSettings(), RemovalScope.Everything).Execute();
        Assert.True(Directory.Exists(types));
    }

    [Fact]
    public void The_users_versions_of_the_built_in_summary_types_go_too()
    {
        using var scratch = LinkFree();
        var folder = Directory.CreateDirectory(Path.Combine(scratch.Paths.ConfigDir, "meeting-templates")).FullName;
        File.WriteAllText(Path.Combine(folder, "general.md"), "# Mine");
        Assert.Equal("# Mine", SummaryTemplates.Get("general", scratch.Paths.ConfigDir).Markdown); // Dictum does read it
        RemovalPlan.Build(scratch.Paths, new AppSettings(), RemovalScope.Everything).Execute();
        Assert.False(Directory.Exists(scratch.Paths.ConfigDir));
    }

    [Fact]
    public void Only_the_built_in_names_in_the_users_own_templates_folder_go()
    {
        using var scratch = LinkFree();
        var folder = Directory.CreateDirectory(Path.Combine(scratch.Paths.ConfigDir, "meeting-templates")).FullName;
        File.WriteAllText(Path.Combine(folder, "notes.md"), "keep"); // Dictum never reads it
        var team = Directory.CreateDirectory(Path.Combine(scratch.Root.FullName, "team")).FullName;
        RemovalPlan.Build(scratch.Paths, new AppSettings(), RemovalScope.Everything).Execute();
        Assert.Equal("keep", File.ReadAllText(Path.Combine(folder, "notes.md")));

        Directory.Delete(folder, true);
        File.WriteAllText(Path.Combine(team, "general.md"), "keep");
        LinkFolder(folder, team); // nor does it read a template through a link
        RemovalPlan.Build(scratch.Paths, new AppSettings(), RemovalScope.Everything).Execute();
        Assert.Equal("keep", File.ReadAllText(Path.Combine(team, "general.md")));
    }

    [Fact]
    public Task A_link_in_a_chosen_folder_stays_even_to_this_accounts_own_meeting() => UiSession.Run(() =>
    {
        using var scratch = new Scratch();
        var chosen = Directory.CreateDirectory(Path.Combine(scratch.Root.FullName, "chosen")).FullName;
        File.WriteAllText(scratch.Paths.SettingsFile, SettingsWith(chosen));
        var (shell, platform, dialogs) = scratch.Shell();
        var elsewhere = Path.Combine(scratch.Root.FullName, "elsewhere");
        var id = SaveMeeting(elsewhere, platform.FakeCredentials);
        LinkFolder(Path.Combine(chosen, id.Value), Path.Combine(elsewhere, id.Value));
        AnswerYesTwice(dialogs);
        Assert.True(shell.RemoveEverything());
        Assert.True(File.Exists(Path.Combine(chosen, id.Value, "meta.json"))); // through the link: link and meeting both stay
    });

    [Fact]
    public Task The_unreadable_settings_message_says_what_deleting_the_file_would_cost() => UiSession.Run(() =>
    {
        using var scratch = new Scratch("""{ "hotkey": "F24" }""");
        var (shell, _, dialogs) = scratch.Shell();
        File.WriteAllText(scratch.Paths.SettingsFile, "{ not json");
        Assert.False(shell.RemoveEverything());
        Assert.DoesNotContain("Correct or delete", Assert.Single(dialogs.Told));
        Assert.Contains("Removing Dictum then leaves those meetings there", dialogs.Told[0]); // deleting the file alone locks nothing
    });

    [Fact]
    public void A_linked_file_goes_as_a_link_and_the_file_it_points_to_keeps_its_permissions()
    {
        // Third lens, 25/12/2026: clearing read-only followed the link and made the user's own file writable.
        using var scratch = LinkFree();
        var folder = DefaultFolder(scratch.Paths);
        SaveMeeting(folder, new FakeCredentialStore());
        File.Delete(Path.Combine(folder, "index.json"));
        string[] links = [Path.Combine(folder, "index.json"), Path.Combine(scratch.Paths.ConfigDir, "meetings", "summary-types", "weekly.md"),
            Path.Combine(scratch.Paths.ConfigDir, "meeting-templates", "general.md")];
        var targets = new List<string>();
        foreach (var link in links)
        {
            var target = Path.Combine(scratch.Root.FullName, "own-" + Path.GetFileName(link));
            File.WriteAllText(target, "keep");
            new FileInfo(target).IsReadOnly = true;
            Directory.CreateDirectory(Path.GetDirectoryName(link)!);
            try { File.CreateSymbolicLink(link, target); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Assert.Skip("This account may not make symbolic links."); }
            targets.Add(target);
        }
        Assert.Empty(RemovalPlan.Build(scratch.Paths, new AppSettings(), RemovalScope.Everything).Execute().Failures);
        foreach (var target in targets)
        {
            Assert.True(new FileInfo(target).IsReadOnly, target);
            Assert.Equal("keep", File.ReadAllText(target));
            new FileInfo(target).IsReadOnly = false;
        }
        Assert.All(links, link => Assert.Null(new FileInfo(link).LinkTarget)); // each link itself is gone
    }

    [Fact]
    public void A_file_swapped_for_a_link_after_the_list_was_made_leaves_the_file_it_points_to_read_only()
    {
        // Fourth lens, 25/12/2026: the list said an ordinary file, so clearing read-only followed the link put there since.
        using var scratch = LinkFree();
        var folder = DefaultFolder(scratch.Paths);
        SaveMeeting(folder, new FakeCredentialStore());
        var index = Path.Combine(folder, "index.json");
        var plan = RemovalPlan.Build(scratch.Paths, new AppSettings(), RemovalScope.Everything);
        var target = Path.Combine(scratch.Root.FullName, "own.json");
        File.WriteAllText(target, "keep");
        new FileInfo(target).IsReadOnly = true;
        File.Delete(index);
        try { File.CreateSymbolicLink(index, target); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Assert.Skip("This account may not make symbolic links."); }
        plan.Execute();
        Assert.True(new FileInfo(target).IsReadOnly);
        Assert.Equal("keep", File.ReadAllText(target));
        Assert.Null(new FileInfo(index).LinkTarget);
        new FileInfo(target).IsReadOnly = false;
    }

    [Fact]
    public void A_meeting_folder_swapped_for_a_link_after_the_list_was_made_is_not_followed()
    {
        // Fifth lens, 25/12/2026: the files listed inside it were then deleted from the folder the link led to.
        using var scratch = LinkFree();
        var folder = DefaultFolder(scratch.Paths);
        var meeting = Path.Combine(folder, SaveMeeting(folder, new FakeCredentialStore()).Value);
        var plan = RemovalPlan.Build(scratch.Paths, new AppSettings(), RemovalScope.Everything);
        var other = Directory.CreateDirectory(Path.Combine(scratch.Root.FullName, "other")).FullName;
        var target = Path.Combine(other, "meta.json");
        File.WriteAllText(target, "keep");
        Directory.Delete(meeting, recursive: true);
        LinkFolder(meeting, other);
        var result = plan.Execute();
        Assert.Equal("keep", File.ReadAllText(target));
        Assert.Contains(result.Failures, f => f.StartsWith(meeting + ":", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("meetings", true)]
    [InlineData("meetings/inner", true)]
    [InlineData("plain/inner", false)]
    [InlineData("plain/missing", false)]
    [InlineData("", false)]
    public void Only_a_link_below_the_root_leads_elsewhere(string below, bool elsewhere)
    {
        using var scratch = new Scratch();
        var real = Directory.CreateDirectory(Path.Combine(scratch.Root.FullName, "real")).FullName;
        var root = Path.Combine(scratch.Root.FullName, "root");
        LinkFolder(root, real); // a link at the root itself, or above it, is where Dictum's folder is
        Directory.CreateDirectory(Path.Combine(real, "plain", "inner"));
        LinkFolder(Path.Combine(root, "meetings"), Directory.CreateDirectory(Path.Combine(scratch.Root.FullName, "away", "inner")).Parent!.FullName);
        Assert.Equal(elsewhere, PathRegistry.LeadsElsewhere(Path.Combine(root, below), root));
        Assert.Equal(elsewhere, PathRegistry.LeadsElsewhere(Path.Combine(root, below) + Path.DirectorySeparatorChar, root));
    }

    [Fact]
    public void A_link_below_a_root_on_a_network_share_leads_elsewhere()
    {
        // Fifth lens, 25/12/2026: links on a share were not looked for, so everyone's meetings behind one counted as Dictum's own.
        if (!OperatingSystem.IsWindows()) Assert.Skip("Windows shares only.");
        using var scratch = new Scratch();
        var local = scratch.Root.FullName;
        LinkFolder(Path.Combine(local, "root", "meetings"), Directory.CreateDirectory(Path.Combine(local, "away")).FullName);
        var root = $@"\\localhost\{local[0]}$\{local[3..]}\root";
        if (!Directory.Exists(root)) Assert.Skip("This account cannot open the drive's administrative share.");
        Assert.True(PathRegistry.LeadsElsewhere(Path.Combine(root, "meetings"), root));
        Assert.False(PathRegistry.LeadsElsewhere(Path.Combine(root, "missing"), root));
    }

    [Fact]
    public void A_chosen_folder_inside_Dictums_own_that_goes_away_is_reported()
    {
        using var scratch = LinkFree();
        var credentials = new FakeCredentialStore();
        SaveMeeting(DefaultFolder(scratch.Paths), credentials);
        var drive = Path.Combine(scratch.Root.FullName, "drive");
        SaveMeeting(drive, credentials);
        var chosen = Path.Combine(DefaultFolder(scratch.Paths), "work");
        LinkFolder(chosen, drive);
        var plan = RemovalPlan.Build(scratch.Paths, new AppSettings(), RemovalScope.Everything, meetings: new(chosen, MeetingRemoval.ExistingKey(credentials)));
        Directory.Move(drive, drive + "-unplugged");
        Assert.StartsWith(chosen + ": ", Assert.Single(plan.Execute().Failures));
    }

    /// <summary>The words about meetings in "Remove Dictum completely", APPROVED by the owner 25/12/2026 14:21 AEDT: do not reword (docs/DECISIONS.md).</summary>
    [Fact]
    public void The_approved_removal_words_are_pinned()
    {
        Assert.Equal("This deletes 3 saved meetings in F (1 GB), with their audio, video, transcripts and summaries.", MeetingsText.APPROVED_RemovalIncludes(3, "F", "1 GB"));
        Assert.Equal("2 other items in F will be left there: Dictum cannot confirm they are your meetings.", MeetingsText.APPROVED_RemovalLeaves(2, "F"));
        Assert.Equal("2 meetings in F cannot be read just now, so they will be left there. If they are yours, choose Cancel, make sure that folder has finished syncing, then try again.", MeetingsText.APPROVED_RemovalUnreadable(2, "F"));
        Assert.Equal("The meetings folder F cannot be opened now, so nothing in it is deleted. To delete the meetings in it too, choose Cancel and connect that folder first.", MeetingsText.APPROVED_RemovalUnreachable("F"));
        Assert.Equal("Dictum's key for your meetings is deleted too. Any of your meetings that are not deleted here, in any folder, can never be opened again.", MeetingsText.APPROVED_RemovalKey);
        Assert.Equal("Dictum is working on a meeting. Stop the recording or wait for it to finish, then choose Remove Dictum completely again.", MeetingsText.APPROVED_RemovalBusy);
        Assert.Equal("Dictum cannot read its key for your meetings just now, so it cannot tell which meetings are yours, and nothing was deleted. Try again in a moment.", MeetingsText.APPROVED_RemovalKeyUnreadable);
        Assert.Equal("Dictum cannot read settings.json, so it cannot tell where your meetings are saved, and nothing was deleted. Correct that file, then try again. If you delete it instead, Dictum will not know about a meetings folder you chose. Removing Dictum then leaves those meetings there, and they can never be opened again.", MeetingsText.APPROVED_RemovalSettingsUnreadable);
        Assert.Equal("Your meetings or summary types changed, or their folder was disconnected, while you were deciding, so nothing was deleted. Choose Remove Dictum completely again to see the new list.", MeetingsText.APPROVED_RemovalChanged);
        Assert.Equal("some of this meeting could not be deleted", RemovalPlan.FolderNotEmpty);
        Assert.Equal("this folder was disconnected before all its meetings were deleted; those left can no longer be opened", RemovalPlan.FolderGone);
        Assert.Equal("the meetings entries stored in S", MeetingsText.APPROVED_RemovalEntries("S"));

        var policy = File.ReadAllText(Path.Combine(FixBatchDownloadTests.RepoRoot(), "site", "privacy.html"));
        Assert.Contains("<li><code>meetings</code> and <code>meeting-templates</code>: the summary types you made or changed, if any.</li>", policy, StringComparison.Ordinal);
        Assert.Contains("<li><code>meetings</code>: your saved meetings and a list of them, unless you chose another folder. Meeting content is encrypted. Titles, dates, lengths, markers and your agreement note are not.</li>", policy, StringComparison.Ordinal);
        Assert.Contains("In a meetings folder you chose, it deletes only the meetings Dictum can open. It also deletes the key to your meetings, so any that are left, in any folder, can never be opened again.", policy, StringComparison.Ordinal);
        Assert.Contains("and any models or meetings folder you chose yourself.", policy, StringComparison.Ordinal);

        // APPROVED by the owner 25/12/2026 14:46 AEDT.
        var help = File.ReadAllText(Path.Combine(FixBatchDownloadTests.RepoRoot(), "site", "help.html"));
        Assert.Contains("uninstalling from Windows Settings &gt; Apps asks whether to delete your saved meetings, models, settings and recordings too.", help, StringComparison.Ordinal);
        Assert.Contains("A model or meetings folder you chose yourself stays after either kind of uninstall, from the Microsoft Store or the direct download.", help, StringComparison.Ordinal);
    }
}
