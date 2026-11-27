using System.Security.Cryptography;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

public static class ConfirmationToken
{
    public const int ByteCount = 32;

    public static byte[] New() => RandomNumberGenerator.GetBytes(ByteCount);

    public static string Encode(byte[] token) =>
        Convert.ToBase64String(token)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

    public static byte[]? Decode(string? encoded)
    {
        if (string.IsNullOrEmpty(encoded))
        {
            return null;
        }

        var padded = encoded.Replace('-', '+').Replace('_', '/');

        switch (padded.Length % 4)
        {
            case 0:
                break;
            case 2:
                padded += "==";
                break;
            case 3:
                padded += "=";
                break;
            default:
                return null;
        }

        try
        {
            return Convert.FromBase64String(padded);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
