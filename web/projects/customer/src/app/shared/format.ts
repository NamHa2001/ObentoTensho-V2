import { Pipe, PipeTransform } from '@angular/core';
import { Schemas } from '@ot/api';

import { INTL_LOCALE, LANG } from '../core/locale';

export const ORDER_STATUS: Record<string, string> = { pending: $localize`Chờ xác nhận`, preparing: $localize`Đang chuẩn bị`, ready: $localize`:order status:Sẵn sàng`, delivering: $localize`Đang giao`, completed: $localize`Hoàn thành`, cancelled: $localize`Đã hủy` };
export const RESERVATION_STATUS: Record<string, string> = { pending: $localize`Chờ xác nhận`, confirmed: $localize`Đã xác nhận`, checked_in: $localize`Đã đến`, completed: $localize`Hoàn thành`, cancelled: $localize`Đã hủy`, no_show: $localize`Không đến` };
export const TIERS: Record<string, string> = { bronze: $localize`:member tier:Đồng`, silver: $localize`:member tier:Bạc`, gold: $localize`:member tier:Vàng`, diamond: $localize`:member tier:Kim cương` };

// yyyy-MM-dd hoặc thời điểm UTC ⇒ ngày giờ Việt Nam
@Pipe({ name: 'vnDate' })
export class VnDatePipe implements PipeTransform {
  transform(value: string | null | undefined, withTime = false): string {
    if (!value) {
      return '';
    }

    // Ngày không kèm giờ đọc theo UTC để không lệch sang ngày khác; định dạng theo ngôn ngữ (BR-I18N-10)
    const dateOnly = /^\d{4}-\d{2}-\d{2}$/.test(value);
    const date = new Intl.DateTimeFormat(INTL_LOCALE, { timeZone: dateOnly ? 'UTC' : 'Asia/Ho_Chi_Minh', day: '2-digit', month: '2-digit', year: 'numeric' }).format(new Date(dateOnly ? `${value}T00:00:00Z` : value));
    if (dateOnly || !withTime) {
      return date;
    }

    const time = new Intl.DateTimeFormat(INTL_LOCALE, { timeZone: 'Asia/Ho_Chi_Minh', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date(value));
    return LANG === 'ja' ? `${date} ${time}` : `${time} ${date}`;
  }
}

export function imageUrl(image: Schemas['ImageDto'] | null | undefined): string | null {
  return image?.variants.at(-1)?.url ?? null;
}

export function today(): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' }).format(new Date());
}

export function addDays(date: string, days: number): string {
  return new Date(Date.parse(`${date}T00:00:00Z`) + days * 86400000).toISOString().slice(0, 10);
}

// Số lưu dạng +84…, khách quen đọc và gõ dạng 0…
export function localPhone(phone: string | null | undefined): string {
  return phone ? phone.replace(/^\+84/, '0') : '';
}

// Người Việt được gọi bằng tên, là từ cuối của họ tên
export function givenName(fullName: string): string {
  return fullName.trim().split(/\s+/).at(-1) ?? fullName;
}
