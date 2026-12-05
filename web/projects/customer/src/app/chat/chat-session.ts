import { HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { Schemas } from '@ot/api';
import { firstValueFrom } from 'rxjs';

import { Api } from '../core/api';

type Reply = Schemas['ChatReplyDto'];
type Turn = Schemas['ChatTurnDto'];

export interface ChatMessage {
  role: Turn['role'];
  text: string;
  kind?: Reply['kind'];
}

export type ChatError = 'network' | 'busy' | 'off';

export const MESSAGE_MAX_LENGTH = 500;
const STORAGE_KEY = 'ot-chat';

// docs/srs/24 D-42: máy chủ không lưu hội thoại; trình duyệt giữ các lượt trong sessionStorage (đóng tab là mất)
// và gửi kèm mỗi câu hỏi. Chỉ lượt đã có câu trả lời mới vào lịch sử để lịch sử luôn xen kẽ khách/trợ lý
@Injectable({ providedIn: 'root' })
export class ChatSession {
  private readonly api = inject(Api);

  readonly messages = signal<ChatMessage[]>(load());
  readonly pending = signal<string | null>(null);
  readonly error = signal<ChatError | null>(null);

  get ended(): boolean {
    return this.messages().at(-1)?.kind === 'turn_limit';
  }

  // Trả false khi gửi không được (mất mạng, quá nhanh) để ô nhập giữ câu hỏi và hiện nút "Gửi lại"
  async ask(question: string, preview: boolean): Promise<boolean> {
    const message = question.trim();
    if (!message || this.pending() !== null || this.ended) {
      return false;
    }

    const history = this.messages().map(({ role, text }) => ({ role, text }));
    this.pending.set(message);
    this.error.set(null);
    try {
      const reply = await firstValueFrom(this.api.post<Reply>('chat/messages', { message, history, preview }));
      this.update([...this.messages(), { role: 'user', text: message }, { role: 'assistant', text: reply.reply, kind: reply.kind }]);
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
    this.update([]);
  }

  private update(messages: ChatMessage[]): void {
    this.messages.set(messages);
    try {
      sessionStorage.setItem(STORAGE_KEY, JSON.stringify(messages));
    } catch {
      // Trình duyệt chặn bộ nhớ phiên: hội thoại vẫn chạy, chỉ mất khi tải lại trang
    }
  }
}

// Bỏ dữ liệu hỏng hoặc lệch xen kẽ thay vì gửi lên để máy chủ trả 400
function load(): ChatMessage[] {
  try {
    const saved: unknown = JSON.parse(sessionStorage.getItem(STORAGE_KEY) ?? '[]');
    if (Array.isArray(saved) && saved.length % 2 === 0 && saved.every((m: ChatMessage, i) => m?.role === (i % 2 === 0 ? 'user' : 'assistant') && typeof m.text === 'string')) {
      return saved as ChatMessage[];
    }
  } catch {
    // Như không có lịch sử
  }
  return [];
}
