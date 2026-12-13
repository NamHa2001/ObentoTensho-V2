import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormsModule } from '@angular/forms';

import { SelectBox } from './select-box';

@Component({
  imports: [FormsModule, SelectBox],
  template: `<ot-select><select class="ot-input" name="kind" [(ngModel)]="kind"><option value="order">Đơn món</option><option value="reservation">Đặt bàn</option></select></ot-select>`,
})
class Host {
  kind = 'reservation';
}

describe('Ô chọn của form', () => {
  it('giữ nguyên ô chọn gốc (bàn phím, đọc màn hình, ngModel) và thêm icon mũi tên không nhận chuột', async () => {
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;

    expect(root.querySelector<HTMLSelectElement>('ot-select select')!.value).toBe('reservation');
    expect(root.querySelector('ot-select .ot-select-arrow')!.getAttribute('aria-hidden')).toBe('true');
  });
});
