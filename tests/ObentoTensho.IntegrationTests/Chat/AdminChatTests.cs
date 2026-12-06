using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ObentoTensho.Api.Realtime;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Realtime;
using ObentoTensho.IntegrationTests.Realtime;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;
using static ObentoTensho.IntegrationTests.Chat.ChatTestHost;

namespace ObentoTensho.IntegrationTests.Chat;

// docs/srs/24 §16 bước 12 (FR-BOT-05, TST-BOT-17 phần xem): admin xem hội thoại; mọi vai trò có quyền ChatSupport (D-46)
[Collection(SqlServerFixture.CollectionName)]
public sealed class AdminChatTests : IDisposable
{
    private const string Admin = "/api/v1/admin/chat/conversations";

    private readonly ApiFactory _factory;
    private readonly HttpClient _http;
    private readonly AdminAuthApiClient _admin;

    public AdminChatTests(SqlServerFixture fixture)
    {
        _factory = Create(fixture.ConnectionString, "on", new FakeChatModel { Reply = "Quán mở 10:30." });
        _http = _factory.CreateApiClient();
        _admin = new AdminAuthApiClient(_factory, fixture);
    }

    public void Dispose()
    {
        _http.Dispose();
        _factory.Dispose();
    }

    private async Task<Guid> ChatAsync(params string[] questions)
    {
        Guid? id = null;
        string? token = null;
        foreach (var message in questions)
        {
            var reply = await AdminAuthApiClient.ReadDataAsync(await _http.PostAsJsonAsync("/api/v1/chat/messages", new { message, conversationId = id, token, preview = false }));
            id = reply.GetProperty("conversationId").GetGuid();
            token ??= reply.GetProperty("token").GetString();
        }

        return id!.Value;
    }

    private async Task<JsonElement> ListAsync(string staff, string query = "")
    {
        var response = await _admin.SendAsync(HttpMethod.Get, Admin + query, staff);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static JsonElement? Row(JsonElement page, Guid id) =>
        page.GetProperty("data").EnumerateArray().Where(r => r.GetProperty("id").GetGuid() == id).Cast<JsonElement?>().FirstOrDefault();

    [Fact]
    public async Task Danh_sach_co_tin_cuoi_so_tin_chua_doc_mo_xem_thi_het_chua_doc()
    {
        var id = await ChatAsync("Quán mở mấy giờ?", "Chủ nhật có mở không?");
        var kitchen = await _admin.SignInAsync(StaffRole.Kitchen);

        var row = Row(await ListAsync(kitchen, "?unreadOnly=true&pageSize=50"), id) ?? throw new InvalidOperationException("Không thấy cuộc chat trong danh sách chưa đọc");
        Assert.Equal(2, row.GetProperty("staffUnread").GetInt32());
        Assert.Equal(4, row.GetProperty("messageCount").GetInt32());
        Assert.Equal("Quán mở 10:30.", row.GetProperty("lastMessage").GetString());
        Assert.Equal("assistant", row.GetProperty("lastSender").GetString());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("customerName").ValueKind);

        var detail = await AdminAuthApiClient.ReadDataAsync(await _admin.SendAsync(HttpMethod.Get, $"{Admin}/{id}", kitchen));
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.SendAsync(HttpMethod.Post, $"{Admin}/{id}/read", kitchen)).StatusCode);
        var messages = detail.GetProperty("messages").EnumerateArray().ToArray();
        Assert.Equal(["customer", "assistant", "customer", "assistant"], messages.Select(m => m.GetProperty("sender").GetString()), StringComparer.Ordinal);
        Assert.Equal("Chủ nhật có mở không?", messages[2].GetProperty("text").GetString());
        Assert.True(detail.GetProperty("aiEnabled").GetBoolean());

        Assert.Null(Row(await ListAsync(kitchen, "?unreadOnly=true&pageSize=50"), id));
        Assert.Equal(0, Row(await ListAsync(kitchen, "?pageSize=50"), id)!.Value.GetProperty("staffUnread").GetInt32());
    }

    // R3 (docs/srs/24 §17): trang Chat tải lại cuộc đang mở mỗi khi có sự kiện; tải lại (GET) không được tự đánh dấu đã xem
    [Fact]
    public async Task Mo_xem_khong_tu_danh_dau_da_xem_chi_khi_bao_da_xem()
    {
        var id = await ChatAsync("Có ai không?");
        var staff = await _admin.SignInAsync(StaffRole.Reception);

        Assert.Equal(HttpStatusCode.OK, (await _admin.SendAsync(HttpMethod.Get, $"{Admin}/{id}", staff)).StatusCode);
        Assert.Equal(1, Row(await ListAsync(staff, "?pageSize=50"), id)!.Value.GetProperty("staffUnread").GetInt32());

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.SendAsync(HttpMethod.Post, $"{Admin}/{id}/read", staff)).StatusCode);
        Assert.Equal(0, Row(await ListAsync(staff, "?pageSize=50"), id)!.Value.GetProperty("staffUnread").GetInt32());
    }

    // R4 (docs/srs/24 §17): một nhân viên bấm Đã gọi lại hoặc đã xem thì màn hình nhân viên khác cập nhật ngay
    [Fact]
    public async Task Nhan_vien_khac_nhan_su_kien_khi_da_goi_lai_va_da_xem()
    {
        var callback = await AdminAuthApiClient.ReadDataAsync(await _http.PostAsJsonAsync("/api/v1/chat/callback", new { name = "An", phone = "0912345678", preview = false }));
        var id = callback.GetProperty("conversationId").GetGuid();
        var a = await _admin.SignInAsync(StaffRole.Manager);
        var b = await _admin.SignInAsync(StaffRole.Cashier);
        var ticket = (await AdminAuthApiClient.ReadDataAsync(await _admin.SendAsync(HttpMethod.Post, "/api/v1/admin/realtime/ticket", b))).GetProperty("ticket").GetString();
        await using var other = await HubTestClient.ConnectAsync(_factory, HubRoutes.Staff, ApiFactory.AdminOrigin, ticket);

        await _admin.SendAsync(HttpMethod.Post, $"{Admin}/{id}/read", a);
        await other.NextAsync(RealtimeEventNames.ChatUpdated, p => p.GetProperty("conversationId").GetGuid() == id);

        await _admin.SendAsync(HttpMethod.Post, $"{Admin}/{id}/callback-done", a);
        Assert.Equal(2, await other.CountAsync(RealtimeEventNames.ChatUpdated, p => p.GetProperty("conversationId").GetGuid() == id));
    }

    [Fact]
    public async Task Moi_vai_tro_nhan_vien_deu_xem_duoc_chat_khach_va_chua_dang_nhap_thi_khong()
    {
        foreach (var role in Enum.GetValues<StaffRole>())
        {
            var staff = await _admin.SignInAsync(role);
            Assert.Equal(HttpStatusCode.OK, (await _admin.SendAsync(HttpMethod.Get, Admin, staff)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync(Admin)).StatusCode);
    }

    [Fact]
    public async Task Phan_trang_moi_nhat_len_dau_va_cuoc_khong_co_tra_404()
    {
        var older = await ChatAsync("Cuộc cũ hơn");
        var newer = await ChatAsync("Cuộc mới hơn");
        var manager = await _admin.SignInAsync(StaffRole.Manager);

        var page = await ListAsync(manager, "?pageSize=500");
        Assert.Equal(50, page.GetProperty("meta").GetProperty("pageSize").GetInt32());
        var ids = page.GetProperty("data").EnumerateArray().Select(r => r.GetProperty("id").GetGuid()).ToList();
        Assert.True(ids.IndexOf(newer) < ids.IndexOf(older));
        Assert.True(page.GetProperty("meta").GetProperty("total").GetInt32() >= 2);

        Assert.Equal(HttpStatusCode.NotFound, (await _admin.SendAsync(HttpMethod.Get, $"{Admin}/{Guid.NewGuid()}", manager)).StatusCode);
    }

    [Fact]
    public async Task Icon_chat_dem_cuoc_co_tin_chua_xem_hoac_cho_goi_lai_mo_xem_thi_giam()
    {
        var staff = await _admin.SignInAsync(StaffRole.ContentEditor);
        async Task<(int Waiting, int Callbacks)> SummaryAsync()
        {
            var s = await AdminAuthApiClient.ReadDataAsync(await _admin.SendAsync(HttpMethod.Get, "/api/v1/admin/chat/summary", staff));
            return (s.GetProperty("needsAttention").GetInt32(), s.GetProperty("callbackRequested").GetInt32());
        }

        var before = await SummaryAsync();
        var asked = await ChatAsync("Quán mở mấy giờ?");
        var callback = await AdminAuthApiClient.ReadDataAsync(await _http.PostAsJsonAsync("/api/v1/chat/callback", new { name = "An", phone = "0912345678", preview = false }));
        var callbackId = callback.GetProperty("conversationId").GetGuid();

        Assert.Equal((before.Waiting + 2, before.Callbacks + 1), await SummaryAsync());

        await _admin.SendAsync(HttpMethod.Post, $"{Admin}/{asked}/read", staff);
        Assert.Equal((before.Waiting + 1, before.Callbacks + 1), await SummaryAsync());

        await _admin.SendAsync(HttpMethod.Post, $"{Admin}/{callbackId}/read", staff);
        Assert.Equal((before.Waiting + 1, before.Callbacks + 1), await SummaryAsync());
        await _admin.SendAsync(HttpMethod.Post, $"{Admin}/{callbackId}/callback-done", staff);
        Assert.Equal(before, await SummaryAsync());
    }
}
