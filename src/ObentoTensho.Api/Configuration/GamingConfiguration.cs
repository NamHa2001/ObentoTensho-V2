using ObentoTensho.Core.Common;
using ObentoTensho.Core.Gaming.Services;

namespace ObentoTensho.Api.Configuration;

// Mini game: vé chơi, biệt danh, lượt chơi (docs/srs/21)
public static class GamingConfiguration
{
    public static IServiceCollection AddGamingServices(this IServiceCollection services)
    {
        services.AddScoped<GameSettings>();
        services.AddScoped<TicketLedger>();
        services.AddScoped<TicketService>();
        services.AddScoped<NicknameService>();
        services.AddScoped<GameSessionService>();
        services.AddScoped<GameLeaderboardService>();
        services.AddScoped<GameReviewService>();
        services.AddScoped<IRecurringJob, TicketExpiryJob>();
        services.AddScoped<IRecurringJob, GameSessionExpiryJob>();
        return services;
    }
}
