using Avalonia.Controls;
using Avalonia.LogicalTree;
using Dictum.Help;
using Dictum.Meetings;
using Dictum.Settings;
using Dictum.UI.Shell;
using Dictum.UI.Views;
using Dictum.UI.Views.Meetings;
using Dictum.UI.Views.Settings;

namespace Dictum.Tests;

/// <summary>
/// Mac 1.6.0 dictation-only (owner's decision 09/11/2026 00:24 AEDT): where the platform has no credential store the Meetings
/// key cannot exist, so Meetings and Learn my voice are hidden (AppShell.MeetingsAvailable). Windows, where the store is there,
/// keeps every one of them.
/// </summary>
public sealed class MeetingsHiddenWithoutCredentialStoreTests
{
    private static (AppShell Shell, Scratch Scratch) Make(bool storeAvailable, bool meetingsEnabled = false, bool platformReady = true)
    {
        var scratch = new Scratch();
        if (meetingsEnabled)
            Assert.True(SettingsFile.SetValue(scratch.Paths.SettingsFile, "meetings", SettingsFile.MeetingsJson(new MeetingsSettings { Enabled = true })));
        var (shell, platform, _) = scratch.Shell();
        platform.FakeCredentials.Available = storeAvailable;
        platform.MeetingsReady = platformReady;
        return (shell, scratch);
    }

    [Fact]
    public Task Settings_navigation_has_no_Meetings_entry_without_a_store_and_keeps_its_place_with_one() => UiSession.Run(() =>
    {
        var (without, s1) = Make(storeAvailable: false);
        var (with, s2) = Make(storeAvailable: true);
        using (s1) using (s2) using (without) using (with)
        {
            Assert.DoesNotContain(MeetingsText.PROPOSED_Meetings, new SettingsWindow(without).PageNames);
            var names = new SettingsWindow(with).PageNames;
            Assert.Equal(["General", "Mode", "Models", "Storage", "Microphone", "Clean-up", MeetingsText.PROPOSED_Meetings, "Privacy", "About",
                Dictum.Core.HowItWorksText.PageTitle, HelpText.PageTitle], names);
        }
    });

    [Fact]
    public Task ShowPage_by_name_never_builds_the_Meetings_page_without_a_store() => UiSession.Run(() =>
    {
        var (without, s1) = Make(storeAvailable: false);
        var (with, s2) = Make(storeAvailable: true);
        using (s1) using (s2) using (without) using (with)
        {
            var hidden = new SettingsWindow(without);
            hidden.ShowPage(MeetingsText.PROPOSED_Meetings);
            Assert.Empty(hidden.GetLogicalDescendants().OfType<MeetingsPage>());
            var shown = new SettingsWindow(with);
            shown.ShowPage(MeetingsText.PROPOSED_Meetings);
            Assert.Single(shown.GetLogicalDescendants().OfType<MeetingsPage>());
        }
    });

    [Fact]
    public Task Learn_my_voice_card_is_hidden_without_a_store_and_shown_with_one() => UiSession.Run(() =>
    {
        var (without, s1) = Make(storeAvailable: false);
        var (with, s2) = Make(storeAvailable: true);
        using (s1) using (s2) using (without) using (with)
        {
            var hidden = new VoiceCard(without, _ => true); hidden.Refresh();
            Assert.False(hidden.IsVisible);
            var shown = new VoiceCard(with, _ => true); shown.Refresh();
            Assert.True(shown.IsVisible);
        }
    });

    [Fact]
    public Task Flyout_shows_neither_Meetings_entry_without_a_store_even_when_meetings_are_enabled() => UiSession.Run(() =>
    {
        var (without, s1) = Make(storeAvailable: false, meetingsEnabled: true);
        var (with, s2) = Make(storeAvailable: true, meetingsEnabled: true);
        using (s1) using (s2) using (without) using (with)
        {
            var hidden = new FlyoutWindow(without);
            Assert.False(Assert.Single(hidden.GetLogicalDescendants().OfType<MeetingsEntries>()).IsVisible);
            var shown = new FlyoutWindow(with);
            Assert.True(Assert.Single(shown.GetLogicalDescendants().OfType<MeetingsEntries>()).IsVisible);
        }
    });

    [Fact]
    public Task OpenMeetings_opens_no_window_without_a_store() => UiSession.Run(() =>
    {
        var (without, s1) = Make(storeAvailable: false, meetingsEnabled: true);
        using (s1) using (without)
        {
            without.OpenMeetings();
            without.OpenMeetings(start: true);
            Assert.False(without.MeetingsWindowOpen);
        }
    });

    // The Mac hold (owner, 09/12/2026): a store is there (a signed Mac build has the Keychain) but the platform is not ready
    // for Meetings (IPlatform.MeetingsReady false), so every surface stays hidden exactly as without a store.

    [Fact]
    public Task Meetings_are_unavailable_with_a_store_while_the_platform_holds_them_and_available_once_ready() => UiSession.Run(() =>
    {
        var (held, s1) = Make(storeAvailable: true, platformReady: false);
        var (ready, s2) = Make(storeAvailable: true, platformReady: true);
        using (s1) using (s2) using (held) using (ready)
        {
            Assert.True(held.Vault.Available);
            Assert.False(held.MeetingsAvailable);
            Assert.True(ready.MeetingsAvailable);
        }
    });

    [Fact]
    public Task Settings_navigation_has_no_Meetings_entry_while_the_platform_holds_them() => UiSession.Run(() =>
    {
        var (held, s1) = Make(storeAvailable: true, platformReady: false);
        using (s1) using (held)
        {
            var window = new SettingsWindow(held);
            Assert.DoesNotContain(MeetingsText.PROPOSED_Meetings, window.PageNames);
            window.ShowPage(MeetingsText.PROPOSED_Meetings);
            Assert.Empty(window.GetLogicalDescendants().OfType<MeetingsPage>());
        }
    });

    [Fact]
    public Task Learn_my_voice_and_both_flyout_entries_are_hidden_while_the_platform_holds_them() => UiSession.Run(() =>
    {
        var (held, s1) = Make(storeAvailable: true, meetingsEnabled: true, platformReady: false);
        using (s1) using (held)
        {
            var card = new VoiceCard(held, _ => true); card.Refresh();
            Assert.False(card.IsVisible);
            Assert.False(Assert.Single(new FlyoutWindow(held).GetLogicalDescendants().OfType<MeetingsEntries>()).IsVisible);
        }
    });

    [Fact]
    public Task OpenMeetings_opens_no_window_while_the_platform_holds_them() => UiSession.Run(() =>
    {
        var (held, s1) = Make(storeAvailable: true, meetingsEnabled: true, platformReady: false);
        using (s1) using (held)
        {
            held.OpenMeetings();
            held.OpenMeetings(start: true);
            Assert.False(held.MeetingsWindowOpen);
        }
    });
}
