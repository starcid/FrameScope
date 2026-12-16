using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using FrameScope;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
try
{
    if (args is ["replay", var path]) return Replay.Run(path);
    if (args is not ["capture", var pidText, var secondsText, var fpsText, var tool] ||
        !int.TryParse(pidText, out var pid) || pid <= 0 ||
        !int.TryParse(secondsText, out var seconds) || seconds is < 1 or > 3600 ||
        !double.TryParse(fpsText, NumberStyles.Float, CultureInfo.InvariantCulture, out var fps) ||
        !double.IsFinite(fps) || fps is < 1 or > 10000)
    {
        Console.Error.WriteLine("FrameScope capture <pid> <seconds:1..3600> <targetFps> <PresentMon-2.6.1-x64.exe> | replay <directory>");
        return 1;
    }

    using var binary = File.OpenRead(tool);
    if (Convert.ToHexString(SHA256.HashData(binary)) != "809C339627136CB618B1C702A330045614D90BED42A9A4C74F0D817D8142845A")
        throw new InvalidDataException("Expected official PresentMon 2.6.1 x64 SHA-256.");
    using var game = Process.GetProcessById(pid);
    if (game.HasExited) throw new InvalidOperationException("Target exited.");
    var session = new Session(1, Guid.NewGuid(), pid, game.StartTime.ToUniversalTime(), DateTime.UtcNow,
        Stopwatch.GetTimestamp(), Stopwatch.Frequency, fps, "PresentMon/2.6.1 + ProcessThread", null);
    var directory = Directory.CreateDirectory(Path.Combine("captures", session.Id.ToString("N"))).FullName;
    Console.WriteLine(directory);
    var manifest = Path.Combine(directory, "session.json");
    File.WriteAllText(manifest, JsonSerializer.Serialize(session));
    var start = new ProcessStartInfo(Path.GetFullPath(tool))
    {
        UseShellExecute = false, RedirectStandardError = true,
        ArgumentList = { "--process_id", pidText, "--session_name", $"FrameScope-{session.Id:N}",
            "--timed", seconds.ToString(), "--terminate_after_timed", "--terminate_on_proc_exit",
            "--no_console_stats", "--no_track_input", "--qpc_time", "--track_frame_type",
            "--output_file", Path.Combine(directory, "frames.csv") }
    };
    using var writer = new StreamWriter(Path.Combine(directory, "threads.jsonl"));
    using var monitor = Process.Start(start) ?? throw new InvalidOperationException("PresentMon failed to start.");
    var diagnostics = monitor.StandardError.ReadToEndAsync();
    while (!monitor.HasExited && !game.HasExited)
    {
        var begin = Stopwatch.GetTimestamp();
        game.Refresh();
        var samples = new List<ThreadSample>();
        int skipped = 0;
        foreach (ProcessThread thread in game.Threads)
        {
            using (thread)
            try
            {
                var created = thread.StartTime.ToUniversalTime().Ticks;
                var cpu = thread.TotalProcessorTime.Ticks;
                samples.Add(new(Stopwatch.GetTimestamp(), thread.Id, created, cpu));
            }
            catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                skipped++;
            }
        }
        writer.WriteLine(JsonSerializer.Serialize(new Snapshot(begin, Stopwatch.GetTimestamp(), skipped, samples)));
        monitor.WaitForExit(250);
    }
    writer.Close();
    monitor.WaitForExit();
    var log = await diagnostics;
    File.WriteAllText(Path.Combine(directory, "presentmon.log"), log);
    Console.Error.Write(log);
    File.WriteAllText(manifest, JsonSerializer.Serialize(session with { ExitCode = monitor.ExitCode }));
    return Replay.Run(directory);
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}