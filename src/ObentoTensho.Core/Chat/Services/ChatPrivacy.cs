using System.Text.RegularExpressions;

namespace ObentoTensho.Core.Chat.Services;

// docs/srs/24 BR-BOT-04: che SĐT và email khách gõ vào trước khi gửi nhà cung cấp AI.
// Số và email của quán giữ nguyên để hỏi lại "số quán là gì" vẫn đúng. Chuỗi 9 chữ số trở lên (cho phép dấu cách, chấm, gạch) coi là SĐT;
// giá tiền như 65.000 hay 1.500.000 không đủ 9 chữ số nên không bị che.
public static partial class ChatPrivacy
{
    public const string PhoneMask = "[số điện thoại]";
    public const string EmailMask = "[email]";

    public static string Mask(string text, string restaurantPhone, string restaurantEmail)
    {
        ArgumentNullException.ThrowIfNull(text);
        var ownPhone = Digits(restaurantPhone);
        var masked = Email().Replace(text, m => string.Equals(m.Value, restaurantEmail, StringComparison.OrdinalIgnoreCase) ? m.Value : EmailMask);
        return Phone().Replace(masked, m => ownPhone.Length > 0 && SamePhone(Digits(m.Value), ownPhone) ? m.Value : PhoneMask);
    }

    // So số theo dạng quốc gia: +84 912… và 0912… là một số
    public static bool SamePhone(string digits, string otherDigits) =>
        string.Equals(National(digits), National(otherDigits), StringComparison.Ordinal);

    public static string Digits(string value) => new([.. (value ?? string.Empty).Where(char.IsAsciiDigit)]);

    private static string National(string digits) => digits.StartsWith("84", StringComparison.Ordinal) && digits.Length >= 11 ? "0" + digits[2..] : digits;

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.None, 1000)]
    internal static partial Regex Email();

    [GeneratedRegex(@"(?<![\d\w])\+?\d(?:[ .\-]?\d){8,13}(?!\d)", RegexOptions.None, 1000)]
    internal static partial Regex Phone();
}
