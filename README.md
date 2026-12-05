# Flatten

A .NET 8 console tool that flattens a directory tree: it moves every file from the subdirectories into the root directory and removes the emptied folders. Files with configured extensions are deleted.

> [!WARNING]
> This tool moves and permanently deletes files. Run with `--dry-run` first.

## Usage

```bash
Flatten [path] [options]
```

`path` defaults to the current directory.

| Option | Description |
| --- | --- |
| `-n`, `--dry-run` | Show what would happen without changing anything |
| `-c`, `--confirm` | Ask for confirmation before making changes (by default the tool just runs) |
| `-e`, `--ext <list>` | Comma-separated extensions to delete; overrides `appsettings.json` |
| `-r`, `--recycle` | Send deleted files to the Recycle Bin instead of deleting permanently (Windows only) |
| `-h`, `--help` | Show help |

Behaviour:

- Name collisions get a counter suffix (`file (1).txt`).
- Files with unwanted extensions are deleted without being moved first.
- Symlinks and junctions are not followed; they are reported and skipped.
- A summary is printed at the end. The exit code is `1` if any operation failed and `2` for invalid arguments.

## Configuration

`appsettings.json` sets the default extensions to delete (with or without leading dots). Leave it empty to delete nothing.

```json
{
  "FileExtensionsToBeRemoved": "txt,nfo,jpg,png,bmp,md,doc,docx,jpeg,gif,exe,srt"
}
```

## Install as a .NET tool

```bash
dotnet pack src/Flatten -c Release -o artifacts/nupkg
dotnet tool install -g Flatten.Tool --add-source artifacts/nupkg
flatten --help
```

## Build, test, publish

```bash
dotnet build
dotnet test
dotnet publish src/Flatten -c Release -r win-arm64   # or win-x64, linux-x64, osx-arm64, ...
```

Without `-r` the build is portable (`dotnet Flatten.dll`). With `-r` it is published as a self-contained single file.

## License

[MIT](LICENSE)



