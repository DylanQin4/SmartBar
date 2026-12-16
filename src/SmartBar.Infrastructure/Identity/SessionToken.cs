using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace SmartBar.Infrastructure.Identity;

public static class SessionToken
{
    public const string CookieName = "sb_session";
    public const string SessionIdClaim = "sid";
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(2);
    public static readonly TimeSpan AbsoluteLifetime = TimeSpan.FromHours(16);
    public static readonly TimeSpan LastSeenResolution = TimeSpan.FromMinutes(1);

    public static string Generate() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
