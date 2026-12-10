import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormsModule } from '@angular/forms';

import { AddressPicker, Pin } from './address-picker';

@Component({
  imports: [FormsModule, AddressPicker],
  template: `
    <form (ngSubmit)="submitted = submitted + 1">
      <ot-address-picker [(address)]="address" [(pin)]="pin" />
      <button>Đặt món</button>
    </form>
  `,
})
class Host {
  address = '';
  pin: Pin | null = null;
  submitted = 0;
}

// Máy chủ trả gợi ý theo thứ tự này: Photon có sẵn toạ độ, Google chỉ có placeId
const PHOTON = [
  { label: '12 Nguyễn Huệ, Quận 1', placeId: null, latitude: 10.7741, longitude: 106.7038 },
  { label: '12 Nguyễn Huệ, Huế', placeId: null, latitude: 16.4637, longitude: 107.5909 },
];

function setup() {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const http = TestBed.inject(HttpTestingController);
  const fixture = TestBed.createComponent(Host);
  fixture.detectChanges();
  const input = fixture.nativeElement.querySelector('input[name="address"]') as HTMLInputElement;
  const type = (text: string) => {
    input.focus();
    input.value = text;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  };
  const key = (name: string) => {
    input.dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true }));
    fixture.detectChanges();
  };
  const settle = async (ms = 0) => {
    await new Promise((r) => setTimeout(r, ms));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };
  const suggest = () => http.match((r) => r.url.endsWith('/orders/address-suggestions'));
  return { host: fixture.componentInstance, http, type, key, settle, suggest, text: () => fixture.nativeElement.textContent as string };
}

describe('Ô địa chỉ giao hàng', () => {
  it('gợi ý lấy từ máy chủ của quán, không gọi thẳng dịch vụ bản đồ bên ngoài', async () => {
    const { http, type, settle, suggest, text } = setup();
    type('Nguyễn Huệ');
    await settle(450);

    const [request] = suggest();
    expect(request.request.body.query).toBe('Nguyễn Huệ');
    expect(request.request.body.sessionToken).toMatch(/^[0-9a-f-]{36}$/);
    request.flush({ data: PHOTON });
    await settle();

    expect(text()).toContain('12 Nguyễn Huệ, Huế');
    http.verify();
  });

  it('gõ xong nhấn Enter ngay thì tìm và ghim địa chỉ đầu tiên, không gửi form đặt món', async () => {
    const { host, type, key, settle, suggest } = setup();
    type('12 Nguyễn Huệ');
    key('Enter');
    suggest()[0].flush({ data: PHOTON });
    await settle();

    expect(host.pin).toEqual({ lat: 10.7741, lng: 106.7038 });
    expect(host.address).toBe('12 Nguyễn Huệ, Quận 1');
    expect(host.submitted).toBe(0);
  });

  it('chọn gợi ý bằng phím mũi tên rồi Enter thì ghim đúng gợi ý đó', async () => {
    const { host, type, key, settle, suggest } = setup();
    type('Nguyễn Huệ');
    await settle(450);
    suggest()[0].flush({ data: PHOTON });
    await settle();
    key('ArrowDown');
    key('ArrowDown');
    key('Enter');
    await settle();

    expect(host.pin).toEqual({ lat: 16.4637, lng: 107.5909 });
    expect(host.address).toBe('12 Nguyễn Huệ, Huế');
    expect(host.submitted).toBe(0);
  });

  it('gợi ý Google chỉ có placeId: chọn rồi hỏi toạ độ cùng phiên gõ', async () => {
    const { host, http, type, key, settle, suggest } = setup();
    type('Bến Thành');
    key('Enter');
    const [first] = suggest();
    const session = first.request.body.sessionToken;
    first.flush({ data: [{ label: 'Chợ Bến Thành, Quận 1', placeId: 'p1', latitude: null, longitude: null }] });
    await settle();

    const place = http.expectOne((r) => r.url.endsWith('/orders/address-place'));
    expect(place.request.body).toEqual({ placeId: 'p1', sessionToken: session });
    place.flush({ data: { label: 'Chợ Bến Thành', placeId: 'p1', latitude: 10.7725, longitude: 106.698 } });
    await settle();

    expect(host.pin).toEqual({ lat: 10.7725, lng: 106.698 });
    expect(host.address).toBe('Chợ Bến Thành, Quận 1');
  });

  it('không tìm thấy thì báo rõ, không ghim', async () => {
    const { host, type, key, settle, suggest, text } = setup();
    type('đường không có thật');
    key('Enter');
    suggest()[0].flush({ data: [] });
    await settle();

    expect(host.pin).toBeNull();
    expect(text()).toContain('Không tìm thấy địa chỉ này trên bản đồ');
    expect(host.submitted).toBe(0);
  });
});
