using Flatten;

namespace Flatten.Tests;

public sealed class FlattenerTests : IDisposable
{
    private readonly DirectoryInfo _root =
        Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "flatten-" + Guid.NewGuid().ToString("N")));

    public void Dispose() => _root.Delete(true);

    private void Touch(string rel, string content = "x")
    {
        var p = Path.Combine(_root.FullName, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, content);
    }

    private FlattenResult Run(string? ext = "", bool dry = false)
    {
        var f = new Flattener(new FlattenOptions(_root, Flattener.ParseExtensions(ext), dry), (_, _) => { });
        return f.Execute(f.CreatePlan());
    }

    [Fact]
    public void MovesFilesAndRemovesDirectories()
    {
        Touch("a/b/one.mp4");
        Touch("a/two.mp4");
        var r = Run();
        Assert.Equal(2, r.Moved);
        Assert.True(File.Exists(Path.Combine(_root.FullName, "one.mp4")));
        Assert.True(File.Exists(Path.Combine(_root.FullName, "two.mp4")));
        Assert.Empty(_root.GetDirectories());
    }

    [Fact]
    public void CollisionsGetCounterSuffix()
    {
        Touch("same.mp4", "root");
        Touch("a/same.mp4", "a");
        Touch("b/same.mp4", "b");
        Run();
        var names = _root.GetFiles().Select(f => f.Name).Order().ToArray();
        Assert.Equal(["same (1).mp4", "same (2).mp4", "same.mp4"], names);
        Assert.Equal("root", File.ReadAllText(Path.Combine(_root.FullName, "same.mp4")));
    }

    [Fact]
    public void RemovesConfiguredExtensionsWithoutMovingThem()
    {
        Touch("a/keep.mkv");
        Touch("a/junk.NFO");
        Touch("root.txt");
        var r = Run(".nfo, txt");
        Assert.Equal(2, r.Removed);
        Assert.Equal(1, r.Moved);
        Assert.Equal(["keep.mkv"], _root.GetFiles().Select(f => f.Name).ToArray());
    }

    [Fact]
    public void KeepsRootExeFiles_WhileRemovingSubfolderExesWithDefaultExtensions()
    {
        Touch("Flatten.exe");
        Touch("Media.exe");
        Touch("a/CodecSetup.exe");
        Touch("a/readme.nfo");
        Touch("a/movie.mkv");

        var r = Run(Flattener.DefaultExtensionsToRemove);

        Assert.Equal(2, r.Removed);
        Assert.Equal(1, r.Moved);
        Assert.True(File.Exists(Path.Combine(_root.FullName, "Flatten.exe")));
        Assert.True(File.Exists(Path.Combine(_root.FullName, "Media.exe")));
        Assert.True(File.Exists(Path.Combine(_root.FullName, "movie.mkv")));
        Assert.False(File.Exists(Path.Combine(_root.FullName, "CodecSetup.exe")));
    }

    [Fact]
    public void DryRunChangesNothing()
    {
        Touch("a/one.mp4");
        Touch("a/junk.txt");
        var r = Run("txt", dry: true);
        Assert.Equal(1, r.Moved);
        Assert.Equal(1, r.Removed);
        Assert.True(File.Exists(Path.Combine(_root.FullName, "a", "one.mp4")));
        Assert.True(File.Exists(Path.Combine(_root.FullName, "a", "junk.txt")));
    }

    [Fact]
    public void SkipsDirectoryLinks()
    {
        var outside = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "flatten-out-" + Guid.NewGuid().ToString("N")));
        try
        {
            File.WriteAllText(Path.Combine(outside.FullName, "secret.txt"), "x");
            try { Directory.CreateSymbolicLink(Path.Combine(_root.FullName, "link"), outside.FullName); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; } // no privilege
            Run("txt");
            Assert.True(File.Exists(Path.Combine(outside.FullName, "secret.txt")));
        }
        finally { outside.Delete(true); }
    }
}
