import { TestBed } from '@angular/core/testing';

import { emptyBuyer, InvoiceBuyer, InvoiceForm } from './invoice-form';

async function render(buyerType: InvoiceBuyer['buyerType']) {
  const fixture = TestBed.createComponent(InvoiceForm);
  fixture.componentRef.setInput('model', { ...emptyBuyer(), buyerType });
  fixture.detectChanges();
  await fixture.whenStable();
  fixture.detectChanges();
  return [...(fixture.nativeElement as HTMLElement).querySelectorAll('label')].filter((l) => l.querySelector('input:not([type="radio"])'));
}

describe('Form xuất hóa đơn', () => {
  for (const type of ['individual', 'company'] as const) {
    it(`${type === 'company' ? 'doanh nghiệp' : 'cá nhân'}: mọi ô bắt buộc có dấu * đỏ ở nhãn`, async () => {
      const labels = await render(type);

      expect(labels.length).toBe(4);
      for (const label of labels) {
        expect(label.querySelector('input')?.required).toBe(true);
        expect(label.querySelector('.ot-req')?.textContent).toBe('*');
      }
    });
  }
});
