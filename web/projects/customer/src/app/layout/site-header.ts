import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { ChevronLeft, LucideAngularModule, Menu, ShoppingBag, User, X } from 'lucide-angular';

import { map } from 'rxjs';

import { Api } from '../core/api';
import { Auth } from '../core/auth';
import { Back } from '../core/back';
import { Cart } from '../core/cart';
import { Languages } from '../core/lang';
import { LANG, LANG_NAMES, LANG_SHORT } from '../core/locale';
import { givenName } from '../shared/format';
import { HEADER_LINKS } from './nav-items';

@Component({
  selector: 'ot-site-header',
  imports: [RouterLink, RouterLinkActive, LucideAngularModule],
  host: { class: 'sticky top-0 z-30 block rounded-b-lg bg-surface shadow-[var(--ot-shadow-1)]', style: 'padding-top: var(--ot-safe-top)' },
  template: `
    <!-- Máy tính: ba cột, hai bên bằng nhau nên menu luôn nằm đúng giữa trang -->
    <div class="ot-container flex items-center justify-between gap-4 lg:grid lg:grid-cols-[1fr_auto_1fr] lg:gap-6" style="height: var(--ot-header-h)">
      <!-- Trang con trên điện thoại: nút quay lại đứng trước logo, dính theo thanh tiêu đề khi kéo xuống -->
      <div class="flex min-w-0 items-center gap-1 justify-self-start">
        @if (back.target()) {
          <button type="button" class="-ml-2 flex size-11 shrink-0 items-center justify-center rounded-sm active:bg-surface-2 lg:hidden" aria-label="Quay lại" i18n-aria-label (click)="back.go()"><lucide-icon [img]="chevron" [size]="18" /></button>
        }
        <a routerLink="/" class="flex min-w-0 items-center gap-2 md:gap-3">
          @if (logo(); as url) { <img class="size-10 rounded-full object-cover md:size-14 lg:size-10 xl:size-14" [src]="url" alt="" /> } @else { <span class="flex size-10 shrink-0 items-center justify-center rounded-full bg-primary font-serif text-2xl leading-none font-semibold text-on-primary md:size-14 md:text-[34px]" aria-hidden="true">天</span> }
          <span class="font-heading truncate text-xl font-semibold text-primary max-[319px]:text-base lg:max-xl:text-lg xl:text-[26px]">Obento Tensho</span>
        </a>
      </div>

      <nav class="hidden items-center gap-1 lg:flex xl:gap-2" aria-label="Điều hướng chính" i18n-aria-label>
        @for (link of links; track link.path) {
          <a [routerLink]="link.path" routerLinkActive="bg-primary text-on-primary" class="flex h-10 items-center rounded-sm px-3 text-[15px] font-medium whitespace-nowrap transition-colors hover:text-primary xl:px-4 xl:text-base [&.bg-primary]:hover:text-on-primary">{{ link.label }}</a>
        }
      </nav>

      <div class="hidden items-center gap-3 justify-self-end md:ml-auto md:flex lg:ml-0">
        @if (languages.enabled().length > 1) {
          <div class="flex items-center text-sm" role="group" aria-label="Ngôn ngữ" i18n-aria-label>
            @for (l of languages.enabled(); track l) {
              <button type="button" class="flex h-11 items-center rounded-sm px-2 font-medium whitespace-nowrap hover:text-primary" [class.text-primary]="l === lang" [class.text-muted]="l !== lang" [attr.aria-pressed]="l === lang" [attr.lang]="l" [title]="langNames[l]" (click)="languages.switchTo(l)">{{ langShort[l] }}</button>
            }
          </div>
        }
        <a routerLink="/gio-hang" class="relative flex size-11 items-center justify-center" aria-label="Giỏ hàng" i18n-aria-label>
          <lucide-icon [img]="cart" [size]="18" />
          @if (cartState.count() > 0) {
            <span class="absolute top-0.5 right-0 flex h-5 min-w-5 items-center justify-center rounded-full bg-primary px-1 text-xs leading-none font-medium text-on-primary">{{ cartState.count() }}</span>
          }
        </a>
        @if (auth.profile(); as me) {
          <a routerLink="/tai-khoan" class="flex h-11 items-center gap-2 font-medium" [title]="me.fullName"><lucide-icon class="shrink-0 text-muted" [img]="user" [size]="18" /><span class="max-w-[160px] truncate xl:max-w-[200px]" i18n>Xin chào, {{ givenName(me.fullName) }}</span></a>
        } @else {
          <a routerLink="/dang-nhap" class="ot-btn ot-btn-primary whitespace-nowrap" [class.invisible]="!auth.ready()"><lucide-icon class="lg:max-xl:hidden" [img]="user" [size]="18" /> <span i18n>Đăng nhập</span></a>
        }
      </div>
      <button type="button" class="flex size-11 shrink-0 items-center justify-center lg:hidden" aria-label="Mở menu" i18n-aria-label [attr.aria-expanded]="open()" (click)="open.set(!open())"><lucide-icon [img]="open() ? close : menu" [size]="18" /></button>
    </div>
    @if (open()) {
      <nav class="ot-container border-t border-line pb-2 lg:hidden" aria-label="Menu" i18n-aria-label>
        @for (link of links; track link.path) {
          <a [routerLink]="link.path" routerLinkActive="text-primary" class="flex min-h-12 items-center font-medium" (click)="open.set(false)">{{ link.label }}</a>
        }
        @if (languages.enabled().length > 1) {
          <div class="flex flex-wrap gap-2 border-t border-line pt-3 pb-1 md:hidden" role="group" aria-label="Ngôn ngữ" i18n-aria-label>
            @for (l of languages.enabled(); track l) {
              <button type="button" class="ot-btn" [class.ot-btn-primary]="l === lang" [class.ot-btn-outline]="l !== lang" [attr.aria-pressed]="l === lang" [attr.lang]="l" (click)="languages.switchTo(l)">{{ langNames[l] }}</button>
            }
          </div>
        }
      </nav>
    }
  `,
})
export class SiteHeader {
  protected readonly links = HEADER_LINKS;
  protected readonly open = signal(false);
  protected readonly logo = toSignal(inject(Api).getOr<Record<string, string>>('public/settings', {}).pipe(map((v) => v['restaurant.logoUrl'] ?? null)), { initialValue: null });
  protected readonly back = inject(Back);
  protected readonly chevron = ChevronLeft;
  protected readonly menu = Menu;
  protected readonly close = X;
  protected readonly cartState = inject(Cart);
  protected readonly cart = ShoppingBag;
  protected readonly user = User;
  protected readonly auth = inject(Auth);
  protected readonly givenName = givenName;
  protected readonly languages = inject(Languages);
  protected readonly lang = LANG;
  protected readonly langNames = LANG_NAMES;
  protected readonly langShort = LANG_SHORT;
}
