namespace Vfs365.Tests.Mounted;

/// <summary>
/// A search at its budget (ExplorerSearch Allow): through the volume, folders the searching process hasn't read fail with access
/// denied, folders it read still list, and deleting a folder still finds what is in it.
/// </summary>
[Collection(MountedCollection.Name)]
public sealed class SearchHoldMountedTests
{
    [MountedFact]
    public void Unread_folders_are_refused_to_the_searching_process_and_listed_again_after_the_search()
    {
        using var drive = MountedDrive.Start(seed: fake =>
        {
            fake.Add("Projects", folder: true);
            fake.Add("Projects/Read", folder: true);
            fake.Add("Projects/Read/a.txt", content: "a");
            fake.Add("Projects/Unread", folder: true);
            fake.Add("Projects/Unread/b.txt", content: "b");
        });
        Assert.Equal(["Read", "Unread"], Directory.GetDirectories(drive.PathOf("Projects")).Select(d => Path.GetFileName(d)!).Order().ToArray());
        Assert.Single(Directory.GetFiles(drive.PathOf(@"Projects\Read")));

        using (drive.Engine.HoldListings(@"\Projects", (uint)Environment.ProcessId))
        {
            Assert.Throws<UnauthorizedAccessException>(() => Directory.GetFiles(drive.PathOf(@"Projects\Unread")));
            Assert.Single(Directory.GetFiles(drive.PathOf(@"Projects\Read")));
            Assert.ThrowsAny<IOException>(() => Directory.Delete(drive.PathOf(@"Projects\Unread"))); // not empty: never taken for empty
            Assert.Contains("Projects/Unread/b.txt", drive.Fake.Paths);
        }

        Assert.Single(Directory.GetFiles(drive.PathOf(@"Projects\Unread")));
    }
}
