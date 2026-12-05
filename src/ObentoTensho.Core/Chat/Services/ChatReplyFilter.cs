using System.Text.RegularExpressions;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Chat.Tools;

namespace ObentoTensho.Core.Chat.Services;

// docs/srs/24 §9.3, BR-BOT-08: lọc câu trả lời trước khi trả khách. Bỏ thẻ HTML, bỏ link ngoài (trừ trang mạng xã hội của quán
// trong Cài đặt) và link nội bộ lạ,
// bỏ SĐT/email không phải của quán (giữ số tài khoản ngân hàng của quán: dãy số dài trông giống SĐT). Trang khách vẫn hiện bằng nội suy chữ thường; đây là lớp chặn thứ hai.
public static partial class ChatReplyFilter
{
    private static readonly string[] AllowedPaths =
    [
        ChatLinks.Menu, ChatLinks.Reservation, ChatLinks.Cart, ChatLinks.Lookup, ChatLinks.Contact, ChatLinks.Promotions,
        ChatLinks.About, ChatLinks.Privacy, ChatLinks.Terms, ChatLinks.Cancellation, ChatLinks.Loyalty, ChatLinks.News,
    ];

    public static string Clean(string reply, string restaurantPhone, string restaurantEmail, IReadOnlyCollection<string>? ownUrls = null, IReadOnlyCollection<string>? ownNumbers = null)
    {
        ArgumentNullException.ThrowIfNull(reply);
        var own = ownUrls ?? [];
        var numbers = (ownNumbers ?? []).Select(ChatPrivacy.Digits).Where(d => d.Length > 0).ToArray();
        var text = Tag().Replace(reply, string.Empty);
        text = MarkdownLink().Replace(text, m => IsAllowedPath(m.Groups["url"].Value) || IsOwnUrl(m.Groups["url"].Value, own) ? m.Value : m.Groups["text"].Value);
        text = AbsoluteUrl().Replace(text, m => IsOwnUrl(m.Value, own) ? m.Value : string.Empty);
        text = ChatPrivacy.Email().Replace(text, m => string.Equals(m.Value, restaurantEmail, StringComparison.OrdinalIgnoreCase) ? m.Value : string.Empty);
        var ownPhone = ChatPrivacy.Digits(restaurantPhone);
        text = ChatPrivacy.Phone().Replace(text, m =>
        {
            var digits = ChatPrivacy.Digits(m.Value);
            return (ownPhone.Length > 0 && ChatPrivacy.SamePhone(digits, ownPhone)) || numbers.Contains(digits, StringComparer.Ordinal) ? m.Value : string.Empty;
        });
        text = Spaces().Replace(text, " ").Trim();
        return text.Length <= ChatLimits.AssistantTextMaxLength ? text : string.Concat(text.AsSpan(0, ChatLimits.AssistantTextMaxLength - 1).TrimEnd(), "…");
    }

    // Đường dẫn trang khách: bắt đầu bằng một trang cho phép, theo sau là hết, "/", "?" hoặc "#"
    public static bool IsAllowedPath(string url) =>
        url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal) && AllowedPaths.Any(p =>
            url.StartsWith(p, StringComparison.Ordinal) && (url.Length == p.Length || url[p.Length] is '/' or '?' or '#'));

    // Chỉ thẻ thật (<b>, </p>, <script …>); "giá < 50k và > 30k" giữ nguyên
    // Đúng link quán đã nhập (bỏ dấu câu dính cuối như "." ","); không nhận link chỉ trùng phần đầu tên miền
    public static bool IsOwnUrl(string url, IReadOnlyCollection<string> ownUrls)
    {
        ArgumentNullException.ThrowIfNull(ownUrls);
        var trimmed = url.TrimEnd('.', ',', ';', ':', ')', '!', '?');
        return ownUrls.Any(o => o.Length > 0 && (string.Equals(trimmed, o, StringComparison.OrdinalIgnoreCase)
            || (trimmed.StartsWith(o.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase) && !trimmed.Contains("..", StringComparison.Ordinal))));
    }

    [GeneratedRegex("</?[A-Za-z][^>]*>", RegexOptions.None, 1000)]
    private static partial Regex Tag();

    // Đường dẫn cho phép một cấp ngoặc lồng, ví dụ javascript:alert(1)
    [GeneratedRegex(@"\[(?<text>[^\]]*)\]\((?<url>(?:[^()\s]|\([^()\s]*\))*)\)", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex MarkdownLink();

    [GeneratedRegex(@"(?i)\b(?:https?://|www\.)\S+|\b(?:javascript|data):\S*", RegexOptions.None, 1000)]
    private static partial Regex AbsoluteUrl();

    [GeneratedRegex(@"[ \t]{2,}", RegexOptions.None, 1000)]
    private static partial Regex Spaces();
}
