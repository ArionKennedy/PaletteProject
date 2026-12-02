using Microsoft.EntityFrameworkCore;
using Palette.Api.Data;

namespace Backend.Features.Users;

public static class CurrentUserEndpointHelpers
{
    public static async Task<IResult> ForCurrentUser(PaletteDbContext db, UserService users,
        Func<Guid, Task<IResult>> action, CancellationToken cancellationToken)
    {
        var clerkId = users.GetCurrentClerkId();
        if (string.IsNullOrWhiteSpace(clerkId))
            return Results.Unauthorized();

        var userId = await db.Users.AsNoTracking()
            .Where(user => user.ClerkId == clerkId)
            .Select(user => (Guid?)user.UserId)
            .SingleOrDefaultAsync(cancellationToken);

        return userId is { } id
            ? await action(id)
            : Results.NotFound(new { message = "Your Palette profile is not set up yet." });
    }
}
