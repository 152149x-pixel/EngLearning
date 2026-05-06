using System.Security.Cryptography;
using System.Text;

namespace EngLearning.Api.Security;

public sealed class SessionTokenService
{
    public string CreateToken()
    {
        return Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
    }

    public string HashToken(string token)
    {
        var tokenBytes = Encoding.UTF8.GetBytes(token);
        var hashBytes = SHA256.HashData(tokenBytes);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}
