using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using QRCoder;

namespace DocReviewer.Api.Services;

public interface IAuthenticatorTotpService
{
    string CreateSecret();
    string ProtectSecret(string secret);
    string UnprotectSecret(string protectedSecret);
    string CreateProvisioningUri(string secret, string email);
    string CreateQrCodeDataUrl(string provisioningUri);
    bool TryVerifyCode(
        string secret,
        string? code,
        long? lastAcceptedTimeStep,
        out long matchedTimeStep);
}

public sealed class AuthenticatorTotpService : IAuthenticatorTotpService
{
    private const int SecretLength = 20;
    private const int TimeStepSeconds = 30;
    private const int AllowedClockSkewSteps = 2;
    private const int CodeLength = 6;
    private const string Issuer = "NIS2 Dokumentumelemző";
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private readonly IDataProtector _secretProtector;

    public AuthenticatorTotpService(IDataProtectionProvider dataProtectionProvider)
    {
        _secretProtector = dataProtectionProvider.CreateProtector(
            "DocReviewer.AuthenticatorSecret.v1");
    }

    public string CreateSecret() =>
        EncodeBase32(RandomNumberGenerator.GetBytes(SecretLength));

    public string ProtectSecret(string secret) =>
        _secretProtector.Protect(secret);

    public string UnprotectSecret(string protectedSecret) =>
        _secretProtector.Unprotect(protectedSecret);

    public string CreateProvisioningUri(string secret, string email)
    {
        var keyIdentifier = secret[^4..];
        var label = Uri.EscapeDataString(
            $"{Issuer}:{email} [{keyIdentifier}]");
        return $"otpauth://totp/{label}?secret={secret}&issuer={Uri.EscapeDataString(Issuer)}&algorithm=SHA1&digits=6&period=30";
    }

    public string CreateQrCodeDataUrl(string provisioningUri)
    {
        using var generator = new QRCodeGenerator();
        using var qrCodeData = generator.CreateQrCode(
            provisioningUri,
            QRCodeGenerator.ECCLevel.Q);
        var qrCode = new PngByteQRCode(qrCodeData);
        var pngBytes = qrCode.GetGraphic(pixelsPerModule: 10);
        return $"data:image/png;base64,{Convert.ToBase64String(pngBytes)}";
    }

    public bool TryVerifyCode(
        string secret,
        string? code,
        long? lastAcceptedTimeStep,
        out long matchedTimeStep)
    {
        matchedTimeStep = 0;
        if (code is null ||
            code.Length != CodeLength ||
            code.Any(character => character is < '0' or > '9'))
        {
            return false;
        }

        byte[] key;
        try
        {
            key = DecodeBase32(secret);
        }
        catch (FormatException)
        {
            return false;
        }

        var currentStep = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / TimeStepSeconds;
        for (var step = currentStep - AllowedClockSkewSteps;
             step <= currentStep + AllowedClockSkewSteps;
             step++)
        {
            if (step < 0 || (lastAcceptedTimeStep.HasValue && step <= lastAcceptedTimeStep.Value))
            {
                continue;
            }

            var expected = CreateCode(key, step);
            if (CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(expected),
                    Encoding.ASCII.GetBytes(code)))
            {
                matchedTimeStep = step;
                return true;
            }
        }

        return false;
    }

    private static string CreateCode(byte[] key, long timeStep)
    {
        Span<byte> counter = stackalloc byte[sizeof(long)];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counter, timeStep);
        var hash = HMACSHA1.HashData(key, counter);
        var offset = hash[^1] & 0x0f;
        var binaryCode =
            ((hash[offset] & 0x7f) << 24) |
            ((hash[offset + 1] & 0xff) << 16) |
            ((hash[offset + 2] & 0xff) << 8) |
            (hash[offset + 3] & 0xff);
        return (binaryCode % 1_000_000).ToString("D6");
    }

    private static string EncodeBase32(ReadOnlySpan<byte> data)
    {
        var result = new StringBuilder((data.Length * 8 + 4) / 5);
        var buffer = 0;
        var bitsInBuffer = 0;
        foreach (var value in data)
        {
            buffer = (buffer << 8) | value;
            bitsInBuffer += 8;
            while (bitsInBuffer >= 5)
            {
                result.Append(Base32Alphabet[(buffer >> (bitsInBuffer - 5)) & 31]);
                bitsInBuffer -= 5;
            }
        }

        if (bitsInBuffer > 0)
        {
            result.Append(Base32Alphabet[(buffer << (5 - bitsInBuffer)) & 31]);
        }

        return result.ToString();
    }

    private static byte[] DecodeBase32(string value)
    {
        var result = new List<byte>(value.Length * 5 / 8);
        var buffer = 0;
        var bitsInBuffer = 0;
        foreach (var character in value)
        {
            var index = Base32Alphabet.IndexOf(char.ToUpperInvariant(character));
            if (index < 0)
            {
                throw new FormatException("Invalid Base32 secret.");
            }

            buffer = (buffer << 5) | index;
            bitsInBuffer += 5;
            if (bitsInBuffer >= 8)
            {
                result.Add((byte)(buffer >> (bitsInBuffer - 8)));
                bitsInBuffer -= 8;
            }
        }

        return result.ToArray();
    }
}
