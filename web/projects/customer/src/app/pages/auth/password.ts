import { afterNextRender, Component, computed, inject, signal } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute as ActivatedRoutePublic, RouterLink } from '@angular/router';

import { Api } from '../../core/api';
import { Submit } from '../../shared/form';
import { AuthCard } from './auth-card';

// SEC-46: token trong #fragment của liên kết email, đọc xong xóa khỏi thanh địa chỉ
export function takeToken(doc: Document): string {
  const match = /[#&]token=([^&]+)/.exec(doc.location.hash);
  if (match) {
    history.replaceState(null, '', doc.location.pathname + doc.location.search);
  }

  return match ? decodeURIComponent(match[1]) : '';
}

const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

@Component({
  selector: 'ot-forgot',
  imports: [FormsModule, AuthCard],
  template: `
    <ot-auth-card heading="Quên mật khẩu" i18n-heading subtitle="Nhập email đã đăng ký, quán sẽ gửi liên kết đặt lại mật khẩu cho bạn." i18n-subtitle>
      <form class="ot-auth-form" (ngSubmit)="submit()">
      @if (done()) {
        <p i18n>Nếu email có tài khoản, liên kết đặt lại mật khẩu đã được gửi tới hộp thư của bạn.</p>
      } @else {
        <label><span i18n>Email</span><input class="ot-input" name="email" type="email" required [(ngModel)]="email" /></label>
        @if (form.error(); as e) { <p class="ot-error" role="alert">{{ e }}</p> }
        <button class="ot-btn ot-btn-primary" [disabled]="form.busy()" i18n>Gửi liên kết</button>
      }
      </form>
    </ot-auth-card>
  `,
})
export class Forgot {
  private readonly api = inject(Api);
  protected readonly form = new Submit();
  protected readonly done = signal(false);
  protected email = '';

  protected submit(): void {
    // Server luôn trả thành công để không lộ email, nên phải tự kiểm tra trước khi báo đã gửi
    if (!EMAIL.test(this.email.trim())) {
      this.form.error.set($localize`Vui lòng nhập đúng địa chỉ email.`);
      return;
    }

    this.form.run(this.api.post('auth/forgot-password', { email: this.email.trim() }), () => this.done.set(true));
  }
}

@Component({
  selector: 'ot-reset',
  imports: [FormsModule, RouterLink, AuthCard],
  template: `
    <ot-auth-card heading="Đặt lại mật khẩu" i18n-heading subtitle="Tạo mật khẩu mới từ 10 ký tự cho tài khoản của bạn." i18n-subtitle>
      <form class="ot-auth-form" (ngSubmit)="submit()">
      @if (done()) {
        <p i18n>Đã đổi mật khẩu.</p><a class="ot-btn ot-btn-primary" routerLink="/dang-nhap" i18n>Đăng nhập</a>
      } @else if (missing()) {
        <p i18n>Liên kết không hợp lệ hoặc đã hết hạn. Vui lòng yêu cầu gửi lại liên kết đặt lại mật khẩu.</p>
        <a class="ot-btn ot-btn-primary" routerLink="/quen-mat-khau" i18n>Gửi lại liên kết</a>
      } @else {
        <label><span i18n>Mật khẩu mới (từ 10 ký tự)</span><input class="ot-input" name="password" type="password" autocomplete="new-password" required minlength="10" [(ngModel)]="password" /></label>
        <label><span i18n>Nhập lại mật khẩu</span><input class="ot-input" name="confirm" type="password" autocomplete="new-password" required [(ngModel)]="confirm" /></label>
        @if (form.error(); as e) { <p class="ot-error" role="alert">{{ e }}</p> }
        <button class="ot-btn ot-btn-primary" [disabled]="form.busy()" i18n>Lưu</button>
      }
      </form>
    </ot-auth-card>
  `,
})
export class Reset {
  private readonly api = inject(Api);
  private readonly token = takeToken(inject(DOCUMENT));
  protected readonly form = new Submit();
  protected readonly done = signal(false);
  // Mã nằm sau dấu # nên máy chủ không thấy; chỉ kết luận thiếu mã khi đã chạy ở trình duyệt
  protected readonly missing = signal(false);
  protected password = '';
  protected confirm = '';

  constructor() {
    afterNextRender(() => this.missing.set(!this.token));
  }

  protected submit(): void {
    if (this.password !== this.confirm) {
      this.form.error.set($localize`Hai mật khẩu chưa khớp.`);
      return;
    }

    this.form.run(this.api.post('auth/reset-password', { token: this.token, newPassword: this.password }), () => this.done.set(true));
  }
}

// Xác nhận bằng một lần POST token: dùng cho xác thực email, đổi email, xác nhận bản tin
@Component({
  selector: 'ot-token-action',
  imports: [RouterLink, AuthCard],
  template: `
    <ot-auth-card [heading]="title" [subtitle]="subtitle()">
      <div class="ot-auth-form">
      @if (form.busy()) { <p i18n>Đang xử lý…</p> }
      @if (done()) { <p i18n>Thành công.</p><a class="ot-btn ot-btn-primary" routerLink="/" i18n>Về trang chủ</a> }
      @if (form.error(); as e) { <p class="ot-error" role="alert">{{ e }}</p> }
      </div>
    </ot-auth-card>
  `,
})
export class TokenAction {
  private readonly api = inject(Api);
  protected readonly form = new Submit();
  protected readonly done = signal(false);
  protected title = '';
  // Dòng phụ đi theo trạng thái: lỗi thì không còn ghi "đang xác nhận"
  protected readonly subtitle = computed(() => (this.form.error() ? '' : this.done() ? $localize`Liên kết đã được xác nhận.` : $localize`Đang xác nhận liên kết bạn mở từ email.`));

  constructor() {
    const route = inject(ActivatedRoutePublic).snapshot.data as { title: string; endpoint: string };
    this.title = route.title;
    this.form.run(this.api.post(route.endpoint, { token: takeToken(inject(DOCUMENT)) }), () => this.done.set(true));
  }
}
