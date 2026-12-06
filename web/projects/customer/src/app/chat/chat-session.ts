import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Schemas } from '@ot/api';
import { firstValueFrom, switchMap } from 'rxjs';

import { Api } from '../core/api';
import { LiveHub } from '../core/live';
import { Turnstile } from '../core/turnstile';

type Reply = Schemas['ChatReplyDto'];
type Conversation = Schemas['ChatConversationDto'];
type CallbackResult = Schemas['ChatCallbackResultDto'];

export interface ChatMessage {
  // staff: nhân viên quán trả lời trực tiếp (FR-BOT-07), hiện tên chung "Nhân viên Tensho" (D-50)
  role: 'user' | 'assistant' | 'staff';
  text: string;
  kind?: Reply['kind'];
}

export type ChatError = 'network' | 'busy' | 'off';
export type CallbackError = 'invalid' | 'busy' | 'network';

export const MESSAGE_MAX_LENGTH = 500;
const STORAGE_KEY = 'ot-chat';
// docs/srs/24 D-48: giữ cuộc chat trên máy 24 giờ kể từ lần hoạt động cuối, mở lại khung chat thì hiện tiếp
const KEEP_MS = 24 * 60 * 60 * 1000;

// Sự kiện chat.updated tới khung chat khách (máy chủ: ChatVisitorEventDto)
interface VisitorEvent {
  conversationId: string;
  aiEnabled: boolean;
  message: { sender: 'staff'; text: string } | null;
}

interface Saved {
  id: string;
  token: string;
  at: number;
}

// docs/srs/24 §16: máy chủ lưu hội thoại; trình duyệt chỉ giữ mã cuộc (localStorage) và gửi kèm câu mới
@Injectable({ providedIn: 'root' })
export class ChatSession {
  private readonly api = inject(Api);
  private readonly turnstile = inject(Turnstile);
  private saved = load();
  private restored = false;

  readonly messages = signal<ChatMessage[]>([]);
  readonly pending = signal<string | null>(null);
  readonly error = signal<ChatError | null>(null);
  // docs/srs/24 FR-BOT-06: khách đã để lại số trong cuộc này
  readonly callbackRequested = signal(false);
  // Câu trả lời mới nhất của trợ lý mời khách để lại số
  readonly offered = computed(() => this.messages().at(-1)?.kind === 'callback_offer');
  // false: nhân viên đang trả lời cuộc này, AI tạm nghỉ (FR-BOT-08)
  readonly aiEnabled = signal(true);
  private hub: LiveHub | null = null;
  private watching: string | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.hub?.stop());
  }

  get ended(): boolean {
    return this.messages().at(-1)?.kind === 'turn_limit';
  }

  // Mở khung chat lần đầu trong trang: tải lại cuộc còn hạn; cuộc đã bị dọn hoặc mã sai thì bắt đầu cuộc mới
  async restore(): Promise<void> {
    if (this.restored || !this.saved) {
      this.restored = true;
      return;
    }

    this.restored = true;
    try {
      const conversation = await firstValueFrom(this.api.post<Conversation>('chat/conversation', { conversationId: this.saved.id, token: this.saved.token }));
      if (this.messages().length === 0) {
        this.apply(conversation);
      }
      this.watch();
    } catch (e) {
      if (e instanceof HttpErrorResponse && e.status === 404) {
        this.forget();
      }
    }
  }

  // Trả false khi gửi không được (mất mạng, quá nhanh) để ô nhập giữ câu hỏi và hiện nút "Gửi lại"
  async ask(question: string, preview: boolean): Promise<boolean> {
    const message = question.trim();
    if (!message || this.pending() !== null || this.ended) {
      return false;
    }

    this.pending.set(message);
    this.error.set(null);
    try {
      const reply = await firstValueFrom(this.api.post<Reply>('chat/messages', { message, conversationId: this.saved?.id ?? null, token: this.saved?.token ?? null, preview }));
      this.remember(reply.conversationId, reply.token ?? this.saved?.token);
      // Nhân viên đang trả lời: chỉ có tin của khách, câu trả lời đến sau qua realtime
      const answer: ChatMessage[] = reply.kind === 'staff_handling' ? [] : [{ role: 'assistant', text: reply.reply, kind: reply.kind }];
      this.messages.update((list) => [...list, { role: 'user', text: message }, ...answer]);
      this.aiEnabled.set(reply.kind !== 'staff_handling');
      this.watch();
      return true;
    } catch (e) {
      const status = e instanceof HttpErrorResponse ? e.status : 0;
      this.error.set(status === 429 ? 'busy' : status === 404 ? 'off' : 'network');
      return false;
    } finally {
      this.pending.set(null);
    }
  }

  restart(): void {
    this.error.set(null);
    this.messages.set([]);
    this.callbackRequested.set(false);
    this.aiEnabled.set(true);
    this.hub?.stop();
    this.hub = null;
    this.watching = null;
    this.forget();
  }

  // Tin nhân viên đến khi khung chat đang mở: nghe nhóm realtime của đúng cuộc này (chứng minh bằng mã cuộc)
  private watch(): void {
    const saved = this.saved;
    if (!saved || this.watching === saved.id) {
      return;
    }

    this.hub?.stop();
    this.watching = saved.id;
    this.hub = new LiveHub({
      url: () => Promise.resolve('/hubs/v1/public'),
      events: ['chat.updated'],
      onEvent: (_, payload) => this.receive(payload as VisitorEvent),
      onOpen: async (connection, reconnected) => {
        await connection.invoke('WatchChat', saved.id, saved.token);
        if (reconnected) {
          await this.refresh();
        }
      },
    });
    void this.hub.start();
  }

  // Tin nhân viên đến kèm sự kiện, không phải đọc lại cả cuộc (docs/srs/24 §17 R1); chỉ nối lại mới đọc lại
  private receive(event: VisitorEvent): void {
    if (event.conversationId !== this.saved?.id) {
      return;
    }

    const message = event.message;
    if (message) {
      this.messages.update((list) => [...list, { role: 'staff', text: message.text }]);
    }
    this.aiEnabled.set(event.aiEnabled);
  }

  private async refresh(): Promise<void> {
    if (!this.saved) {
      return;
    }

    try {
      this.apply(await firstValueFrom(this.api.post<Conversation>('chat/conversation', { conversationId: this.saved.id, token: this.saved.token })));
    } catch {
      // Lần sau có sự kiện hoặc mở lại khung chat thì tải lại
    }
  }

  // Máy chủ là nguồn lịch sử; giữ dấu câu cuối (mời để lại số, hết lượt) vì máy chủ không lưu loại câu trả lời
  private apply(conversation: Conversation): void {
    const lastKind = this.messages().at(-1)?.kind;
    const messages: ChatMessage[] = conversation.messages.map((m) => ({ role: m.sender === 'customer' ? 'user' : m.sender, text: m.text }));
    const last = messages.at(-1);
    if (last?.role === 'assistant' && lastKind && this.messages().at(-1)?.text === last.text) {
      last.kind = lastKind;
    }

    this.messages.set(messages);
    this.callbackRequested.set(conversation.callbackRequested);
    this.aiEnabled.set(conversation.aiEnabled);
  }

  // Tên, SĐT gửi qua endpoint riêng (có Turnstile), không thành tin nhắn và không tới trợ lý AI. null = đã gửi
  async requestCallback(name: string, phone: string, preview: boolean): Promise<CallbackError | null> {
    const body = { conversationId: this.saved?.id ?? null, token: this.saved?.token ?? null, name: name.trim(), phone: phone.trim(), preview };
    try {
      const result = await firstValueFrom(this.turnstile.headers().pipe(switchMap((headers) => this.api.post<CallbackResult>('chat/callback', body, headers))));
      this.remember(result.conversationId, result.token ?? this.saved?.token);
      this.callbackRequested.set(true);
      return null;
    } catch (e) {
      const status = e instanceof HttpErrorResponse ? e.status : 0;
      return status === 400 ? 'invalid' : status === 429 ? 'busy' : 'network';
    }
  }

  private remember(id: string, token: string | undefined): void {
    if (!token) {
      return;
    }

    this.saved = { id, token, at: Date.now() };
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(this.saved));
    } catch {
      // Trình duyệt chặn bộ nhớ: hội thoại vẫn chạy, chỉ không mở lại được sau khi tải lại trang
    }
  }

  private forget(): void {
    this.saved = null;
    try {
      localStorage.removeItem(STORAGE_KEY);
    } catch {
      // Như trên
    }
  }
}

// Dữ liệu hỏng hoặc quá 24 giờ thì như chưa có cuộc nào
function load(): Saved | null {
  try {
    const saved: unknown = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? 'null');
    if (saved && typeof saved === 'object') {
      const { id, token, at } = saved as Partial<Saved>;
      if (typeof id === 'string' && typeof token === 'string' && typeof at === 'number' && Date.now() - at < KEEP_MS) {
        return { id, token, at };
      }
    }
  } catch {
    // Như chưa có cuộc nào
  }
  return null;
}
