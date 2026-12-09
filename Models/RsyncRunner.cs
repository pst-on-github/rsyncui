using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace RsyncUi.Models;

public static partial class RsyncRunner
{
    // Matches rsync --progress lines like "  1,234,567  45%  1.23MB/s  0:00:12 (xfr#3, to-chk=10/50)"
    [GeneratedRegex(@"^\s*([\d.,]+)([KMGTkmgt]?)\s+(\d{1,3})%")]
    private static partial Regex ProgressRegex();

    // Matches the lines of transferred files written by --out-format="%i %l %n", e.g. ">f+++++++ 1234 sub/file.txt".
    [GeneratedRegex(@"^[<>]f\S* (\d+) (.+)$")]
    private static partial Regex FileItemRegex();

    /// <summary>Parses a progress line: percent of the current file and bytes of it transferred so far.</summary>
    public static bool TryParseProgress(string line, out double percent, out long bytes)
    {
        percent = 0;
        bytes = 0;
        var m = ProgressRegex().Match(line);
        if (!m.Success || !double.TryParse(m.Groups[3].Value, CultureInfo.InvariantCulture, out percent))
            return false;

        if (double.TryParse(m.Groups[1].Value.Replace(",", ""), CultureInfo.InvariantCulture, out var n))
        {
            var factor = char.ToUpperInvariant(m.Groups[2].Value.FirstOrDefault()) switch
            {
                'K' => 1024d, 'M' => 1024d * 1024, 'G' => 1024d * 1024 * 1024, 'T' => 1024d * 1024 * 1024 * 1024, _ => 1d,
            };
            bytes = (long)(n * factor);
        }
        return true;
    }

    /// <summary>True if the line announces a file that is (or would be) transferred; returns its path and size as reported by rsync.</summary>
    public static bool TryParseFileItem(string line, out string relativePath, out long size)
    {
        var m = FileItemRegex().Match(line);
        relativePath = m.Success ? m.Groups[2].Value : "";
        size = m.Success && long.TryParse(m.Groups[1].Value, out var n) ? n : 0;
        return m.Success;
    }

    /// <summary>Dry-runs the job to find which files a real run will transfer, with their sizes.</summary>
    public static async Task<Dictionary<string, long>> ScanAsync(RsyncJob job, CancellationToken ct)
    {
        var sizes = new Dictionary<string, long>();
        await RunAsync(job with { DryRun = true }, line =>
        {
            if (TryParseFileItem(line, out var path, out var size))
                lock (sizes) sizes[path] = size;
        }, ct);
        return sizes;
    }

    /// <summary>Runs rsync, streams every output line to <paramref name="onLine"/> (stderr lines are prefixed with "! "), returns the exit code.</summary>
    public static async Task<int> RunAsync(RsyncJob job, Action<string> onLine, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(job.RsyncPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        // ArgumentList passes every argument as-is: no shell, no quoting problems with spaces or [ ] *.
        foreach (var a in job.BuildArguments())
            psi.ArgumentList.Add(a);

        using var process = new Process { StartInfo = psi };
        process.Start();

        using var registration = ct.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch { /* already gone */ }
        });

        var outTask = PumpAsync(process.StandardOutput, onLine);
        var errTask = PumpAsync(process.StandardError, l => onLine("! " + l));
        await Task.WhenAll(outTask, errTask);
        await process.WaitForExitAsync(CancellationToken.None);
        return process.ExitCode;
    }

    // rsync redraws its progress line with '\r', so split on both '\r' and '\n'.
    private static async Task PumpAsync(StreamReader reader, Action<string> onLine)
    {
        var sb = new StringBuilder();
        var buffer = new char[2048];
        int n;
        while ((n = await reader.ReadAsync(buffer, 0, buffer.Length)) > 0)
        {
            for (var i = 0; i < n; i++)
            {
                var c = buffer[i];
                if (c == '\n' || c == '\r')
                {
                    if (sb.Length > 0) { onLine(sb.ToString()); sb.Clear(); }
                }
                else sb.Append(c);
            }
        }
        if (sb.Length > 0) onLine(sb.ToString());
    }
}
