using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Chat.Tools;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;
using static ObentoTensho.IntegrationTests.Chat.ChatTestHost;

namespace ObentoTensho.IntegrationTests.Chat;

// docs/srs/24 §16 bước 13 (FR-BOT-06, TST-BOT-16): mô hình chỉ báo hiệu mở form; khách tự gửi tên, SĐT; SĐT không vào lời nhắc;
// admin lọc Chờ gọi lại và đánh dấu Đã gọi lại có nhật ký
[Collection(SqlServerFixture.CollectionName)]
public sealed class ChatCallbackTests(SqlServerFixture fixture)
{
    private const string Messages = "/api/v1/chat/messages";
    private const string Callback = "/api/v1/chat/callback";
    private const string Admin = "/api/v1/admin/chat/conversations";

    private static async Task<JsonElement> AskAsync(HttpClient http, string message, Guid? conversationId = null, string? token = null) =>
        await AdminAuthApiClient.ReadDataAsync(await http.PostAsJsonAsync(Messages, new { message, conversationId, token, preview = false }));

    [Fact]
    public async Task Mo_hinh_goi_offer_callback_thi_cau_tra_loi_kem_loi_moi_de_lai_so()
    {
        var model = new FakeChatModel
        {
            Script = (call, _) => call == 1
                ? new ChatModelReply(null, [new ChatToolCall(ChatToolNames.OfferCallback, JsonSerializer.SerializeToElement(new { }))])
                : new ChatModelReply("Tensho xin lỗi bạn. Bạn để lại tên và số điện thoại ở form bên dưới để quán gọi lại nhé.", []),
        };
        using var factory = Create(fixture.ConnectionString, "on", model);
        using var http = factory.CreateApiClient();

        var reply = await AskAsync(http, "Đơn của mình giao trễ quá");

        Assert.Equal("callback_offer", reply.GetProperty("kind").GetString());
        Assert.Contains(model.Prompts.First().Tools, t => string.Equals(t.Name, ChatToolNames.OfferCallback, StringComparison.Ordinal));
        Assert.Contains("form", model.Prompts.Last().Turns[^1].ToolResults[0].Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TST_BOT_16_De_lai_so_luu_rieng_khong_thanh_tin_khong_vao_loi_nhac_va_khung_chat_biet_da_gui()
    {
        var model = new FakeChatModel { Reply = "Dạ" };
        using var factory = Create(fixture.ConnectionString, "on", model);
        using var http = factory.CreateApiClient();
        var first = await AskAsync(http, "Mình muốn đặt 30 suất");
        var (id, token) = (first.GetProperty("conversationId").GetGuid(), first.GetProperty("token").GetString());

        var response = await http.PostAsJsonAsync(Callback, new { conversationId = id, token, name = " Trần Bình ", phone = "0912 345 678", preview = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(id, (await AdminAuthApiClient.ReadDataAsync(response)).GetProperty("conversationId").GetGuid());
        await using (var db = fixture.CreateContext())
        {
            var conversation = await db.ChatConversations.SingleAsync(c => c.Id == id);
            Assert.Equal((ChatConversationStatus.CallbackRequested, "Trần Bình", "0912 345 678"), (conversation.Status, conversation.CallbackName, conversation.CallbackPhone));
            Assert.Equal(2, await db.ChatMessages.CountAsync(m => m.ConversationId == id));
        }

        await AskAsync(http, "Khi nào quán gọi?", id, token);
        Assert.DoesNotContain(model.Prompts.Last().Turns, t => t.Text.Contains("345", StringComparison.Ordinal));
        var mine = await AdminAuthApiClient.ReadDataAsync(await http.PostAsJsonAsync("/api/v1/chat/conversation", new { conversationId = id, token }));
        Assert.True(mine.GetProperty("callbackRequested").GetBoolean());
    }

    [Fact]
    public async Task Chua_hoi_gi_ma_de_lai_so_thi_mo_cuoc_moi_va_tra_ma_cuoc()
    {
        using var factory = Create(fixture.ConnectionString, "on", new FakeChatModel());
        using var http = factory.CreateApiClient();

        var data = await AdminAuthApiClient.ReadDataAsync(await http.PostAsJsonAsync(Callback, new { name = "An", phone = "0912345678", preview = false }));

        Assert.False(string.IsNullOrEmpty(data.GetProperty("token").GetString()));
        await using var db = fixture.CreateContext();
        Assert.Equal("0912345678", (await db.ChatConversations.SingleAsync(c => c.Id == data.GetProperty("conversationId").GetGuid())).CallbackPhone);
    }

    [Theory]
    [InlineData("An", "123", "phone")]
    [InlineData("An", "", "phone")]
    [InlineData("", "0912345678", "name")]
    [InlineData("<b>An</b>", "0912345678", "name")]
    public async Task TST_BOT_16_Ten_hoac_SDT_sai_bi_tu_choi(string name, string phone, string field)
    {
        using var factory = Create(fixture.ConnectionString, "on", new FakeChatModel());
        using var http = factory.CreateApiClient();

        var response = await http.PostAsJsonAsync(Callback, new { name, phone, preview = false });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task TST_BOT_16_Vuot_gioi_han_form_lien_he_tra_429_chatbot_tat_tra_404()
    {
        var limits = new Dictionary<string, string>(StringComparer.Ordinal) { ["RateLimiting:ContactPerHour"] = "1" };
        using (var factory = Create(fixture.ConnectionString, "on", new FakeChatModel(), settings: limits))
        {
            using var http = factory.CreateApiClient();
            Assert.Equal(HttpStatusCode.OK, (await http.PostAsJsonAsync(Callback, new { name = "An", phone = "0912345678", preview = false })).StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, (await http.PostAsJsonAsync(Callback, new { name = "An", phone = "0912345678", preview = false })).StatusCode);
        }

        using var off = Create(fixture.ConnectionString, "off");
        Assert.Equal(HttpStatusCode.NotFound, (await off.CreateApiClient().PostAsJsonAsync(Callback, new { name = "An", phone = "0912345678", preview = false })).StatusCode);
    }

    [Fact]
    public async Task Admin_loc_cho_goi_lai_va_danh_dau_da_goi_lai_co_nhat_ky()
    {
        using var factory = Create(fixture.ConnectionString, "on", new FakeChatModel());
        using var http = factory.CreateApiClient();
        var admin = new AdminAuthApiClient(factory, fixture);
        var id = (await AdminAuthApiClient.ReadDataAsync(await http.PostAsJsonAsync(Callback, new { name = "Lê Chi", phone = "0987654321", preview = false }))).GetProperty("conversationId").GetGuid();
        var reception = await admin.SignInAsync(StaffRole.Reception);

        var waiting = await (await admin.SendAsync(HttpMethod.Get, $"{Admin}?status=callback_requested&pageSize=50", reception)).Content.ReadFromJsonAsync<JsonElement>();
        var row = waiting.GetProperty("data").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == id);
        Assert.Equal(("Lê Chi", "0987654321"), (row.GetProperty("callbackName").GetString(), row.GetProperty("callbackPhone").GetString()));
        Assert.All(waiting.GetProperty("data").EnumerateArray(), r => Assert.Equal("callback_requested", r.GetProperty("status").GetString()));

        var done = await AdminAuthApiClient.ReadDataAsync(await admin.SendAsync(HttpMethod.Post, $"{Admin}/{id}/callback-done", reception));
        Assert.Equal("callback_done", done.GetProperty("status").GetString());
        Assert.False(string.IsNullOrEmpty(done.GetProperty("callbackDoneByName").GetString()));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.SendAsync(HttpMethod.Post, $"{Admin}/{id}/callback-done", reception)).StatusCode);

        var after = await (await admin.SendAsync(HttpMethod.Get, $"{Admin}?status=callback_requested&pageSize=50", reception)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.DoesNotContain(after.GetProperty("data").EnumerateArray(), r => r.GetProperty("id").GetGuid() == id);
        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "chat.conversation.callback_done" && a.EntityId == id.ToString()));
    }
}
