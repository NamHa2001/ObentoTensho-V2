import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Schemas } from '@ot/api';
import { map } from 'rxjs';
import { Bot, ChevronLeft, ChevronRight, LucideAngularModule, User, UserRound } from 'lucide-angular';

import { Api } from '../core/api';
import { reloadOnLive } from '../core/live';
import { Latest, VnDatePipe } from '../shared/ui';

type Row = Schemas['AdminChatConversationListItemDto'];
type Conversation = Schemas['AdminChatConversationDto'];
type Message = Schemas['AdminChatMessageDto'];

const SENDER: Record<Message['sender'], string> = { customer: 'Khách', assistant: 'AI', staff: 'Nhân viên' };

// docs/srs/24 §16 FR-BOT-05: hội thoại khách với trợ lý. Máy tính: danh sách bên trái, cuộc đang mở bên phải;
// điện thoại: danh sách, bấm vào thì sang trang của cuộc đó. Tin mới (realtime) thì tải lại cả hai
@Component({
  selector: 'ot-chat',
  imports: [RouterLink, VnDatePipe, LucideAngularModule],
  template: `
    <div class="a-head"><h1>Chat với khách</h1></div>
    @if (loader.error() || detailLoader.error(); as e) { <p class="ot-error mb-3" role="alert">{{ e }}</p> }
    <div class="a-chat">
      <section class="a-chat-list a-card" [class.a-chat-hide]="id()" aria-label="Các cuộc chat">
        <div class="flex gap-2 border-b border-line p-3" role="tablist" aria-label="Lọc cuộc chat">
          <button type="button" role="tab" class="ot-chip" [class.ot-chip-active]="unreadOnly()" [attr.aria-selected]="unreadOnly()" (click)="filter(true)">Chưa xem</button>
          <button type="button" role="tab" class="ot-chip" [class.ot-chip-active]="!unreadOnly()" [attr.aria-selected]="!unreadOnly()" (click)="filter(false)">Tất cả</button>
        </div>
        @for (r of rows(); track r.id) {
          <a class="a-chat-row" [class.is-active]="r.id === id()" [routerLink]="['/chat', r.id]">
            <span class="flex items-center justify-between gap-2">
              <span class="min-w-0 truncate font-medium">{{ r.customerName ?? 'Khách chưa đăng nhập' }}</span>
              <span class="shrink-0 text-xs text-muted">{{ r.lastMessageAtUtc | vnDate: true }}</span>
            </span>
            <span class="flex items-center justify-between gap-2">
              <span class="min-w-0 truncate text-sm text-muted">@if (r.lastSender && r.lastSender !== 'customer') { {{ sender[r.lastSender] }}: }{{ r.lastMessage }}</span>
              @if (r.staffUnread > 0) { <span class="a-badge a-badge-bad shrink-0" [attr.aria-label]="r.staffUnread + ' tin chưa xem'">{{ r.staffUnread }}</span> }
            </span>
          </a>
        } @empty {
          <p class="p-4 text-center text-sm text-muted">{{ unreadOnly() ? 'Không có cuộc chat nào chưa xem.' : 'Chưa có cuộc chat nào.' }}</p>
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
              <span class="block truncate font-medium">{{ c.customerName ?? 'Khách chưa đăng nhập' }}</span>
              <span class="block text-xs text-muted">Bắt đầu {{ c.createdAtUtc | vnDate: true }}</span>
            </span>
            <span class="a-badge" [class.a-badge-good]="c.aiEnabled">{{ c.aiEnabled ? 'AI đang trả lời' : 'AI đã tắt' }}</span>
          </header>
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
        } @else {
          <p class="p-6 text-center text-sm text-muted">Chọn một cuộc chat bên trái để xem.</p>
        }
      </section>
    </div>
  `,
})
export class Chat {
  protected readonly sender = SENDER;
  protected readonly icons = { prev: ChevronLeft, next: ChevronRight, bot: Bot, customer: UserRound, staff: User };
  protected readonly pageSize = 20;
  protected readonly rows = signal<Row[]>([]);
  protected readonly total = signal(0);
  protected readonly page = signal(1);
  protected readonly unreadOnly = signal(false);
  protected readonly conversation = signal<Conversation | null>(null);
  protected readonly pages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize)));
  protected readonly id = toSignal(inject(ActivatedRoute).paramMap.pipe(map((p) => p.get('id'))), { initialValue: null });
  protected readonly loader = new Latest();
  protected readonly detailLoader = new Latest();

  private readonly api = inject(Api);
  private shown: string | null = null;

  constructor() {
    effect(() => {
      this.id();
      untracked(() => this.open());
    });
    this.load();
    reloadOnLive(() => {
      this.load();
      this.shown = null;
      this.open();
    });
  }

  protected filter(unread: boolean): void {
    this.unreadOnly.set(unread);
    this.page.set(1);
    this.load();
  }

  protected go(page: number): void {
    this.page.set(page);
    this.load();
  }

  private load(): void {
    this.loader.run(this.api.raw<Row[]>('chat/conversations', { unreadOnly: String(this.unreadOnly()), page: this.page(), pageSize: this.pageSize }), (r) => {
      this.rows.set(r.data);
      this.total.set(r.meta?.total ?? r.data.length);
    });
  }

  // Mở xem thì máy chủ xóa số chưa xem của cuộc đó, nên tải lại danh sách cho khớp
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
      this.rows.update((list) => list.map((r) => (r.id === c.id ? { ...r, staffUnread: 0 } : r)));
    });
  }
}
