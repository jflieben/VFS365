using System.Diagnostics;
using Vfs365.Core;
using Vfs365.Core.Discovery;
using Vfs365.Core.Drive;

namespace Vfs365.Tests.Drive;

/// <summary>
/// Looking at files (names, sizes, dates) doesn't wait for a slow network when an answer is known, as after hours of idle time;
/// opening content still waits for the current version.
/// </summary>
public sealed class GlanceTests : IDisposable
{
    readonly string directory = Path.Combine(Path.GetTempPath(), "vfs365-tests", Guid.NewGuid().ToString("N"));
    readonly FakeDriveApi fake = new();
    readonly StallingDriveApi api;
    DateTimeOffset now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Well above the time an answer without waiting takes on a busy machine, well below the 3 s of a catch-up.</summary>
    static readonly TimeSpan AtOnce = TimeSpan.FromSeconds(1.5);
    static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    const string Finance = "\\Sites\\Finance\\Documents";

    public GlanceTests() => api = new StallingDriveApi(fake);

    DriveEngine Create(TimeSpan? glance = null, TimeSpan? lookup = null, int libraries = 1) =>
        new(DriveNamespace.Build(new MyDrive("b!me", "https://x-my.sharepoint.com/personal/u"),
                Enumerable.Range(1, libraries).Select(i => i == 1 ? "Finance" : $"Site{i}")
                    .Select(site => new LibraryEntry(site, "s", "w", site, $"https://x.sharepoint.com/sites/{site}", site, "Documents", false, 1)).ToList(),
                (library, _) => Task.FromResult($"b!{library.SiteTitle}")),
            api,
            new ContentCache(Path.Combine(directory, "cache"), api),
            new DriveEngineOptions
            {
                StagingDirectory = Path.Combine(directory, "staging"),
                Clock = () => now,
                GlanceDeadline = glance ?? TimeSpan.FromSeconds(3),
                LookupDeadline = lookup ?? TimeSpan.FromSeconds(10),
            });

    static async Task<FsEntry?> GlanceAsync(DriveEngine engine, string path, TimeSpan? within = null)
    {
        var watch = Stopwatch.StartNew();
        var entry = await engine.GetEntryAsync(path, default, Glance.Yes).WaitAsync(Patience);
        Assert.True(watch.Elapsed < (within ?? AtOnce), $"{path}: {watch.ElapsedMilliseconds} ms");
        return entry;
    }

    static async Task ListAsync(DriveEngine engine, string path) => await engine.ListAsync((await engine.GetEntryAsync(path, default))!, default);

    static async Task Eventually(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 300 && !await condition(); i++)
        {
            await Task.Delay(10);
        }
        Assert.True(await condition());
    }

    /// <summary>The docs folder of the OneDrive, listed and kept by the change feed.</summary>
    async Task<DriveEngine> DocsAsync(TimeSpan? glance = null, TimeSpan? lookup = null)
    {
        fake.Add("docs", folder: true);
        fake.Add("docs/a.txt", content: "one");
        var engine = Create(glance, lookup);
        await engine.PollAsync("b!me");
        await ListAsync(engine, "\\OneDrive");
        await ListAsync(engine, "\\OneDrive\\docs");
        return engine;
    }

    [Theory]
    [InlineData(15)] // minutes
    [InlineData(180)]
    public async Task After_idle_time_a_known_file_is_shown_at_once_and_its_content_still_opens_as_the_version_now_there(int idle)
    {
        var engine = await DocsAsync();
        now += TimeSpan.FromMinutes(idle);
        fake.RemoteEdit("docs/a.txt", "two two");
        var answer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        api.AfterDeltaRead = () => answer.Task;

        Assert.Equal(3, (await GlanceAsync(engine, "\\OneDrive\\docs\\a.txt"))!.Size); // as last seen: the changes are still being read
        var opening = engine.GetEntryAsync("\\OneDrive\\docs\\a.txt", default);
        await Task.Delay(100);
        Assert.False(opening.IsCompleted);

        answer.SetResult();
        Assert.Equal(7, (await opening.WaitAsync(Patience))!.Size);
        Assert.Equal(7, (await GlanceAsync(engine, "\\OneDrive\\docs\\a.txt"))!.Size);
    }

    [Fact]
    public async Task An_open_that_may_be_a_folder_listing_is_a_glance_only_for_a_folder()
    {
        var engine = await DocsAsync();
        now += TimeSpan.FromHours(3);
        fake.RemoteEdit("docs/a.txt", "two two");
        var answer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        api.AfterDeltaRead = () => answer.Task;

        Assert.True((await engine.GetEntryAsync("\\OneDrive\\docs", default, Glance.Folder).WaitAsync(AtOnce))!.IsDirectory);
        var opening = engine.GetEntryAsync("\\OneDrive\\docs\\a.txt", default, Glance.Folder);
        await Task.Delay(100);
        Assert.False(opening.IsCompleted);

        answer.SetResult();
        Assert.Equal(7, (await opening.WaitAsync(Patience))!.Size);
    }

    [Fact]
    public async Task A_glance_after_idle_time_reads_the_changes_in_the_background()
    {
        var engine = await DocsAsync();
        now += TimeSpan.FromHours(3);
        fake.RemoteEdit("docs/a.txt", "two two");

        await GlanceAsync(engine, "\\OneDrive\\docs\\a.txt");

        await Eventually(async () => (await GlanceAsync(engine, "\\OneDrive\\docs\\a.txt"))!.Size == 7);
    }

    [Fact]
    public async Task With_a_dead_network_after_hours_known_files_and_folders_are_shown_at_once()
    {
        var engine = await DocsAsync();
        now += TimeSpan.FromHours(3);
        (api.HangDelta, api.HangItems) = (true, true);

        Assert.True((await GlanceAsync(engine, "\\OneDrive\\docs"))!.IsDirectory);
        Assert.Equal(3, (await GlanceAsync(engine, "\\OneDrive\\docs\\a.txt"))!.Size);
    }

    [Fact]
    public async Task A_listing_no_feed_keeps_answers_a_glance_at_once_and_is_read_again()
    {
        fake.DeltaUnavailable = true;
        fake.Add("docs", folder: true);
        fake.Add("docs/a.txt", content: "one");
        var engine = Create();
        await ListAsync(engine, "\\OneDrive\\docs");
        now += TimeSpan.FromHours(3);
        fake.RemoteEdit("docs/a.txt", "two two");
        var listing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        api.BeforeListing = () => listing.Task;

        Assert.Equal(3, (await GlanceAsync(engine, "\\OneDrive\\docs\\a.txt"))!.Size);

        listing.SetResult();
        await Eventually(async () => (await GlanceAsync(engine, "\\OneDrive\\docs\\a.txt"))!.Size == 7);
    }

    [Fact]
    public async Task A_name_not_known_is_asked_for_and_given_up_within_the_glance_deadline()
    {
        var engine = await DocsAsync(glance: TimeSpan.FromMilliseconds(300), lookup: TimeSpan.FromMinutes(1));
        now += TimeSpan.FromHours(3);
        fake.Add("docs/desktop.ini");
        Assert.NotNull(await GlanceAsync(engine, "\\OneDrive\\docs\\desktop.ini", Patience)); // new since: found

        now += TimeSpan.FromHours(3);
        (api.HangDelta, api.HangItems) = (true, true);
        // The changes are waited for (3 s), then the lookup is given up: the listing, which doesn't have it, is the last known answer
        Assert.Null(await GlanceAsync(engine, "\\OneDrive\\docs\\folder.jpg", TimeSpan.FromSeconds(6)));
    }

    [Fact]
    public async Task Once_nothing_answers_a_glance_at_the_next_library_does_not_wait_to_find_that_out_again()
    {
        fake.Add("docs", folder: true);
        fake.Add("docs/a.txt");
        var engine = Create(glance: TimeSpan.FromMilliseconds(300));
        foreach (var (drive, root) in new[] { ("b!me", "\\OneDrive"), ("b!Finance", Finance) })
        {
            await engine.PollAsync(drive);
            await ListAsync(engine, root);
            await ListAsync(engine, $"{root}\\docs");
        }
        now += TimeSpan.FromHours(3);
        (api.HangDelta, api.HangItems) = (true, true);
        await GlanceAsync(engine, "\\OneDrive\\docs\\desktop.ini", TimeSpan.FromSeconds(6)); // finds out
        var calls = api.ItemCalls;

        for (var i = 0; i < 10; i++)
        {
            Assert.Null(await GlanceAsync(engine, $"{Finance}\\docs\\new{i}.txt", TimeSpan.FromSeconds(1)));
        }

        Assert.InRange(api.ItemCalls - calls, 0, 1); // one asks in the background

        // Answering again: a name that exists since is found
        (api.HangDelta, api.HangItems) = (false, false);
        fake.Add("docs/later.txt");
        now += TimeSpan.FromSeconds(31);
        await Eventually(async () => await engine.GetEntryAsync($"{Finance}\\docs\\later.txt", default, Glance.Yes) is not null);
    }

    [Fact]
    public async Task Without_any_last_known_answer_only_a_glance_is_given_up()
    {
        fake.Add("docs", folder: true);
        fake.Add("docs/a.txt");
        var engine = Create(lookup: TimeSpan.FromMilliseconds(300), glance: TimeSpan.FromMilliseconds(100));
        api.HangItems = true;

        await Assert.ThrowsAsync<TimeoutException>(() => engine.GetEntryAsync("\\OneDrive\\docs\\a.txt", default, Glance.Yes).WaitAsync(Patience));

        using var stop = new CancellationTokenSource();
        var opening = engine.GetEntryAsync("\\OneDrive\\docs\\b.txt", stop.Token);
        await Task.Delay(1000);
        Assert.False(opening.IsCompleted); // the client's own timeouts end it
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => opening.WaitAsync(Patience));
    }

    [Fact]
    public async Task Back_after_hours_the_drives_used_last_are_read_and_no_others()
    {
        fake.Add("docs", folder: true);
        var engine = Create(libraries: 6);
        async Task UseAsync(string drive, string root)
        {
            await engine.PollAsync(drive);
            await ListAsync(engine, root);
            await ListAsync(engine, $"{root}\\docs");
            now += TimeSpan.FromMinutes(1);
        }
        await UseAsync("b!Finance", Finance);
        now += TimeSpan.FromDays(5); // the first library is left alone: not used for days
        await UseAsync("b!Site2", "\\Sites\\Site2\\Documents");
        Assert.Equal(0, await engine.CatchUpAfterIdleAsync()); // away for a minute: the listings are current

        now += TimeSpan.FromHours(3);
        var calls = api.DeltaCalls;
        Assert.Equal(1, await engine.CatchUpAfterIdleAsync());
        Assert.Equal(calls + 1, api.DeltaCalls);
        Assert.Equal(0, await engine.CatchUpAfterIdleAsync());

        for (var i = 3; i <= 6; i++)
        {
            await UseAsync($"b!Site{i}", $"\\Sites\\Site{i}\\Documents");
        }
        now += TimeSpan.FromHours(3);
        calls = api.DeltaCalls;
        Assert.Equal(3, await engine.CatchUpAfterIdleAsync()); // five were used within days
        Assert.Equal(calls + 3, api.DeltaCalls);
    }

    [Fact]
    public async Task After_the_catch_up_a_file_opens_without_waiting()
    {
        var engine = await DocsAsync();
        now += TimeSpan.FromHours(10);
        fake.RemoteEdit("docs/a.txt", "two two");
        Assert.Equal(1, await engine.CatchUpAfterIdleAsync());
        (api.HangDelta, api.HangItems) = (true, true);

        Assert.Equal(7, (await engine.GetEntryAsync("\\OneDrive\\docs\\a.txt", default).WaitAsync(AtOnce))!.Size);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
