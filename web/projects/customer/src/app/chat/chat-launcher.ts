import { afterNextRender, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { LucideAngularModule, MessageCircle } from 'lucide-angular';
import { filter, map } from 'rxjs';

import { Api } from '../core/api';
import { LANG } from '../core/locale';
import { ChatPanel } from './chat-panel';

const PREVIEW_KEY = 'ot-chat-preview';

// Trang thanh toán không hiện trợ lý để khách không bị phân tâm và nút không che nút Đặt hàng
const HIDDEN = [/^\/thanh-toan(?:[/?#]|$)/];
// Trang có thanh "Thêm vào giỏ" cố định ở đáy (điện thoại): nút nằm cao hơn thanh đó
const BUY_BAR = /^\/menu\/[^/?#]+/;

// docs/srs/24 FR-BOT-01, §10: chỉ chạy ở trình duyệt, đọc cài đặt khi trình duyệt rảnh; khung chat là phần tải riêng
// (@defer) nên trang chủ không nặng thêm. chat.mode: off = không hiện, preview = chỉ khi mở trang có ?chat=preview, on = mọi khách
@Component({
  selector: 'ot-chat-launcher',
  imports: [LucideAngularModule, ChatPanel],
  template: `
    @if (visible()) {
      @if (!open()) {
        <button type="button" class="ot-chat-launch" [class.ot-chat-launch-high]="raised()" aria-label="Hỏi Tensho" i18n-aria-label title="Hỏi Tensho" i18n-title aria-haspopup="dialog" (click)="open.set(true)">
          <lucide-icon [img]="icon" [size]="24" />
        </button>
      }
      @defer (when open(); prefetch on idle) {
        @if (open()) {
          <ot-chat-panel [greeting]="greeting()" [preview]="preview()" (closed)="open.set(false)" />
        }
      }
    }
  `,
})
export class ChatLauncher {
  protected readonly icon = MessageCircle;
  protected readonly open = signal(false);
  protected readonly greeting = signal('');
  protected readonly preview = signal(false);

  private readonly mode = signal<'off' | 'preview' | 'on'>('off');
  private readonly router = inject(Router);
  private readonly url = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      map((e) => e.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );

  protected readonly visible = computed(() => (this.mode() === 'on' || (this.mode() === 'preview' && this.preview())) && !HIDDEN.some((r) => r.test(this.url())));
  protected readonly raised = computed(() => BUY_BAR.test(this.url()));

  private readonly api = inject(Api);

  constructor() {
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      this.preview.set(previewRequested());
      const idle = window.requestIdleCallback ?? ((fn: () => void) => window.setTimeout(fn, 1));
      idle(() => {
        const sub = this.api.getOr<Record<string, string>>('public/settings', {}).subscribe((s) => {
          const mode = s['chat.mode'];
          // Lời chào trong Cài đặt viết bằng tiếng Việt; bản en/ja dùng câu chào cố định đã dịch
          this.greeting.set(LANG === 'vi' ? (s['chat.greeting'] ?? '') : $localize`Chào bạn, Tensho có thể giúp gì cho bạn?`);
          this.mode.set(mode === 'on' || mode === 'preview' ? mode : 'off');
        });
        destroyRef.onDestroy(() => sub.unsubscribe());
      });
    });
  }
}

// ?chat=preview chỉ cần ở trang đầu tiên; nhớ trong phiên để đi sang trang khác vẫn thấy
function previewRequested(): boolean {
  try {
    if (new URLSearchParams(location.search).get('chat') === 'preview') {
      sessionStorage.setItem(PREVIEW_KEY, '1');
    }
    return sessionStorage.getItem(PREVIEW_KEY) === '1';
  } catch {
    return new URLSearchParams(location.search).get('chat') === 'preview';
  }
}
