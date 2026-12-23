namespace Vfs365.Agent;

/// <summary>
/// One running agent per data folder (%LOCALAPPDATA%\VFS365). The same user can have a second session, on this PC or on another with
/// the same profile disk; an agent there would take the first one's unsaved changes for those of a crashed run, upload or delete them,
/// and clear its cache. Held by an open file, so it ends with the process however that ends.
/// </summary>
public sealed class DataFolderLock : IDisposable
{
    public const string FileName = "agent.lock";

    const int SharingViolation = unchecked((int)0x80070020), LockViolation = unchecked((int)0x80070021);

    readonly FileStream? file;

    DataFolderLock(FileStream? file) => this.file = file;

    /// <summary>
    /// Null while another agent holds the folder. A folder that can't be written at all gives a lock that holds nothing: the start then
    /// reports that problem itself.
    /// </summary>
    public static DataFolderLock? TryTake(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            return new DataFolderLock(new FileStream(Path.Combine(folder, FileName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1));
        }
        catch (IOException e) when (e.HResult is SharingViolation or LockViolation)
        {
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new DataFolderLock(null);
        }
    }

    public void Dispose() => file?.Dispose();
}
