using System.Text.RegularExpressions;
using Xunit;

namespace Ben.Web.Tests.Controllers;

/// <summary>
/// A person with no display name is shown by their @name, never by their email address.
/// </summary>
/// <remarks>
/// <para>Clearing a display name stores null, and <c>UserName</c> is the email address the account was
/// made with. So <c>DisplayName ?? Email</c> and <c>DisplayName ?? UserName</c> both published a
/// member's address on the feed, on reviews and on public case comments (found 12/23/2026).</para>
/// <para>A source scan, because the fallback was written out separately in every controller and the next
/// one would be too. The administration screens are not listed: there the address is wanted.</para>
/// </remarks>
public sealed class PublicNamesNeverFallBackToAnEmailTests
{
    private static readonly string[] Named =
    [
        "Ben.Data.WebApi/Controllers/FeedController.cs",
        "Ben.Data.WebApi/Controllers/MyBlocksController.cs",
        "Ben.Data.WebApi/Controllers/MyMessagesController.cs",
        "Ben.Data.WebApi/Controllers/Entities/OrgFeedAttributionController.cs",
        "Ben.Data.WebApi/Controllers/Entities/TourController.cs",
        "Ben.Data.WebApi/Controllers/Entities/OrgCalendarController.cs",
        "Ben.Data.WebApi/Controllers/Entities/HostedEventAnnouncementController.cs",
        "Ben.Data.WebApi/Controllers/Entities/HostedEventAfterController.cs",
        "Ben.Data.WebApi/Services/Tours/TourGuestMailer.cs",
        "Ben.Data.WebApi/Services/Promotions/FoundingGroups.cs",
        "Ben.Data.WebApi/Services/Promotions/FoundingGroupsScore.cs",
        "Ben.Service.Mappings/Entities/Phase4Profiles.cs",
    ];

    private static readonly Regex NameThenAddress =
        new(@"DisplayName\s*\?\?\s*[\w!?.]*\b(Email|UserName)\b", RegexOptions.Compiled);

    [Fact]
    public void NoPublicOrMemberFacingName_FallsBackToAnEmailAddress()
    {
        var root = RepoRoot().FullName;
        var files = Named.Select(f => Path.Combine(root, f))
            .Concat(Directory.GetFiles(Path.Combine(root, "Ben.Data.WebApi", "Controllers", "Public"), "*.cs", SearchOption.AllDirectories))
            .ToList();

        Assert.All(files, f => Assert.True(File.Exists(f), $"{f} has moved: update this list."));

        var leaks = files
            .SelectMany(f => NameThenAddress.Matches(File.ReadAllText(f))
                .Select(m => $"{Path.GetRelativePath(root, f)}: {m.Value}"))
            .ToList();

        Assert.True(leaks.Count == 0, "These would show somebody's email address as their name:\n" + string.Join("\n", leaks));
    }

    private static DirectoryInfo RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Ben.slnx"))) dir = dir.Parent;
        return dir ?? throw new InvalidOperationException("Ben.slnx was not found above the test's folder.");
    }
}
