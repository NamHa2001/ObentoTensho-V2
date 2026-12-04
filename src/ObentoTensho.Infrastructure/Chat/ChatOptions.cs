namespace ObentoTensho.Infrastructure.Chat;

// docs/srs/24 §8: nhà cung cấp AI cho chatbot. Khóa chỉ đặt qua biến môi trường hoặc secrets, không ghi vào appsettings.
// Provider "none" (mặc định) ⇒ không gọi đi đâu, khách luôn nhận câu dự phòng.
public sealed class ChatOptions
{
    public const string SectionName = "Chat";
    public const string NoProvider = "none";

    public string Provider { get; set; } = NoProvider;

    public string? Model { get; set; }

    public string? ApiKey { get; set; }

    public int TimeoutSeconds { get; set; } = 20;
}
