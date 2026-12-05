import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';

import { ChatPanel } from './chat-panel';

describe('Khung chat', () => {
  beforeEach(() => sessionStorage.clear());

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
    expect(root.textContent).toContain('AI tự động trả lời');

    button('Đặt bàn thế nào?')!.click();
    await step();
    expect(root.textContent).toContain('Tensho đang nhập');
    const req = http.expectOne((r) => r.url.endsWith('/api/v1/chat/messages'));
    expect(req.request.body).toEqual({ message: 'Đặt bàn thế nào?', history: [], preview: true });
    req.flush({ data: { reply: 'Bạn vào trang /dat-ban nhé <script>alert(1)</script>', kind: 'answer' } });
    await step();

    expect(root.querySelector('script')).toBeNull();
    expect(root.textContent).toContain('Bạn vào trang Đặt bàn nhé <script>alert(1)</script>');
    expect(root.textContent).toContain('Trả lời tự động bởi AI');
    expect(root.textContent).not.toContain('Tensho đang nhập');

    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    button('Đặt bàn')!.click();
    expect(navigate).toHaveBeenCalledWith('/dat-ban');
  });

  it('câu sau gửi kèm các lượt trước theo thứ tự khách, trợ lý', async () => {
    const { http, step, input, root } = await open();
    for (const [q, a] of [['Mấy giờ mở cửa?', 'Quán mở 10:30.'], ['Chủ nhật thì sao?', 'Chủ nhật vẫn mở.']]) {
      input().value = q;
      input().dispatchEvent(new Event('input'));
      await step();
      (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
      await step();
      const req = http.expectOne((r) => r.url.endsWith('/chat/messages'));
      if (q === 'Chủ nhật thì sao?') {
        expect(req.request.body.history).toEqual([
          { role: 'user', text: 'Mấy giờ mở cửa?' },
          { role: 'assistant', text: 'Quán mở 10:30.' },
        ]);
      }
      req.flush({ data: { reply: a, kind: 'answer' } });
      await step();
    }
    expect(input().value).toBe('');
    expect(JSON.parse(sessionStorage.getItem('ot-chat')!)).toHaveLength(4);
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
    expect(sessionStorage.getItem('ot-chat')).toBeNull();

    button('Gửi lại')!.click();
    await step();
    http.expectOne((r) => r.url.endsWith('/chat/messages')).flush({ data: { reply: 'Có cơm rau củ chay.', kind: 'answer' } });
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
    http.expectOne((r) => r.url.endsWith('/chat/messages')).flush({ data: { reply: 'Hội thoại đã dài, bạn mở hội thoại mới nhé.', kind: 'turn_limit' } });
    await step();
    expect(input().disabled).toBe(true);

    button('Bắt đầu hội thoại mới')!.click();
    await step();
    expect(input().disabled).toBe(false);
    expect(JSON.parse(sessionStorage.getItem('ot-chat')!)).toEqual([]);
  });

  it('lịch sử trong phiên bị sửa lệch xen kẽ thì bỏ, không gửi lên để bị 400', async () => {
    sessionStorage.setItem('ot-chat', JSON.stringify([{ role: 'assistant', text: 'x' }, { role: 'user', text: 'y' }]));
    const { root } = await open();
    expect(root.querySelectorAll('.ot-chat-user')).toHaveLength(0);
  });
});
