using Avalonia.Controls;
using Avalonia.Threading;
using Dictum.Core;
using Dictum.Platform;
using Dictum.UI.Shell;
using Dictum.UI.Views.Meetings;
using Dictum.UI.Views.Settings;

namespace Dictum.Tests;

public sealed partial class MeetingsWorkflowUiTests
{
    /// <summary>The page shows the drive warning in its platform's words: the approved Windows text, or the Mac's PROPOSED last sentence.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Drive_warning_uses_the_platforms_words(bool mac) => UiSession.Run(() =>
    {
        using var fixture = new Fixture();
        var words = mac ? PlatformWords.Mac : PlatformWords.Windows;
        using var shell = new AppShell(new FakePlatform(fixture.Paths) { Words = words }, fixture.Paths, NullLog.Instance, new SecretRedactor(),
            new ShellOptions(), gpuMachine: () => false);
        var page = new MeetingsPage(shell, fixture.Host with { DriveEncrypted = _ => Task.FromResult<bool?>(null) });
        var window = new Window { Content = page, Width = 850, Height = 900 }; window.Show(); page.Refresh(); Dispatcher.UIThread.RunJobs();
        var shown = Texts(page);
        Assert.Contains(MeetingsText.DriveWarning(words), shown);
        Assert.Equal(!mac, shown.Contains(MeetingsText.APPROVED_DriveWarning, StringComparison.Ordinal));
        window.Close();
    });
}
