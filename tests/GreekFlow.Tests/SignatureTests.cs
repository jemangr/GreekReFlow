using System.Text;
using System.Text.Json;
using GreekFlow.Core.Updates;

namespace GreekFlow.Tests;

/// <summary>Updates signed with a key that is not on GitHub.</summary>
public class SignatureTests
{
    // Made with the openssl commands of tools/signing, with a key made for this test only.
    private const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEKrty5s+m0rbVJm3VGgtztYQ/f6SFzH6iZ24pltOHHzgV+R5rjjOmXAMeMaZcAXz1Ftauo5TOPiznT6CLLCOUTQ==";
    private const string Signature = "MEUCIHYY9Gh9bX9fAbjuHeubeYFRk+V311w/Jks/l9kowhwlAiEAoSsd0Xi5LWPpqWXNfIqweorBNzkJZtTCzl93vyOpqTM=";
    private static readonly byte[] Checksums = Encoding.UTF8.GetBytes("abc  GreekReFlow-1.4.0-win-x64.zip\n");
    private const string OtherKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEaxfR8uEsQkf4vOblY6RA8ncDfYEt6zOg9KE5RdiYwpZP40Li/hp/m47n60p8D54WK84zV2sxXs7LtkBoN79R9Q==";

    [Fact]
    public void OnlyTheKeysOwnSignatureOfTheseBytesCounts()
    {
        Assert.True(ReleaseSignature.IsValid(Checksums, Signature, new[] { PublicKey }));
        Assert.True(ReleaseSignature.IsValid(Checksums, Signature + "\n", new[] { OtherKey, PublicKey })); // while keys change
        Assert.False(ReleaseSignature.IsValid(Encoding.UTF8.GetBytes("abd  GreekReFlow-1.4.0-win-x64.zip\n"), Signature, new[] { PublicKey }));
        Assert.False(ReleaseSignature.IsValid(Checksums, Signature, new[] { OtherKey }));
        Assert.False(ReleaseSignature.IsValid(Checksums, Signature, Array.Empty<string>()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not base64!")]
    [InlineData("AAAA")]
    [InlineData("<html>Not found</html>")]
    public void AnythingElseIsNoSignature(string signature) =>
        Assert.False(ReleaseSignature.IsValid(Checksums, signature, new[] { PublicKey }));

    [Fact]
    public void AReleaseWithoutItsSignatureIsNotOffered()
    {
        Assert.Null(Read("GreekReFlow-1.4.0-win-x64.zip", "SHA256SUMS.txt"));
        Assert.EndsWith("SHA256SUMS.txt.sig", Read("GreekReFlow-1.4.0-win-x64.zip", "SHA256SUMS.txt", "SHA256SUMS.txt.sig")!.SignatureUrl);
        // The zip whose name says no version could be an old one, signed back then.
        Assert.Null(Read("GreekReFlow-win-x64.zip", "SHA256SUMS.txt", "SHA256SUMS.txt.sig"));
    }

    private static ReleaseInfo? Read(params string[] files)
    {
        const string prefix = "https://github.com/Joji228/GreekReFlow/releases/download/";
        string assets = string.Join(",", files.Select(f => $"{{\"name\":\"{f}\",\"browser_download_url\":\"{prefix}v1.4.0/{f}\"}}"));
        using JsonDocument json = JsonDocument.Parse($"{{\"tag_name\":\"v1.4.0\",\"assets\":[{assets}]}}");
        return ReleaseFeed.Read(json.RootElement, new Version(1, 3, 3), prefix, signed: true);
    }
}
