import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, of } from 'rxjs';
import { vi } from 'vitest';

import { Api } from '../core/api';
import { Chat } from './chat';

const rows = [
  { id: 'c1', createdAtUtc: '2026-12-06T01:00:00Z', lastMessageAtUtc: '2026-12-06T01:05:00Z', status: 'open', aiEnabled: true, staffUnread: 2, messageCount: 4, lastMessage: 'Quán mở 10:30.', lastSender: 'assistant', customerName: null },
  { id: 'c2', createdAtUtc: '2026-12-06T00:00:00Z', lastMessageAtUtc: '2026-12-06T00:01:00Z', status: 'open', aiEnabled: true, staffUnread: 0, messageCount: 2, lastMessage: 'Có món chay không?', lastSender: 'customer', customerName: 'Nguyễn Văn An' },
];

const conversation = {
  id: 'c1',
  createdAtUtc: '2026-12-06T01:00:00Z',
  lastMessageAtUtc: '2026-12-06T01:05:00Z',
  status: 'open',
  aiEnabled: true,
  aiResumesAtUtc: null,
  customerName: null,
  callbackName: null,
  callbackPhone: null,
  callbackRequestedAtUtc: null,
  callbackDoneAtUtc: null,
  callbackDoneByName: null,
  messages: [
    { id: 1, sender: 'customer', text: 'Quán mở mấy giờ?', createdAtUtc: '2026-12-06T01:00:00Z', staffName: null },
    { id: 2, sender: 'assistant', text: 'Quán mở 10:30.', createdAtUtc: '2026-12-06T01:00:05Z', staffName: null },
  ],
};

async function render(id: string | null, detail: object = conversation) {
  const params = new BehaviorSubject(convertToParamMap(id ? { id } : {}));
  const api = {
    raw: vi.fn(() => of({ data: rows, meta: { page: 1, pageSize: 20, total: 2 } })),
    get: vi.fn(() => of(detail)),
    post: vi.fn(() => of({ ...detail, status: 'callback_done', callbackDoneByName: 'Lễ tân', callbackDoneAtUtc: '2026-12-06T02:00:00Z' })),
    put: vi.fn(() => of({ ...detail, aiEnabled: false, aiResumesAtUtc: '2026-12-06T02:15:00Z' })),
  };
  TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: Api, useValue: api }, { provide: ActivatedRoute, useValue: { paramMap: params } }] });
  const fixture = TestBed.createComponent(Chat);
  fixture.detectChanges();
  await fixture.whenStable();
  fixture.detectChanges();
  return { el: fixture.nativeElement as HTMLElement, api, fixture };
}

describe('Chat với khách (admin)', () => {
  it('danh sách: tên khách hoặc khách chưa đăng nhập, tin cuối có ai gửi, số chưa xem', async () => {
    const { el } = await render(null);
    const items = [...el.querySelectorAll('.a-chat-row')].map((r) => r.textContent?.replace(/\s+/g, ' ').trim());
    expect(items[0]).toContain('Khách chưa đăng nhập');
    expect(items[0]).toContain('AI: Quán mở 10:30.');
    expect(items[0]).toContain('2');
    expect(items[1]).toContain('Nguyễn Văn An');
    expect(items[1]).not.toContain('Khách:');
    expect(el.textContent).toContain('Chọn một cuộc chat bên trái để xem.');
  });

  it('mở một cuộc: tải nội dung, ghi rõ khách hay AI, số chưa xem của cuộc đó về 0', async () => {
    const { el, api } = await render('c1');
    expect(api.get).toHaveBeenCalledWith('chat/conversations/c1');
    const messages = [...el.querySelectorAll('.a-chat-msg')];
    expect(messages).toHaveLength(2);
    expect(messages[0].classList).toContain('is-customer');
    expect(messages[0].textContent).toContain('Khách');
    expect(messages[1].textContent).toContain('AI');
    expect(el.textContent).toContain('AI đang trả lời');
    expect(el.querySelector('.a-chat-row.is-active .a-badge')).toBeNull();
    // Mở xem thì báo đã xem bằng API riêng, GET không tự đánh dấu (docs/srs/24 §17 R3)
    expect(api.post).toHaveBeenCalledWith('chat/conversations/c1/read');
  });

  it('AI đang tắt: ghi tên nhân viên đã trả lời gần nhất, không ghi "Bạn"', async () => {
    const staffMessage = { id: 3, sender: 'staff', text: 'Dạ quán đây ạ.', createdAtUtc: '2026-12-06T01:06:00Z', staffName: 'Lễ tân Hoa' };
    const { el } = await render('c1', { ...conversation, aiEnabled: false, aiResumesAtUtc: '2026-12-06T01:21:00Z', messages: [...conversation.messages, staffMessage] });
    expect(el.textContent).toContain('Lễ tân Hoa đang trả lời');
    expect(el.textContent).not.toContain('Bạn đang trả lời');
  });

  it('lọc chưa xem thì gọi lại API với unreadOnly và về trang 1', async () => {
    const { el, api, fixture } = await render(null);
    ([...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Chưa xem') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(api.raw).toHaveBeenLastCalledWith('chat/conversations', { unreadOnly: 'true', page: 1, pageSize: 20 });
  });

  it('tab Chờ gọi lại lọc theo trạng thái; khung gọi lại có SĐT bấm gọi được và nút Đã gọi lại', async () => {
    const waiting = { ...conversation, status: 'callback_requested', callbackName: 'Trần Bình', callbackPhone: '0912 345 678', callbackRequestedAtUtc: '2026-12-06T01:10:00Z' };
    const { el, api, fixture } = await render('c1', waiting);
    ([...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Chờ gọi lại') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(api.raw).toHaveBeenLastCalledWith('chat/conversations', { status: 'callback_requested', page: 1, pageSize: 20 });

    const box = el.querySelector('.a-chat-callback') as HTMLElement;
    expect(box.textContent).toContain('Khách nhờ gọi lại: Trần Bình');
    expect(box.querySelector('a')?.getAttribute('href')).toBe('tel:0912345678');
    ([...box.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Đã gọi lại') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(api.post).toHaveBeenCalledWith('chat/conversations/c1/callback-done');
    expect(el.querySelector('.a-chat-callback')?.textContent).toContain('Đã gọi lại: Trần Bình');
    expect(el.querySelector('.a-chat-callback button')).toBeNull();
  });

  it('Chat với khách: tắt AI riêng cuộc này, hiện ô trả lời; gửi tin qua API nhân viên', async () => {
    const { el, api, fixture } = await render('c1');
    expect(el.querySelector('.a-chat-reply')).toBeNull();
    ([...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Chat với khách') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(api.put).toHaveBeenCalledWith('chat/conversations/c1/ai', { enabled: false });
    expect(el.textContent).toContain('Nhân viên đang trả lời');
    expect([...el.querySelectorAll('button')].some((b) => b.textContent?.trim() === 'Trả lại cho AI')).toBe(true);
    // Ô trả lời vừa hiện: ngModel ghi giá trị ban đầu ở lượt sau, chờ xong rồi mới gõ
    await fixture.whenStable();
    fixture.detectChanges();

    const box = el.querySelector('.a-chat-reply textarea') as HTMLTextAreaElement;
    box.value = 'Chào bạn, mình là nhân viên quán';
    box.dispatchEvent(new Event('input'));
    for (let i = 0; i < 2; i++) {
      fixture.detectChanges();
      await fixture.whenStable();
    }
    (el.querySelector('.a-chat-reply') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    expect(api.post).toHaveBeenCalledWith('chat/conversations/c1/messages', { text: 'Chào bạn, mình là nhân viên quán' });
  });
});
