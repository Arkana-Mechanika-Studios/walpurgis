namespace Darklands.TestSupport;

/// <summary>
/// Links between temporary folders a test made itself, for the tests of what the game and the Workshop never follow. Compiled into each test
/// project that needs it.
/// </summary>
internal static class TestLinks
{
    /// <summary>
    /// Makes a link to a folder: on Windows a junction, which every account may make, elsewhere a symbolic link. So a test of a linked folder
    /// runs everywhere. Disposing it takes the link away, never what it leads to.
    /// </summary>
    public static IDisposable Folder(string link, string target)
    {
        (link, target) = (Own(link), Own(target));
        Assert.True(Directory.Exists(target), $"{target} is not there to be linked to");
        Assert.False(Path.Exists(link), $"{link} is there already");
        if (OperatingSystem.IsWindows())
        {
            using var made = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target])
            {
                CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            })!;
            // (one short line each: neither can fill its pipe)
            made.WaitForExit();
            Assert.True(made.ExitCode == 0, $"no junction could be made at {link}: {made.StandardError.ReadToEnd()}");
        }
        else
        {
            Directory.CreateSymbolicLink(link, target);
        }
        var folder = new FolderLink(link);
        Assert.NotNull(new DirectoryInfo(link).LinkTarget);
        return folder;
    }

    /// <summary>
    /// Why this account cannot make a link to a file (Windows lets only some), or null: it can. Tried once, in a temporary folder.
    /// </summary>
    public static string? NoFileLinks => Tried.Value;

    private static readonly Lazy<string?> Tried = new(() =>
    {
        var folder = Directory.CreateTempSubdirectory("darklands-link-").FullName;
        var (file, link) = (Path.Combine(folder, "file"), Path.Combine(folder, "link"));
        try
        {
            File.WriteAllText(file, "");
            File.CreateSymbolicLink(link, file);
            File.Delete(link);
            return null;
        }
        catch (Exception e) when (OperatingSystem.IsWindows() && e is IOException or UnauthorizedAccessException)
        {
            return $"this account may not make a link to a file, so it was not tested here: {e.Message}";
        }
        finally
        {
            File.Delete(file);
            Directory.Delete(folder);
        }
    });

    // a path under the system's temporary folder, with no separator at its end (a link's name has none)
    private static string Own(string path)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        Assert.StartsWith(Path.GetFullPath(Path.GetTempPath()), full, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        return full;
    }

    private sealed class FolderLink(string link) : IDisposable
    {
        public void Dispose()
        {
            // the link alone: not recursive, and only while it is a link
            if (new DirectoryInfo(link) is { Exists: true, LinkTarget: not null })
            {
                Directory.Delete(link);
            }
        }
    }
}

/// <summary>A test that makes a link to a file: reported as skipped, with the reason, where the account may not make one.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class FileLinkFactAttribute : FactAttribute
{
    public FileLinkFactAttribute() => Skip = TestLinks.NoFileLinks;
}

/// <summary><see cref="FileLinkFactAttribute"/> for a test with data.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class FileLinkTheoryAttribute : TheoryAttribute
{
    public FileLinkTheoryAttribute() => Skip = TestLinks.NoFileLinks;
}
