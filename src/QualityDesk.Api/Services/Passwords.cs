using QualityDesk.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace QualityDesk.Api.Services;

/// <summary>ASP.NET Core Identity's own hashing, so no password is ever kept in a readable form.</summary>
public static class Passwords
{
    private static readonly PasswordHasher<User> Hasher = new();
    private static readonly string Nobody = Hasher.HashPassword(null!, Guid.NewGuid().ToString());

    public static string Hash(User user, string password) => Hasher.HashPassword(user, password);

    /// <summary>Does the same amount of work for an unknown address, so the reply time does not reveal who has an account.</summary>
    public static bool Verify(User? user, string password) =>
        Hasher.VerifyHashedPassword(user!, user?.PasswordHash ?? Nobody, password) != PasswordVerificationResult.Failed && user is not null;
}
