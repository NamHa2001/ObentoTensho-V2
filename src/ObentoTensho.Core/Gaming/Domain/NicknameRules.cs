using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ObentoTensho.Core.Gaming.Domain;

// BR-GAM-10, SEC-36: biệt danh 3–20 ký tự (chữ có dấu, chữ Nhật, số, khoảng trắng, . _ -), không lộ PII (email, số điện
// thoại), không mạo danh quán/nhân viên, không từ tục. So khớp từ cấm sau khi bỏ dấu, đổi về chữ thường và bỏ ký tự phân cách
public static partial class NicknameRules
{
    public const int MinLength = 3;
    public const int MaxLength = 20;
    public static readonly TimeSpan ChangeInterval = TimeSpan.FromDays(30);

    // Mạo danh quán, nhân viên; từ tục thường gặp (tiếng Việt viết có dấu hoặc không, tiếng Anh)
    private static readonly string[] Banned =
    [
        "obento", "tensho", "admin", "quantri", "nhanvien", "staff", "moderator", "support", "hotro",
        "dit", "djt", "deo", "lon", "cac", "buoi", "dume", "dcm", "vcl", "vkl", "clgt", "fuck", "shit", "bitch", "dick",
    ];

    // Chuẩn hóa NFC, bỏ khoảng trắng đầu/cuối, gộp khoảng trắng liền nhau
    public static string Normalize(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);
        return Spaces().Replace(nickname.Normalize(NormalizationForm.FormC).Trim(), " ");
    }

    public static bool HasValidFormat(string normalized) =>
        normalized.Length is >= MinLength and <= MaxLength && Allowed().IsMatch(normalized);

    // Chuỗi số dài (số điện thoại) cũng bị chặn ở đây
    public static bool IsBanned(string normalized)
    {
        if (LongDigits().IsMatch(normalized))
        {
            return true;
        }

        var folded = Fold(normalized);
        return Banned.Any(word => ContainsWord(folded, word));
    }

    // Từ ngắn (vd "lon", "cac") chỉ chặn khi đứng riêng hoặc ở đầu/cuối, để "Melon", "Pecan" vẫn dùng được
    private static bool ContainsWord(string folded, string word)
    {
        if (word.Length >= 5)
        {
            return folded.Replace(" ", string.Empty, StringComparison.Ordinal).Contains(word, StringComparison.Ordinal);
        }

        return folded.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(part => string.Equals(part, word, StringComparison.Ordinal));
    }

    // Bỏ dấu tiếng Việt, đ → d, chữ thường; dấu chấm, gạch dưới, gạch ngang thành khoảng trắng
    private static string Fold(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(c switch
            {
                'đ' or 'Đ' => 'd',
                '.' or '_' or '-' => ' ',
                _ => char.ToLowerInvariant(c),
            });
        }

        return builder.ToString();
    }

    [GeneratedRegex(@"^[\p{L}\p{M}\p{N}][\p{L}\p{M}\p{N} ._\-]*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Allowed();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\d{7,}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LongDigits();
}
