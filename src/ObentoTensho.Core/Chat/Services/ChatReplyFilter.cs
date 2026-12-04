using System.Text.RegularExpressions;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Chat.Tools;

namespace ObentoTensho.Core.Chat.Services;

// docs/srs/24 §9.3, BR-BOT-08: lọc câu trả lời trước khi trả khách. Bỏ thẻ HTML, bỏ link ngoài và link nội bộ lạ,
// bỏ SĐT/email không phải của quán. Trang khách vẫn hiện bằng nội suy chữ thường; đây là lớp chặn thứ hai.
public static partial class ChatReplyFilter
{
    private static readonly string[] AllowedPaths =
    [
        ChatLinks.Menu, ChatLinks.Reservation, ChatLinks.Cart, ChatLinks.Lookup, ChatLinks.Contact, ChatLinks.Promotions,
        ChatLinks.About, ChatLinks.Privacy, ChatLinks.Terms, ChatLinks.Cancellation, ChatLinks.Loyalty,
    ];

    public static string Clean(string reply, string restaurantPhone, string restaurantEmail)
    {
        ArgumentNullException.ThrowIfNull(reply);
        var text = Tag().Replace(reply, string.Empty);
        text = MarkdownLink().Replace(text, m => IsAllowedPath(m.Groups["url"].Value) ? m.Value : m.Groups["text"].Value);
        text = AbsoluteUrl().Replace(text, string.Empty);
        text = ChatPrivacy.Email().Replace(text, m => string.Equals(m.Value, restaurantEmail, StringComparison.OrdinalIgnoreCase) ? m.Value : string.Empty);
        var ownPhone = ChatPrivacy.Digits(restaurantPhone);
        text = ChatPrivacy.Phone().Replace(text, m => ownPhone.Length > 0 && ChatPrivacy.SamePhone(ChatPrivacy.Digits(m.Value), ownPhone) ? m.Value : string.Empty);
        text = Spaces().Replace(text, " ").Trim();
        return text.Length <= ChatLimits.AssistantTextMaxLength ? text : string.Concat(text.AsSpan(0, ChatLimits.AssistantTextMaxLength - 1).TrimEnd(), "…");
    }

    // Đường dẫn trang khách: bắt đầu bằng một trang cho phép, theo sau là hết, "/", "?" hoặc "#"
    public static bool IsAllowedPath(string url) =>
        url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal) && AllowedPaths.Any(p =>
            url.StartsWith(p, StringComparison.Ordinal) && (url.Length == p.Length || url[p.Length] is '/' or '?' or '#'));

    // Chỉ thẻ thật (<b>, </p>, <script …>); "giá < 50k và > 30k" giữ nguyên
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
