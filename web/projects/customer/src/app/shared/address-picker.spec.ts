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

// Photon trả về theo thứ tự này cho mọi câu tìm
const PLACES = [
  { name: 'Nguyễn Huệ', lat: 10.7741, lng: 106.7038 },
  { name: 'Nguyễn Huệ, Huế', lat: 16.4637, lng: 107.5909 },
];

function photon(places: typeof PLACES) {
  return vi.fn(() =>
    Promise.resolve({
      ok: true,
      json: () =>
        Promise.resolve({
          features: places.map((p) => ({ properties: { countrycode: 'VN', street: p.name }, geometry: { coordinates: [p.lng, p.lat] } })),
        }),
    }),
  );
}

function setup(places = PLACES) {
  const fetch = photon(places);
  vi.stubGlobal('fetch', fetch);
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
  return { fixture, host: fixture.componentInstance, fetch, type, key, settle, text: () => fixture.nativeElement.textContent as string };
}

describe('Ô địa chỉ giao hàng', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('gõ xong nhấn Enter ngay thì tìm và ghim địa chỉ đầu tiên, không gửi form đặt món', async () => {
    const { host, fetch, type, key, settle } = setup();
    type('12 Nguyễn Huệ');
    key('Enter');
    await settle();

    expect(fetch).toHaveBeenCalled();
    expect(host.pin).toEqual({ lat: 10.7741, lng: 106.7038 });
    expect(host.address).toBe('12 Nguyễn Huệ');
    expect(host.submitted).toBe(0);
  });

  it('chọn gợi ý bằng phím mũi tên rồi Enter thì ghim đúng gợi ý đó', async () => {
    const { host, type, key, settle } = setup();
    type('Nguyễn Huệ');
    await settle(450);
    key('ArrowDown');
    key('ArrowDown');
    key('Enter');
    await settle();

    expect(host.pin).toEqual({ lat: 16.4637, lng: 107.5909 });
    expect(host.address).toBe('Nguyễn Huệ, Huế');
    expect(host.submitted).toBe(0);
  });

  it('không tìm thấy thì báo rõ, không ghim', async () => {
    const { host, type, key, settle, text } = setup([]);
    type('đường không có thật');
    key('Enter');
    await settle();

    expect(host.pin).toBeNull();
    expect(text()).toContain('Không tìm thấy địa chỉ này trên bản đồ');
    expect(host.submitted).toBe(0);
  });
});
