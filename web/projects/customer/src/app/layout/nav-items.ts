import { CalendarDays, House, LucideIconData, ShoppingBag, User, UtensilsCrossed } from 'lucide-angular';

export interface NavItem {
  label: string;
  path: string;
  icon: LucideIconData;
  exact?: boolean;
}

// Thanh dưới trên điện thoại: đúng 5 mục, chia đều bề ngang
export const TAB_ITEMS: NavItem[] = [
  { label: $localize`Trang chủ`, path: '/', icon: House, exact: true },
  { label: $localize`Thực đơn`, path: '/menu', icon: UtensilsCrossed },
  { label: $localize`:bottom tab|short label on the bottom tab bar:Đặt bàn`, path: '/dat-ban', icon: CalendarDays },
  { label: $localize`Giỏ hàng`, path: '/gio-hang', icon: ShoppingBag },
  { label: $localize`Tài khoản`, path: '/tai-khoan', icon: User },
];

export const HEADER_LINKS = [
  { label: $localize`Thực đơn`, path: '/menu' },
  { label: $localize`Khuyến mãi`, path: '/khuyen-mai' },
  { label: $localize`Không gian`, path: '/khong-gian' },
  { label: $localize`Tin tức`, path: '/tin-tuc' },
  { label: $localize`Liên hệ`, path: '/lien-he' },
];
