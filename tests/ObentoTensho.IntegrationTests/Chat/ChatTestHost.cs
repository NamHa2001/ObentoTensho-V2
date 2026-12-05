using System.Collections.Concurrent;
using System.Globalization;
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
    public const string Email = "lienhe@tensho.test";

    // Trùng ChatOptions.ProviderServiceKey; viết thẳng để test chạy được cả trên mã trước khi có hằng số đó (CI đỏ trước khi sửa)
    private const string ProviderKey = "chat-provider";

    public static ApiFactory Create(
        string connectionString,
        string mode,
        FakeChatModel? model = null,
        string phone = Phone,
        IReadOnlyDictionary<string, string>? settings = null,
        int? dailyLimit = null,
        IReadOnlyDictionary<string, string>? values = null) =>
        new(connectionString, settings, s =>
        {
            if (model is not null)
            {
                s.AddKeyedSingleton<IChatModel>(ProviderKey, model);
            }

            var overrides = new Dictionary<string, string>(values ?? new Dictionary<string, string>(StringComparer.Ordinal), StringComparer.Ordinal)
            {
                [SettingKeys.ChatMode] = mode,
                [SettingKeys.RestaurantPhone] = phone,
                [SettingKeys.RestaurantEmail] = Email,
            };
            if (dailyLimit is { } limit)
            {
                overrides[SettingKeys.ChatDailyLimit] = limit.ToString(CultureInfo.InvariantCulture);
            }

            s.AddSingleton<ISettingsReader>(sp => new Overrides((ISettingsReader)sp.GetRequiredService<ISettingsSnapshot>(), overrides));
        });

    // Mặc định trả `Reply` (null = giả nhà cung cấp lỗi). `Script` (nếu có) quyết định từng lần gọi: số thứ tự lần gọi, lời nhắc ⇒ câu trả lời.
    // Ghi lại mọi lời nhắc đã nhận để kiểm nội dung gửi đi.
    public sealed class FakeChatModel : IChatModel
    {
        private int _calls;

        public string? Reply { get; set; } = "Tensho xin chào bạn.";

        public Func<int, ChatPrompt, ChatModelReply?>? Script { get; set; }

        // Giả nhà cung cấp ném lỗi
        public Exception? Throws { get; set; }

        // Giả nhà cung cấp treo tới khi bị hủy
        public bool Hangs { get; set; }

        public ConcurrentQueue<ChatPrompt> Prompts { get; } = new();

        public async Task<ChatModelReply?> CompleteAsync(ChatPrompt prompt, CancellationToken cancellationToken)
        {
            // Lời nhắc bị sửa tiếp sau lần gọi (thêm lượt công cụ) nên chụp lại danh sách lượt lúc nhận
            Prompts.Enqueue(prompt with { Turns = [.. prompt.Turns] });
            var call = Interlocked.Increment(ref _calls);
            if (Hangs)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            if (Throws is not null)
            {
                throw Throws;
            }

            return Script is not null ? Script(call, prompt) : Reply is null ? null : new ChatModelReply(Reply, []);
        }
    }

    private sealed class Overrides(ISettingsReader inner, IReadOnlyDictionary<string, string> values) : ISettingsReader
    {
        public string Get(string key) => values.TryGetValue(key, out var value) ? value : inner.Get(key);

        public int GetInt(string key) => values.TryGetValue(key, out var value) ? int.Parse(value, CultureInfo.InvariantCulture) : inner.GetInt(key);

        public decimal GetDecimal(string key) => inner.GetDecimal(key);

        public bool GetBool(string key) => inner.GetBool(key);

        public IReadOnlyDictionary<string, string> Public() => inner.Public();
    }
}
