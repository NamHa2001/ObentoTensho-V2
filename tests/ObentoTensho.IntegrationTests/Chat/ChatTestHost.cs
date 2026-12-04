using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Settings.Abstractions;
using ObentoTensho.Core.Settings.Domain;
using ObentoTensho.IntegrationTests.Fixtures;

namespace ObentoTensho.IntegrationTests.Chat;

// API test có chatbot ở nấc `mode` và mô hình giả. Không đổi cài đặt trong CSDL để không ảnh hưởng test khác chạy song song.
public static class ChatTestHost
{
    public const string Phone = "0281234567";

    // Trùng ChatOptions.ProviderServiceKey; viết thẳng để test chạy được cả trên mã trước khi có hằng số đó (CI đỏ trước khi sửa)
    private const string ProviderKey = "chat-provider";

    public static ApiFactory Create(string connectionString, string mode, FakeChatModel? model = null, string phone = Phone, IReadOnlyDictionary<string, string>? settings = null) =>
        new(connectionString, settings, s =>
        {
            if (model is not null)
            {
                s.AddKeyedSingleton<IChatModel>(ProviderKey, model);
            }

            s.AddSingleton<ISettingsReader>(sp => new Overrides((ISettingsReader)sp.GetRequiredService<ISettingsSnapshot>(), mode, phone));
        });

    // Trả `Reply` (null = giả nhà cung cấp lỗi) và ghi lại mọi lời nhắc đã nhận
    public sealed class FakeChatModel : IChatModel
    {
        public string? Reply { get; set; } = "Tensho xin chào bạn.";

        // Giả nhà cung cấp ném lỗi
        public Exception? Throws { get; set; }

        // Giả nhà cung cấp treo tới khi bị hủy
        public bool Hangs { get; set; }

        public ConcurrentQueue<ChatPrompt> Prompts { get; } = new();

        public async Task<string?> CompleteAsync(ChatPrompt prompt, CancellationToken cancellationToken)
        {
            Prompts.Enqueue(prompt);
            if (Hangs)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return Throws is null ? Reply : throw Throws;
        }
    }

    private sealed class Overrides(ISettingsReader inner, string mode, string phone) : ISettingsReader
    {
        public string Get(string key) => key switch
        {
            SettingKeys.ChatMode => mode,
            SettingKeys.RestaurantPhone => phone,
            _ => inner.Get(key),
        };

        public int GetInt(string key) => inner.GetInt(key);

        public decimal GetDecimal(string key) => inner.GetDecimal(key);

        public bool GetBool(string key) => inner.GetBool(key);

        public IReadOnlyDictionary<string, string> Public() => inner.Public();
    }
}
