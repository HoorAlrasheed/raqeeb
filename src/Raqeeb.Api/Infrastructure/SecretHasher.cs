using System.Security.Cryptography;
using System.Text;

namespace Raqeeb.Api.Infrastructure;

/// <summary>
/// Creates and hashes high-entropy secrets (API keys and refresh tokens).
/// </summary>
/// <remarks>
/// These secrets are 256-bit random values, so a fast SHA-256 hash is enough: there is nothing to
/// brute-force. Slow hashes like bcrypt are for low-entropy secrets such as passwords, which
/// ASP.NET Core Identity already handles.
/// </remarks>
public static class SecretHasher
{
    public static string NewSecret(string prefix) =>
        prefix + Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string secret) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
