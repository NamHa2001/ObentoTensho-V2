// docs/srs/22: mỗi ngôn ngữ một bản build. vi ở gốc "/", en và ja ở "/en/…", "/ja/…" (angular.json i18n.subPath)
export type Lang = 'vi' | 'en' | 'ja';

export const LANGS: readonly Lang[] = ['vi', 'en', 'ja'];

// Tên ngôn ngữ luôn viết bằng chính ngôn ngữ đó để người không đọc được bản đang xem vẫn tìm ra
export const LANG_NAMES: Record<Lang, string> = { vi: 'Tiếng Việt', en: 'English', ja: '日本語' };
export const LANG_SHORT: Record<Lang, string> = { vi: 'VI', en: 'EN', ja: '日本語' };

// BR-I18N-10: en dùng kiểu Anh (ngày/tháng, 24 giờ)
const INTL: Record<Lang, string> = { vi: 'vi-VN', en: 'en-GB', ja: 'ja-JP' };

export const LANG_COOKIE = 'ot-lang';

export function langOf(code: string | null | undefined): Lang {
  const lang = (code ?? '').slice(0, 2).toLowerCase();
  return lang === 'en' || lang === 'ja' ? lang : 'vi';
}

// Bản build gắn $localize.locale lúc dịch; build dev và test không dịch nên là tiếng Việt
export const LANG: Lang = langOf(typeof $localize === 'undefined' ? undefined : $localize.locale);

export const INTL_LOCALE = INTL[LANG];

// Đường dẫn trong ứng dụng ("/menu?x=1") ⇒ đường dẫn đầy đủ của bản ngôn ngữ khác
export function langPath(lang: Lang, path: string): string {
  const inApp = path.startsWith('/') ? path : `/${path}`;
  if (lang === 'vi') {
    return inApp;
  }

  return inApp === '/' ? `/${lang}/` : `/${lang}${inApp}`;
}

// Đường dẫn trong ứng dụng của trang đang mở, kèm ?… và #… (bỏ tiền tố /en, /ja của bản này).
// Đọc từ thanh địa chỉ chứ không từ Router: lúc mới tải trang Router chưa điều hướng xong nên router.url vẫn là "/"
export function currentInAppPath(location: Location): string {
  const path = (LANG === 'vi' ? location.pathname : location.pathname.slice(LANG.length + 1)) || '/';
  return path + location.search + location.hash;
}

// Giá trị cấu hình i18n.enabledLocales ("vi,en") ⇒ danh sách ngôn ngữ đang bật, luôn có vi
export function enabledLangs(value: string | null | undefined): Lang[] {
  const listed = (value ?? '').split(',').map((v) => v.trim());
  return LANGS.filter((lang) => lang === 'vi' || listed.includes(lang));
}

export function readLangCookie(cookie: string): Lang | null {
  const match = /(?:^|;\s*)ot-lang=(vi|en|ja)(?:;|$)/.exec(cookie);
  return match ? (match[1] as Lang) : null;
}

export function writeLangCookie(document: Document, lang: Lang): void {
  const secure = document.location.protocol === 'https:' ? '; Secure' : '';
  document.cookie = `${LANG_COOKIE}=${lang}; Path=/; Max-Age=31536000; SameSite=Lax${secure}`;
}

// BR-I18N-10: tiền luôn là VND, không quy đổi; vi "150.000 ₫", en/ja "₫150,000"
export function formatVnd(value: number): string {
  return LANG === 'vi'
    ? `${new Intl.NumberFormat('vi-VN').format(value)}\u00a0₫`
    : new Intl.NumberFormat(INTL_LOCALE, { style: 'currency', currency: 'VND', maximumFractionDigits: 0 }).format(value);
}

// Liệt kê theo ngôn ngữ: "a, b, c" (vi, en), "a、b、c" (ja)
export function formatList(items: readonly string[]): string {
  return items.join(LANG === 'ja' ? '、' : ', ');
}
