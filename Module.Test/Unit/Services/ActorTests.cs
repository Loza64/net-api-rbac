using Module.Application.Common;

namespace Module.Test.Unit.Services;

[Trait("Category", "security")]
public class ActorTests
{
    private static Actor ActorWith(int level, params string[] permissions) =>
        new(1, level, permissions.ToHashSet());

    [Theory]
    [Trait("Category", "positive")]
    [InlineData(100, 99)]
    [InlineData(50, 49)]
    [InlineData(50, 0)]
    [InlineData(1, 0)]
    public void EnsureCanManageLevel_allows_lower_levels(int actorLevel, int targetLevel)
    {
        var exception = Record.Exception(() => ActorWith(actorLevel).EnsureCanManageLevel(targetLevel));

        Assert.Null(exception);
    }

    [Theory]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    [InlineData(50, 50)]
    [InlineData(50, 51)]
    [InlineData(50, 100)]
    [InlineData(0, 0)]
    [InlineData(100, 100)]
    public void EnsureCanManageLevel_rejects_same_or_higher_levels(int actorLevel, int targetLevel)
    {
        var exception = Assert.Throws<AppException>(() => ActorWith(actorLevel).EnsureCanManageLevel(targetLevel));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    [Trait("Category", "positive")]
    public void EnsureCanGrant_allows_permissions_the_actor_has()
    {
        var actor = ActorWith(50, "users.read", "users.manage", "roles.read");

        var exception = Record.Exception(() => actor.EnsureCanGrant(["users.read", "roles.read"]));

        Assert.Null(exception);
    }

    [Fact]
    [Trait("Category", "boundary")]
    public void EnsureCanGrant_allows_granting_nothing()
    {
        var exception = Record.Exception(() => ActorWith(50).EnsureCanGrant([]));

        Assert.Null(exception);
    }

    [Fact]
    [Trait("Category", "negative")]
    public void EnsureCanGrant_rejects_and_lists_every_missing_permission_sorted()
    {
        var actor = ActorWith(50, "users.read");

        var exception = Assert.Throws<AppException>(() =>
            actor.EnsureCanGrant(["users.read", "system.read", "roles.manage"]));

        Assert.Equal(403, exception.StatusCode);
        Assert.EndsWith("roles.manage, system.read", exception.Message);
    }
}
