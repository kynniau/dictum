using Dictum.Core;
using Dictum.Settings;
using Dictum.UI.Shell;
using static Dictum.UI.Views.Meetings.MeetingsText;

namespace Dictum.Tests;

public sealed partial class MeetingsWorkflowUiTests
{
    /// <summary>A recording's files are open, so nothing is asked or deleted until it is stopped; an idle Meetings window just closes.</summary>
    [Fact]
    public Task Remove_Dictum_completely_waits_for_a_recording_and_closes_an_idle_window() => UiSession.RunAsync(async () =>
    {
        using var fixture = new Fixture();
        var dialogs = new ScriptedDialogs { ConfirmWord = true };
        using var shell = new AppShell(new FakePlatform(fixture.Paths), fixture.Paths, NullLog.Instance, new SecretRedactor(), new ShellOptions(), dialogs, gpuMachine: () => false);
        File.WriteAllText(fixture.Paths.EnvFile, "LLM_API_KEY=x\n"); // stands for everything the removal deletes
        var window = shell.CreateMeetingsWindow(fixture.Host);
        window.Show(); window.BeginAgreement(); Click(window, APPROVED_Start);
        dialogs.Answers.Enqueue(0);
        Assert.False(shell.RemoveEverything());
        Assert.Empty(dialogs.Asked);
        Assert.Equal(APPROVED_RemovalBusy, Assert.Single(dialogs.Told));
        Assert.True(window.IsVisible);
        Click(window, PROPOSED_Stop);
        await Until(() => !window.Busy);
        // The window stays usable while the questions are open: a recording begun there stops the removal too.
        dialogs.Told.Clear();
        dialogs.OnConfirm = () => { window.BeginAgreement(); Click(window, APPROVED_Start); };
        Assert.False(shell.RemoveEverything());
        Assert.Equal(APPROVED_RemovalBusy, Assert.Single(dialogs.Told));
        Assert.True(File.Exists(fixture.Paths.EnvFile));
        dialogs.OnConfirm = null;
        Click(window, PROPOSED_Stop);
        await Until(() => !window.Busy);
        dialogs.Answers.Enqueue(0);
        Assert.True(shell.RemoveEverything());
        Assert.False(window.IsVisible);
        Assert.False(File.Exists(fixture.Paths.EnvFile));
        return true;
    });
}
