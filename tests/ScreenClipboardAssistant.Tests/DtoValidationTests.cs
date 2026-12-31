using System.ComponentModel.DataAnnotations;
using ScreenClipboardAssistant.Application.DTOs.Auth;
using ScreenClipboardAssistant.Application.DTOs.Captures;
using ScreenClipboardAssistant.Application.DTOs.PromptTemplates;
using ScreenClipboardAssistant.Domain.Enums;

namespace ScreenClipboardAssistant.Tests;

public sealed class DtoValidationTests
{
    private static IList<ValidationResult> Validate(object dto)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(dto);
        Validator.TryValidateObject(dto, context, results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void RegisterRequestDto_ValidPayload_PassesValidation()
    {
        var dto = new RegisterRequestDto
        {
            Email = "user@example.com",
            Password = "StrongPassword123!",
            DisplayName = "Test User"
        };

        var errors = Validate(dto);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("", "StrongPassword123!", "Test User", nameof(RegisterRequestDto.Email))]
    [InlineData("not-an-email", "StrongPassword123!", "Test User", nameof(RegisterRequestDto.Email))]
    [InlineData("user@example.com", "short", "Test User", nameof(RegisterRequestDto.Password))]
    [InlineData("user@example.com", "StrongPassword123!", "A", nameof(RegisterRequestDto.DisplayName))]
    public void RegisterRequestDto_InvalidFields_FailsValidation(
        string email,
        string password,
        string displayName,
        string expectedMember)
    {
        var dto = new RegisterRequestDto
        {
            Email = email,
            Password = password,
            DisplayName = displayName
        };

        var errors = Validate(dto);

        Assert.NotEmpty(errors);
        Assert.Contains(errors, e => e.MemberNames.Contains(expectedMember));
    }

    [Fact]
    public void RegisterRequestDto_OversizedFields_FailValidation()
    {
        var dto = new RegisterRequestDto
        {
            Email = new string('a', 250) + "@test.com", // > 256
            Password = new string('P', 129),            // > 128
            DisplayName = new string('D', 101)          // > 100
        };

        var errors = Validate(dto);

        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RegisterRequestDto.Email)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RegisterRequestDto.Password)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RegisterRequestDto.DisplayName)));
    }

    [Fact]
    public void LoginRequestDto_ValidPayload_PassesValidation()
    {
        var dto = new LoginRequestDto
        {
            Email = "user@example.com",
            Password = "AnyPassword1!"
        };

        Assert.Empty(Validate(dto));
    }

    [Theory]
    [InlineData("invalid-email", "AnyPassword1!", nameof(LoginRequestDto.Email))]
    [InlineData("user@example.com", "", nameof(LoginRequestDto.Password))]
    public void LoginRequestDto_InvalidFields_FailsValidation(
        string email,
        string password,
        string expectedMember)
    {
        var dto = new LoginRequestDto
        {
            Email = email,
            Password = password
        };

        var errors = Validate(dto);

        Assert.NotEmpty(errors);
        Assert.Contains(errors, e => e.MemberNames.Contains(expectedMember));
    }

    [Fact]
    public void CreateCaptureRequestDto_ValidPayload_PassesValidation()
    {
        var dto = new CreateCaptureRequestDto
        {
            Title = "Invoice capture",
            SourceType = CaptureSourceType.ScreenSnip,
            OcrText = "Sample OCR text",
            PromptUsed = "Summarize this",
            RunGeminiAnalysis = false
        };

        Assert.Empty(Validate(dto));
    }

    [Fact]
    public void CreateCaptureRequestDto_MissingTitleOrOversizedFields_FailsValidation()
    {
        var missingTitle = new CreateCaptureRequestDto
        {
            Title = "",
            SourceType = CaptureSourceType.ClipboardText
        };
        var missingErrors = Validate(missingTitle);
        Assert.Contains(missingErrors, e => e.MemberNames.Contains(nameof(CreateCaptureRequestDto.Title)));

        var oversized = new CreateCaptureRequestDto
        {
            Title = new string('T', 201),
            SourceType = CaptureSourceType.ClipboardText,
            OcrText = new string('O', 32001),
            PromptUsed = new string('P', 4001),
            ImageFileName = new string('F', 256),
            ImageContentType = new string('C', 101)
        };
        var oversizedErrors = Validate(oversized);

        Assert.Contains(oversizedErrors, e => e.MemberNames.Contains(nameof(CreateCaptureRequestDto.Title)));
        Assert.Contains(oversizedErrors, e => e.MemberNames.Contains(nameof(CreateCaptureRequestDto.OcrText)));
        Assert.Contains(oversizedErrors, e => e.MemberNames.Contains(nameof(CreateCaptureRequestDto.PromptUsed)));
        Assert.Contains(oversizedErrors, e => e.MemberNames.Contains(nameof(CreateCaptureRequestDto.ImageFileName)));
        Assert.Contains(oversizedErrors, e => e.MemberNames.Contains(nameof(CreateCaptureRequestDto.ImageContentType)));
    }

    [Fact]
    public void CreatePromptTemplateRequestDto_ValidPayload_PassesValidation()
    {
        var dto = new CreatePromptTemplateRequestDto
        {
            Title = "Code Review",
            PromptText = "Review the captured snippet for bugs."
        };

        Assert.Empty(Validate(dto));
    }

    [Theory]
    [InlineData("", "Valid prompt text", nameof(CreatePromptTemplateRequestDto.Title))]
    [InlineData("A", "Valid prompt text", nameof(CreatePromptTemplateRequestDto.Title))]
    [InlineData("Valid Title", "ab", nameof(CreatePromptTemplateRequestDto.PromptText))]
    public void CreatePromptTemplateRequestDto_InvalidFields_FailsValidation(
        string title,
        string promptText,
        string expectedMember)
    {
        var dto = new CreatePromptTemplateRequestDto
        {
            Title = title,
            PromptText = promptText
        };

        var errors = Validate(dto);

        Assert.Contains(errors, e => e.MemberNames.Contains(expectedMember));
    }

    [Fact]
    public void CreatePromptTemplateRequestDto_OversizedFields_FailValidation()
    {
        var dto = new CreatePromptTemplateRequestDto
        {
            Title = new string('T', 201),
            PromptText = new string('P', 4001)
        };

        var errors = Validate(dto);

        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CreatePromptTemplateRequestDto.Title)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CreatePromptTemplateRequestDto.PromptText)));
    }
}
