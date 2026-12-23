using Vfs365.Agent;

namespace Vfs365.Tests;

/// <summary>Two agents never work on the same unsaved changes: a second session of the same user waits for the first.</summary>
public sealed class DataFolderLockTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), "vfs365-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void One_agent_holds_the_folder_until_it_ends()
    {
        using (var first = DataFolderLock.TryTake(folder))
        {
            Assert.NotNull(first);
            Assert.Null(DataFolderLock.TryTake(folder));
        }
        using var next = DataFolderLock.TryTake(folder);
        Assert.NotNull(next);
    }

    [Fact]
    public void A_lock_file_left_by_an_agent_that_was_killed_is_no_lock()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, DataFolderLock.FileName), "");
        using var taken = DataFolderLock.TryTake(folder);
        Assert.NotNull(taken);
    }

    [Fact]
    public void A_folder_that_cannot_be_written_does_not_look_like_another_agent()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(folder)!);
        File.WriteAllText(folder, "a file where the folder should be");
        using var taken = DataFolderLock.TryTake(folder);
        Assert.NotNull(taken);
        File.Delete(folder);
    }

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
