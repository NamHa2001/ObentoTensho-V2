// Đường dẫn trang khách mà câu trả lời được phép dẫn tới; khớp ChatLinks/ChatReplyFilter.IsAllowedPath ở máy chủ
const PAGES: Record<string, string> = {
  '/menu': $localize`Thực đơn`,
  '/dat-ban': $localize`Đặt bàn`,
  '/gio-hang': $localize`Giỏ hàng`,
  '/tra-cuu': $localize`Tra cứu đơn`,
  '/lien-he': $localize`Liên hệ`,
  '/khuyen-mai': $localize`Khuyến mãi`,
  '/gioi-thieu': $localize`Giới thiệu`,
  '/chinh-sach-bao-mat': $localize`Chính sách bảo mật`,
  '/dieu-khoan': $localize`Điều khoản`,
  '/chinh-sach-huy-hoan': $localize`Chính sách hủy và hoàn tiền`,
  '/tai-khoan/diem-thuong': $localize`Điểm thưởng`,
  '/tin-tuc': $localize`Tin tức`,
};

export interface ChatLink {
  label: string;
  path: string;
  // Link mạng xã hội của quán (máy chủ chỉ giữ đúng link trong Cài đặt), mở tab mới
  external?: boolean;
}

export interface ChatText {
  text: string;
  links: ChatLink[];
}

// Một trang cho phép, theo sau là hết, "/", "?" hoặc "#"
export function isAllowedPath(url: string): boolean {
  return url.startsWith('/') && !url.startsWith('//') && Object.keys(PAGES).some((p) => url.startsWith(p) && (url.length === p.length || '/?#'.includes(url[p.length])));
}

function labelOf(path: string): string {
  const base = path.replace(/[?#].*$/, '').replace(/\/$/, '');
  if (PAGES[base]) {
    return path.includes('?danhMuc=') ? $localize`Xem danh mục` : PAGES[base];
  }
  return base.startsWith('/menu/') ? $localize`Xem món` : base.startsWith('/khuyen-mai/') ? $localize`Xem khuyến mãi` : base.startsWith('/tin-tuc/') ? $localize`Xem bài` : $localize`Mở trang`;
}

const MARKDOWN = /\[([^\]]*)\]\(((?:[^()\s]|\([^()\s]*\))*)\)/g;
// Đường dẫn đứng riêng ("trang /dat-ban"); "10/12" hay "a/b" không tính vì trước "/" là chữ hoặc số
const BARE = /(?<![\p{L}\p{N}/])\/[a-z0-9][a-z0-9\-/]*(?:\?[\p{L}\p{N}=&%\-]+)?(?:#[a-z0-9-]+)?/gu;
const ABSOLUTE = /https:\/\/[^\s<>"]+/g;
// Số điện thoại (028 3822 1234) không bị ngắt dòng giữa số: đổi khoảng trắng bên trong thành khoảng trắng không ngắt
const PHONE = /\+?\d(?:[ .]?\d){8,13}/g;

// Câu trả lời hiện bằng nội suy chữ (không innerHTML). Đường dẫn trang quán đổi thành tên trang trong câu
// và gom thành nút bấm ở dưới; link khác chỉ giữ chữ
export function parseReply(reply: string): ChatText {
  const links: ChatLink[] = [];
  const add = (path: string, label: string) => {
    if (!links.some((l) => l.path === path)) {
      links.push({ path, label });
    }
  };

  const addExternal = (url: string, label?: string) => {
    try {
      const host = new URL(url).hostname.replace(/^www\./, '').split('.')[0];
      if (!links.some((l) => l.path === url)) {
        links.push({ path: url, label: label || host.charAt(0).toUpperCase() + host.slice(1), external: true });
      }
    } catch {
      // Không phải URL hợp lệ thì để nguyên là chữ
    }
  };

  let text = reply.replace(MARKDOWN, (_, label: string, url: string) => {
    if (isAllowedPath(url)) {
      add(url, label.trim() || labelOf(url));
    } else if (url.startsWith('https://')) {
      addExternal(url, label.trim());
    }
    return label;
  });
  text = text.replace(BARE, (match: string) => {
    const path = match.replace(/[.,;:]+$/, '');
    if (!isAllowedPath(path)) {
      return match;
    }
    const label = labelOf(path);
    add(path, label);
    return label + match.slice(path.length);
  });
  for (const match of text.matchAll(ABSOLUTE)) {
    addExternal(match[0].replace(/[.,;:)]+$/, ''));
  }
  text = text.replace(PHONE, (phone) => phone.replace(/ /g, '\u00a0'));
  return { text, links };
}
