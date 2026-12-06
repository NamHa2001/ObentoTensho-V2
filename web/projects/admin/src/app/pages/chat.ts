import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Schemas } from '@ot/api';
import { map } from 'rxjs';
import { Bot, ChevronLeft, ChevronRight, LucideAngularModule, PhoneCall, SendHorizontal, User, UserRound } from 'lucide-angular';

import { Api } from '../core/api';
import { Live, reloadOnLive } from '../core/live';
import { Latest, Submit, VnDatePipe } from '../shared/ui';

type Row = Schemas['AdminChatConversationListItemDto'];
type Conversation = Schemas['AdminChatConversationDto'];
type Message = Schemas['AdminChatMessageDto'];

const SENDER: Record<Message['sender'], string> = { customer: 'Khách', assistant: 'AI', staff: 'Nhân viên' };

// Chờ gọi lại đứng đầu: việc nhân viên phải làm ngay (FR-BOT-06)
type Filter = 'callback' | 'unread' | 'all';
// Giữ tab và trang khi chuyển giữa /chat và /chat/:id (hai đường dẫn nên trang được dựng lại)
const lastMode = signal<Filter>('all');
const lastPage = signal(1);

const FILTERS: { key: Filter; label: string }[] = [
  { key: 'callback', label: 'Chờ gọi lại' },
  { key: 'unread', label: 'Chưa xem' },
  { key: 'all', label: 'Tất cả' },
];

// docs/srs/24 §16 FR-BOT-05: hội thoại khách với trợ lý. Máy tính: danh sách bên trái, cuộc đang mở bên phải;
// điện thoại: danh sách, bấm vào thì sang trang của cuộc đó. Tin mới (realtime) thì tải lại cả hai
@Component({
  selector: 'ot-chat',
  imports: [FormsModule, RouterLink, VnDatePipe, LucideAngularModule],
  template: `
    <div class="a-head"><h1>Chat với khách</h1></div>
    @if (loader.error() || detailLoader.error() || form.error(); as e) { <p class="ot-error mb-3" role="alert">{{ e }}</p> }
    <div class="a-chat">
      <section class="a-chat-list a-card" [class.a-chat-hide]="id()" aria-label="Các cuộc chat">
        <div class="flex gap-2 border-b border-line p-3" role="tablist" aria-label="Lọc cuộc chat">
          @for (f of filters; track f.key) {
            <button type="button" role="tab" class="ot-chip" [class.ot-chip-active]="mode() === f.key" [attr.aria-selected]="mode() === f.key" (click)="filter(f.key)">{{ f.label }}</button>
          }
        </div>
        @for (r of rows(); track r.id) {
          <a class="a-chat-row" [class.is-active]="r.id === id()" [routerLink]="['/chat', r.id]">
            <span class="flex items-center justify-between gap-2">
              <span class="min-w-0 truncate font-medium">{{ r.callbackName ?? r.customerName ?? 'Khách chưa đăng nhập' }}</span>
              <span class="shrink-0 text-xs text-muted">{{ r.lastMessageAtUtc | vnDate: true }}</span>
            </span>
            @if (r.status === 'callback_requested') {
              <span class="flex items-center gap-1 text-sm font-medium text-primary"><lucide-icon [img]="icons.phone" [size]="14" aria-hidden="true" /> Chờ gọi lại {{ r.callbackPhone }}</span>
            }
            <span class="flex items-center justify-between gap-2">
              <span class="min-w-0 truncate text-sm text-muted">@if (r.lastSender && r.lastSender !== 'customer') { {{ sender[r.lastSender] }}: }{{ r.lastMessage }}</span>
              @if (r.staffUnread > 0) { <span class="a-badge a-badge-bad shrink-0" [attr.aria-label]="r.staffUnread + ' tin chưa xem'">{{ r.staffUnread }}</span> }
            </span>
          </a>
        } @empty {
          <p class="p-4 text-center text-sm text-muted">{{ empty[mode()] }}</p>
        }
        @if (total() > pageSize) {
          <div class="flex items-center justify-between gap-2 border-t border-line p-3">
            <button type="button" class="ot-chip gap-1" [disabled]="page() === 1" (click)="go(page() - 1)"><lucide-icon [img]="icons.prev" [size]="18" />Trước</button>
            <span class="text-sm text-muted">Trang {{ page() }} / {{ pages() }}</span>
            <button type="button" class="ot-chip gap-1" [disabled]="page() >= pages()" (click)="go(page() + 1)">Sau<lucide-icon [img]="icons.next" [size]="18" /></button>
          </div>
        }
      </section>

      <section class="a-chat-view a-card" [class.a-chat-hide]="!id()" aria-label="Nội dung cuộc chat">
        @if (conversation(); as c) {
          <header class="a-card-h flex flex-wrap items-center justify-between gap-2">
            <span class="min-w-0">
              <span class="block truncate font-medium">{{ c.callbackName ?? c.customerName ?? 'Khách chưa đăng nhập' }}</span>
              <span class="block text-xs text-muted">Bắt đầu {{ c.createdAtUtc | vnDate: true }}</span>
            </span>
            <!-- FR-BOT-08: công tắc AI riêng cuộc này. D-49: nhân viên không hoạt động 15 phút thì AI tự trả lời lại -->
            <span class="flex flex-wrap items-center gap-2">
              @if (c.aiEnabled) {
                <span class="a-badge a-badge-good">AI đang trả lời</span>
                <button type="button" class="ot-btn ot-btn-primary" [disabled]="form.busy()" (click)="setAi(c, false)">Chat với khách</button>
              } @else {
                <span class="a-badge">{{ handler(c) }} đang trả lời · AI tự bật lại lúc {{ c.aiResumesAtUtc | vnDate: true }}</span>
                <button type="button" class="ot-btn ot-btn-outline" [disabled]="form.busy()" (click)="setAi(c, true)">Trả lại cho AI</button>
              }
            </span>
          </header>
          @if (c.callbackPhone) {
            <div class="a-chat-callback" [class.is-done]="c.status === 'callback_done'">
              <span class="min-w-0">
                <span class="block font-medium">{{ c.status === 'callback_done' ? 'Đã gọi lại' : 'Khách nhờ gọi lại' }}: {{ c.callbackName }}</span>
                <a class="block text-primary" [href]="'tel:' + c.callbackPhone.replace(spaces, '')">{{ c.callbackPhone }}</a>
                <span class="block text-xs text-muted">
                  Để lại số lúc {{ c.callbackRequestedAtUtc | vnDate: true }}
                  @if (c.status === 'callback_done') { · {{ c.callbackDoneByName }} gọi lúc {{ c.callbackDoneAtUtc | vnDate: true }} }
                </span>
              </span>
              @if (c.status === 'callback_requested') {
                <button type="button" class="ot-btn ot-btn-primary" [disabled]="form.busy()" (click)="done(c)">Đã gọi lại</button>
              }
            </div>
          }
          <ol class="a-chat-log" aria-label="Tin nhắn">
            @for (m of c.messages; track m.id) {
              <li class="a-chat-msg" [class.is-customer]="m.sender === 'customer'">
                <span class="flex items-center gap-1 text-xs text-muted">
                  <lucide-icon [img]="m.sender === 'customer' ? icons.customer : m.sender === 'assistant' ? icons.bot : icons.staff" [size]="12" aria-hidden="true" />
                  {{ m.sender === 'staff' && m.staffName ? m.staffName : sender[m.sender] }} · {{ m.createdAtUtc | vnDate: true }}
                </span>
                <p class="a-chat-bubble">{{ m.text }}</p>
              </li>
            }
          </ol>
          @if (!c.aiEnabled) {
            <form class="a-chat-reply" (ngSubmit)="reply(c)">
              <label class="sr-only" for="a-chat-reply">Trả lời khách</label>
              <textarea id="a-chat-reply" name="reply" class="ot-input" rows="2" maxlength="2000" placeholder="Nhập tin trả lời khách" [ngModel]="draft()" (ngModelChange)="draft.set($event)" (keydown.enter)="enter($event, c)"></textarea>
              <button class="ot-btn ot-btn-primary" [disabled]="form.busy() || !draft().trim()"><lucide-icon [img]="icons.send" [size]="18" />Gửi</button>
            </form>
            <p class="px-4 pb-4 text-xs text-muted">Khách thấy tên "Nhân viên Tensho". Enter để gửi, Shift+Enter để xuống dòng.</p>
          }
        } @else {
          <p class="p-6 text-center text-sm text-muted">Chọn một cuộc chat bên trái để xem.</p>
        }
      </section>
    </div>
  `,
})
export class Chat {
  protected readonly sender = SENDER;
  protected readonly icons = { prev: ChevronLeft, next: ChevronRight, bot: Bot, customer: UserRound, staff: User, phone: PhoneCall, send: SendHorizontal };
  protected readonly filters = FILTERS;
  protected readonly spaces = /[\s.]/g;
  protected readonly empty: Record<Filter, string> = { callback: 'Không có khách nào đang chờ gọi lại.', unread: 'Không có cuộc chat nào chưa xem.', all: 'Chưa có cuộc chat nào.' };
  protected readonly pageSize = 20;
  protected readonly rows = signal<Row[]>([]);
  protected readonly total = signal(0);
  protected readonly page = lastPage;
  protected readonly mode = lastMode;
  protected readonly conversation = signal<Conversation | null>(null);
  protected readonly pages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize)));
  protected readonly id = toSignal(inject(ActivatedRoute).paramMap.pipe(map((p) => p.get('id'))), { initialValue: null });
  protected readonly loader = new Latest();
  protected readonly detailLoader = new Latest();
  protected readonly form = new Submit();
  protected readonly draft = signal('');

  private readonly api = inject(Api);
  private readonly live = inject(Live);
  private shown: string | null = null;

  constructor() {
    effect(() => {
      this.id();
      untracked(() => this.open());
    });
    this.load();
    // Mỗi tin nhân viên gửi cũng quay về thành sự kiện: chỉ tải lại nội dung khi sự kiện đúng cuộc đang mở, tránh chạm giới hạn yêu cầu
    reloadOnLive(() => {
      this.load();
      const event = this.live.lastChat;
      if (!event || event.conversationId === this.shown) {
        this.reloadShown(event?.name === 'chat.message' || event?.name === 'chat.callback');
      }
    }, true);
  }

  protected filter(mode: Filter): void {
    this.mode.set(mode);
    this.page.set(1);
    this.load();
  }

  protected go(page: number): void {
    this.page.set(page);
    this.load();
  }

  private load(): void {
    const mode = this.mode();
    const params: Record<string, string | number> = { page: this.page(), pageSize: this.pageSize };
    if (mode === 'callback') {
      params['status'] = 'callback_requested';
    } else if (mode === 'unread') {
      params['unreadOnly'] = 'true';
    }

    this.loader.run(this.api.raw<Row[]>('chat/conversations', params), (r) => {
      this.rows.set(r.data);
      this.total.set(r.meta?.total ?? r.data.length);
    });
  }

  protected setAi(c: Conversation, enabled: boolean): void {
    this.form.run(this.api.put<Conversation>(`chat/conversations/${c.id}/ai`, { enabled }), (updated) => this.conversation.set(updated));
  }

  protected reply(c: Conversation): void {
    const text = this.draft().trim();
    if (!text || this.form.busy()) {
      return;
    }

    this.form.run(this.api.post<Conversation>(`chat/conversations/${c.id}/messages`, { text }), (updated) => {
      this.draft.set('');
      this.conversation.set(updated);
    });
  }

  // Enter gửi, Shift+Enter xuống dòng; đang gõ tiếng Việt (bộ gõ chưa chốt chữ) thì Enter không gửi
  protected enter(event: Event, c: Conversation): void {
    const key = event as KeyboardEvent;
    if (!key.shiftKey && !key.isComposing) {
      event.preventDefault();
      this.reply(c);
    }
  }

  protected done(c: Conversation): void {
    // Danh sách tải lại khi sự kiện chat.updated của chính thao tác này quay về
    this.form.run(this.api.post<Conversation>(`chat/conversations/${c.id}/callback-done`), (updated) => this.conversation.set(updated));
  }

  // Người gửi tin nhân viên gần nhất; bấm "Chat với khách" mà chưa gửi tin thì chưa biết tên
  protected handler(c: Conversation): string {
    return [...c.messages].reverse().find((m) => m.sender === 'staff')?.staffName ?? 'Nhân viên';
  }

  // Có thay đổi trong cuộc đang mở: tải lại nội dung. Khách vừa nhắn mà nhân viên đang nhìn trang thì tính đã xem (docs/srs/24 §17 R3)
  private reloadShown(fromCustomer: boolean): void {
    const id = this.shown;
    if (!id) {
      return;
    }

    this.detailLoader.run(this.api.get<Conversation>(`chat/conversations/${id}`), (c) => {
      this.conversation.set(c);
      if (fromCustomer && document.visibilityState === 'visible' && document.hasFocus()) {
        this.markRead(c.id);
      }
    });
  }

  private markRead(id: string): void {
    this.api.post(`chat/conversations/${id}/read`).subscribe({
      next: () => this.rows.update((list) => list.map((r) => (r.id === id ? { ...r, staffUnread: 0 } : r))),
      error: () => undefined,
    });
  }

  // Nhân viên mở xem một cuộc thì báo đã xem
  private open(): void {
    const id = this.id();
    if (id === this.shown) {
      return;
    }

    this.shown = id;
    if (!id) {
      this.conversation.set(null);
      return;
    }

    this.detailLoader.run(this.api.get<Conversation>(`chat/conversations/${id}`), (c) => {
      this.conversation.set(c);
      this.markRead(c.id);
    });
  }
}
