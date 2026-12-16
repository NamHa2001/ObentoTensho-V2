import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { switchMap } from 'rxjs';

import { Api } from '../../core/api';
import { Auth } from '../../core/auth';
import { safeNext } from '../../core/safe-next';
import { Turnstile } from '../../core/turnstile';
import { Submit } from '../../shared/form';
import { localPhone } from '../../shared/format';
import { AuthCard } from './auth-card';

const RESEND_SECONDS = 60;

@Component({
  selector: 'ot-phone-verify',
  imports: [FormsModule, RouterLink, AuthCard],
  template: `
    <ot-auth-card heading="Xác minh số điện thoại" i18n-heading subtitle="Bước cuối để đặt bàn, đặt món và nhận voucher sinh nhật." i18n-subtitle>
      <form class="ot-auth-form" (ngSubmit)="verify()">
      @if (auth.profile()?.isPhoneVerified) {
        <p i18n>Số điện thoại đã được xác minh.</p>
        <a class="ot-btn ot-btn-primary" routerLink="/tai-khoan" i18n>Về tài khoản</a>
      } @else {
        @if (!phone()) {
          <p i18n>Tài khoản chưa có số điện thoại. Hãy thêm số trong tài khoản rồi quay lại để xác minh.</p>
          <a class="ot-btn ot-btn-primary" routerLink="/tai-khoan/thong-tin" i18n>Thêm số điện thoại</a>
        } @else {
        <p i18n>Mã 6 số sẽ gửi qua SMS tới <b>{{ phone() }}</b>. Cần xác minh để đặt bàn, đặt món và nhận voucher sinh nhật.</p>
        <button type="button" class="ot-btn ot-btn-outline" [disabled]="sender.busy() || wait() > 0" (click)="send()">@if (wait() > 0) { <ng-container i18n>Gửi lại sau {{ wait() }} giây</ng-container> } @else if (sent()) { <ng-container i18n>Gửi lại mã</ng-container> } @else { <ng-container i18n>Gửi mã</ng-container> }</button>
        @if (sender.error(); as e) { <p class="ot-error" role="alert">{{ e }}</p> }
        @if (sent()) {
          <label><span i18n>Mã xác minh</span><input class="ot-input" name="code" inputmode="numeric" autocomplete="one-time-code" maxlength="6" required [(ngModel)]="code" /></label>
          @if (form.error(); as e) { <p class="ot-error" role="alert">{{ e }}</p> }
          <button class="ot-btn ot-btn-primary" [disabled]="form.busy()" i18n>Xác minh</button>
        }
        <p class="text-sm"><a class="text-primary" routerLink="/tai-khoan/thong-tin" i18n>Sai số điện thoại? Sửa trong tài khoản</a></p>
        }
      }
      </form>
    </ot-auth-card>
  `,
})
export class PhoneVerify {
  private readonly api = inject(Api);
  private readonly turnstile = inject(Turnstile);
  private readonly router = inject(Router);
  private readonly next = inject(ActivatedRoute).snapshot.queryParamMap.get('next');
  protected readonly auth = inject(Auth);
  protected readonly phone = computed(() => localPhone(this.auth.profile()?.phoneNumber));
  protected readonly form = new Submit();
  protected readonly sender = new Submit();
  protected readonly sent = signal(false);
  protected readonly wait = signal(0);
  private readonly destroy = inject(DestroyRef);
  protected code = '';

  protected send(): void {
    this.sender.run(this.turnstile.headers().pipe(switchMap((h) => this.api.post('account/phone/send-code', {}, h))), () => {
      this.sent.set(true);
      this.startWait();
    });
  }

  // Server cho gửi lại sau 60 giây
  private startWait(): void {
    this.wait.set(RESEND_SECONDS);
    const timer = setInterval(() => {
      this.wait.update((s) => s - 1);
      if (this.wait() <= 0) {
        clearInterval(timer);
      }
    }, 1000);
    this.destroy.onDestroy(() => clearInterval(timer));
  }

  protected verify(): void {
    this.form.run(this.api.post('account/phone/verify', { code: this.code }).pipe(switchMap(() => this.auth.loadProfile())), () => void this.router.navigateByUrl(safeNext(this.next)));
  }
}

// Khi tắt bắt buộc xác minh SĐT: đặt bàn, đặt món chỉ cần email đã xác thực qua liên kết trong thư
@Component({
  selector: 'ot-email-verify',
  imports: [RouterLink, AuthCard],
  template: `
    <ot-auth-card heading="Xác thực email" i18n-heading subtitle="Bước cuối để đặt bàn, đặt món và nhận voucher sinh nhật." i18n-subtitle>
      <div class="ot-auth-form">
        @if (auth.profile()?.isEmailVerified) {
          <p i18n>Email đã được xác thực.</p>
          <button type="button" class="ot-btn ot-btn-primary" (click)="continue()" i18n>Tiếp tục</button>
        } @else {
          <p i18n>Quán đã gửi liên kết xác thực tới <b>{{ auth.profile()?.email }}</b>. Mở thư, bấm liên kết rồi quay lại đây bấm "Tôi đã xác thực". Không thấy thư thì xem cả mục Spam.</p>
          <button type="button" class="ot-btn ot-btn-primary" [disabled]="form.busy()" (click)="check()" i18n>Tôi đã xác thực</button>
          @if (form.error(); as e) { <p class="ot-error" role="alert">{{ e }}</p> }
          <button type="button" class="ot-btn ot-btn-outline" [disabled]="sender.busy() || resent()" (click)="resend()">@if (resent()) { <ng-container i18n>Đã gửi lại thư</ng-container> } @else { <ng-container i18n>Gửi lại thư</ng-container> }</button>
          <p class="text-sm"><a class="text-primary" routerLink="/tai-khoan/thong-tin" i18n>Sai email? Sửa trong tài khoản</a></p>
        }
      </div>
    </ot-auth-card>
  `,
})
export class EmailVerify {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly next = inject(ActivatedRoute).snapshot.queryParamMap.get('next');
  protected readonly auth = inject(Auth);
  protected readonly form = new Submit();
  protected readonly sender = new Submit();
  protected readonly resent = signal(false);

  protected check(): void {
    this.form.run(this.auth.loadProfile(), (p) => {
      if (p.isEmailVerified) {
        this.continue();
      } else {
        this.form.error.set($localize`Email chưa được xác thực. Hãy bấm liên kết trong thư trước.`);
      }
    });
  }

  protected resend(): void {
    this.sender.run(this.api.post('auth/resend-verification', { email: this.auth.profile()?.email }), () => this.resent.set(true));
  }

  protected continue(): void {
    void this.router.navigateByUrl(safeNext(this.next));
  }
}
