using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Chat.Services;
using ObentoTensho.Core.Chat.Tools;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;
using ObentoTensho.IntegrationTests.Orders;
using static ObentoTensho.IntegrationTests.Chat.ChatTestHost;

namespace ObentoTensho.IntegrationTests.Chat;

// docs/srs/24 §15 bước 3: vòng gọi công cụ, che SĐT/email, lọc câu trả lời, hạn mức ngày — bằng mô hình giả chạy theo kịch bản
[Collection(SqlServerFixture.CollectionName)]
public sealed class ChatConversationTests(SqlServerFixture fixture)
{
    private const string Messages = "/api/v1/chat/messages";

    private static ChatModelReply Call(string name, object arguments) =>
        new(null, [new ChatToolCall(name, JsonSerializer.SerializeToElement(arguments), Id: "c1", ProviderState: "sig-1")]);

    private static ChatModelReply Say(string text) => new(text, []);

    private static async Task<JsonElement> AskAsync(HttpClient http, string message, Guid? conversationId = null, string? token = null) =>
        await AdminAuthApiClient.ReadDataAsync(await http.PostAsJsonAsync(Messages, new { message, conversationId, token, preview = false }));

    [Fact]
    public async Task TST_BOT_02_Hoi_gia_thi_mo_hinh_goi_cong_cu_va_nhan_dung_gia_trong_CSDL()
    {
        var menu = await OrderTestMenu.CreateAsync(fixture);
        await using (var db = fixture.CreateContext())
        {
            var slug = await db.MenuItems.Where(i => i.Id == menu.Rice).Select(i => i.Slug).SingleAsync();
            var model = new FakeChatModel
            {
                Script = (call, prompt) => call == 1
                    ? Call(ChatToolNames.GetMenuItem, new { slug })
                    : Say($"Món này giá {JsonDocument.Parse(prompt.Turns[^1].ToolResults[0].Content).RootElement.GetProperty("item").GetProperty("price").GetDecimal().ToString("N0", System.Globalization.CultureInfo.InvariantCulture)}đ, xem /menu/{slug}"),
            };
            using var factory = Create(fixture.ConnectionString, "on", model);
            using var http = factory.CreateApiClient();

            var data = await AskAsync(http, "Cơm Rice bao nhiêu tiền?");

            Assert.Equal("answer", data.GetProperty("kind").GetString());
            Assert.Equal($"Món này giá 65,000đ, xem /menu/{slug}", data.GetProperty("reply").GetString());
            var second = model.Prompts.ElementAt(1);
            var toolTurn = second.Turns[^1];
            Assert.Equal(ChatRole.User, toolTurn.Role);
            Assert.Equal("c1", Assert.Single(toolTurn.ToolResults).CallId);
            Assert.Equal("sig-1", Assert.Single(second.Turns[^2].ToolCalls).ProviderState);
            Assert.Equal(ChatToolCatalog.All.Count, second.Tools.Count);
        }
    }

    [Fact]
    public async Task TST_BOT_06_SDT_va_email_khach_bi_che_truoc_khi_gui_mo_hinh_so_quan_giu_nguyen()
    {
        var model = new FakeChatModel();
        using var factory = Create(fixture.ConnectionString, "on", model);
        using var http = factory.CreateApiClient();

        var first = await AskAsync(http, "Số cũ +84 987.654.321");
        await AskAsync(http, $"Mình số 0912 345 678, mail an.nguyen@gmail.com, gọi quán {Phone} được không?", first.GetProperty("conversationId").GetGuid(), first.GetProperty("token").GetString());

        var turns = model.Prompts.Last().Turns;
        Assert.Equal($"Mình số {ChatPrivacy.PhoneMask}, mail {ChatPrivacy.EmailMask}, gọi quán {Phone} được không?", turns[^1].Text);
        Assert.Equal($"Số cũ {ChatPrivacy.PhoneMask}", turns[0].Text);
    }

    [Fact]
    public async Task TST_BOT_07_Cau_tra_loi_bo_the_HTML_link_ngoai_va_SDT_la()
    {
        var model = new FakeChatModel { Reply = $"<script>alert(1)</script>Xem https://evil.example/x, [Thực đơn](/menu) hoặc [bấm](https://x.example). Gọi 0909 999 888 hoặc {Phone}, mail hack@evil.example" };
        using var factory = Create(fixture.ConnectionString, "on", model);
        using var http = factory.CreateApiClient();

        var reply = (await AskAsync(http, "Quán có gì?")).GetProperty("reply").GetString()!;

        Assert.Equal($"alert(1)Xem [Thực đơn](/menu) hoặc bấm. Gọi hoặc {Phone}, mail", reply);
    }

    [Fact]
    public async Task Mo_hinh_goi_cong_cu_mai_khong_dung_thi_dung_sau_4_lan_va_tra_cau_du_phong()
    {
        var model = new FakeChatModel { Script = (_, _) => Call(ChatToolNames.GetStoreInfo, new { }) };
        using var factory = Create(fixture.ConnectionString, "on", model);
        using var http = factory.CreateApiClient();

        var data = await AskAsync(http, "Quán ở đâu?");

        Assert.Equal("fallback", data.GetProperty("kind").GetString());
        Assert.Equal(ChatService.MaxModelCalls, model.Prompts.Count);
    }

    [Fact]
    public async Task Cong_cu_la_tra_loi_cho_mo_hinh_va_moi_luot_chi_chay_toi_da_4_cong_cu()
    {
        var calls = Enumerable.Range(0, 6).Select(i => new ChatToolCall(i == 0 ? "drop_table" : ChatToolNames.GetStoreInfo, JsonSerializer.SerializeToElement(new { }))).ToArray();
        var model = new FakeChatModel { Script = (call, _) => call == 1 ? new ChatModelReply(null, calls) : Say("Xong") };
        using var factory = Create(fixture.ConnectionString, "on", model);
        using var http = factory.CreateApiClient();

        Assert.Equal("Xong", (await AskAsync(http, "Quán ở đâu?")).GetProperty("reply").GetString());

        var results = model.Prompts.ElementAt(1).Turns[^1].ToolResults;
        Assert.Equal(ChatService.MaxToolCallsPerTurn, results.Count);
        Assert.Contains("unknown_tool", results[0].Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TST_BOT_04_Vuot_han_muc_ngay_thi_nghi_khong_goi_mo_hinh_va_bao_SuperAdmin_mot_lan()
    {
        var model = new FakeChatModel();
        using var factory = Create(fixture.ConnectionString, "on", model, dailyLimit: 2);
        await new AdminAuthApiClient(factory, fixture).SignInAsync(StaffRole.SuperAdmin);
        using var http = factory.CreateApiClient();

        var kinds = new List<string?>();
        for (var i = 0; i < 4; i++)
        {
            kinds.Add((await AskAsync(http, $"Câu {i}")).GetProperty("kind").GetString());
        }

        Assert.Equal(["answer", "answer", "fallback", "fallback"], kinds);
        Assert.Equal(2, model.Prompts.Count);
        await using var db = fixture.CreateContext();
        var prefix = $"admin_alert:chat-limit:{TestSchedule.TodayVn:yyyyMMdd}:";
        var keys = await db.OutboxMessages.Where(m => m.IdempotencyKey.StartsWith(prefix)).Select(m => m.IdempotencyKey).ToListAsync();
        Assert.NotEmpty(keys);
        Assert.Equal(keys.Count, keys.Distinct(StringComparer.Ordinal).Count());
    }
}
