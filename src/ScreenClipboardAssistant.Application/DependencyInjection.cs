using Microsoft.Extensions.DependencyInjection;
using ScreenClipboardAssistant.Application.Interfaces;
using ScreenClipboardAssistant.Application.Services;

namespace ScreenClipboardAssistant.Application;

/// <summary>
/// Dependency injection registration extensions for the Application layer.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IPrivacyGuardService, PrivacyGuardService>();
        services.AddScoped<ICaptureService, CaptureService>();
        services.AddScoped<IPromptTemplateService, PromptTemplateService>();

        return services;
    }
}
