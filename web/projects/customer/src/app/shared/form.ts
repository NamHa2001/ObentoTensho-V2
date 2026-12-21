import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { Observable } from 'rxjs';

import { LANG } from '../core/locale';

const FIELD_ERRORS: Record<string, string> = {
  REQUIRED: $localize`chưa nhập`,
  TOO_SHORT: $localize`quá ngắn`,
  TOO_LONG: $localize`quá dài`,
  INVALID_FORMAT: $localize`không đúng định dạng`,
  OUT_OF_RANGE: $localize`ngoài khoảng cho phép`,
  PASSWORD_TOO_COMMON: $localize`quá phổ biến, hãy chọn mật khẩu khác`,
  PASSWORD_CONTAINS_EMAIL: $localize`không được chứa email`,
  SAME_AS_CURRENT: $localize`phải khác hiện tại`,
};

const FIELD_NAMES: Record<string, string> = {
  fullname: $localize`Họ tên`,
  guestname: $localize`Họ tên`,
  customername: $localize`Họ tên`,
  email: $localize`Email`,
  guestemail: $localize`Email`,
  customeremail: $localize`Email`,
  newemail: $localize`Email mới`,
  phonenumber: $localize`Số điện thoại`,
  guestphone: $localize`Số điện thoại`,
  customerphone: $localize`Số điện thoại`,
  password: $localize`Mật khẩu`,
  newpassword: $localize`Mật khẩu mới`,
  message: $localize`Nội dung`,
  'invoice.buyername': $localize`Tên người mua / công ty`,
  'invoice.nationalid': $localize`Số CCCD`,
  'invoice.taxcode': $localize`Mã số thuế`,
  'invoice.address': $localize`Địa chỉ`,
  'invoice.email': $localize`Email nhận hóa đơn`,
  'invoice.phone': $localize`SĐT người mua`,
  invoicenumber: $localize`Số hóa đơn`,
  reason: $localize`Lý do`,
  memberphone: $localize`SĐT thành viên`,
  guestcount: $localize`Số khách`,
  name: $localize`Tên`,
  title: $localize`Tiêu đề`,
  slug: $localize`Đường dẫn`,
  price: $localize`Giá`,
  categoryid: $localize`Danh mục`,
  startdate: $localize`Từ ngày`,
  enddate: $localize`Đến ngày`,
  contenthtml: $localize`Nội dung`,
  date: $localize`Ngày`,
  time: $localize`Giờ`,
  code: $localize`Mã`,
  note: $localize`Ghi chú`,
};

// Lỗi khách có thể gặp, cùng câu với ApiProblems.cs; chỉ dùng ở bản en/ja
const ERROR_TEXT: Record<string, string> = {
  VALIDATION_FAILED: $localize`Dữ liệu không hợp lệ`,
  UNAUTHENTICATED: $localize`Vui lòng đăng nhập lại`,
  TOKEN_EXPIRED: $localize`Phiên đã hết hạn`,
  INVALID_CREDENTIALS: $localize`Email hoặc mật khẩu không đúng`,
  FORBIDDEN: $localize`Không đủ quyền`,
  NOT_FOUND: $localize`Không tìm thấy`,
  ACCOUNT_LOCKED: $localize`Tài khoản đang bị khóa`,
  TOKEN_INVALID: $localize`Liên kết không hợp lệ hoặc đã hết hạn`,
  SLOT_FULL: $localize`Ca đã đầy`,
  DATE_OUT_OF_RANGE: $localize`Ngày giờ không nằm trong khoảng nhận đặt`,
  OUTSIDE_OPENING_HOURS: $localize`Ngoài giờ mở cửa`,
  OUTSIDE_SERVICE_SLOT: $localize`Giờ đặt không thuộc ca phục vụ nào`,
  DATE_BLOCKED: $localize`Quán tạm ngừng nhận đặt vào thời gian này`,
  RSV_LIMIT: $localize`Số điện thoại đã có đủ đặt bàn đang chờ`,
  OTP_REQUIRED: $localize`Cần xác minh liên hệ`,
  OTP_INVALID: $localize`Mã xác minh không đúng hoặc đã hết hạn`,
  CAPTCHA_FAILED: $localize`Xác minh chống máy tự động không thành công`,
  INVALID_TRANSITION: $localize`Không thể chuyển sang trạng thái này`,
  OPTION_INVALID: $localize`Lựa chọn tùy chọn không hợp lệ`,
  OPTION_UNAVAILABLE: $localize`Tùy chọn đã hết`,
  ITEM_UNAVAILABLE: $localize`Có món không đặt được`,
  ORD_LIMIT: $localize`Số điện thoại đã có đủ đơn đang xử lý`,
  PAYMENT_REQUIRED: $localize`Đơn chưa thanh toán`,
  INVOICE_EXISTS: $localize`Đơn này đã có yêu cầu xuất hóa đơn`,
  DELIVERY_DISABLED: $localize`Quán chưa nhận giao tận nơi`,
  DELIVERY_TOO_FAR: $localize`Địa chỉ ngoài phạm vi giao hàng`,
  ADDRESS_NOT_FOUND: $localize`Không tìm thấy địa chỉ, vui lòng ghi rõ hơn`,
  VOUCHER_SHIPPING_ONLY: $localize`Mã này chỉ giảm phí ship cho đơn giao tận nơi`,
  DELIVERY_UNAVAILABLE: $localize`Chưa tính được phí giao hàng, vui lòng thử lại sau`,
  POINTS_INSUFFICIENT: $localize`Không đủ điểm`,
  VOUCHER_INVALID: $localize`Mã không hợp lệ`,
  VOUCHER_MIN_ORDER: $localize`Chưa đạt giá trị đơn tối thiểu`,
  VOUCHER_TIER_MISMATCH: $localize`Mã không áp dụng cho hạng thành viên này`,
  VOUCHER_EXHAUSTED: $localize`Mã đã hết lượt dùng`,
  VOUCHER_LOGIN_REQUIRED: $localize`Cần đăng nhập để dùng mã này`,
  DATE_OF_BIRTH_LOCKED: $localize`Không thể đổi ngày sinh lúc này, vui lòng liên hệ quán`,
  EMAIL_NOT_VERIFIED: $localize`Cần xác thực email trước`,
  PHONE_NOT_VERIFIED: $localize`Cần xác minh số điện thoại trước`,
  PHONE_TAKEN: $localize`Số điện thoại đã được tài khoản khác xác minh`,
  STEP_UP_REQUIRED: $localize`Cần xác thực lại trước thao tác này`,
  EMAIL_TAKEN: $localize`Email đã được dùng`,
  REVIEW_NOT_ALLOWED: $localize`Đơn hoặc món này không đánh giá được`,
  REVIEW_EXISTS: $localize`Bạn đã đánh giá mục này`,
  REVIEW_LOCKED: $localize`Đánh giá đã quá thời gian sửa`,
  RATE_LIMITED: $localize`Quá nhiều yêu cầu, vui lòng thử lại sau`,
  GAME_DISABLED: $localize`Quán đang tạm tắt mini game`,
  NICKNAME_TAKEN: $localize`Biệt danh đã có người dùng`,
  NICKNAME_LOCKED: $localize`Biệt danh chỉ đổi được 30 ngày một lần`,
  GAME_NO_TICKETS: $localize`Bạn đã hết vé chơi`,
  GAME_DAILY_LIMIT: $localize`Hôm nay bạn đã chơi đủ số lượt, mai quay lại nhé`,
  GAME_COOLDOWN: $localize`Chờ vài giây rồi chơi lượt mới`,
  GAME_SESSION_CLOSED: $localize`Lượt chơi này đã nộp điểm`,
  GAME_SESSION_EXPIRED: $localize`Lượt chơi đã quá hạn nộp điểm`,
};

// labels: nhãn của form đang mở (khóa viết thường) để gọi trường đúng tên người dùng thấy.
// Không bao giờ in tên trường kỹ thuật ("request", "$.categoryId"...) hay mã lỗi thô ra màn hình
export function errorText(e: unknown, labels: Record<string, string> = {}): string {
  const response = e as HttpErrorResponse;
  if (response.status === 0) {
    return $localize`Không kết nối được máy chủ, vui lòng thử lại.`;
  }

  const body = response.error as { title?: string; errorCode?: string; errors?: Record<string, string[]> } | null;
  if (body?.errors) {
    const lines: string[] = [];
    let unknown = false;
    for (const [field, codes] of Object.entries(body.errors)) {
      const key = field.replace(/^\$\./, '').toLowerCase();
      const name = labels[key] ?? FIELD_NAMES[key];
      const reason = FIELD_ERRORS[codes[0]];
      if (name && reason) {
        lines.push(`${name}: ${reason}`);
      } else {
        unknown = true;
      }
    }

    if (unknown) {
      lines.push(lines.length > 0 ? $localize`Một số ô khác chưa đúng` : $localize`Vui lòng kiểm tra lại các ô đã nhập`);
    }

    return lines.join('. ');
  }

  // Máy chủ ghi tiêu đề lỗi bằng tiếng Việt; bản en/ja dịch theo errorCode (docs/srs/22 §4.1), mã lạ thì báo câu chung
  const title = LANG === 'vi' ? body?.title : body?.errorCode ? ERROR_TEXT[body.errorCode] : undefined;
  return title ?? $localize`Có lỗi xảy ra, vui lòng thử lại.`;
}

export function errorCode(e: unknown): string | null {
  return ((e as HttpErrorResponse).error as { errorCode?: string } | null)?.errorCode ?? null;
}

export class Submit {
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  // Nhãn các ô của form hiện tại, để lỗi từ server gọi đúng tên ô
  labels: Record<string, string> = {};

  run<T>(request: Observable<T>, done: (value: T) => void, failed?: (e: unknown) => boolean): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: (value) => {
        this.busy.set(false);
        done(value);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        if (!failed?.(e)) {
          this.error.set(errorText(e, this.labels));
        }
      },
    });
  }
}
