using Microsoft.AspNetCore.Authentication;
using ObentoTensho.Infrastructure.Security;

namespace ObentoTensho.Api.Configuration;

// Chạy trước UseRateLimiter: yêu cầu /api/v1/admin có vé nhân viên hợp lệ thì ghi mã nhân viên để giới hạn chung tính theo tài khoản.
// Vé sai hoặc không có vé thì giữ giới hạn theo IP. Kết quả xác thực được bộ xử lý JWT giữ lại, bước phân quyền sau không kiểm lại
public sealed class StaffRateKeyMiddleware(RequestDelegate next)
{
    private const string AdminPath = "/api/v1/admin";
    private static readonly object Key = new();

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments(AdminPath, StringComparison.OrdinalIgnoreCase))
        {
            var result = await context.AuthenticateAsync(AuthSchemes.Staff);
            if (result.Succeeded && result.Principal.FindFirst(AccessTokenClaims.Subject)?.Value is { Length: > 0 } staffId)
            {
                context.Items[Key] = staffId;
            }
        }

        await next(context);
    }

    public static string? StaffKey(HttpContext context) => context.Items.TryGetValue(Key, out var value) ? value as string : null;
}
