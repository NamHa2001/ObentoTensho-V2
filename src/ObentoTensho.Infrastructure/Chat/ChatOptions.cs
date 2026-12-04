namespace ObentoTensho.Infrastructure.Chat;

// docs/srs/24 §8: nhà cung cấp AI cho chatbot. Khóa chỉ đặt qua biến môi trường hoặc secrets, không ghi vào appsettings.
// Provider "none" (mặc định) ⇒ không gọi đi đâu, khách luôn nhận câu dự phòng; "google" ⇒ GoogleChatModel, bắt buộc ApiKey và Model.
public sealed class ChatOptions
{
    public const string SectionName = "Chat";
    public const string NoProvider = "none";
    public const string Google = "google";

    // Khóa đăng ký DI của nhà cung cấp; IChatModel dùng ở nghiệp vụ luôn là GuardedChatModel bọc nhà cung cấp này
    public const string ProviderServiceKey = "chat-provider";

    public string Provider { get; set; } = NoProvider;

    public string? Model { get; set; }

    public string? ApiKey { get; set; }

    public int TimeoutSeconds { get; set; } = 20;

    public Uri GoogleBaseUrl { get; set; } = new("https://generativelanguage.googleapis.com/v1beta/");

    public bool IsValid() => Provider switch
    {
        NoProvider => true,
        Google => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Model),
        _ => false,
    };
}
