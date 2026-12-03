using EduHub.Services.Abstractions;
using EduHub.Services.Authorization;
using EduHub.Services.Exceptions;
using NSubstitute;

namespace EduHub.Tests.Unit.Authorization;

public class OwnershipGuardTests
{
    [Fact]
    public void Owner_is_allowed()
    {
        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.UserId.Returns(7);

        OwnershipGuard.EnsureOwner(7, caller);
    }

    [Fact]
    public void Another_user_gets_not_found_not_forbidden()
    {
        // NotFound (not Forbidden) so foreign IDs cannot be distinguished from missing ones (IDOR).
        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.UserId.Returns(8);

        Assert.Throws<NotFoundException>(() => OwnershipGuard.EnsureOwner(7, caller));
    }

    [Fact]
    public void Anonymous_caller_gets_not_found()
    {
        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(false);
        caller.UserId.Returns((int?)null);

        Assert.Throws<NotFoundException>(() => OwnershipGuard.EnsureOwner(7, caller));
    }
}
