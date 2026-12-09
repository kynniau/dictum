using System.Text.RegularExpressions;

namespace Dictum.Tests;

/// <summary>The privacy policy's Dictum Recorder section (APPROVED by the owner 09/12/2026, "Approve as drafted"):
/// App Store review needs a privacy policy URL that covers the iPhone and iPad app. Pins the section's place and the
/// two promises the App Store privacy answer ("Data Not Collected") rests on.</summary>
public sealed class RecorderPrivacySiteTests
{
    private static string Visible(string page) => Regex.Replace(
        File.ReadAllText(Path.Combine(FixBatchDownloadTests.RepoRoot(), "site", page)),
        "<!--.*?-->", "", RegexOptions.Singleline);

    [Fact]
    public void The_privacy_policy_has_the_Recorder_section_before_Changes_with_its_approved_promises()
    {
        var html = Visible("privacy.html");
        var recorder = html.IndexOf("<h2 id=\"recorder\">Dictum Recorder for iPhone and iPad</h2>", StringComparison.Ordinal);
        var changes = html.IndexOf("<h2 id=\"changes\">", StringComparison.Ordinal);
        Assert.True(recorder > 0 && recorder < changes, "the Recorder section sits before section 11, Changes");
        var section = html[recorder..changes];
        Assert.Contains("Dictum Recorder has no account, no analytics and no ads, and it makes no internet connections of its own. Nothing you record reaches Kynni.", section, StringComparison.Ordinal);
        Assert.Contains("Only when you choose: Send to computer creates an encrypted file you move yourself", section, StringComparison.Ordinal);
    }
}
