namespace TaskService.Storage;

public static class ProjectRootLocator
{
    public static string FindProjectRoot(string projectFileName)
    {
        var fromCwd = FindContainingDirectoryWithFile(Directory.GetCurrentDirectory(), projectFileName);
        if (fromCwd is not null) 
            return fromCwd;

        var fromBase = FindContainingDirectoryWithFile(AppContext.BaseDirectory, projectFileName);
        if (fromBase is not null) 
            return fromBase;

        return Directory.GetCurrentDirectory();
    }

    private static string? FindContainingDirectoryWithFile(string startPath, string fileName)
    {
        var dir = new DirectoryInfo(startPath);
        if (!dir.Exists)
            dir = new DirectoryInfo(Path.GetDirectoryName(startPath) ?? ".");

        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, fileName);
            if (File.Exists(candidate))
                return dir.FullName;

            dir = dir.Parent;
        }

        return null;
    }
}

