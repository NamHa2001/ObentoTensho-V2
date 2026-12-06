using FluentValidation;
using Microsoft.Extensions.Options;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Services;
using ObentoTensho.Core.Chat.Tools;
using ObentoTensho.Core.Chat.Validators;
using ObentoTensho.Infrastructure.Chat;

namespace ObentoTensho.Api.Configuration;

// Chatbot trang khách (docs/srs/24): phân hệ riêng, chỉ gọi dịch vụ đọc có sẵn
public static class ChatConfiguration
{
    public static IServiceCollection AddChatServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ChatOptions>()
            .Bind(configuration.GetSection(ChatOptions.SectionName))
            .Validate(o => o.IsValid(), "Chat:Provider phải là \"none\" hoặc \"google\"; \"google\" cần Chat:ApiKey và Chat:Model.")
            .Validate(o => o.TimeoutSeconds is > 0 and <= 60, "Chat:TimeoutSeconds phải từ 1 đến 60.")
            .ValidateOnStart();

        services.AddSingleton<IValidator<ChatMessageRequest>, ChatMessageRequestValidator>();
        services.AddHttpClient(GoogleChatModel.HttpClientName, (sp, c) =>
        {
            c.BaseAddress = sp.GetRequiredService<IOptions<ChatOptions>>().Value.GoogleBaseUrl;
            c.Timeout = TimeSpan.FromSeconds(60);
        });
        services.AddKeyedSingleton<IChatModel>(ChatOptions.ProviderServiceKey, (sp, _) =>
            string.Equals(sp.GetRequiredService<IOptions<ChatOptions>>().Value.Provider, ChatOptions.Google, StringComparison.Ordinal)
                ? ActivatorUtilities.CreateInstance<GoogleChatModel>(sp)
                : new UnconfiguredChatModel());
        services.AddSingleton<IChatModel>(sp => ActivatorUtilities.CreateInstance<GuardedChatModel>(sp, sp.GetRequiredKeyedService<IChatModel>(ChatOptions.ProviderServiceKey)));
        services.AddScoped<ChatTools>();
        services.AddScoped<ChatQuota>();
        services.AddScoped<ChatService>();
        services.AddScoped<ChatAdminService>();
        services.AddSingleton<IValidator<ChatCallbackRequest>, ChatCallbackRequestValidator>();
        services.AddSingleton<IValidator<ChatStaffMessageRequest>, ChatStaffMessageRequestValidator>();
        return services;
    }
}
