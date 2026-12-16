import { Schemas } from '@ot/api';

import { LANG, formatVnd } from '../core/locale';

export type RedeemReward = Schemas['RedeemRewardDto'];
export type VoucherOption = Schemas['VoucherOptionDto'];

interface Discount {
  discountType: 'percent' | 'fixed';
  discountValue: number;
  maxDiscountAmount: number | null;
  minOrderValue: number;
  appliesTo?: 'items' | 'shipping';
}

const THOUSAND = 1000;
const money = new Intl.NumberFormat('vi-VN');
// Bản tiếng Việt giữ kiểu viết liền "50.000₫" của cuống vé; en/ja theo kiểu chung "₫50,000"
const vnd = (value: number) => (LANG === 'vi' ? `${money.format(value)}₫` : formatVnd(value));

// Cuống vé ghi gọn: "20%" hoặc "30K"
export function discountShort(v: Discount): string {
  if (v.appliesTo === 'shipping' && v.discountType === 'percent' && v.discountValue >= 100) {
    return $localize`Free ship`;
  }

  if (v.discountType === 'percent') {
    return `${v.discountValue}%`;
  }

  return v.discountValue % THOUSAND === 0 ? `${v.discountValue / THOUSAND}K` : vnd(v.discountValue);
}

// Một dòng điều kiện đọc được ngay: "Giảm tối đa 50.000₫ · Đơn từ 100.000₫"
export function discountTerms(v: Discount): string {
  const parts: string[] = v.appliesTo === 'shipping' ? [$localize`Giảm phí ship, chỉ cho đơn giao tận nơi`] : [];
  if (v.discountType === 'percent' && v.maxDiscountAmount) {
    parts.push($localize`Giảm tối đa ${vnd(v.maxDiscountAmount)}:amount:`);
  }

  parts.push(v.minOrderValue > 0 ? $localize`Đơn từ ${vnd(v.minOrderValue)}:amount:` : $localize`Mọi đơn hàng`);
  return parts.join(' · ');
}

export const VOUCHER_SOURCE: Record<string, string> = { redeem: $localize`Đổi điểm`, birthday: $localize`Quà sinh nhật`, admin: $localize`Quán tặng`, promotion: $localize`Khuyến mãi` };

// Lý do mã chưa dùng được, theo mã lỗi của API
export const VOUCHER_REASON: Record<string, string> = {
  VOUCHER_MIN_ORDER: $localize`Chưa đủ giá trị đơn tối thiểu`,
  VOUCHER_TIER_MISMATCH: $localize`Không áp dụng cho hạng thành viên của bạn`,
  VOUCHER_LOGIN_REQUIRED: $localize`Cần đăng nhập để dùng mã`,
};
