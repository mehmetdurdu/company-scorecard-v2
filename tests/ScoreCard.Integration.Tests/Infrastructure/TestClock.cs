namespace ScoreCard.Integration.Tests.Infrastructure;

/// <summary>
/// The app's clock under test (docs/testing.md, Determinism). Unlike FakeTimeProvider it can be set
/// back, because one host is shared by every test and each test starts at the same instant.
/// </summary>
public sealed class TestClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Set(DateTimeOffset value) => _now = value;

    public void Advance(TimeSpan by) => _now += by;
}
