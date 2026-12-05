using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Chat.Tools;
using ObentoTensho.Core.Settings.Abstractions;
using ObentoTensho.Core.Settings.Domain;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;

namespace ObentoTensho.IntegrationTests.Chat;

// docs/srs/24 §15 bước 2: công cụ chỉ đọc ra đúng dữ liệu CSDL qua các dịch vụ trang khách đang dùng
[Collection(SqlServerFixture.CollectionName)]
public sealed class ChatToolsTests : IDisposable
{
    private const string AdminMenu = "/api/v1/admin/menu/";
    private static readonly string[] Allergens = ["soy", "egg"];

    private readonly SqlServerFixture _fixture;
    private readonly ApiFactory _factory;
    private readonly AdminAuthApiClient _admin;

    public ChatToolsTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
        _factory = ChatTestHost.Create(fixture.ConnectionString, "off");
        _admin = new AdminAuthApiClient(_factory, fixture);
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task TST_BOT_02_Tim_mon_tra_dung_gia_nhan_va_link_bo_mon_an_loc_duoc_mon_chay()
    {
        var manager = await _admin.SignInAsync(StaffRole.Manager);
        var tag = Unique();
        var categoryId = await CategoryAsync(manager, tag);
        await ItemAsync(manager, categoryId, $"Cơm chay {tag}", 45_000m, vegetarian: true);
        await ItemAsync(manager, categoryId, $"Cơm gà {tag}", 65_000m);
        await ItemAsync(manager, categoryId, $"Cơm bò ẩn {tag}", 99_000m, status: "hidden");

        var all = await RunAsync(ChatToolNames.FindMenuItems, new { query = tag });
        Assert.Equal(2, all.GetProperty("total").GetInt32());
        var chay = all.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("name").GetString()!.StartsWith("Cơm chay", StringComparison.Ordinal));
        Assert.Equal(45_000m, chay.GetProperty("price").GetDecimal());
        Assert.True(chay.GetProperty("vegetarian").GetBoolean());
        Assert.False(chay.GetProperty("soldOut").GetBoolean());
        Assert.Equal("/menu/" + chay.GetProperty("slug").GetString(), chay.GetProperty("link").GetString());
        Assert.DoesNotContain(all.GetProperty("items").EnumerateArray(), i => i.GetProperty("name").GetString()!.Contains("ẩn", StringComparison.Ordinal));

        var vegetarian = await RunAsync(ChatToolNames.FindMenuItems, new { query = tag, vegetarian = true });
        Assert.Equal(1, vegetarian.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Chi_tiet_mon_co_tuy_chon_mo_ta_chu_thuong_va_mon_an_thi_khong_tim_thay()
    {
        var manager = await _admin.SignInAsync(StaffRole.Manager);
        var tag = Unique();
        var categoryId = await CategoryAsync(manager, tag);
        var groupId = await SizeGroupAsync(manager);
        var (_, slug) = await ItemAsync(manager, categoryId, $"Mì udon {tag}", 70_000m, groupIds: [groupId]);
        var (_, hiddenSlug) = await ItemAsync(manager, categoryId, $"Mì ẩn {tag}", 70_000m, status: "hidden");

        var detail = await RunAsync(ChatToolNames.GetMenuItem, new { slug });

        Assert.Equal(70_000m, detail.GetProperty("item").GetProperty("price").GetDecimal());
        Assert.Equal("Gà ta", detail.GetProperty("details").GetString());
        Assert.Equal(["egg", "soy"], detail.GetProperty("allergens").EnumerateArray().Select(a => a.GetString()).Order(StringComparer.Ordinal), StringComparer.Ordinal);
        var size = Assert.Single(detail.GetProperty("options").EnumerateArray());
        Assert.True(size.GetProperty("required").GetBoolean());
        Assert.Equal([0m, 15_000m], size.GetProperty("choices").EnumerateArray().Select(c => c.GetProperty("extra").GetDecimal()).Order());

        Assert.Equal("not_found", (await RunAsync(ChatToolNames.GetMenuItem, new { slug = hiddenSlug })).GetProperty("error").GetString());
        Assert.Equal("slug_required", (await RunAsync(ChatToolNames.GetMenuItem, new { })).GetProperty("error").GetString());
    }

    [Fact]
    public async Task TST_BOT_03_Admin_doi_gia_thi_cong_cu_tra_gia_moi_ngay()
    {
        var manager = await _admin.SignInAsync(StaffRole.Manager);
        var tag = Unique();
        var categoryId = await CategoryAsync(manager, tag);
        var (id, slug) = await ItemAsync(manager, categoryId, $"Cơm cà ri {tag}", 55_000m);
        Assert.Equal(55_000m, await PriceAsync(slug));

        var current = await _admin.SendAsync(HttpMethod.Get, $"{AdminMenu}items/{id}", manager);
        var version = $"\"{(await AdminAuthApiClient.ReadDataAsync(current)).GetProperty("version").GetString()}\"";
        var updated = await _admin.SendAsync(HttpMethod.Put, $"{AdminMenu}items/{id}", manager, Item(categoryId, $"Cơm cà ri {tag}", 59_000m, "available", vegetarian: false, []), version);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        Assert.Equal(59_000m, await PriceAsync(slug));
    }

    [Fact]
    public async Task Gio_mo_cua_theo_tuan_bat_dau_thu_hai_kem_ngay_gio_hien_tai()
    {
        await TestSchedule.OpenEveryDayAsync(_fixture);

        var hours = await RunAsync(ChatToolNames.GetOpeningHours, new { });

        var weekly = hours.GetProperty("weekly").EnumerateArray().ToArray();
        Assert.Equal(7, weekly.Length);
        Assert.Equal("Thứ hai", weekly[0].GetProperty("day").GetString());
        Assert.Equal("Chủ nhật", weekly[6].GetProperty("day").GetString());
        Assert.All(weekly, d => Assert.Equal("06:00–23:00", d.GetProperty("hours").GetString()));
        Assert.Contains(TestSchedule.TodayVn.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture), hours.GetProperty("now").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Khuyen_mai_cong_khai_dang_chay_co_ngay_va_link()
    {
        var manager = await _admin.SignInAsync(StaffRole.Manager);
        var tag = Unique();
        var created = await _admin.SendAsync(HttpMethod.Post, "/api/v1/admin/promotions", manager, new { title = $"Khai trương {tag}", slug = $"khai-truong-{tag}", descriptionHtml = "<p>Giảm <b>10%</b> toàn menu</p>", startDate = TestSchedule.TodayVn, endDate = TestSchedule.TodayVn.AddDays(3), publicTeaser = true, isActive = true, bannerImageId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var list = await RunAsync(ChatToolNames.GetPromotions, new { });

        var promotion = list.GetProperty("promotions").EnumerateArray().Single(p => string.Equals(p.GetProperty("title").GetString(), $"Khai trương {tag}", StringComparison.Ordinal));
        Assert.Equal($"/khuyen-mai/khai-truong-{tag}", promotion.GetProperty("link").GetString());
        Assert.Equal("Giảm 10% toàn menu", promotion.GetProperty("details").GetString());
        Assert.False(promotion.GetProperty("upcoming").GetBoolean());
    }

    [Fact]
    public async Task Thong_tin_quan_va_quy_tac_diem_lay_tu_cai_dat()
    {
        var store = await RunAsync(ChatToolNames.GetStoreInfo, new { });
        Assert.Equal(ChatTestHost.Phone, store.GetProperty("phone").GetString());
        var settings = _factory.Services.GetRequiredService<ISettingsReader>();
        Assert.Equal(settings.GetBool(SettingKeys.DeliveryEnabled), store.GetProperty("delivery").GetProperty("enabled").GetBoolean());
        Assert.Equal("/dat-ban", store.GetProperty("links").GetProperty("reservation").GetString());

        var loyalty = await RunAsync(ChatToolNames.GetPolicy, new { topic = "loyalty" });
        Assert.Equal(settings.GetInt(SettingKeys.LoyaltyPointsPerVnd), loyalty.GetProperty("vndPerPoint").GetInt32());
        Assert.Equal(["Đồng", "Bạc", "Vàng", "Kim cương"], loyalty.GetProperty("tiers").EnumerateArray().Select(t => t.GetProperty("name").GetString()), StringComparer.Ordinal);
        Assert.Equal(settings.GetInt(SettingKeys.LoyaltyTierGoldDiscount), loyalty.GetProperty("tiers")[2].GetProperty("discountPercent").GetInt32());
    }

    [Fact]
    public async Task Cong_cu_la_va_doi_so_sai_kieu_tra_loi_cho_mo_hinh_khong_nem_ngoai_le()
    {
        Assert.Equal("unknown_tool", (await RunAsync("delete_order", new { })).GetProperty("error").GetString());
        Assert.Equal("unknown_topic", (await RunAsync(ChatToolNames.GetPolicy, new { topic = "salary" })).GetProperty("error").GetString());
        Assert.Equal("slug_required", (await RunAsync(ChatToolNames.GetMenuItem, new { slug = 123 })).GetProperty("error").GetString());
        Assert.True((await RunAsync(ChatToolNames.FindMenuItems, new { query = Allergens, vegetarian = "yes" })).TryGetProperty("items", out _));
        Assert.All(ChatToolCatalog.All, d => JsonDocument.Parse(d.ParametersSchema).Dispose());
    }

    [Fact]
    public async Task TST_BOT_19_Thanh_toan_lay_tu_cai_dat_cong_khai()
    {
        var bank = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [SettingKeys.PaymentBankName] = "Vietcombank",
            [SettingKeys.PaymentAccountHolderName] = "OBENTO TENSHO",
            [SettingKeys.PaymentAccountNumber] = "0123456789",
        };
        using var factory = ChatTestHost.Create(_fixture.ConnectionString, "off", values: bank);

        var payment = await RunAsync(factory, ChatToolNames.GetPaymentMethods, new { });

        Assert.False(string.IsNullOrEmpty(payment.GetProperty("cash").GetString()));
        var transfer = payment.GetProperty("bankTransfer");
        Assert.Equal("Vietcombank", transfer.GetProperty("bankName").GetString());
        Assert.Equal("OBENTO TENSHO", transfer.GetProperty("accountHolderName").GetString());
        Assert.Equal("0123456789", transfer.GetProperty("accountNumber").GetString());
        Assert.Equal("/menu", payment.GetProperty("orderLink").GetString());
    }

    [Fact]
    public async Task TST_BOT_19_Tin_tuc_chi_bai_da_dang_moi_nhat_kem_link()
    {
        var editor = await _admin.SignInAsync(StaffRole.ContentEditor);
        var tag = Unique();
        var live = await NewsAsync(editor, $"Tin đăng {tag}", "published");
        await NewsAsync(editor, $"Tin nháp {tag}", "draft");
        await NewsAsync(editor, $"Tin hẹn {tag}", "published", DateTime.UtcNow.AddHours(1));

        var result = await RunAsync(ChatToolNames.GetNews, new { });

        var titles = result.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()).ToArray();
        Assert.Contains($"Tin đăng {tag}", titles, StringComparer.Ordinal);
        Assert.DoesNotContain($"Tin nháp {tag}", titles, StringComparer.Ordinal);
        Assert.DoesNotContain($"Tin hẹn {tag}", titles, StringComparer.Ordinal);
        var item = result.GetProperty("items").EnumerateArray().Single(i => string.Equals(i.GetProperty("title").GetString(), $"Tin đăng {tag}", StringComparison.Ordinal));
        Assert.Equal("/tin-tuc/" + live, item.GetProperty("link").GetString());
        Assert.Equal("/tin-tuc", result.GetProperty("newsLink").GetString());
    }

    [Fact]
    public async Task TST_BOT_19_Cho_trong_dat_ban_khop_trang_dat_ban_va_ngay_sai_bao_loi()
    {
        await TestSchedule.OpenEveryDayAsync(_fixture, maxReservations: 7, maxGuests: 30);
        var date = TestSchedule.Tomorrow;
        var page = (await _factory.CreateClient().GetFromJsonAsync<JsonElement>($"/api/v1/reservations/availability?date={date:yyyy-MM-dd}")).GetProperty("data");

        var result = await RunAsync(ChatToolNames.GetReservationAvailability, new { date = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) });

        Assert.True(result.GetProperty("bookable").GetBoolean());
        var slots = result.GetProperty("slots").EnumerateArray().ToArray();
        Assert.Single(slots);
        Assert.Equal(("10:00", "14:00", 7, 30), (slots[0].GetProperty("from").GetString(), slots[0].GetProperty("to").GetString(), slots[0].GetProperty("remainingBookings").GetInt32(), slots[0].GetProperty("remainingGuests").GetInt32()));
        var expected = page.GetProperty("slots").EnumerateArray().ToArray();
        Assert.Equal(expected.Length, slots.Length);
        for (var i = 0; i < slots.Length; i++)
        {
            Assert.Equal(expected[i].GetProperty("remainingReservations").GetInt32(), slots[i].GetProperty("remainingBookings").GetInt32());
            Assert.Equal(expected[i].GetProperty("times").GetArrayLength(), slots[i].GetProperty("times").GetArrayLength());
        }

        Assert.Equal("/dat-ban", result.GetProperty("link").GetString());
        Assert.Equal("date_invalid", (await RunAsync(ChatToolNames.GetReservationAvailability, new { date = "06/12/2026" })).GetProperty("error").GetString());
        var past = await RunAsync(ChatToolNames.GetReservationAvailability, new { date = "2000-01-01" });
        Assert.False(past.GetProperty("bookable").GetBoolean());
        Assert.StartsWith("Chỉ đặt được từ hôm nay", past.GetProperty("reason").GetString(), StringComparison.Ordinal);
    }

    private Task<JsonElement> RunAsync(string name, object arguments) => RunAsync(_factory, name, arguments);

    private static async Task<JsonElement> RunAsync(ApiFactory factory, string name, object arguments)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var tools = scope.ServiceProvider.GetRequiredService<ChatTools>();
        var json = await tools.RunAsync(name, JsonSerializer.SerializeToElement(arguments), CancellationToken.None);
        return JsonDocument.Parse(json).RootElement.Clone();
    }

    private async Task<decimal> PriceAsync(string slug) =>
        (await RunAsync(ChatToolNames.GetMenuItem, new { slug })).GetProperty("item").GetProperty("price").GetDecimal();

    private static string Unique() => Guid.NewGuid().ToString("N")[..8];

    private async Task<string> NewsAsync(string token, string title, string status, DateTime? publishedAt = null)
    {
        var response = await _admin.SendAsync(HttpMethod.Post, "/api/v1/admin/news", token, new { title, summary = "Tóm tắt", contentHtml = "<p>Nội dung</p>", status, publishedAtUtc = publishedAt });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await AdminAuthApiClient.ReadDataAsync(response)).GetProperty("slug").GetString()!;
    }

    private async Task<int> CategoryAsync(string token, string tag)
    {
        var response = await _admin.SendAsync(HttpMethod.Post, AdminMenu + "categories", token, new { name = $"Chatbot {tag}", isActive = true });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await AdminAuthApiClient.ReadDataAsync(response)).GetProperty("id").GetInt32();
    }

    private async Task<int> SizeGroupAsync(string token)
    {
        var group = await _admin.SendAsync(HttpMethod.Post, AdminMenu + "option-groups", token, new { name = "Size", selectionType = "one", isRequired = true, minSelect = 1, maxSelect = 1, isActive = true });
        var groupId = (await AdminAuthApiClient.ReadDataAsync(group)).GetProperty("id").GetInt32();
        foreach (var (name, delta) in new[] { ("Nhỏ", 0m), ("Lớn", 15_000m) })
        {
            Assert.Equal(HttpStatusCode.Created, (await _admin.SendAsync(HttpMethod.Post, $"{AdminMenu}option-groups/{groupId}/options", token, new { name, priceDelta = delta, isDefault = delta == 0, status = "available", allergens = Array.Empty<string>() })).StatusCode);
        }

        return groupId;
    }

    private async Task<(int Id, string Slug)> ItemAsync(string token, int categoryId, string name, decimal price, bool vegetarian = false, string status = "available", int[]? groupIds = null)
    {
        var response = await _admin.SendAsync(HttpMethod.Post, AdminMenu + "items", token, Item(categoryId, name, price, status, vegetarian, groupIds ?? []));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var data = await AdminAuthApiClient.ReadDataAsync(response);
        return (data.GetProperty("id").GetInt32(), data.GetProperty("slug").GetString()!);
    }

    private static object Item(int categoryId, string name, decimal price, string status, bool vegetarian, int[] groupIds) => new
    {
        categoryId,
        nameVi = name,
        price,
        originalPrice = (decimal?)null,
        fullDescHtml = "<p><strong>Gà</strong> ta</p>",
        labels = new { isNew = false, isBestseller = false, isFeatured = false, isVegetarian = vegetarian, isSpicy = false },
        status,
        allergens = Allergens,
        optionGroupIds = groupIds,
        allowTakeaway = true,
        shortDesc = "Món ăn kèm canh",
    };
}
