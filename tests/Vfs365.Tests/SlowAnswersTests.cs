using Vfs365.Drive.WinFsp;

namespace Vfs365.Tests;

/// <summary>The log lines that tell whether a program that hung was waiting for the drive.</summary>
public sealed class SlowAnswersTests
{
    readonly List<string> log = [];
    TimeSpan now = TimeSpan.FromHours(1);

    SlowAnswers Answers() => new(log.Add) { Monotonic = () => now, Program = id => $"explorer.exe ({id})" };

    [Fact]
    public void A_wait_someone_notices_is_logged_with_the_program_and_a_shorter_one_is_not()
    {
        var slow = Answers();
        slow.Note("looking up", @"\OneDrive\a.txt", 42, TimeSpan.FromSeconds(2.9), SlowAnswers.Looking);
        slow.Note("looking up", @"\OneDrive\b.txt", 42, TimeSpan.FromSeconds(12.34), SlowAnswers.Looking);
        slow.Note("listing", @"\OneDrive", 0, TimeSpan.FromSeconds(5), SlowAnswers.Looking);

        Assert.Equal([$@"slow: looking up \OneDrive\b.txt for explorer.exe (42) took {12.3:0.0} s", $@"slow: listing \OneDrive took {5:0.0} s"], log);
    }

    [Fact]
    public void A_dead_network_does_not_fill_the_log()
    {
        var slow = Answers();
        for (var i = 0; i < 500; i++)
        {
            slow.Note("looking up", $@"\OneDrive\{i}", 42, TimeSpan.FromSeconds(10), SlowAnswers.Looking);
        }
        Assert.Equal(SlowAnswers.PerWindow, log.Count);

        now += SlowAnswers.Window;
        slow.Note("looking up", @"\OneDrive\later", 42, TimeSpan.FromSeconds(10), SlowAnswers.Looking);

        Assert.Equal(SlowAnswers.PerWindow + 1, log.Count);
        Assert.EndsWith($"({500 - SlowAnswers.PerWindow} more since the last such line)", log[^1]);
    }

    [Fact]
    public void A_program_that_ended_meanwhile_is_named_by_its_number()
    {
        var slow = new SlowAnswers(log.Add);
        slow.Note("saving", @"\OneDrive\a.txt", uint.MaxValue - 3, TimeSpan.FromSeconds(11), SlowAnswers.Transfer);
        Assert.Contains($"for process {uint.MaxValue - 3} took", Assert.Single(log));
    }
}
