using FluentValidation;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Services;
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
            .Validate(o => string.Equals(o.Provider, ChatOptions.NoProvider, StringComparison.Ordinal), "Chat:Provider: hiện chỉ nhận \"none\".")
            .Validate(o => o.TimeoutSeconds is > 0 and <= 60, "Chat:TimeoutSeconds phải từ 1 đến 60.")
            .ValidateOnStart();

        services.AddSingleton<IValidator<ChatMessageRequest>, ChatMessageRequestValidator>();
        services.AddSingleton<IChatModel, UnconfiguredChatModel>();
        services.AddScoped<ChatService>();
        return services;
    }
}
