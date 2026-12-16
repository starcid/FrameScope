namespace FrameScope;

public record Session(int Version, Guid Id, int Pid, DateTime ProcessStartUtc, DateTime AnchorUtc,
    long AnchorQpc, long Frequency, double TargetFps, string Source, int? ExitCode);
public record ThreadSample(long Qpc, int Tid, long CreatedUtcTicks, long Cpu100ns);
public record Snapshot(long BeginQpc, long EndQpc, int Unreadable, List<ThreadSample> Threads);
public record UploadChunk(Guid ProjectId, Guid SessionId, int Version, string Stream, long Sequence,
    long StartQpc, long EndQpc, string Compression, string Sha256, long Bytes);
public record Diagnosis(string Primary, string? Secondary, double? Confidence, string[] Evidence,
    string[] Sources, string Completeness);
public record StackSample(long Qpc, int Tid, long CreatedUtcTicks, ulong[] Addresses);