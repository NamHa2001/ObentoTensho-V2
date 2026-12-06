using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using ObentoTensho.Api.Realtime;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Realtime;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;
using ObentoTensho.IntegrationTests.Realtime;
using static ObentoTensho.IntegrationTests.Chat.ChatTestHost;

namespace ObentoTensho.IntegrationTests.Chat;

// docs/srs/24 §16 bước 14 (FR-BOT-07, 08; TST-BOT-15, 17): nhân viên trả lời trực tiếp, công tắc AI riêng từng cuộc,
// AI tự bật lại sau 15 phút nhân viên không hoạt động (D-49), khách thấy tin nhân viên ngay qua nhóm realtime của cuộc
[Collection(SqlServerFixture.CollectionName)]
public sealed class ChatStaffTests : IAsyncDisposable
{
    private const string Messages = "/api/v1/chat/messages";
    private const string Admin = "/api/v1/admin/chat/conversations";

    private readonly SqlServerFixture _fixture;
    private readonly FakeChatModel _model = new() { Reply = "Dạ, AI trả lời." };
    private readonly ApiFactory _factory;
    private readonly HttpClient _http;
    private readonly AdminAuthApiClient _admin;

    public ChatStaffTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
        _factory = Create(fixture.ConnectionString, "on", _model);
        _http = _factory.CreateApiClient();
        _admin = new AdminAuthApiClient(_factory, fixture);
    }

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();
        await _factory.DisposeAsync();
    }

    private async Task<(Guid Id, string Token)> StartAsync(string message = "Chào quán")
    {
        var reply = await AdminAuthApiClient.ReadDataAsync(await _http.PostAsJsonAsync(Messages, new { message, preview = false }));
        return (reply.GetProperty("conversationId").GetGuid(), reply.GetProperty("token").GetString()!);
    }

    private async Task<JsonElement> AskAsync((Guid Id, string Token) c, string message) =>
        await AdminAuthApiClient.ReadDataAsync(await _http.PostAsJsonAsync(Messages, new { message, conversationId = c.Id, token = c.Token, preview = false }));

    private async Task<JsonElement> CustomerViewAsync((Guid Id, string Token) c) =>
        await AdminAuthApiClient.ReadDataAsync(await _http.PostAsJsonAsync("/api/v1/chat/conversation", new { conversationId = c.Id, token = c.Token }));

    [Fact]
    public async Task TST_BOT_15_Tat_AI_cuoc_A_thi_tin_khach_o_A_chi_luu_cuoc_B_van_goi_mo_hinh()
    {
        var a = await StartAsync("Câu đầu cuộc A");
        var b = await StartAsync("Câu đầu cuộc B");
        var staff = await _admin.SignInAsync(StaffRole.Cashier);

        var off = await AdminAuthApiClient.ReadDataAsync(await _admin.SendAsync(HttpMethod.Put, $"{Admin}/{a.Id}/ai", staff, new { enabled = false }));
        Assert.False(off.GetProperty("aiEnabled").GetBoolean());
        Assert.Equal(JsonValueKind.String, off.GetProperty("aiResumesAtUtc").ValueKind);
        var calls = _model.Prompts.Count;

        var inA = await AskAsync(a, "Có ai không?");
        Assert.Equal(("staff_handling", ""), (inA.GetProperty("kind").GetString(), inA.GetProperty("reply").GetString()));
        Assert.Equal(calls, _model.Prompts.Count);
        Assert.False((await CustomerViewAsync(a)).GetProperty("aiEnabled").GetBoolean());

        Assert.Equal("answer", (await AskAsync(b, "Quán mở mấy giờ?")).GetProperty("kind").GetString());
        Assert.Equal(calls + 1, _model.Prompts.Count);

        await using var db = _fixture.CreateContext();
        Assert.Equal(
            [ChatSender.Customer, ChatSender.Assistant, ChatSender.Customer],
            await db.ChatMessages.Where(m => m.ConversationId == a.Id).OrderBy(m => m.Id).Select(m => m.Sender).ToListAsync());
    }

    [Fact]
    public async Task Nhan_vien_gui_tin_khach_thay_ngay_ten_chung_AI_tam_tat_tra_lai_AI_thi_tin_nhan_vien_vao_loi_nhac()
    {
        var c = await StartAsync();
        var staff = await _admin.SignInAsync(StaffRole.Reception);
        await using var visitor = await HubTestClient.ConnectAsync(_factory, HubRoutes.Public, ApiFactory.CustomerOrigin);
        Assert.False(await visitor.Connection.InvokeAsync<bool>("WatchChat", c.Id, c.Token + "x"));
        Assert.True(await visitor.Connection.InvokeAsync<bool>("WatchChat", c.Id, c.Token));

        var sent = await AdminAuthApiClient.ReadDataAsync(await _admin.SendAsync(HttpMethod.Post, $"{Admin}/{c.Id}/messages", staff, new { text = " Chào bạn, mình là nhân viên quán. " }));

        Assert.False(sent.GetProperty("aiEnabled").GetBoolean());
        var last = sent.GetProperty("messages").EnumerateArray().Last();
        Assert.Equal(("staff", "Chào bạn, mình là nhân viên quán."), (last.GetProperty("sender").GetString(), last.GetProperty("text").GetString()));
        Assert.False(string.IsNullOrEmpty(last.GetProperty("staffName").GetString()));
        // Sự kiện tới khung chat khách kèm tin nhân viên, khách không phải đọc lại cả cuộc (R1)
        var pushed = await visitor.NextAsync(RealtimeEventNames.ChatUpdated, p => p.GetProperty("conversationId").GetGuid() == c.Id);
        Assert.Equal(("staff", "Chào bạn, mình là nhân viên quán."), (pushed.GetProperty("message").GetProperty("sender").GetString(), pushed.GetProperty("message").GetProperty("text").GetString()));
        Assert.False(pushed.GetProperty("aiEnabled").GetBoolean());
        Assert.False(pushed.GetProperty("message").TryGetProperty("staffName", out _));

        var mine = await CustomerViewAsync(c);
        var forCustomer = mine.GetProperty("messages").EnumerateArray().Last();
        Assert.Equal("staff", forCustomer.GetProperty("sender").GetString());
        Assert.False(forCustomer.TryGetProperty("staffName", out _));

        Assert.True((await AdminAuthApiClient.ReadDataAsync(await _admin.SendAsync(HttpMethod.Put, $"{Admin}/{c.Id}/ai", staff, new { enabled = true }))).GetProperty("aiEnabled").GetBoolean());
        Assert.Equal("answer", (await AskAsync(c, "Cảm ơn, cho mình hỏi giờ mở cửa")).GetProperty("kind").GetString());
        var turns = _model.Prompts.Last().Turns;
        Assert.Contains(turns, t => t.Role == ChatRole.Assistant && t.Text.Contains("nhân viên quán", StringComparison.Ordinal));

        await using var db = _fixture.CreateContext();
        var actions = await db.AuditLogs.Where(l => l.EntityId == c.Id.ToString()).Select(l => l.Action).ToListAsync();
        Assert.Contains("chat.conversation.staff_message", actions, StringComparer.Ordinal);
        Assert.Contains("chat.conversation.ai_enabled", actions, StringComparer.Ordinal);
        Assert.DoesNotContain(await db.AuditLogs.Where(l => l.EntityId == c.Id.ToString()).Select(l => l.NewDataJson ?? string.Empty).ToListAsync(), j => j.Contains("nhân viên quán", StringComparison.Ordinal));
    }

    [Fact]
    public async Task D49_Nhan_vien_khong_hoat_dong_15_phut_thi_AI_tu_tra_loi_lai()
    {
        var c = await StartAsync();
        var staff = await _admin.SignInAsync(StaffRole.Manager);
        await _admin.SendAsync(HttpMethod.Put, $"{Admin}/{c.Id}/ai", staff, new { enabled = false });
        await using (var db = _fixture.CreateContext())
        {
            await db.ChatConversations.Where(x => x.Id == c.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.StaffActiveAtUtc, DateTime.UtcNow - ChatConversation.StaffIdle - TimeSpan.FromSeconds(5)));
        }

        Assert.Equal("answer", (await AskAsync(c, "Còn ai không?")).GetProperty("kind").GetString());

        await using var check = _fixture.CreateContext();
        var conversation = await check.ChatConversations.SingleAsync(x => x.Id == c.Id);
        Assert.True(conversation.AiEnabled);
        Assert.Null(conversation.StaffActiveAtUtc);
    }

    [Fact]
    public async Task Tin_nhan_vien_trong_hoac_cuoc_khong_co_bi_tu_choi()
    {
        var c = await StartAsync();
        var staff = await _admin.SignInAsync(StaffRole.Kitchen);

        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.SendAsync(HttpMethod.Post, $"{Admin}/{c.Id}/messages", staff, new { text = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.SendAsync(HttpMethod.Post, $"{Admin}/{c.Id}/messages", staff, new { text = new string('a', 2001) })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.SendAsync(HttpMethod.Post, $"{Admin}/{Guid.NewGuid()}/messages", staff, new { text = "Chào" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.SendAsync(HttpMethod.Put, $"{Admin}/{Guid.NewGuid()}/ai", staff, new { enabled = false })).StatusCode);
    }
}
