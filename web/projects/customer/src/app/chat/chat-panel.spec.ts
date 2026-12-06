import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';

import { ChatPanel } from './chat-panel';
import { ChatSession } from './chat-session';

describe('Khung chat', () => {
  beforeEach(() => localStorage.clear());

  const saved = () => JSON.parse(localStorage.getItem('ot-chat') ?? 'null');

  async function open(preview = false) {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(ChatPanel);
    fixture.componentRef.setInput('greeting', 'Chào bạn');
    fixture.componentRef.setInput('preview', preview);
    document.body.append(fixture.nativeElement);
    fixture.detectChanges();
    await fixture.whenStable();
    const root: HTMLElement = fixture.nativeElement;
    const http = TestBed.inject(HttpTestingController);
    // ngModel ghi giá trị vào ô nhập ở lượt sau nên chạy hai lượt
    const step = async () => {
      for (let i = 0; i < 2; i++) {
        await fixture.whenStable();
        fixture.detectChanges();
      }
    };
    const buttons = () => [...root.querySelectorAll('button')];
    const button = (text: string) => buttons().find((b) => b.textContent?.trim() === text);
    const input = () => root.querySelector('textarea') as HTMLTextAreaElement;
    return { fixture, root, http, step, button, input };
  }

  it('hiện câu chào và gợi ý; bấm gợi ý thì gửi kèm cờ preview, câu trả lời hiện bằng chữ và link trang quán thành nút', async () => {
    const { root, http, step, button } = await open(true);
    expect(root.textContent).toContain('Chào bạn');

    button('Đặt bàn thế nào?')!.click();
    await step();
    expect(root.textContent).toContain('Tensho đang nhập');
    const req = http.expectOne((r) => r.url.endsWith('/api/v1/chat/messages'));
    expect(req.request.body).toEqual({ message: 'Đặt bàn thế nào?', conversationId: null, token: null, preview: true });
    req.flush({ data: { reply: 'Bạn vào trang /dat-ban nhé <script>alert(1)</script>', kind: 'answer', conversationId: 'c1', token: 't1' } });
    await step();

    expect(root.querySelector('script')).toBeNull();
    expect(root.textContent).toContain('Bạn vào trang Đặt bàn nhé <script>alert(1)</script>');
    expect(root.textContent).toContain('Trả lời tự động bởi AI');
    expect(root.textContent).not.toContain('Tensho đang nhập');

    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    button('Đặt bàn')!.click();
    expect(navigate).toHaveBeenCalledWith('/dat-ban');
  });

  it('câu sau gửi kèm mã cuộc máy chủ trả ở câu đầu, không gửi lịch sử; mã giữ ở localStorage', async () => {
    const { http, step, input, root } = await open();
    for (const [q, a] of [['Mấy giờ mở cửa?', 'Quán mở 10:30.'], ['Chủ nhật thì sao?', 'Chủ nhật vẫn mở.']]) {
      input().value = q;
      input().dispatchEvent(new Event('input'));
      await step();
      (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
      await step();
      const req = http.expectOne((r) => r.url.endsWith('/chat/messages'));
      if (q === 'Chủ nhật thì sao?') {
        expect(req.request.body).toEqual({ message: q, conversationId: 'c1', token: 't1', preview: false });
      }
      req.flush({ data: { reply: a, kind: 'answer', conversationId: 'c1', token: q === 'Mấy giờ mở cửa?' ? 't1' : null } });
      await step();
    }
    expect(input().value).toBe('');
    expect(root.querySelectorAll('.ot-chat-user')).toHaveLength(2);
    expect(saved()).toMatchObject({ id: 'c1', token: 't1' });
  });

  it('gửi không được thì giữ câu hỏi trong ô nhập, có nút Gửi lại, không thêm vào lịch sử', async () => {
    const { http, step, input, root, button } = await open();
    input().value = 'Có món chay không?';
    input().dispatchEvent(new Event('input'));
    await step();
    (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await step();
    http.expectOne((r) => r.url.endsWith('/chat/messages')).flush(null, { status: 429, statusText: 'Too Many Requests' });
    await step();

    expect(input().value).toBe('Có món chay không?');
    expect(root.textContent).toContain('Bạn hỏi hơi nhanh');
    expect(saved()).toBeNull();

    button('Gửi lại')!.click();
    await step();
    http.expectOne((r) => r.url.endsWith('/chat/messages')).flush({ data: { reply: 'Có cơm rau củ chay.', kind: 'answer', conversationId: 'c1', token: 't1' } });
    await step();
    expect(root.textContent).toContain('Có cơm rau củ chay.');
    expect(input().value).toBe('');
  });

  it('quá số lượt thì khóa ô nhập và mời bắt đầu hội thoại mới', async () => {
    const { http, step, input, root, button } = await open();
    input().value = 'Còn gì nữa?';
    input().dispatchEvent(new Event('input'));
    await step();
    (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await step();
    http.expectOne((r) => r.url.endsWith('/chat/messages')).flush({ data: { reply: 'Hội thoại đã dài, bạn mở hội thoại mới nhé.', kind: 'turn_limit', conversationId: 'c1', token: 't1' } });
    await step();
    expect(input().disabled).toBe(true);

    button('Bắt đầu hội thoại mới')!.click();
    await step();
    expect(input().disabled).toBe(false);
    expect(saved()).toBeNull();
  });

  it('trợ lý mời để lại số thì hiện form; gửi kèm mã cuộc qua endpoint riêng, xong thì báo quán sẽ gọi lại', async () => {
    const { http, step, button, root, input } = await open();
    input().value = 'Đơn của mình giao trễ quá';
    input().dispatchEvent(new Event('input'));
    await step();
    (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await step();
    http.expectOne((r) => r.url.endsWith('/chat/messages')).flush({ data: { reply: 'Tensho xin lỗi bạn. Bạn để lại số ở form bên dưới nhé.', kind: 'callback_offer', conversationId: 'c1', token: 't1' } });
    await step();

    const form = root.querySelector('.ot-chat-callback') as HTMLFormElement;
    expect(form).not.toBeNull();
    expect(button('Để sau')).toBeUndefined();
    const [name, phone] = [...form.querySelectorAll('input')];
    name.value = 'Trần Bình';
    name.dispatchEvent(new Event('input'));
    phone.value = '0912 345 678';
    phone.dispatchEvent(new Event('input'));
    await step();
    form.dispatchEvent(new Event('submit'));
    await step();
    http.expectOne((r) => r.url.endsWith('/public/settings')).flush({ data: {} });
    await step();
    const req = http.expectOne((r) => r.url.endsWith('/api/v1/chat/callback'));
    expect(req.request.body).toEqual({ conversationId: 'c1', token: 't1', name: 'Trần Bình', phone: '0912 345 678', preview: false });
    req.flush({ data: { conversationId: 'c1', token: null } });
    await step();

    expect(root.querySelector('.ot-chat-callback')).toBeNull();
    expect(root.textContent).toContain('Quán đã nhận số của bạn');
    expect(button('Để lại số để quán gọi lại')).toBeUndefined();
  });

  it('nút để lại số luôn có; số sai thì báo lỗi, giữ form; Để sau thì đóng', async () => {
    const { http, step, button, root } = await open();
    button('Để lại số để quán gọi lại')!.click();
    await step();
    const form = root.querySelector('.ot-chat-callback') as HTMLFormElement;
    const [name, phone] = [...form.querySelectorAll('input')];
    name.value = 'An';
    name.dispatchEvent(new Event('input'));
    phone.value = '123';
    phone.dispatchEvent(new Event('input'));
    await step();
    form.dispatchEvent(new Event('submit'));
    await step();
    http.expectOne((r) => r.url.endsWith('/public/settings')).flush({ data: {} });
    await step();
    http.expectOne((r) => r.url.endsWith('/chat/callback')).flush({ errors: { phone: ['x'] } }, { status: 400, statusText: 'Bad Request' });
    await step();

    expect(root.textContent).toContain('Tên hoặc số điện thoại chưa đúng');
    expect(root.querySelector('.ot-chat-callback')).not.toBeNull();
    button('Để sau')!.click();
    await step();
    expect(root.querySelector('.ot-chat-callback')).toBeNull();
  });

  it('nhân viên đang trả lời: tin khách chỉ lưu, không có câu tự động; tin nhân viên ghi Nhân viên Tensho', async () => {
    localStorage.setItem('ot-chat', JSON.stringify({ id: 'c1', token: 't1', at: Date.now() }));
    const { http, step, root, input } = await open();
    http.expectOne((r) => r.url.endsWith('/chat/conversation')).flush({
      data: { id: 'c1', callbackRequested: false, aiEnabled: false, messages: [{ sender: 'customer', text: 'Đơn trễ', createdAtUtc: '' }, { sender: 'staff', text: 'Mình là nhân viên quán, bạn chờ chút nhé.', createdAtUtc: '' }] },
    });
    await step();
    expect(root.textContent).toContain('Nhân viên đang hỗ trợ bạn');
    expect(root.textContent).toContain('Nhân viên Tensho');
    expect(root.textContent).not.toContain('Trả lời tự động bởi AI');

    input().value = 'Dạ cảm ơn';
    input().dispatchEvent(new Event('input'));
    await step();
    (root.querySelector('form:last-of-type') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await step();
    http.expectOne((r) => r.url.endsWith('/chat/messages')).flush({ data: { reply: '', kind: 'staff_handling', conversationId: 'c1', token: null } });
    await step();
    expect(root.querySelectorAll('.ot-chat-user')).toHaveLength(2);
    expect(root.querySelectorAll('.ot-chat-bot')).toHaveLength(2);
  });

  it('tin nhân viên đến kèm sự kiện realtime thì hiện ngay, không đọc lại cả cuộc; sự kiện của cuộc khác bỏ qua', async () => {
    localStorage.setItem('ot-chat', JSON.stringify({ id: 'c1', token: 't1', at: Date.now() }));
    const { http, step, root } = await open();
    http.expectOne((r) => r.url.endsWith('/chat/conversation')).flush({ data: { id: 'c1', callbackRequested: false, aiEnabled: true, messages: [{ sender: 'customer', text: 'Đơn trễ', createdAtUtc: '' }] } });
    await step();

    // LiveHub gọi onEvent với dữ liệu máy chủ đẩy (ChatVisitorEventDto)
    const session = TestBed.inject(ChatSession) as unknown as { receive(event: unknown): void };
    session.receive({ conversationId: 'other', aiEnabled: false, message: { sender: 'staff', text: 'Không phải của bạn', createdAtUtc: '' } });
    session.receive({ conversationId: 'c1', aiEnabled: false, message: { sender: 'staff', text: 'Quán kiểm tra đơn ngay ạ.', createdAtUtc: '' } });
    await step();

    expect(root.textContent).toContain('Quán kiểm tra đơn ngay ạ.');
    expect(root.textContent).not.toContain('Không phải của bạn');
    expect(root.textContent).toContain('Nhân viên đang hỗ trợ bạn');
    http.expectNone((r) => r.url.endsWith('/chat/conversation'));
  });

  it('mở lại khung chat trong 24 giờ thì tải tiếp cuộc cũ từ máy chủ', async () => {
    localStorage.setItem('ot-chat', JSON.stringify({ id: 'c1', token: 't1', at: Date.now() - 60_000 }));
    const { http, step, root } = await open();
    const req = http.expectOne((r) => r.url.endsWith('/api/v1/chat/conversation'));
    expect(req.request.body).toEqual({ conversationId: 'c1', token: 't1' });
    req.flush({ data: { id: 'c1', callbackRequested: true, messages: [{ sender: 'customer', text: 'Quán mở mấy giờ?', createdAtUtc: '' }, { sender: 'assistant', text: 'Quán mở 10:30.', createdAtUtc: '' }] } });
    await step();

    expect(root.querySelector('.ot-chat-user')?.textContent).toContain('Quán mở mấy giờ?');
    expect(root.textContent).toContain('Quán mở 10:30.');
    expect(root.textContent).toContain('Quán đã nhận số của bạn');
  });

  it('cuộc quá 24 giờ hoặc dữ liệu hỏng thì không tải; cuộc đã bị dọn (404) thì quên mã', async () => {
    localStorage.setItem('ot-chat', JSON.stringify({ id: 'c1', token: 't1', at: Date.now() - 25 * 60 * 60 * 1000 }));
    (await open()).http.expectNone((r) => r.url.endsWith('/chat/conversation'));
    TestBed.resetTestingModule();

    localStorage.setItem('ot-chat', '{"id":1}');
    (await open()).http.expectNone((r) => r.url.endsWith('/chat/conversation'));
    TestBed.resetTestingModule();

    localStorage.setItem('ot-chat', JSON.stringify({ id: 'c1', token: 't1', at: Date.now() }));
    const { http, step } = await open();
    http.expectOne((r) => r.url.endsWith('/chat/conversation')).flush(null, { status: 404, statusText: 'Not Found' });
    await step();
    expect(saved()).toBeNull();
  });
});
