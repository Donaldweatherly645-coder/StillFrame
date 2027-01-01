using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace StillFrame;

// Adapted from the StillFrame 1.1.0 probe, selection filters and image2 export.
internal sealed class Engine
{
    readonly string ffmpeg, probe;
    public Engine()
    {
        string suffix = OperatingSystem.IsWindows() ? ".exe" : "";
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator);
        foreach (var dir in paths.Prepend(AppContext.BaseDirectory).Prepend(Path.Combine(AppContext.BaseDirectory, "tools")))
        {
            if (!Path.IsPathFullyQualified(dir)) continue;
            string a = Path.Combine(dir, "ffmpeg" + suffix), b = Path.Combine(dir, "ffprobe" + suffix);
            if (File.Exists(a) && File.Exists(b)) { ffmpeg = a; probe = b; return; }
        }
        throw new FileNotFoundException("Place matching FFmpeg and FFprobe executables in tools beside StillFrame, or on PATH.");
    }

    static Process Start(string exe, string dir, params string[] args)
    {
        var start = new ProcessStartInfo(exe) {
            WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        return Process.Start(start) ?? throw new IOException($"Could not launch {exe}.");
    }

    static async Task<string> Errors(Process p)
    {
        string tail = "";
        while (await p.StandardError.ReadLineAsync() is string line)
        {
            tail += line + " ";
            if (tail.Length > 800) tail = tail[^800..];
        }
        return tail.Trim();
    }

    static async Task Stop(Process p)
    {
        if (p.HasExited) return;
        try { await p.StandardInput.WriteLineAsync("q"); }
        catch (IOException) { }
        catch (InvalidOperationException) { }
        if (!p.WaitForExit(3000))
        {
            try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        }
        await p.WaitForExitAsync();
    }

    public async Task<Recording> Inspect(string source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var p = Start(probe, Environment.CurrentDirectory,
            "-v","error","-protocol_whitelist","file","-select_streams","V:0","-show_entries",
            "stream=width,height,avg_frame_rate,nb_frames,duration:format=duration","-of","json",source);
        var json = p.StandardOutput.ReadToEndAsync();
        var error = Errors(p);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(1));
        try { await p.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            await Stop(p);
            token.ThrowIfCancellationRequested();
            throw new IOException("Reading the recording timed out.");
        }
        if (p.ExitCode != 0) throw new IOException("Cannot read the recording. " + await error);
        using var doc = JsonDocument.Parse(await json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("streams", out var streams) || streams.GetArrayLength() == 0)
            throw new IOException("No playable video track.");
        var stream = streams[0];
        static double Number(string? s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture,
            out var x) && double.IsFinite(x) && x > 0 ? x : 0;
        static string Value(JsonElement obj, string key) => obj.TryGetProperty(key, out var v) ? v.ToString() : "";
        if (Number(Value(stream,"width")) == 0 || Number(Value(stream,"height")) == 0)
            throw new IOException("No playable video track.");
        double seconds = Number(Value(stream,"duration")), frames = Number(Value(stream,"nb_frames"));
        if (seconds == 0 && root.TryGetProperty("format", out var format)) seconds = Number(Value(format,"duration"));
        var parts = Value(stream,"avg_frame_rate").Split('/');
        double rate = 0;
        if (parts.Length == 2 && Number(parts[1]) > 0)
        {
            rate = Number(parts[0]) / Number(parts[1]);
            if (frames == 0) frames = rate * seconds;
            if (seconds == 0 && rate > 0) seconds = frames / rate;
        }
        return new Recording(source, (int)Number(Value(stream,"width")), (int)Number(Value(stream,"height")), rate, seconds, frames);
    }

    static string[] Arguments(Options o)
    {
        // One image per occupied time interval; do not catch up after timestamp gaps.
        string filter = o.Seconds
            ? $@"setpts=PTS-STARTPTS,select=isnan(prev_selected_t)+gt(floor(t/{o.Step})\,floor(prev_selected_t/{o.Step}))"
            : $"framestep={o.Step}";
        string[] codec = o.Png ? ["-c:v","png","-compression_level","3"]
            : ["-c:v","mjpeg","-q:v","2","-pix_fmt","yuvj444p"];
        return ["-hide_banner","-loglevel","error","-xerror","-n","-nostats","-progress","pipe:1",
            "-protocol_whitelist","file","-i",o.Source,"-map","0:V:0","-an","-sn","-dn",
            "-vf",filter,"-fps_mode","passthrough", ..codec,"-f","image2","-atomic_writing","1",
            "-start_number","0",o.Png ? "Still-%08d.png" : "Still-%08d.jpg"];
    }

    public static bool TooLittleSpace(string path) => Low(Volume(path));

    static DriveInfo? Volume(string dir)
    {
        try
        {
            return DriveInfo.GetDrives().Where(d => (dir + Path.DirectorySeparatorChar).StartsWith(d.Name,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
                && (d.Name.EndsWith(Path.DirectorySeparatorChar) || dir.Length == d.Name.Length ||
                    dir[d.Name.Length] == Path.DirectorySeparatorChar)).MaxBy(d => d.Name.Length);
        }
        catch (IOException) { return null; }
    }

    static bool Low(DriveInfo? drive)
    {
        try { return drive?.AvailableFreeSpace < 1L << 30; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    static async Task<long> Progress(Process p, Action<long> report)
    {
        long count = 0;
        while (await p.StandardOutput.ReadLineAsync() is string line)
            if (line.StartsWith("frame=") && long.TryParse(line.AsSpan(6), out var n))
            {
                count = n;
                report(n);
            }
        return count;
    }

    public async Task<long> Export(Options o, string dir, Action<long> report, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var drive = Volume(dir);
        const string warning = "Stopped because less than 1 GiB of free space remains.";
        if (Low(drive)) throw new IOException(warning);
        using var p = Start(ffmpeg, dir, Arguments(o));
        var error = Errors(p);
        var progress = Progress(p, report);
        try
        {
            var finished = p.WaitForExitAsync();
            while (!finished.IsCompleted)
            {
                await Task.WhenAny(finished, Task.Delay(500, token));
                token.ThrowIfCancellationRequested();
                if (!finished.IsCompleted && Low(drive)) throw new IOException(warning);
            }
            await finished;
            long count = await progress;
            token.ThrowIfCancellationRequested();
            if (p.ExitCode != 0) throw new IOException("FFmpeg stopped. " + await error);
            string ext = o.Png ? "png" : "jpg";
            if (count < 1 || !File.Exists(Path.Combine(dir, $"Still-{count-1:D8}.{ext}")))
                throw new IOException("Could not verify the final still.");
            return count;
        }
        finally
        {
            await Stop(p);
            await Task.WhenAll(error, progress);
            // The image2 muxer uses a .tmp file until each image is complete.
            foreach (var path in Directory.EnumerateFiles(dir, "Still-*.*.tmp"))
            {
                var name = Path.GetFileName(path);
                if (System.Text.RegularExpressions.Regex.IsMatch(name, @"^Still-[0-9]{8,}\.(jpg|png)\.tmp$"))
                    try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }
}
