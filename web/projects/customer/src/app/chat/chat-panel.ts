import { afterNextRender, Component, computed, ElementRef, inject, Injector, input, output, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Bot, Ellipsis, ExternalLink, LucideAngularModule, MessageCircle, PhoneCall, RotateCcw, SendHorizontal, UserRound, X } from 'lucide-angular';

import { Modal } from '../shared/modal';
import { CallbackError, ChatSession, MESSAGE_MAX_LENGTH } from './chat-session';
import { ChatLink, parseReply } from './chat-text';

const SUGGESTIONS = [$localize`Quán mở cửa mấy giờ?`, $localize`Món nào bán chạy?`, $localize`Đang có khuyến mãi gì?`, $localize`Đặt bàn thế nào?`];

const ERRORS = {
  network: $localize`Chưa gửi được. Bạn kiểm tra mạng rồi gửi lại nhé.`,
  busy: $localize`Bạn hỏi hơi nhanh, đợi một chút rồi gửi lại nhé.`,
  off: $localize`Trợ lý đang tạm nghỉ. Bạn xem trang Liên hệ để gọi quán nhé.`,
};

const CALLBACK_ERRORS: Record<CallbackError, string> = {
  invalid: $localize`Tên hoặc số điện thoại chưa đúng. Bạn kiểm tra lại nhé.`,
  busy: $localize`Bạn gửi hơi nhiều lần, đợi một lúc rồi gửi lại nhé.`,
  network: $localize`Chưa gửi được. Bạn kiểm tra mạng rồi gửi lại nhé.`,
};

// docs/srs/24 §11: máy tính 380×560 góc phải, điện thoại toàn màn hình. Câu trả lời hiện bằng nội suy chữ, không innerHTML
@Component({
  selector: 'ot-chat-panel',
  imports: [FormsModule, LucideAngularModule, Modal],
  host: { class: 'contents' },
  template: `
    <section class="ot-chat" role="dialog" aria-label="Trợ lý Tensho" i18n-aria-label otModal [closeOnBackdrop]="false" (dismiss)="closed.emit()">
      <header class="flex items-center gap-2 border-b border-line px-4 py-2">
        <lucide-icon [img]="icons.chat" [size]="20" class="shrink-0 text-primary" aria-hidden="true" />
        <div class="min-w-0 flex-1">
          <h2 class="truncate font-medium text-heading" i18n>Trợ lý Tensho</h2>
          @if (!session.aiEnabled()) { <p class="text-xs text-muted" role="status" i18n>Nhân viên đang hỗ trợ bạn</p> }
        </div>
        @if (session.messages().length > 0) {
          <button type="button" class="ot-chat-icon-btn" aria-label="Bắt đầu hội thoại mới" i18n-aria-label title="Bắt đầu hội thoại mới" i18n-title (click)="restart()"><lucide-icon [img]="icons.restart" [size]="18" /></button>
        }
        <button type="button" class="ot-chat-icon-btn" aria-label="Đóng trợ lý" i18n-aria-label (click)="closed.emit()"><lucide-icon [img]="icons.close" [size]="20" /></button>
      </header>

      <div #log class="flex flex-1 flex-col gap-3 overflow-y-auto px-4 py-4" role="log" aria-live="polite" aria-label="Hội thoại" i18n-aria-label>
        <p class="ot-chat-bubble ot-chat-bot">{{ greeting() }}</p>
        @if (session.messages().length === 0 && !session.pending()) {
          <div class="flex flex-wrap gap-2">
            @for (q of suggestions; track q) {
              <button type="button" class="ot-chat-chip" (click)="send(q)">{{ q }}</button>
            }
          </div>
        }
        @for (m of session.messages(); track $index) {
          @if (m.role === 'user') {
            <p class="ot-chat-bubble ot-chat-user">{{ m.text }}</p>
          } @else if (m.role === 'staff') {
            <div class="flex flex-col items-start gap-1">
              <p class="ot-chat-bubble ot-chat-bot">{{ m.text }}</p>
              <p class="flex items-center gap-1 px-1 text-xs text-muted"><lucide-icon [img]="icons.staff" [size]="12" aria-hidden="true" /> <span i18n>Nhân viên Tensho</span></p>
            </div>
          } @else {
            @let reply = parse(m.text);
            <div class="flex flex-col items-start gap-1">
              <p class="ot-chat-bubble ot-chat-bot">{{ reply.text }}</p>
              <p class="flex items-center gap-1 px-1 text-xs text-muted"><lucide-icon [img]="icons.bot" [size]="12" aria-hidden="true" /> <span i18n>Trả lời tự động bởi AI</span></p>
              @if (reply.links.length > 0) {
                <div class="flex flex-wrap gap-2">
                  @for (l of reply.links; track l.path) {
                    @if (l.external) {
                      <a class="ot-chat-chip" [href]="l.path" target="_blank" rel="noopener noreferrer">{{ l.label }} <lucide-icon [img]="icons.external" [size]="14" /></a>
                    } @else {
                      <button type="button" class="ot-chat-chip" (click)="go(l)">{{ l.label }}</button>
                    }
                  }
                </div>
              }
              @if (m.kind === 'turn_limit') {
                <button type="button" class="ot-btn ot-btn-outline" (click)="restart()" i18n>Bắt đầu hội thoại mới</button>
              }
            </div>
          }
        }
        @if (session.pending(); as q) {
          <p class="ot-chat-bubble ot-chat-user">{{ q }}</p>
          <p class="ot-chat-bubble ot-chat-bot flex items-center gap-2 text-muted">
            <lucide-icon [img]="icons.typing" [size]="20" class="animate-pulse" aria-hidden="true" />
            <span i18n>Tensho đang nhập</span>
          </p>
        }
        @if (session.callbackRequested()) {
          <p class="ot-chat-bubble ot-chat-bot" role="status" i18n>Quán đã nhận số của bạn. Nhân viên sẽ gọi lại cho bạn sớm.</p>
        } @else if (callbackShown()) {
          <!-- FR-BOT-06: form riêng, tên và SĐT không thành tin nhắn, không gửi cho trợ lý AI -->
          <form class="ot-chat-callback" (ngSubmit)="callback()">
            <p class="font-medium" i18n>Để lại số để quán gọi lại</p>
            <label class="text-sm"><span i18n>Tên của bạn</span><input class="ot-input" name="cbName" autocomplete="name" maxlength="100" [ngModel]="cbName()" (ngModelChange)="cbName.set($event)" /></label>
            <label class="text-sm"><span i18n>Số điện thoại</span><input class="ot-input" name="cbPhone" type="tel" inputmode="tel" autocomplete="tel" maxlength="20" [ngModel]="cbPhone()" (ngModelChange)="cbPhone.set($event)" /></label>
            @if (cbError(); as e) { <p class="text-sm text-danger" role="alert">{{ callbackErrors[e] }}</p> }
            <div class="flex flex-wrap gap-2">
              <button class="ot-btn ot-btn-primary" [disabled]="cbBusy() || !cbName().trim() || !cbPhone().trim()" i18n>Gửi số</button>
              @if (callbackOpen()) { <button type="button" class="ot-btn ot-btn-outline" (click)="callbackOpen.set(false)" i18n>Để sau</button> }
            </div>
            <p class="text-xs text-muted" i18n>Số chỉ dùng để quán gọi lại, không gửi cho trợ lý AI.</p>
          </form>
        }
        @if (session.error(); as e) {
          <div class="flex flex-col items-start gap-2" role="alert">
            <p class="text-sm text-danger">{{ errors[e] }}</p>
            @if (e !== 'off') {
              <button type="button" class="ot-btn ot-btn-outline" (click)="send(text())" i18n>Gửi lại</button>
            }
          </div>
        }
      </div>

      <form class="border-t border-line px-4 pt-3 pb-2" (ngSubmit)="send(text())">
        @if (!session.callbackRequested() && !callbackShown()) {
          <button type="button" class="ot-chat-chip mb-2" (click)="openCallback()"><lucide-icon [img]="icons.phone" [size]="14" aria-hidden="true" /> <span i18n>Để lại số để quán gọi lại</span></button>
        }
        <div class="flex items-end gap-2">
          <label class="sr-only" for="ot-chat-input" i18n>Câu hỏi cho trợ lý</label>
          <textarea
            #box
            id="ot-chat-input"
            name="message"
            class="ot-input ot-chat-input"
            rows="1"
            placeholder="Nhập câu hỏi"
            i18n-placeholder
            [maxlength]="maxLength"
            [disabled]="session.ended"
            [ngModel]="text()"
            (ngModelChange)="text.set($event)"
            (keydown.enter)="enter($event)"
          ></textarea>
          <button class="ot-btn ot-btn-primary ot-chat-send" aria-label="Gửi" i18n-aria-label [disabled]="!text().trim() || session.pending() !== null || session.ended">
            <lucide-icon [img]="icons.send" [size]="18" />
          </button>
        </div>
        @if (text().length > maxLength - 100) {
          <p class="mt-1 text-right text-xs text-muted">{{ text().length }}/{{ maxLength }}</p>
        }
        <p class="mt-2 text-xs text-muted" i18n>Có thể nhầm. Giá và giờ chính xác xem ở trang Thực đơn. Hội thoại được lưu 90 ngày để quán hỗ trợ bạn.</p>
      </form>
    </section>
  `,
})
export class ChatPanel {
  readonly greeting = input.required<string>();
  readonly preview = input(false);
  readonly closed = output<void>();

  protected readonly session = inject(ChatSession);
  protected readonly suggestions = SUGGESTIONS;
  protected readonly errors = ERRORS;
  protected readonly maxLength = MESSAGE_MAX_LENGTH;
  protected readonly icons = { chat: MessageCircle, close: X, restart: RotateCcw, send: SendHorizontal, typing: Ellipsis, bot: Bot, external: ExternalLink, phone: PhoneCall, staff: UserRound };
  protected readonly parse = parseReply;
  protected readonly text = signal('');
  protected readonly callbackErrors = CALLBACK_ERRORS;
  // Khách bấm nút để lại số, hoặc trợ lý vừa mời để lại số
  protected readonly callbackOpen = signal(false);
  protected readonly callbackShown = computed(() => this.callbackOpen() || this.session.offered());
  protected readonly cbName = signal('');
  protected readonly cbPhone = signal('');
  protected readonly cbError = signal<CallbackError | null>(null);
  protected readonly cbBusy = signal(false);

  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly log = viewChild.required<ElementRef<HTMLElement>>('log');
  private readonly box = viewChild.required<ElementRef<HTMLTextAreaElement>>('box');

  constructor() {
    afterNextRender(() => this.scrollToEnd());
    void this.session.restore().then(() => this.scrollToEnd());
  }

  protected async send(question: string): Promise<void> {
    this.text.set(question);
    this.scrollToEnd();
    if (await this.session.ask(question, this.preview())) {
      this.text.set('');
    }
    this.scrollToEnd();
  }

  // Enter gửi, Shift+Enter xuống dòng; đang gõ tiếng Việt (bộ gõ chưa chốt chữ) thì Enter không gửi
  protected enter(event: Event): void {
    const key = event as KeyboardEvent;
    if (!key.shiftKey && !key.isComposing) {
      event.preventDefault();
      void this.send(this.text());
    }
  }

  // Điện thoại: khung chat che cả màn hình nên đóng lại để thấy trang vừa mở; máy tính giữ khung bên cạnh
  protected go(link: ChatLink): void {
    if (!window.matchMedia?.('(min-width: 768px)').matches) {
      this.closed.emit();
    }
    void this.router.navigateByUrl(link.path);
  }

  protected openCallback(): void {
    this.callbackOpen.set(true);
    this.scrollToEnd();
  }

  protected async callback(): Promise<void> {
    if (this.cbBusy()) {
      return;
    }

    this.cbBusy.set(true);
    this.cbError.set(await this.session.requestCallback(this.cbName(), this.cbPhone(), this.preview()));
    this.cbBusy.set(false);
    if (!this.cbError()) {
      this.callbackOpen.set(false);
    }
    this.scrollToEnd();
  }

  protected restart(): void {
    this.callbackOpen.set(false);
    this.session.restart();
    this.text.set('');
    this.box().nativeElement.focus();
  }

  private scrollToEnd(): void {
    afterNextRender(
      () => {
        const log = this.log().nativeElement;
        log.scrollTop = log.scrollHeight;
      },
      { injector: this.injector },
    );
  }
}
