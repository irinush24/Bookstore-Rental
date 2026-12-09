using System.Security.Cryptography;
using System.Text;
using SharpQuest.Contracts;

namespace Capstone.Api;

/// <summary>
/// Reading is public; changing needs the key. The key the server expects comes from configuration
/// (user secrets on a laptop, the <c>Capstone__ApiKey</c> environment variable on a server) and from
/// nowhere else — there is deliberately no fallback string anywhere in this project.
/// </summary>
public static class ApiKey
{
    /// <summary>
    /// True only when a key is configured and the request carries exactly that key.
    /// No configured key means no change is ever allowed: a server that has lost its key locks up, not open.
    /// </summary>
    public static bool Allows(HttpRequest request, IConfiguration configuration)
    {
        var expected = configuration[ApiConventions.ApiKeySetting];
        if (string.IsNullOrEmpty(expected))
            return false;   // the classic bug is null == null; this line is the whole defence

        if (!request.Headers.TryGetValue(ApiConventions.ApiKeyHeader, out var sent) || sent.Count != 1)
            return false;

        // Constant-time, so how long the comparison takes says nothing about how much of a guess was right.
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(sent.ToString()),
            Encoding.UTF8.GetBytes(expected));
    }
}
