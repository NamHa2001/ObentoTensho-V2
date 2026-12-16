import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Eye, EyeOff, Lock, LucideAngularModule, Mail } from 'lucide-angular';

import { Auth } from '../../core/auth';
import { safeNext } from '../../core/safe-next';
import { Submit } from '../../shared/form';
import { AuthCard } from './auth-card';

@Component({
  selector: 'ot-login',
  imports: [FormsModule, RouterLink, LucideAngularModule, AuthCard],
  template: `
    <ot-auth-card heading="Đăng nhập" i18n-heading subtitle="Đăng nhập để đặt món, giữ bàn và tích điểm dễ dàng hơn." i18n-subtitle>
      <form class="ot-auth-form" (ngSubmit)="submit()">
        <label><span i18n>Email</span><span class="ot-auth-field"><span class="ot-auth-icon"><lucide-icon [img]="icons.mail" [size]="18" /></span><input class="ot-input" name="email" type="email" inputmode="email" placeholder="Email của bạn" i18n-placeholder autocomplete="username" required [attr.aria-invalid]="missing().email || null" [(ngModel)]="email" /></span>@if (missing().email) { <span class="ot-error mt-1 block text-sm" i18n>Chưa nhập email</span> }</label>
        <label><span i18n>Mật khẩu</span><span class="ot-auth-field"><span class="ot-auth-icon"><lucide-icon [img]="icons.lock" [size]="18" /></span><input class="ot-input" name="password" [type]="show() ? 'text' : 'password'" placeholder="Nhập mật khẩu của bạn" i18n-placeholder autocomplete="current-password" required [attr.aria-invalid]="missing().password || null" [(ngModel)]="password" /><button type="button" class="ot-auth-eye" [attr.aria-label]="show() ? hidePassword : showPassword" [attr.aria-pressed]="show()" (click)="show.set(!show())"><lucide-icon [img]="show() ? icons.hide : icons.eye" [size]="18" /></button></span>@if (missing().password) { <span class="ot-error mt-1 block text-sm" i18n>Chưa nhập mật khẩu</span> }</label>
        <a class="ot-auth-link inline-flex min-h-11 items-center justify-self-end" routerLink="/quen-mat-khau" i18n>Quên mật khẩu?</a>
        @if (form.error(); as e) { <p class="ot-error" role="alert">{{ e }}</p> }
        <button class="ot-btn ot-btn-primary w-full" [disabled]="form.busy()" i18n>Đăng nhập</button>
        <p class="ot-auth-foot" i18n>Chưa có tài khoản? <a class="ot-auth-link" routerLink="/dang-ky" [queryParams]="{ next: next }">Đăng ký</a></p>
      </form>
    </ot-auth-card>
  `,
})
export class Login {
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);
  protected readonly next = inject(ActivatedRoute).snapshot.queryParamMap.get('next');
  protected readonly form = new Submit();
  protected readonly icons = { mail: Mail, lock: Lock, eye: Eye, hide: EyeOff };
  protected readonly show = signal(false);
  protected readonly showPassword = $localize`Hiện mật khẩu`;
  protected readonly hidePassword = $localize`Ẩn mật khẩu`;
  protected email = '';
  protected password = '';

  // Ô trống báo ngay dưới ô đó, không gửi lên server
  protected readonly missing = signal({ email: false, password: false });

  protected submit(): void {
    const missing = { email: !this.email.trim(), password: !this.password };
    this.missing.set(missing);
    if (missing.email || missing.password) {
      return;
    }

    this.form.run(this.auth.login(this.email, this.password), () => void this.router.navigateByUrl(safeNext(this.next)));
  }
}
