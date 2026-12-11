using Flatten;
using Microsoft.Extensions.Configuration;

const string Help = """
Usage: Flatten [path] [options]

Moves every file in the subdirectories of <path> (default: current directory)
into <path>, then removes the emptied folders.

Options:
  -n, --dry-run        Show what would happen without changing anything
  -c, --confirm        Ask for confirmation before making changes
  -e, --ext <list>     Comma-separated extensions to delete (overrides default / appsettings.json)
  -r, --recycle        Send deleted files to the Recycle Bin instead of deleting them (Windows only)
  -h, --help           Show this help
""";

string? path = null, extOverride = null;
bool dryRun = false, confirm = false, recycle = false;

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "-h" or "--help": Console.WriteLine(Help); return 0;
        case "-n" or "--dry-run": dryRun = true; break;
        case "-c" or "--confirm": confirm = true; break;
        case "-y" or "--yes": break; // accepted for compatibility; running without a prompt is the default
        case "-r" or "--recycle": recycle = true; break;
        case "-e" or "--ext":
            if (++i >= args.Length) return Fail("--ext requires a value");
            extOverride = args[i];
            break;
        case var a when a.StartsWith('-'): return Fail($"unknown option: {a}");
        default:
            if (path is not null) return Fail("only one path may be given");
            path = args[i];
            break;
    }
}

if (recycle && !OperatingSystem.IsWindows()) return Fail("--recycle is only supported on Windows");

var root = new DirectoryInfo(Path.GetFullPath(path ?? Directory.GetCurrentDirectory()));
if (!root.Exists) return Fail($"directory not found: {root.FullName}");

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
    .Build();

var extensions = Flattener.ParseExtensions(extOverride ?? config["FileExtensionsToBeRemoved"] ?? Flattener.DefaultExtensionsToRemove);
var flattener = new Flattener(new FlattenOptions(root, extensions, dryRun, recycle), Log);
var plan = flattener.CreatePlan();

Console.WriteLine($"{root.FullName}: {plan.Moves.Count} to move, {plan.FilesToRemove.Count} to delete, {plan.DirectoriesToRemove.Count} folders to remove.");

if (plan.Moves.Count + plan.FilesToRemove.Count + plan.DirectoriesToRemove.Count == 0)
{
    Console.WriteLine("nothing to do.");
    return 0;
}

if (!dryRun && confirm)
{
    if (Console.IsInputRedirected)
        return Fail("--confirm needs interactive input");
    Console.Write("Continue? [y/N] ");
    if (!string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine("aborted.");
        return 1;
    }
}

var result = flattener.Execute(plan);

Console.ForegroundColor = ConsoleColor.Yellow;
Console.WriteLine($"{(dryRun ? "(dry run) " : "")}moved {result.Moved}, deleted {result.Removed}, folders removed {result.DirectoriesRemoved}, failed {result.Failed}");
Console.ResetColor();
return result.Failed > 0 ? 1 : 0;

static void Log(string message, LogKind kind)
{
    Console.ForegroundColor = kind switch
    {
        LogKind.Move => ConsoleColor.Green,
        LogKind.Remove => ConsoleColor.DarkYellow,
        LogKind.Error => ConsoleColor.DarkRed,
        _ => ConsoleColor.Gray
    };
    (kind == LogKind.Error ? Console.Error : Console.Out).WriteLine(message);
    Console.ResetColor();
}

static int Fail(string message)
{
    Log(message, LogKind.Error);
    return 2;
}


