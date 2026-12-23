using System.Diagnostics;
using Xunit.Abstractions;

namespace Vfs365.Tests.Mounted;

/// <summary>What Explorer does in its window's thread doesn't wait for a slow network; what opens content does (GlanceTests, on a volume).</summary>
[Collection(MountedCollection.Name)]
public sealed class GlanceMountedTests(ITestOutputHelper output)
{
    DateTimeOffset now = DateTimeOffset.UtcNow;

    /// <summary>A volume with \docs listed and kept by the change feed, then left alone for hours.</summary>
    async Task<MountedDrive> IdleAsync()
    {
        var drive = MountedDrive.Start(trace: true, seed: fake =>
        {
            fake.Add("docs", folder: true);
            fake.Add("docs/a.txt", content: "one");
        }, configure: options => options with { Clock = () => now });
        await drive.Engine.PollAsync("b!me");
        Assert.Single(Directory.GetDirectories(drive.Root));
        Assert.Single(Directory.GetFiles(drive.PathOf("docs")));
        now += TimeSpan.FromHours(5);
        return drive;
    }

    TimeSpan Time(string what, Action action)
    {
        var watch = Stopwatch.StartNew();
        action();
        output.WriteLine($"{what}: {watch.ElapsedMilliseconds} ms");
        return watch.Elapsed;
    }

    [MountedFact]
    public async Task Hours_idle_on_a_slow_network_attributes_and_listings_answer_at_once_and_content_waits()
    {
        using var drive = await IdleAsync();
        drive.Fake.RemoteEdit("docs/a.txt", "two two");
        drive.Api.DeltaDelay = TimeSpan.FromSeconds(2.5);

        var before = drive.Lines().Count;
        var looked = Time("a file's attributes", () => Assert.True(File.Exists(drive.PathOf("docs/a.txt"))))
            + Time("a folder's attributes", () => Assert.True(Directory.Exists(drive.PathOf("docs"))))
            + Time("a search by name", () => Assert.Single(Directory.GetFiles(drive.PathOf("docs"), "a.txt")))
            + Time("a listing", () => Assert.Single(Directory.GetFiles(drive.PathOf("docs"))));
        foreach (var line in drive.Lines().Skip(before))
        {
            output.WriteLine(line);
        }
        var text = "";
        var opened = Time("content", () => text = File.ReadAllText(drive.PathOf("docs/a.txt")));

        Assert.True(looked < TimeSpan.FromSeconds(1.5));
        Assert.Equal("two two", text);
        Assert.True(looked + opened > TimeSpan.FromSeconds(2)); // it waited for the changes
        var opens = drive.Lines().Where(l => l.StartsWith(@"open \docs\a.txt", StringComparison.Ordinal)).ToList();
        Assert.Contains(opens, l => l.EndsWith(" glance=Yes", StringComparison.Ordinal));
        Assert.EndsWith(" glance=Folder", opens[^1]); // it can be a folder's listing as far as the request tells; the engine knows it is a file
        Assert.Empty(drive.Errors());
    }

    [MountedFact]
    public async Task A_file_looked_at_before_its_newer_version_was_known_saves_without_a_conflict_copy()
    {
        using var drive = await IdleAsync();
        var original = drive.Fake.ItemAt("docs/a.txt")!.Id;
        drive.Fake.RemoteEdit("docs/a.txt", "two two");
        drive.Api.DeltaDelay = TimeSpan.FromSeconds(1);

        Assert.Equal(3, new FileInfo(drive.PathOf("docs/a.txt")).Length); // as last seen
        File.AppendAllText(drive.PathOf("docs/a.txt"), " three");
        await drive.SettleAsync();
        await drive.Engine.WaitForUploadsAsync();

        Assert.Equal("two two three", drive.Fake.ContentOf("docs/a.txt"));
        Assert.Equal(original, drive.Fake.ItemAt("docs/a.txt")!.Id);
        Assert.Equal(["docs", "docs/a.txt"], drive.ServerTree());
        Assert.Empty(drive.Errors());
    }

    [MountedFact]
    public void A_program_kept_waiting_is_in_the_log()
    {
        using var drive = MountedDrive.Start(seed: fake => fake.Add("a.txt"));
        drive.Api.LookupDelay = _ => TimeSpan.FromSeconds(3.5);

        Assert.True(File.Exists(drive.PathOf("a.txt")));

        var line = Assert.Single(drive.Lines(), l => l.StartsWith("slow:", StringComparison.Ordinal));
        output.WriteLine(line);
        Assert.StartsWith(@"slow: looking up \a.txt for ", line);
        Assert.Contains($"({Environment.ProcessId})", line);
    }
}
