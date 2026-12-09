namespace RsyncUi.Models;

/// <summary>Describes one rsync run and turns it into an argument list.</summary>
public sealed record RsyncJob
{
    public string RsyncPath { get; init; } = "/usr/bin/rsync";
    public string Source { get; init; } = "";
    public string Destination { get; init; } = "";

    /// <summary>Name patterns to copy, separated by ';' (e.g. "[A-La-l]*"). Empty = copy everything.</summary>
    public string Filter { get; init; } = "";

    public bool IncludeSubfolders { get; init; } = true;
    public bool SkipMacMetadata { get; init; } = true;
    public bool Mirror { get; init; }
    public bool OnlyNewer { get; init; }

    /// <summary>Treat files with equal size as identical, ignoring modification times (useful when times differ on SMB).</summary>
    public bool SizeOnly { get; init; }
    public bool DryRun { get; init; }

    public List<string> BuildArguments()
    {
        // -r recursive, -t keep times, -v list files. No -a: owner/permission
        // flags usually cause errors on SMB shares.
        // Each file is logged as "<reason> <size> <path>". The reason (itemize code) says why it is copied,
        // e.g. ">f+++++++" = new, ">f..t...." = only the time differs, ">f.st...." = size and time differ.
        // The size lets the app compute overall progress without reading the files itself.
        var args = new List<string> { "-rtv", "--out-format=%i %l %n", "--progress", "--modify-window=2" };

        if (DryRun) args.Add("-n");
        if (Mirror) args.Add("--delete");
        if (OnlyNewer) args.Add("-u");
        if (SizeOnly) args.Add("--size-only");

        // rsync uses the FIRST rule that matches a file, so order matters:
        // specific excludes/includes first, the catch-all "--exclude=*" last.
        if (SkipMacMetadata)
        {
            foreach (var p in new[] { ".DS_Store", "._*", ".Trashes", ".Spotlight-V100", ".fseventsd" })
                args.Add("--exclude=" + p);
        }

        var patterns = Filter.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (patterns.Length > 0)
        {
            if (IncludeSubfolders) args.Add("--include=*/");
            foreach (var p in patterns) args.Add("--include=" + p);
            args.Add("--exclude=*");
            if (IncludeSubfolders) args.Add("--prune-empty-dirs");
        }

        // Trailing slash on the source = copy the folder's contents, not the folder itself.
        args.Add(Source.Length == 0 || Source.EndsWith('/') ? Source : Source + "/");
        args.Add(Destination);
        return args;
    }

    /// <summary>The command as it would be typed in Terminal (for display/copying).</summary>
    public string CommandLine =>
        Quote(RsyncPath) + " " + string.Join(' ', BuildArguments().Select(Quote));

    private static string Quote(string s) =>
        s.Length > 0 && s.All(c => char.IsLetterOrDigit(c) || "-_./=:+@%,".Contains(c))
            ? s
            : "'" + s.Replace("'", "'\\''") + "'";
}
