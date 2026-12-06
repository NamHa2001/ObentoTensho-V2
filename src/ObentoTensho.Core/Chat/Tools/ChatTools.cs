using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ObentoTensho.Contracts.Dtos.Menu;
using ObentoTensho.Contracts.Dtos.Tables;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Content.Services;
using ObentoTensho.Core.Menu.Services;
using ObentoTensho.Core.Content.Abstractions;
using ObentoTensho.Core.Promotions.Services;
using ObentoTensho.Core.Reservations.Services;
using ObentoTensho.Core.Settings.Abstractions;
using ObentoTensho.Core.Tables.Services;
using ObentoTensho.Core.Time;
using static ObentoTensho.Core.Settings.Domain.SettingKeys;

namespace ObentoTensho.Core.Chat.Tools;

// docs/srs/24 §6, BR-BOT-01: mô hình chỉ biết giá, giờ, khuyến mãi qua đây. Chỉ GỌI các dịch vụ đọc trang khách đang dùng,
// nên tự hưởng cache có sẵn của chúng (thực đơn, khuyến mãi 5 phút; giờ mở cửa 10 phút; admin sửa là xóa ngay).
// Không có công cụ ghi; đối số lạ hoặc thiếu trả {"error": …} để mô hình tự sửa, không ném lỗi.
public sealed class ChatTools(
    PublicMenuService menu,
    OpeningHoursService hours,
    PublicPromotionService promotions,
    StaticPageService pages,
    PublicNewsService news,
    ReservationSchedule reservations,
    ISettingsReader settings,
    IClock clock)
{
    public const int MaxItems = 20;
    private const int ShortTextLength = 200;
    private const int DetailTextLength = 800;
    private const int PageTextLength = 3000;
    private const string SourceLanguage = "vi";
    private const int NewsCount = 5;

    private static readonly string[] DayNames = ["Chủ nhật", "Thứ hai", "Thứ ba", "Thứ tư", "Thứ năm", "Thứ sáu", "Thứ bảy"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public async Task<string> RunAsync(string name, JsonElement arguments, CancellationToken cancellationToken)
    {
        object result = name switch
        {
            ChatToolNames.FindMenuItems => await FindMenuItemsAsync(arguments, cancellationToken),
            ChatToolNames.GetMenuItem => await GetMenuItemAsync(Text(arguments, "slug"), cancellationToken),
            ChatToolNames.GetOpeningHours => await OpeningHoursAsync(cancellationToken),
            ChatToolNames.GetPromotions => await PromotionsAsync(cancellationToken),
            ChatToolNames.GetStoreInfo => StoreInfo(),
            ChatToolNames.GetPolicy => await PolicyAsync(Text(arguments, "topic"), cancellationToken),
            ChatToolNames.GetPaymentMethods => PaymentMethods(),
            ChatToolNames.GetNews => await NewsAsync(cancellationToken),
            ChatToolNames.GetReservationAvailability => await AvailabilityAsync(Text(arguments, "date"), cancellationToken),
            ChatToolNames.OfferCallback => new { shown = true, note = "Khung chat đã hiện form để khách để lại tên và số điện thoại; quán sẽ gọi lại." },
            _ => Error("unknown_tool"),
        };
        return JsonSerializer.Serialize(result, Json);
    }

    private async Task<object> FindMenuItemsAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var query = Text(arguments, "query");
        var category = Text(arguments, "category");
        var vegetarian = Flag(arguments, "vegetarian");
        var spicy = Flag(arguments, "spicy");
        var page = await menu.ItemsAsync(
            new PublicMenuQuery(category, query, null, null, null, 1, PublicMenuService.MaxPageSize, SourceLanguage),
            cancellationToken);
        var matches = page.Data
            .Where(i => (!vegetarian || i.Labels.IsVegetarian) && (!spicy || i.Labels.IsSpicy))
            .ToArray();
        var categories = query is null && category is null
            ? (await menu.CategoriesAsync(SourceLanguage, cancellationToken))
                .Where(c => c.ItemCount > 0)
                .Select(c => new { slug = c.Slug, name = c.Name, items = c.ItemCount, link = ChatLinks.MenuCategory(c.Slug) })
                .ToArray()
            : null;
        return new
        {
            total = matches.Length,
            items = matches.Take(MaxItems).Select(Card).ToArray(),
            categories,
            menuLink = ChatLinks.Menu,
        };
    }

    private static object Card(PublicMenuItemDto i) => new
    {
        slug = i.Slug,
        name = i.Name,
        price = i.Price,
        originalPrice = i.OriginalPrice,
        soldOut = i.Status == SaleStatus.SoldOut,
        vegetarian = i.Labels.IsVegetarian,
        spicy = i.Labels.IsSpicy,
        bestseller = i.Labels.IsBestseller,
        takeaway = i.AllowTakeaway,
        description = ChatText.Cut(i.ShortDesc, ShortTextLength),
        link = ChatLinks.MenuItem(i.Slug),
    };

    private async Task<object> GetMenuItemAsync(string? slug, CancellationToken cancellationToken)
    {
        if (slug is null)
        {
            return Error("slug_required");
        }

        var found = await menu.DetailAsync(slug, SourceLanguage, cancellationToken);
        if (!found.IsSuccess)
        {
            return Error("not_found");
        }

        var detail = found.Value;
        return new
        {
            item = Card(detail.Item),
            details = ChatText.Plain(detail.FullDescHtml, DetailTextLength),
            allergens = detail.Item.Allergens.Select(a => JsonNamingPolicy.SnakeCaseLower.ConvertName(a.ToString())).ToArray(),
            options = detail.OptionGroups.Select(g => new
            {
                name = g.Name,
                required = g.IsRequired,
                pick = g.SelectionType == OptionSelectionType.One ? "một" : $"{g.MinSelect}–{g.MaxSelect}",
                choices = g.Options.Select(o => new { name = o.Name, extra = o.PriceDelta, soldOut = o.Status == SaleStatus.SoldOut }).ToArray(),
            }).ToArray(),
        };
    }

    private async Task<object> OpeningHoursAsync(CancellationToken cancellationToken)
    {
        var schedule = await hours.GetPublicAsync(cancellationToken);
        var now = clock.ToLocal(clock.UtcNow);
        return new
        {
            now = $"{DayNames[(int)now.DayOfWeek]} {now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}",
            weekly = schedule.Weekly.OrderBy(d => (d.DayOfWeek + 6) % 7).Select(d => new { day = DayNames[d.DayOfWeek], hours = Ranges(d.Closed, d.Ranges) }).ToArray(),
            special = schedule.Special.Select(s => new
            {
                date = $"{DayNames[(int)s.Date.DayOfWeek]} {s.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}",
                hours = Ranges(s.Closed, s.Ranges),
                note = s.Note,
            }).ToArray(),
        };
    }

    private static string Ranges(bool closed, IReadOnlyList<OpeningRangeDto> ranges) =>
        closed || ranges.Count == 0
            ? "nghỉ"
            : string.Join(", ", ranges.Select(r => $"{r.Open:HH\\:mm}–{r.Close:HH\\:mm}{(r.CrossesMidnight ? " (sang hôm sau)" : string.Empty)}"));

    private async Task<object> PromotionsAsync(CancellationToken cancellationToken)
    {
        var list = await promotions.ListAsync(SourceLanguage, cancellationToken);
        return new
        {
            promotions = list.Select(p => new
            {
                title = p.Title,
                from = p.StartDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                to = p.EndDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                upcoming = p.Upcoming,
                codes = p.VoucherCodes,
                details = ChatText.Plain(p.DescriptionHtml, ShortTextLength * 2),
                link = ChatLinks.Promotion(p.Slug),
            }).ToArray(),
            promotionsLink = ChatLinks.Promotions,
        };
    }

    private object StoreInfo() => new
    {
        name = settings.Get(RestaurantName),
        address = Blank(settings.Get(RestaurantAddress)),
        phone = Blank(settings.Get(RestaurantPhone)),
        email = Blank(settings.Get(RestaurantEmail)),
        social = ChatLinks.SocialNetworks
            .Select(n => (n, url: settings.Get($"social.{n}")))
            .Where(s => s.url.Length > 0)
            .ToDictionary(s => s.n, s => s.url, StringComparer.Ordinal),
        delivery = settings.GetBool(DeliveryEnabled)
            ? new { enabled = true, freeWithinKm = (decimal?)settings.GetDecimal(DeliveryFreeKm), feePerExtraKm = (decimal?)settings.GetDecimal(DeliveryFeePerKm), maxKm = (decimal?)settings.GetDecimal(DeliveryMaxKm) }
            : new { enabled = false, freeWithinKm = (decimal?)null, feePerExtraKm = (decimal?)null, maxKm = (decimal?)null },
        ordering = new { earliestPickupAfterMinutes = settings.GetInt(OrderMinLeadMinutes), orderAheadMaxDays = settings.GetInt(OrderMaxLeadDays) },
        reservation = new { maxGuests = settings.GetInt(ReservationMaxGuests), bookAheadMaxDays = settings.GetInt(ReservationMaxAdvanceDays) },
        links = new { menu = ChatLinks.Menu, reservation = ChatLinks.Reservation, cart = ChatLinks.Cart, orderLookup = ChatLinks.Lookup, contact = ChatLinks.Contact },
    };

    private async Task<object> PolicyAsync(string? topic, CancellationToken cancellationToken)
    {
        var (slug, link) = topic switch
        {
            ChatToolCatalog.PolicyAbout => ("about", ChatLinks.About),
            ChatToolCatalog.PolicyPrivacy => ("privacy", ChatLinks.Privacy),
            ChatToolCatalog.PolicyTerms => ("terms", ChatLinks.Terms),
            ChatToolCatalog.PolicyCancellation => ("policy", ChatLinks.Cancellation),
            ChatToolCatalog.PolicyLoyalty => (null, ChatLinks.Loyalty),
            _ => (null, null),
        };
        if (link is null)
        {
            return Error("unknown_topic");
        }

        if (slug is null)
        {
            return Loyalty();
        }

        var page = await pages.GetPublicAsync(slug, SourceLanguage, cancellationToken);
        return page.IsSuccess
            ? new { title = (string?)page.Value.Title, content = ChatText.Plain(page.Value.ContentHtml, PageTextLength), link }
            : new { title = (string?)null, content = (string?)"Quán chưa đăng nội dung này.", link };
    }

    // Trang thanh toán luôn cho chọn tiền mặt hoặc chuyển khoản. Chủ quán 06/12/2026: chỉ kể cách thanh toán,
    // không đưa ngân hàng, chủ tài khoản, số tài khoản (khách thấy ở trang đơn sau khi đặt) nên không gửi cho mô hình
    private static object PaymentMethods() => new
    {
        methods = new[] { "Tiền mặt khi lấy món tại quán, hoặc khi nhận hàng nếu giao tận nơi", "Chuyển khoản ngân hàng" },
        howTo = "Chọn tiền mặt hoặc chuyển khoản ở bước thanh toán khi đặt món; số tài khoản và mã QR chuyển khoản hiện ở trang đơn sau khi đặt xong",
        orderLink = ChatLinks.Menu,
    };

    // BR-CNT-01: chỉ bài đã đăng và tới giờ đăng (PublicNewsService đã lọc)
    private async Task<object> NewsAsync(CancellationToken cancellationToken)
    {
        var page = await news.ListAsync(new PublicNewsQuery(null, null, 1, NewsCount), SourceLanguage, cancellationToken);
        return new
        {
            items = page.Data.Select(n => new
            {
                title = n.Title,
                summary = ChatText.Cut(n.Summary, ShortTextLength),
                published = clock.ToLocal(n.PublishedAtUtc).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                link = ChatLinks.NewsArticle(n.Slug),
            }).ToArray(),
            newsLink = ChatLinks.News,
        };
    }

    // docs/srs/11: cùng số liệu trang đặt bàn đang hiện; chỉ để tham khảo, đặt chính thức ở /dat-ban
    private async Task<object> AvailabilityAsync(string? text, CancellationToken cancellationToken)
    {
        var today = clock.TodayLocal;
        DateOnly date;
        if (text is null)
        {
            date = today;
        }
        else if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            return Error("date_invalid");
        }

        var maxDays = settings.GetInt(ReservationMaxAdvanceDays);
        var day = $"{DayNames[(int)date.DayOfWeek]} {date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";
        if (date < today || date > today.AddDays(maxDays))
        {
            return new { date = day, bookable = false, reason = $"Chỉ đặt được từ hôm nay đến {maxDays} ngày tới", link = ChatLinks.Reservation };
        }

        var availability = await reservations.GetAvailabilityAsync(date, cancellationToken);
        return new
        {
            date = day,
            bookable = availability.Open && availability.Slots.Any(s => s.Times.Count > 0 && s.RemainingReservations > 0),
            slots = availability.Slots.Select(s => new
            {
                from = s.Start.ToString("HH:mm", CultureInfo.InvariantCulture),
                to = s.End.ToString("HH:mm", CultureInfo.InvariantCulture),
                remainingGuests = s.RemainingGuests,
                remainingBookings = s.RemainingReservations,
                times = s.Times.Select(t => t.ToString("HH:mm", CultureInfo.InvariantCulture)).ToArray(),
            }).ToArray(),
            link = ChatLinks.Reservation,
        };
    }

    // docs/srs/14: quy tắc điểm và hạng lấy từ cài đặt, không viết cứng
    private object Loyalty() => new
    {
        vndPerPoint = settings.GetInt(LoyaltyPointsPerVnd),
        pointsPerReservationCheckIn = settings.GetInt(LoyaltyReservationPoints),
        pointsExpireAfterMonths = settings.GetInt(LoyaltyPointExpiryMonths),
        birthdayVoucherVnd = settings.GetInt(LoyaltyBirthdayVoucherValue),
        tiers = new[]
        {
            new { name = "Đồng", fromPoints = 0, discountPercent = 0 },
            new { name = "Bạc", fromPoints = settings.GetInt(LoyaltyTierSilver), discountPercent = settings.GetInt(LoyaltyTierSilverDiscount) },
            new { name = "Vàng", fromPoints = settings.GetInt(LoyaltyTierGold), discountPercent = settings.GetInt(LoyaltyTierGoldDiscount) },
            new { name = "Kim cương", fromPoints = settings.GetInt(LoyaltyTierDiamond), discountPercent = settings.GetInt(LoyaltyTierDiamondDiscount) },
        },
        link = ChatLinks.Loyalty,
    };

    private static object Error(string code) => new { error = code };

    private static string? Blank(string value) => value.Length == 0 ? null : value;

    private static string? Text(JsonElement arguments, string name) =>
        arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim()
            : null;

    private static bool Flag(JsonElement arguments, string name) =>
        arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}
