namespace Flatten;

public enum LogKind { Move, Remove, Error, Info }

public sealed record FlattenOptions(
    DirectoryInfo Root,
    IReadOnlySet<string> ExtensionsToRemove,
    bool DryRun = false,
    bool Recycle = false);

public sealed record FlattenPlan(
    IReadOnlyList<FileInfo> FilesToRemove,
    IReadOnlyList<(FileInfo Source, string Target)> Moves,
    IReadOnlyList<DirectoryInfo> DirectoriesToRemove,
    IReadOnlyList<DirectoryInfo> SkippedLinks);

public sealed record FlattenResult(int Moved, int Removed, int DirectoriesRemoved, int Failed);

public sealed class Flattener(FlattenOptions options, Action<string, LogKind> log)
{
    public const string DefaultExtensionsToRemove = "txt,nfo,jpg,png,bmp,md,doc,docx,jpeg,gif,exe,srt";

    public static IReadOnlySet<string> ParseExtensions(string? list) =>
        (list ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(e => e.TrimStart('.'))
            .Where(e => e.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public FlattenPlan CreatePlan()
    {
        var root = options.Root;
        var remove = new List<FileInfo>();
        var moves = new List<(FileInfo, string)>();
        var dirs = new List<DirectoryInfo>();
        var links = new List<DirectoryInfo>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var f in SafeFiles(root))
            taken.Add(f.Name);

        Walk(root, isRoot: true);
        return new FlattenPlan(remove, moves, dirs, links);

        void Walk(DirectoryInfo dir, bool isRoot)
        {
            foreach (var file in SafeFiles(dir))
            {
                if (isRoot && file.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (IsRemovable(file))
                {
                    remove.Add(file);
                    continue;
                }
                if (isRoot) continue;
                moves.Add((file, UniqueName(file.Name)));
            }

            foreach (var sub in SafeDirs(dir))
            {
                if (sub.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    links.Add(sub);
                    continue;
                }
                Walk(sub, isRoot: false);
            }

            if (!isRoot) dirs.Add(dir);
        }

        string UniqueName(string fileName)
        {
            var name = Path.GetFileNameWithoutExtension(fileName);
            var ext = Path.GetExtension(fileName);
            var candidate = fileName;
            for (var i = 1; !taken.Add(candidate); i++)
                candidate = $"{name} ({i}){ext}";
            return Path.Combine(root.FullName, candidate);
        }
    }

    public FlattenResult Execute(FlattenPlan plan)
    {
        int moved = 0, removed = 0, dirsRemoved = 0, failed = 0;
        var dry = options.DryRun;

        foreach (var file in plan.FilesToRemove)
        {
            log($"remove: {file.FullName}", LogKind.Remove);
            if (dry || Try(() => DeleteFile(file))) removed++; else failed++;
        }

        foreach (var (source, target) in plan.Moves)
        {
            log($"{source.FullName} -> {target}", LogKind.Move);
            if (dry || Try(() => File.Move(source.FullName, target))) moved++; else failed++;
        }

        foreach (var dir in plan.DirectoriesToRemove)
        {
            log($"remove dir: {dir.FullName}", LogKind.Remove);
            if (dry || Try(() => dir.Delete())) dirsRemoved++; else failed++;
        }

        foreach (var link in plan.SkippedLinks)
            log($"skipped link: {link.FullName}", LogKind.Info);

        return new FlattenResult(moved, removed, dirsRemoved, failed);
    }

    private void DeleteFile(FileInfo file)
    {
        if (!options.Recycle)
        {
            file.Delete();
            return;
        }

        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Recycle bin is only supported on Windows.");

        Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
            file.FullName,
            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
    }

    private bool IsRemovable(FileInfo f) =>
        options.ExtensionsToRemove.Contains(f.Extension.TrimStart('.'));

    private bool Try(Action action)
    {
        try { action(); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException or PlatformNotSupportedException)
        {
            log(ex.Message, LogKind.Error);
            return false;
        }
    }

    private IEnumerable<FileInfo> SafeFiles(DirectoryInfo d)
    {
        try { return d.GetFiles(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log(ex.Message, LogKind.Error);
            return [];
        }
    }

    private IEnumerable<DirectoryInfo> SafeDirs(DirectoryInfo d)
    {
        try { return d.GetDirectories(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log(ex.Message, LogKind.Error);
            return [];
        }
    }
}

