using FluentValidation;
using Mediator;
using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Behaviors;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Tests;

public class PipelineBehaviorTests
{
    public sealed record OwnerOnly(string Name) : IQuery<Result<string>>, IAuthorizedRequest
    {
        public static IReadOnlyCollection<Role> AllowedRoles => [Role.Owner];
    }

    private sealed class NameRequired : AbstractValidator<OwnerOnly>
    {
        public NameRequired() => RuleFor(x => x.Name).NotEmpty();
    }

    private sealed class FakeUser(bool authenticated, Role role, Guid tenant) : ICurrentUser
    {
        public bool IsAuthenticated => authenticated;

        public Guid UserId => Guid.CreateVersion7();

        public Guid TenantId => tenant;

        public Role Role => role;

        public string DisplayName => "Test";
    }

    private static ValueTask<Result<string>> Reached(OwnerOnly message, CancellationToken ct) =>
        ValueTask.FromResult(Result<string>.Success("handled"));

    [Fact]
    public async Task Authorization_Unauthenticated_ReturnsUnauthorized()
    {
        var behavior = new AuthorizationBehavior<OwnerOnly, Result<string>>(new FakeUser(false, Role.Owner, Guid.CreateVersion7()));

        var result = await behavior.Handle(new OwnerOnly("x"), Reached, CancellationToken.None);

        result.Error!.Kind.ShouldBe(ErrorKind.Unauthorized);
    }

    [Theory]
    [InlineData(Role.Sales)]
    [InlineData(Role.Finance)]
    [InlineData(Role.Viewer)]
    public async Task Authorization_RoleNotAllowed_ReturnsForbidden(Role role)
    {
        var behavior = new AuthorizationBehavior<OwnerOnly, Result<string>>(new FakeUser(true, role, Guid.CreateVersion7()));

        var result = await behavior.Handle(new OwnerOnly("x"), Reached, CancellationToken.None);

        result.Error!.Kind.ShouldBe(ErrorKind.Forbidden);
    }

    [Fact]
    public async Task Authorization_AllowedRole_ReachesHandler()
    {
        var behavior = new AuthorizationBehavior<OwnerOnly, Result<string>>(new FakeUser(true, Role.Owner, Guid.CreateVersion7()));

        var result = await behavior.Handle(new OwnerOnly("x"), Reached, CancellationToken.None);

        result.Value.ShouldBe("handled");
    }

    [Fact]
    public async Task Tenant_EmptyTenant_ReturnsUnauthorized()
    {
        var behavior = new TenantBehavior<OwnerOnly, Result<string>>(new FakeUser(true, Role.Owner, Guid.Empty));

        var result = await behavior.Handle(new OwnerOnly("x"), Reached, CancellationToken.None);

        result.Error!.Code.ShouldBe("auth/no-tenant");
    }

    [Fact]
    public async Task Validation_Invalid_ReturnsFieldErrorsWithoutReachingHandler()
    {
        var behavior = new ValidationBehavior<OwnerOnly, Result<string>>([new NameRequired()]);

        var result = await behavior.Handle(new OwnerOnly(""), Reached, CancellationToken.None);

        result.Error!.Kind.ShouldBe(ErrorKind.Validation);
        result.Error.FieldErrors!.Keys.ShouldContain("Name");
    }
}
