using ScreenClipboardAssistant.Application.Interfaces;
using ScreenClipboardAssistant.Application.Services;

namespace ScreenClipboardAssistant.Tests;

public sealed class PrivacyGuardServiceTests
{
    private readonly PrivacyGuardService _sut = new();

    [Theory]
    [InlineData("10000000146")]
    [InlineData("23456789060")]
    public void MaskText_ValidTckn_MasksWithNationalIdPlaceholder(string validTckn)
    {
        var input = $"TCKN: {validTckn} is registered.";

        var masked = _sut.MaskText(input, out var result);

        Assert.Equal("TCKN: [REDACTED: NATIONAL_ID] is registered.", masked);
        Assert.Equal(1, result.TotalCount);
        Assert.Equal(1, result.CategoryCounts[PrivacyCategory.Tckn]);
    }

    [Theory]
    [InlineData("10000000147")] // invalid d11
    [InlineData("10000000156")] // invalid d10
    [InlineData("01234567890")] // starts with zero
    [InlineData("12345678901")] // ordinary 11-digit number failing mod-10/11
    public void MaskText_InvalidOrOrdinaryElevenDigitNumber_DoesNotMask(string nonTcknNumber)
    {
        var input = $"Reference number: {nonTcknNumber}";

        var masked = _sut.MaskText(input, out var result);

        Assert.Equal(input, masked);
        Assert.False(result.HasFindings);
    }

    [Theory]
    [InlineData("TR330006100519786457841326")]
    [InlineData("TR33 0006 1005 1978 6457 8413 26")]
    [InlineData("TR200000000000000000000001")]
    public void MaskText_ValidTurkishIban_MasksWithIbanPlaceholder(string validIban)
    {
        var input = $"Send transfer to {validIban} for cloud hosting renewal.";

        var masked = _sut.MaskText(input, out var result);

        Assert.Equal("Send transfer to [REDACTED: IBAN] for cloud hosting renewal.", masked);
        Assert.Equal(1, result.TotalCount);
        Assert.Equal(1, result.CategoryCounts[PrivacyCategory.Iban]);
    }

    [Theory]
    [InlineData("TR340006100519786457841326")] // mod-97 != 1
    [InlineData("TR33000610051978645784132")]  // invalid TR length (25)
    public void MaskText_InvalidIban_DoesNotMask(string invalidIban)
    {
        var input = $"Code: {invalidIban}";

        var masked = _sut.MaskText(input, out var result);

        Assert.Equal(input, masked);
        Assert.False(result.HasFindings);
    }

    [Theory]
    [InlineData("4111-1111-1111-1111")]
    [InlineData("4111 1111 1111 1111")]
    public void MaskText_ValidCreditCard_MasksWithCardPlaceholder(string validCard)
    {
        var input = $"Card: {validCard}";

        var masked = _sut.MaskText(input, out var result);

        Assert.Equal("Card: [REDACTED: CARD]", masked);
        Assert.Equal(1, result.CategoryCounts[PrivacyCategory.CreditCard]);
    }

    [Theory]
    [InlineData("4111-1111-1111-1112")] // fails Luhn
    [InlineData("0000-0000-0000-0000")] // repeated digits rejected
    public void MaskText_InvalidCreditCard_DoesNotMask(string invalidCard)
    {
        var input = $"Number: {invalidCard}";

        var masked = _sut.MaskText(input, out var result);

        Assert.Equal(input, masked);
        Assert.False(result.HasFindings);
    }

    [Theory]
    [InlineData("user.name+tag@example.com")]
    [InlineData("support@screenclipboard.test")]
    [InlineData("ops@example.org")]
    public void MaskText_Email_MasksWithEmailPlaceholder(string email)
    {
        var input = $"Contact: {email}.";

        var masked = _sut.MaskText(input, out var result);

        Assert.Equal("Contact: [REDACTED: EMAIL].", masked);
        Assert.Equal(1, result.CategoryCounts[PrivacyCategory.Email]);
    }

    [Theory]
    [InlineData("+90 532 123 45 67")]
    [InlineData("0532 123 45 67")]
    [InlineData("0(532) 123-45-67")]
    [InlineData("0090 532 123 45 67")]
    public void MaskText_TurkishPhone_MasksWithPhonePlaceholder(string phone)
    {
        var input = $"Call {phone} now";

        var masked = _sut.MaskText(input, out var result);

        Assert.Equal("Call [REDACTED: PHONE] now", masked);
        Assert.Equal(1, result.CategoryCounts[PrivacyCategory.Phone]);
    }

    [Fact]
    public void MaskText_ApiKeysAndJwt_MasksAllWithApiKeyPlaceholder()
    {
        var googleStyleKey = "AIza" + new string('A', 35);
        var openAiStyleKey = "sk-" + new string('x', 24);
        var githubStyleKey = "ghp_" + new string('1', 36);
        var jwtToken = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJ0ZXN0In0.c2lnbmF0dXJlVG9rZW5WYWx1ZTEyMw";

        var input = $"Keys: {googleStyleKey} | {openAiStyleKey} | {githubStyleKey} | {jwtToken}";

        var masked = _sut.MaskText(input, out var result);

        Assert.Equal(
            "Keys: [REDACTED: API_KEY] | [REDACTED: API_KEY] | [REDACTED: API_KEY] | [REDACTED: API_KEY]",
            masked);
        Assert.Equal(4, result.TotalCount);
        Assert.Equal(4, result.CategoryCounts[PrivacyCategory.ApiKey]);
    }

    [Fact]
    public void MaskText_SecretAssignment_MasksOnlySecretValue()
    {
        var input = "password=SyntheticTestSecret123";

        var masked = _sut.MaskText(input, out var result);

        Assert.Equal("password=[REDACTED: SECRET]", masked);
        Assert.Equal(1, result.CategoryCounts[PrivacyCategory.Secret]);
    }

    [Theory]
    [InlineData("Alza" + "BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB", "[REDACTED: API_KEY]", PrivacyCategory.ApiKey)]
    [InlineData("passwd:ocrSecret9", "passwd:[REDACTED: SECRET]", PrivacyCategory.Secret)]
    [InlineData("0532 123 45 6O", "[REDACTED: PHONE]", PrivacyCategory.Phone)]
    public void MaskText_OcrModeEnabled_ToleratesCommonOcrConfusions(
        string ocrText,
        string expectedMasked,
        PrivacyCategory expectedCategory)
    {
        var masked = _sut.MaskText(ocrText, out var result, isOcr: true);

        Assert.Equal(expectedMasked, masked);
        Assert.True(result.HasFindings);
        Assert.True(result.CategoryCounts.TryGetValue(expectedCategory, out var count) && count == 1);
    }

    [Fact]
    public void MaskText_OcrModeWithPlainWords_DoesNotFalsePositiveAsPhone()
    {
        var input = "Hello World Office Tool";

        var masked = _sut.MaskText(input, out var result, isOcr: true);

        Assert.Equal(input, masked);
        Assert.False(result.HasFindings);
    }

    [Fact]
    public void ScanText_CategoryTogglesDisabled_SkipsDisabledCategories()
    {
        var googleStyleKey = "AIza" + new string('Z', 35);
        var input = $"Key {googleStyleKey}, TCKN 10000000146, Email test@example.com";

        var scan = _sut.ScanText(input, maskSecrets: false, maskFinanceId: false, maskContact: true);

        Assert.Equal(1, scan.TotalCount);
        Assert.Equal(1, scan.CategoryCounts[PrivacyCategory.Email]);
    }
}
