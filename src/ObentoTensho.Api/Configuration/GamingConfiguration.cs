using ObentoTensho.Core.Common;
using ObentoTensho.Core.Gaming.Services;

namespace ObentoTensho.Api.Configuration;

// Mini game: vé chơi, biệt danh (docs/srs/21)
public static class GamingConfiguration
{
    public static IServiceCollection AddGamingServices(this IServiceCollection services)
    {
        services.AddScoped<GameSettings>();
        services.AddScoped<TicketLedger>();
        services.AddScoped<TicketService>();
        services.AddScoped<NicknameService>();
        services.AddScoped<IRecurringJob, TicketExpiryJob>();
        return services;
    }
}
