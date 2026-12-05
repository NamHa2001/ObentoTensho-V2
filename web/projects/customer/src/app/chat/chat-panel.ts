import { afterNextRender, Component, ElementRef, inject, Injector, input, output, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Bot, Ellipsis, ExternalLink, LucideAngularModule, MessageCircle, RotateCcw, SendHorizontal, X } from 'lucide-angular';

import { Modal } from '../shared/modal';
import { ChatSession, MESSAGE_MAX_LENGTH } from './chat-session';
import { ChatLink, parseReply } from './chat-text';

const SUGGESTIONS = ['Quán mở cửa mấy giờ?', 'Món nào bán chạy?', 'Đang có khuyến mãi gì?', 'Đặt bàn thế nào?'];

const ERRORS = {
  network: 'Chưa gửi được. Bạn kiểm tra mạng rồi gửi lại nhé.',
  busy: 'Bạn hỏi hơi nhanh, đợi một chút rồi gửi lại nhé.',
  off: 'Trợ lý đang tạm nghỉ. Bạn xem trang Liên hệ để gọi quán nhé.',
};

// docs/srs/24 §11: máy tính 380×560 góc phải, điện thoại toàn màn hình. Câu trả lời hiện bằng nội suy chữ, không innerHTML
@Component({
  selector: 'ot-chat-panel',
  imports: [FormsModule, LucideAngularModule, Modal],
  host: { class: 'contents' },
  template: `
    <section class="ot-chat" role="dialog" aria-label="Trợ lý Tensho" otModal [closeOnBackdrop]="false" (dismiss)="closed.emit()">
      <header class="flex items-center gap-2 border-b border-line px-4 py-2">
        <span class="flex size-8 items-center justify-center rounded-full bg-primary-soft text-primary"><lucide-icon [img]="icons.chat" [size]="16" /></span>
        <div class="min-w-0 flex-1">
          <h2 class="truncate font-medium text-heading">Trợ lý Tensho</h2>
          <p class="flex items-center gap-1 text-xs text-muted"><lucide-icon [img]="icons.bot" [size]="12" aria-hidden="true" /> AI tự động trả lời</p>
        </div>
        @if (session.messages().length > 0) {
          <button type="button" class="ot-chat-icon-btn" aria-label="Bắt đầu hội thoại mới" title="Bắt đầu hội thoại mới" (click)="restart()"><lucide-icon [img]="icons.restart" [size]="18" /></button>
        }
        <button type="button" class="ot-chat-icon-btn" aria-label="Đóng trợ lý" (click)="closed.emit()"><lucide-icon [img]="icons.close" [size]="20" /></button>
      </header>

      <div #log class="flex flex-1 flex-col gap-3 overflow-y-auto px-4 py-4" role="log" aria-live="polite" aria-label="Hội thoại">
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
          } @else {
            @let reply = parse(m.text);
            <div class="flex flex-col items-start gap-1">
              <p class="ot-chat-bubble ot-chat-bot">{{ reply.text }}</p>
              <p class="flex items-center gap-1 px-1 text-xs text-muted"><lucide-icon [img]="icons.bot" [size]="12" aria-hidden="true" /> Trả lời tự động bởi AI</p>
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
                <button type="button" class="ot-btn ot-btn-outline" (click)="restart()">Bắt đầu hội thoại mới</button>
              }
            </div>
          }
        }
        @if (session.pending(); as q) {
          <p class="ot-chat-bubble ot-chat-user">{{ q }}</p>
          <p class="ot-chat-bubble ot-chat-bot flex items-center gap-2 text-muted">
            <lucide-icon [img]="icons.typing" [size]="20" class="animate-pulse" aria-hidden="true" />
            <span>Tensho đang nhập</span>
          </p>
        }
        @if (session.error(); as e) {
          <div class="flex flex-col items-start gap-2" role="alert">
            <p class="text-sm text-danger">{{ errors[e] }}</p>
            @if (e !== 'off') {
              <button type="button" class="ot-btn ot-btn-outline" (click)="send(text())">Gửi lại</button>
            }
          </div>
        }
      </div>

      <form class="border-t border-line px-4 pt-3 pb-2" (ngSubmit)="send(text())">
        <div class="flex items-end gap-2">
          <label class="sr-only" for="ot-chat-input">Câu hỏi cho trợ lý</label>
          <textarea
            #box
            id="ot-chat-input"
            name="message"
            class="ot-input ot-chat-input"
            rows="1"
            placeholder="Hỏi về món, giờ mở cửa, khuyến mãi"
            [maxlength]="maxLength"
            [disabled]="session.ended"
            [ngModel]="text()"
            (ngModelChange)="text.set($event)"
            (keydown.enter)="enter($event)"
          ></textarea>
          <button class="ot-btn ot-btn-primary ot-chat-send" aria-label="Gửi" [disabled]="!text().trim() || session.pending() !== null || session.ended">
            <lucide-icon [img]="icons.send" [size]="18" />
          </button>
        </div>
        @if (text().length > maxLength - 100) {
          <p class="mt-1 text-right text-xs text-muted">{{ text().length }}/{{ maxLength }}</p>
        }
        <p class="mt-2 text-xs text-muted">Trợ lý tự động, có thể nhầm. Giá và giờ chính xác xem ở trang Thực đơn.</p>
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
  protected readonly icons = { chat: MessageCircle, close: X, restart: RotateCcw, send: SendHorizontal, typing: Ellipsis, bot: Bot, external: ExternalLink };
  protected readonly parse = parseReply;
  protected readonly text = signal('');

  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly log = viewChild.required<ElementRef<HTMLElement>>('log');
  private readonly box = viewChild.required<ElementRef<HTMLTextAreaElement>>('box');

  constructor() {
    afterNextRender(() => this.scrollToEnd());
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

  protected restart(): void {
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
