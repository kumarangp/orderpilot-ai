using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace OrderPilot.Api.Mcp;

// Who may call /mcp:
//   - no Mcp:ApiKey configured -> only this machine (loopback), so nothing on the network can reach it;
//   - Mcp:ApiKey configured    -> anyone sending "Authorization: Bearer <key>" (needed for Docker).
// Pure function, so it is unit-tested.
public static class McpAccess
{
    public static bool IsAllowed(string? configuredKey, string? authorizationHeader, IPAddress? remoteIp)
    {
        if (string.IsNullOrWhiteSpace(configuredKey))
            return remoteIp is not null && IPAddress.IsLoopback(remoteIp);

        const string prefix = "Bearer ";
        if (authorizationHeader is null || !authorizationHeader.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        // Constant-time compare, so response timing can't reveal how much of the key was right.
        var given = Encoding.UTF8.GetBytes(authorizationHeader[prefix.Length..].Trim());
        var expected = Encoding.UTF8.GetBytes(configuredKey);
        return CryptographicOperations.FixedTimeEquals(given, expected);
    }
}
