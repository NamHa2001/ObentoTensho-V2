using System.Net;
using System.Text.RegularExpressions;

namespace ObentoTensho.Core.Chat.Tools;

// HTML đã làm sạch của trang quản trị → chữ thường gọn cho mô hình, cắt theo độ dài để không tốn token
public static partial class ChatText
{
    public static string? Plain(string? html, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var text = BlockEnd().Replace(html, "\n");
        text = WebUtility.HtmlDecode(Tag().Replace(text, " "));
        text = Spaces().Replace(text, " ");
        text = string.Join('\n', text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
        return Cut(text, maxLength);
    }

    public static string? Cut(string? text, int maxLength) =>
        text is null || text.Length <= maxLength ? text : string.Concat(text.AsSpan(0, maxLength).TrimEnd(), "…");

    [GeneratedRegex(@"</(p|li|h2|h3|h4|blockquote|tr)>|<br\s*/?>", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex BlockEnd();

    [GeneratedRegex("<[^>]*>", RegexOptions.None, 1000)]
    private static partial Regex Tag();

    [GeneratedRegex(@"[ \t\r\f\v ]+", RegexOptions.None, 1000)]
    private static partial Regex Spaces();
}
