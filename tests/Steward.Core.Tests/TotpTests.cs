using System.Security.Cryptography;
using System.Text;

namespace Steward.Core.Tests;

public sealed class TotpTests
{
    [Theory]
    [InlineData(59L, "94287082", "46119246", "90693936")]
    [InlineData(1111111109L, "07081804", "68084774", "25091201")]
    [InlineData(1111111111L, "14050471", "67062674", "99943326")]
    [InlineData(1234567890L, "89005924", "91819424", "93441116")]
    [InlineData(2000000000L, "69279037", "90698825", "38618901")]
    [InlineData(20000000000L, "65353130", "77737706", "47863826")]
    public void Codes_match_the_rfc_6238_appendix_b_vectors(long seconds, string sha1, string sha256, string sha512)
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(seconds);

        Assert.Equal(sha1, new Totp(Encoding.ASCII.GetBytes("12345678901234567890"), 8, 30, HashAlgorithmName.SHA1).Code(now));
        Assert.Equal(sha256, new Totp(Encoding.ASCII.GetBytes("12345678901234567890123456789012"), 8, 30, HashAlgorithmName.SHA256).Code(now));
        Assert.Equal(sha512, new Totp(Encoding.ASCII.GetBytes("1234567890123456789012345678901234567890123456789012345678901234"), 8, 30, HashAlgorithmName.SHA512).Code(now));
    }

    [Fact]
    public void Base32_seed_parses_with_the_defaults()
    {
        var totp = Totp.Parse("gezd gnbv gy3t qojq gezd gnbv gy3t qojq")!;

        Assert.Equal("12345678901234567890", Encoding.ASCII.GetString(totp.Key));
        Assert.Equal((6, 30, HashAlgorithmName.SHA1), (totp.Digits, totp.Period, totp.Algorithm));
        Assert.Equal("287082", totp.Code(DateTimeOffset.FromUnixTimeSeconds(59)));
    }

    [Fact]
    public void Otpauth_uri_reads_secret_digits_period_and_algorithm()
    {
        var totp = Totp.Parse("otpauth://totp/RestedXP:hoobi?secret=GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ&issuer=RestedXP&algorithm=SHA1&digits=8&period=60")!;

        Assert.Equal((8, 60, HashAlgorithmName.SHA1), (totp.Digits, totp.Period, totp.Algorithm));
        Assert.Equal("12345678901234567890", Encoding.ASCII.GetString(totp.Key));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not base32!")]
    [InlineData("otpauth://hotp/x?secret=GEZDGNBV")]
    [InlineData("otpauth://totp/x?issuer=RestedXP")]
    [InlineData("otpauth://totp/x?secret=GEZDGNBV&algorithm=MD5")]
    public void Unusable_input_is_not_a_secret(string? input) => Assert.Null(Totp.Parse(input));

    [Theory]
    [InlineData(0L, 0)]
    [InlineData(27L, 0)]
    [InlineData(28L, 2)]
    [InlineData(29L, 1)]
    public void Code_waits_for_the_next_step_when_under_three_seconds_remain(long seconds, int wait) =>
        Assert.Equal(
            TimeSpan.FromSeconds(wait),
            new Totp([1], 6, 30, HashAlgorithmName.SHA1).WaitBeforeSubmit(DateTimeOffset.FromUnixTimeSeconds(seconds)));
}
