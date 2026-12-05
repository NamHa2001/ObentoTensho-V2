using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;
using static ObentoTensho.IntegrationTests.Chat.ChatTestHost;

namespace ObentoTensho.IntegrationTests.Chat;

// docs/srs/24 §15 bước 1: nền chatbot tắt sẵn, mô hình giả thay nhà cung cấp AI
[Collection(SqlServerFixture.CollectionName)]
public sealed class ChatApiTests(SqlServerFixture fixture)
{
    private const string Messages = "/api/v1/chat/messages";

    private static object Ask(string message, bool preview = false, IEnumerable<object>? history = null) =>
        new { message, history = history?.ToArray(), preview };

    private static object Turn(string role, string text) => new { role, text };

    [Fact]
    public async Task TST_BOT_01_Mac_dinh_chatbot_tat_tra_404_va_trang_khach_doc_duoc_che_do_tat()
    {
        using var factory = new ApiFactory(fixture.ConnectionString);
        using var http = factory.CreateApiClient();

        var response = await http.PostAsJsonAsync(Messages, Ask("Quán mở cửa mấy giờ?", preview: true));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var settings = await AdminAuthApiClient.ReadDataAsync(await http.GetAsync("/api/v1/public/settings"));
        Assert.Equal("off", settings.GetProperty("chat.mode").GetString());
        Assert.False(settings.TryGetProperty("chat.fallbackText", out _));
        Assert.False(settings.TryGetProperty("chat.dailyLimit", out _));
    }

    [Fact]
    public async Task Bat_chatbot_gui_cau_hoi_kem_lich_su_cho_mo_hinh_va_tra_cau_tra_loi()
    {
        var model = new FakeChatModel { Reply = "  Bạn xem trang Thực đơn nhé.  " };
        using var factory = Create(fixture.ConnectionString, "on", model);
        using var http = factory.CreateApiClient();

        var response = await http.PostAsJsonAsync(Messages, Ask(" Có món chay không? ", history: [Turn("user", "Chào"), Turn("assistant", "Chào bạn")]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await AdminAuthApiClient.ReadDataAsync(response);
        Assert.Equal("Bạn xem trang Thực đơn nhé.", data.GetProperty("reply").GetString());
        Assert.Equal("answer", data.GetProperty("kind").GetString());

        var prompt = Assert.Single(model.Prompts);
        Assert.Contains("Trợ lý Tensho", prompt.Instructions, StringComparison.Ordinal);
        Assert.Equal([ChatRole.User, ChatRole.Assistant, ChatRole.User], prompt.Turns.Select(t => t.Role));
        Assert.Equal("Có món chay không?", prompt.Turns[^1].Text);
    }

    // Lỗi gặp trên host 05/12/2026: "số tài khoản là ." vì bộ lọc coi số tài khoản 10 chữ số là SĐT lạ và xóa
    [Fact]
    public async Task So_tai_khoan_ngan_hang_cua_quan_khong_bi_loc_nhu_so_dien_thoai_la()
    {
        var model = new FakeChatModel { Reply = "Chuyển khoản tới số tài khoản 1903 5678 9012 của quán, đừng chuyển cho 0909 999 888." };
        var bank = new Dictionary<string, string>(StringComparer.Ordinal) { ["payment.accountNumber"] = "190356789012" };
        using var factory = Create(fixture.ConnectionString, "on", model, values: bank);
        using var http = factory.CreateApiClient();

        var data = await AdminAuthApiClient.ReadDataAsync(await http.PostAsJsonAsync(Messages, Ask("Số tài khoản của quán là gì?")));

        Assert.Equal("Chuyển khoản tới số tài khoản 1903 5678 9012 của quán, đừng chuyển cho .", data.GetProperty("reply").GetString());
    }

    [Fact]
    public async Task Che_do_preview_chi_tra_loi_khi_trang_mo_bang_chat_preview()
    {
        var model = new FakeChatModel();
        using var factory = Create(fixture.ConnectionString, "preview", model);
        using var http = factory.CreateApiClient();

        Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsJsonAsync(Messages, Ask("Chào quán"))).StatusCode);
        Assert.Empty(model.Prompts);
        Assert.Equal(HttpStatusCode.OK, (await http.PostAsJsonAsync(Messages, Ask("Chào quán", preview: true))).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task TST_BOT_05_Cau_hoi_trong_bi_tu_choi(string message)
    {
        await AssertRejectedAsync(Ask(message), "message");
    }

    [Fact]
    public async Task TST_BOT_05_Cau_hoi_qua_500_ky_tu_bi_tu_choi_va_khong_goi_mo_hinh()
    {
        await AssertRejectedAsync(Ask(new string('a', 501)), "message");
    }

    [Fact]
    public async Task Lich_su_qua_40_luot_hoac_vai_tro_la_bi_tu_choi()
    {
        await AssertRejectedAsync(Ask("Hỏi tiếp", history: Enumerable.Range(0, 41).Select(i => Turn(i % 2 == 0 ? "user" : "assistant", "x"))), "history");
        await AssertRejectedAsync(Ask("Hỏi tiếp", history: [Turn("user", "Chào"), Turn("assistant", "")]), "history[1].Text");
    }

    [Fact]
    public async Task TST_BOT_05_Cau_cu_cua_khach_trong_lich_su_cung_toi_da_500_ky_tu()
    {
        await AssertRejectedAsync(Ask("Hỏi tiếp", history: [Turn("user", new string('a', 501)), Turn("assistant", "Dạ")]), "history[0].Text");
        await AssertRejectedAsync(Ask("Hỏi tiếp", history: [Turn("user", "Chào"), Turn("assistant", new string('a', 2001))]), "history[1].Text");
    }

    [Fact]
    public async Task Lich_su_phai_xen_ke_khach_tro_ly_bat_dau_bang_khach_va_khong_co_luot_rong()
    {
        await AssertRejectedAsync(Ask("Hỏi tiếp", history: [Turn("assistant", "Chào bạn"), Turn("user", "Chào")]), "history");
        await AssertRejectedAsync(Ask("Hỏi tiếp", history: [Turn("user", "Chào"), Turn("user", "Có ai không")]), "history");
        await AssertRejectedAsync(Ask("Hỏi tiếp", history: [Turn("user", "Chào")]), "history");
        await AssertRejectedAsync(new { message = "Hỏi tiếp", history = new object?[] { null, Turn("assistant", "Dạ") } }, "history[0]");
    }

    [Fact]
    public async Task TST_BOT_05_Du_20_luot_khach_thi_moi_mo_hoi_thoai_moi_ma_khong_goi_mo_hinh()
    {
        var model = new FakeChatModel();
        using var factory = Create(fixture.ConnectionString, "on", model);
        using var http = factory.CreateApiClient();
        var history = Enumerable.Range(0, 40).Select(i => Turn(i % 2 == 0 ? "user" : "assistant", $"Lượt {i}"));

        var data = await AdminAuthApiClient.ReadDataAsync(await http.PostAsJsonAsync(Messages, Ask("Câu thứ 21", history: history)));

        Assert.Equal("turn_limit", data.GetProperty("kind").GetString());
        Assert.Empty(model.Prompts);
    }

    [Fact]
    public async Task TST_BOT_08_Mo_hinh_loi_thi_tra_cau_du_phong_kem_so_dien_thoai_quan()
    {
        using var factory = Create(fixture.ConnectionString, "on", new FakeChatModel { Reply = null });
        using var http = factory.CreateApiClient();

        var data = await AdminAuthApiClient.ReadDataAsync(await http.PostAsJsonAsync(Messages, Ask("Quán ở đâu?")));

        Assert.Equal("fallback", data.GetProperty("kind").GetString());
        Assert.Equal($"Trợ lý đang nghỉ. Bạn gọi quán theo số {Phone} nhé.", data.GetProperty("reply").GetString());
    }

    [Fact]
    public async Task TST_BOT_08_Nha_cung_cap_nem_loi_thi_tra_cau_du_phong_khong_tra_500()
    {
        using var factory = Create(fixture.ConnectionString, "on", new FakeChatModel { Throws = new HttpRequestException("503") });
        using var http = factory.CreateApiClient();

        var response = await http.PostAsJsonAsync(Messages, Ask("Quán ở đâu?"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("fallback", (await AdminAuthApiClient.ReadDataAsync(response)).GetProperty("kind").GetString());
    }

    [Fact]
    public async Task TST_BOT_08_Nha_cung_cap_qua_thoi_gian_cho_thi_dung_va_tra_cau_du_phong()
    {
        var limits = new Dictionary<string, string>(StringComparer.Ordinal) { ["Chat:TimeoutSeconds"] = "1" };
        using var factory = Create(fixture.ConnectionString, "on", new FakeChatModel { Hangs = true }, settings: limits);
        using var http = factory.CreateApiClient();
        var started = System.Diagnostics.Stopwatch.StartNew();

        var data = await AdminAuthApiClient.ReadDataAsync(await http.PostAsJsonAsync(Messages, Ask("Quán ở đâu?")));

        Assert.Equal("fallback", data.GetProperty("kind").GetString());
        Assert.InRange(started.Elapsed, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Chua_co_so_dien_thoai_quan_thi_cau_du_phong_dan_toi_trang_lien_he()
    {
        using var factory = Create(fixture.ConnectionString, "on", new FakeChatModel { Reply = " " }, phone: string.Empty);
        using var http = factory.CreateApiClient();

        var data = await AdminAuthApiClient.ReadDataAsync(await http.PostAsJsonAsync(Messages, Ask("Quán ở đâu?")));

        Assert.Equal("fallback", data.GetProperty("kind").GetString());
        Assert.Contains("trang Liên hệ", data.GetProperty("reply").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Chua_chon_nha_cung_cap_AI_thi_khong_goi_ra_ngoai_va_tra_cau_du_phong()
    {
        using var factory = Create(fixture.ConnectionString, "on");
        using var http = factory.CreateApiClient();

        var data = await AdminAuthApiClient.ReadDataAsync(await http.PostAsJsonAsync(Messages, Ask("Quán ở đâu?")));

        Assert.Equal("fallback", data.GetProperty("kind").GetString());
    }

    [Fact]
    public async Task TST_BOT_04_Vuot_gioi_han_moi_phut_theo_IP_tra_429()
    {
        var limits = new Dictionary<string, string>(StringComparer.Ordinal) { ["RateLimiting:ChatPerMinute"] = "2" };
        using var factory = Create(fixture.ConnectionString, "on", new FakeChatModel(), settings: limits);
        using var http = factory.CreateApiClient();

        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await http.PostAsJsonAsync(Messages, Ask("Chào"))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await http.PostAsJsonAsync(Messages, Ask("Chào"))).StatusCode);
    }

    private async Task AssertRejectedAsync(object body, string field)
    {
        var model = new FakeChatModel();
        using var factory = Create(fixture.ConnectionString, "on", model);
        using var http = factory.CreateApiClient();

        var response = await http.PostAsJsonAsync(Messages, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.ToString());
        Assert.Empty(model.Prompts);
    }
}
