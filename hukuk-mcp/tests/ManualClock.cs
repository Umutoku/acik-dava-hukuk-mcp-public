internal sealed class ManualClock : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => Now;
    internal DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
}
