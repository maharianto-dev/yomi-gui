namespace YomiGui.Services;

/// <summary>Opens a folder in the file manager, creating it first.</summary>
public static class FolderOpener
{
    public static bool Open(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        return SystemOpener.Open(folder);
    }
}
