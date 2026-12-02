using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace Steward.Core;

public sealed record Totp(byte[] Key, int Digits, int Period, HashAlgorithmName Algorithm)
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static Totp? Parse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var text = input.Trim();
        if (!text.StartsWith("otpauth://", StringComparison.OrdinalIgnoreCase))
        {
            return Base32(text) is { Length: > 0 } seed ? new Totp(seed, 6, 30, HashAlgorithmName.SHA1) : null;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || !string.Equals(uri.Host, "totp", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .ToDictionary(pair => pair[0].ToUpperInvariant(), pair => pair.Length > 1 ? Uri.UnescapeDataString(pair[1]) : string.Empty);
        var digits = query.TryGetValue("DIGITS", out var d) ? int.TryParse(d, out var n) ? n : 0 : 6;
        var period = query.TryGetValue("PERIOD", out var p) ? int.TryParse(p, out var s) ? s : 0 : 30;
        HashAlgorithmName? algorithm = (query.GetValueOrDefault("ALGORITHM") ?? "SHA1").ToUpperInvariant() switch
        {
            "SHA1" => HashAlgorithmName.SHA1,
            "SHA256" => HashAlgorithmName.SHA256,
            "SHA512" => HashAlgorithmName.SHA512,
            _ => null,
        };
        return query.TryGetValue("SECRET", out var secret) && Base32(secret) is { Length: > 0 } key
            && digits is >= 6 and <= 8 && period > 0 && algorithm is { } name
            ? new Totp(key, digits, period, name)
            : null;
    }

    public static byte[]? Base32(string text)
    {
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in text.ToUpperInvariant())
        {
            if (c is ' ' or '-' or '=')
            {
                continue;
            }

            var value = Base32Alphabet.IndexOf(c, StringComparison.Ordinal);
            if (value < 0)
            {
                return null;
            }

            buffer = (buffer << 5) | value;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)(buffer >> bits));
                buffer &= (1 << bits) - 1;
            }
        }

        return [.. bytes];
    }

    [SuppressMessage("Security", "CA5350", Justification = "RFC 6238 authenticator apps default to HMAC-SHA1, so the code has to match it")]
    public string Code(DateTimeOffset now)
    {
        var counter = BitConverter.GetBytes(now.ToUnixTimeSeconds() / Period);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(counter);
        }

        var hash = Algorithm == HashAlgorithmName.SHA256 ? HMACSHA256.HashData(Key, counter)
            : Algorithm == HashAlgorithmName.SHA512 ? HMACSHA512.HashData(Key, counter)
            : HMACSHA1.HashData(Key, counter);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % (int)Math.Pow(10, Digits)).ToString(new string('0', Digits), System.Globalization.CultureInfo.InvariantCulture);
    }

    public TimeSpan WaitBeforeSubmit(DateTimeOffset now)
    {
        var left = Period - (now.ToUnixTimeSeconds() % Period);
        return left < 3 ? TimeSpan.FromSeconds(left) : TimeSpan.Zero;
    }
}
