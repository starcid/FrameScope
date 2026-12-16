using System.Text.Json;
using Microsoft.VisualBasic.FileIO;

namespace FrameScope;

static class Replay
{
    public static int Run(string directory)
    {
        var session = JsonSerializer.Deserialize<Session>(File.ReadAllText(Path.Combine(directory, "session.json")));
        if (session is not { Version: 1, ExitCode: 0, Frequency: > 0, TargetFps: > 0 })
            throw new InvalidDataException("Unsupported or unfinished session. Check presentmon.log.");
        var budget = 1000 / session.TargetFps;
        var totals = new Dictionary<(int Tid, long Created), long>();
        var previous = new Dictionary<(int, long), long>();
        long unreadable = 0;
        foreach (var line in File.ReadLines(Path.Combine(directory, "threads.jsonl")))
        {
            var snapshot = JsonSerializer.Deserialize<Snapshot>(line) ?? throw new InvalidDataException();
            unreadable += snapshot.Unreadable;
            foreach (var sample in snapshot.Threads)
            {
                var key = (sample.Tid, sample.CreatedUtcTicks);
                if (previous.TryGetValue(key, out var last) && sample.Cpu100ns >= last)
                    totals[key] = totals.GetValueOrDefault(key) + sample.Cpu100ns - last;
                previous[key] = sample.Cpu100ns;
            }
        }
        Console.WriteLine($"Thread CPU deltas: {totals.Count} threads, {unreadable} unreadable observations");
        foreach (var pair in totals.OrderByDescending(item => item.Value).Take(5))
            Console.WriteLine($"TID {pair.Key.Tid} CPU {pair.Value / 10000d:F3} ms (session sample span)");

        var file = Path.Combine(directory, "frames.csv");
        if (!File.Exists(file)) throw new InvalidDataException("No frames.csv. Check PID, presentation activity and ETW permissions.");
        using var csv = new TextFieldParser(file);
        csv.SetDelimiters(",");
        var header = csv.ReadFields() ?? throw new InvalidDataException("Empty CSV.");
        int Column(string name) => Array.IndexOf(header, name) is >= 0 and var index ? index : throw new InvalidDataException($"Missing {name}");
        int pid = Column("ProcessID"), chain = Column("SwapChainAddress"), type = Column("FrameType"),
            interval = Column("MsBetweenPresents"), gpu = Column("MsGPUBusy"), time = Column("TimeInQPC");
        var groups = new Dictionary<(string Chain, string Type), Stats>();
        while (csv.ReadFields() is { } row)
        {
            if (row.Length != header.Length || int.Parse(row[pid]) != session.Pid || long.Parse(row[time]) <= 0)
                throw new InvalidDataException($"Invalid frame near line {csv.LineNumber}");
            var key = (row[chain], row[type]);
            if (!groups.TryGetValue(key, out var stats)) groups[key] = stats = new();
            stats.Rows++;
            if (double.TryParse(row[interval], out var ms) && double.IsFinite(ms) && ms > 0)
            {
                stats.Intervals++;
                stats.IntervalMs += ms;
            }
            if (double.TryParse(row[gpu], out var busy) && double.IsFinite(busy) && busy >= 0)
            {
                stats.GpuCount++;
                stats.GpuMs += busy;
            }
        }
        Console.WriteLine($"Target budget {budget:F3} ms; bottleneck UNKNOWN; ETW loss unknown");
        foreach (var (key, stats) in groups)
        {
            var intervalText = stats.Intervals == 0 ? "NA" : $"{stats.IntervalMs / stats.Intervals:F3} ms";
            var mean = stats.GpuMs / stats.GpuCount;
            var gpuText = stats.GpuCount == 0 ? "NA" : $"{mean:F3} ms, budget {100 * mean / budget:F1}%, time left {budget - mean:F3} ms";
            Console.WriteLine($"{key.Chain} {key.Type} rows={stats.Rows} mean Present interval[{stats.Intervals}]={intervalText} mean GPU Busy[{stats.GpuCount}]={gpuText}");
        }
        return totals.Count > 0 && groups.Values.Any(stats => stats.Intervals > 0 && stats.GpuCount > 0) ? 0 : 2;
    }

    sealed class Stats
    {
        public int Rows, Intervals, GpuCount;
        public double IntervalMs, GpuMs;
    }
}