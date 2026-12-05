import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';

import { ChatLauncher } from './chat-launcher';

@Component({ template: '' })
class Blank {}

describe('Nút trợ lý chat', () => {
  // Cài đặt đọc khi trình duyệt rảnh: trong test cho chạy ngay
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal('requestIdleCallback', (fn: () => void) => {
      fn();
      return 0;
    });
    vi.stubGlobal('cancelIdleCallback', () => undefined);
  });

  async function start(mode: string, url = '/', search = '') {
    window.history.replaceState(null, '', `/${search}`);
    TestBed.configureTestingModule({ imports: [ChatLauncher], providers: [provideRouter([{ path: '**', component: Blank }]), provideHttpClient(), provideHttpClientTesting()] });
    await TestBed.compileComponents();
    await TestBed.inject(Router).navigateByUrl(url);
    const fixture = TestBed.createComponent(ChatLauncher);
    fixture.detectChanges();
    await fixture.whenStable();
    TestBed.inject(HttpTestingController).expectOne((r) => r.url.endsWith('/public/settings')).flush({ data: { 'chat.mode': mode, 'chat.greeting': 'Chào bạn' } });
    await fixture.whenStable();
    fixture.detectChanges();
    const launch = () => fixture.nativeElement.querySelector('button[aria-label="Hỏi Tensho"]') as HTMLButtonElement | null;
    return { fixture, launch };
  }

  afterEach(() => {
    window.history.replaceState(null, '', '/');
    vi.unstubAllGlobals();
  });

  it('chat.mode = off thì không có nút', async () => {
    const { launch } = await start('off');
    expect(launch()).toBeNull();
  });

  it('chat.mode = on thì có nút có tên đọc được', async () => {
    const { launch } = await start('on');
    expect(launch()).not.toBeNull();
  });

  it('chat.mode = preview: khách thường không thấy, mở trang có ?chat=preview thì thấy và nhớ trong phiên', async () => {
    expect((await start('preview')).launch()).toBeNull();
    TestBed.resetTestingModule();
    expect((await start('preview', '/', '?chat=preview')).launch()).not.toBeNull();
    TestBed.resetTestingModule();
    expect((await start('preview', '/menu')).launch()).not.toBeNull();
  });

  it('trang thanh toán không hiện nút', async () => {
    const { launch } = await start('on', '/thanh-toan');
    expect(launch()).toBeNull();
  });

  it('trang chi tiết món: nút nằm cao hơn thanh Thêm vào giỏ', async () => {
    const { launch } = await start('on', '/menu/com-ga');
    expect(launch()!.classList).toContain('ot-chat-launch-high');
  });
});
