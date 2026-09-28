namespace DebugAssistance.HotPatch;

// A file's last-write time and size, the two things AssemblyWatcher compares between polls.
internal readonly record struct FileStamp(DateTime LastWriteTimeUtc, long Length)
{
    // Null when the file doesn't exist or can't be read, as can happen while a build is writing it.
    internal static FileStamp? Read(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists ? new FileStamp(info.LastWriteTimeUtc, info.Length) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
