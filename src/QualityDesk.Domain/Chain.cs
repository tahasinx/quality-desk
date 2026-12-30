using System.Security.Cryptography;
using System.Text;

namespace QualityDesk.Domain;

/// <summary>
/// Ties each line of the record to the one before it. Whoever changes, removes or slips in a line, even with full
/// access to the database, breaks every hash after it.
/// </summary>
public static class Chain
{
    public const string Start = "0000000000000000000000000000000000000000000000000000000000000000";

    public static string Next(string before, long number, DateTimeOffset at, string by, string action, string subject, IEnumerable<string> values)
    {
        var text = new StringBuilder();
        // Each part carries its length, so that moving a letter from one field to the next gives another hash.
        foreach (var part in (string[])[before, number.ToString(System.Globalization.CultureInfo.InvariantCulture), at.ToUnixTimeMilliseconds().ToString(System.Globalization.CultureInfo.InvariantCulture), by, action, subject, .. values])
            text.Append(part.Length).Append(':').Append(part);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }
}
