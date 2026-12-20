using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using ScoreCard.Domain.Common;
using ScoreCard.Infrastructure.Identity;
using ScoreCard.Integration.Tests.Infrastructure;

namespace ScoreCard.Integration.Tests;

public class LoginServiceTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    private const string Wrong = "definitely-wrong-1";

    private async Task<Result<TokenPair>> AttemptAsync(string password)
    {
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<LoginService>().SignInAsync(BoreasOwner, password, CancellationToken.None);
    }

    private async Task FailTimesAsync(int times)
    {
        for (var i = 0; i < times; i++)
        {
            (await AttemptAsync(Wrong)).Error!.Code.ShouldBe("auth/invalid-credentials");
            Fixture.Clock.Advance(TimeSpan.FromSeconds(30));
        }
    }

    [Fact]
    public async Task Login_FourFailures_NotLocked()
    {
        await FailTimesAsync(4);

        (await AttemptAsync(ApiFixture.DemoPassword)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Login_FifthFailure_Locks()
    {
        await FailTimesAsync(4);

        (await AttemptAsync(Wrong)).Error!.Code.ShouldBe("auth/locked-out");
        (await AttemptAsync(ApiFixture.DemoPassword)).Error!.Code.ShouldBe("auth/locked-out");
        Fixture.Clock.Advance(TimeSpan.FromMinutes(14));
        (await AttemptAsync(ApiFixture.DemoPassword)).Error!.Code.ShouldBe("auth/locked-out");
    }

    [Fact]
    public async Task Login_AfterLockoutWindow_Succeeds()
    {
        await FailTimesAsync(4);
        (await AttemptAsync(Wrong)).Error!.Code.ShouldBe("auth/locked-out");

        Fixture.Clock.Advance(TimeSpan.FromMinutes(15));

        (await AttemptAsync(ApiFixture.DemoPassword)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Login_SuccessResetsCounter()
    {
        await FailTimesAsync(4);
        (await AttemptAsync(ApiFixture.DemoPassword)).IsSuccess.ShouldBeTrue();

        await FailTimesAsync(4);

        (await AttemptAsync(ApiFixture.DemoPassword)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Login_FailuresOlderThanWindow_DoNotCount()
    {
        await FailTimesAsync(4);
        Fixture.Clock.Advance(TimeSpan.FromMinutes(15));

        (await AttemptAsync(Wrong)).Error!.Code.ShouldBe("auth/invalid-credentials");
        (await AttemptAsync(ApiFixture.DemoPassword)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Login_ParallelFailures_StillLock()
    {
        // Review 0001, H-1: a burst of parallel guesses must not share one stale failure count.
        var attempts = Enumerable.Range(0, 12).Select(_ => LoginAsync(NewClient(), BoreasOwner, Wrong));
        await Task.WhenAll(attempts);

        (await AttemptAsync(ApiFixture.DemoPassword)).Error!.Code.ShouldBe("auth/locked-out");
    }

    [Fact]
    public async Task Login_UnknownEmail_VerifiesDummyHash()
    {
        var hasher = new CountingHasher();
        await using var factory = Fixture.Factory.WithWebHostBuilder(b =>
            b.ConfigureServices(s => s.AddSingleton<IPasswordHasher<AppUser>>(hasher)));
        await using var scope = factory.Services.CreateAsyncScope();
        var login = scope.ServiceProvider.GetRequiredService<LoginService>();

        var result = await login.SignInAsync("kimse@boreas.example", Wrong, CancellationToken.None);

        result.Error!.Code.ShouldBe("auth/invalid-credentials");
        hasher.Verifications.ShouldBe(1);
    }

    private sealed class CountingHasher : IPasswordHasher<AppUser>
    {
        private readonly PasswordHasher<AppUser> _inner = new();

        public int Verifications { get; private set; }

        public string HashPassword(AppUser user, string password) => _inner.HashPassword(user, password);

        public PasswordVerificationResult VerifyHashedPassword(AppUser user, string hashedPassword, string providedPassword)
        {
            Verifications++;
            return _inner.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }
}
