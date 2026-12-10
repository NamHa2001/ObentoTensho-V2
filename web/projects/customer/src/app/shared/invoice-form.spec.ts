import { TestBed } from '@angular/core/testing';

import { emptyBuyer, InvoiceBuyer, InvoiceForm } from './invoice-form';

async function render(buyerType: InvoiceBuyer['buyerType'], filled: Partial<InvoiceBuyer> = {}) {
  const fixture = TestBed.createComponent(InvoiceForm);
  document.body.append(fixture.nativeElement);
  fixture.componentRef.setInput('model', { ...emptyBuyer(), buyerType, ...filled });
  fixture.detectChanges();
  await fixture.whenStable();
  fixture.detectChanges();
  const root = fixture.nativeElement as HTMLElement;
  const labels = () => [...root.querySelectorAll('label')].filter((l) => l.querySelector('input:not([type="radio"])'));
  const errors = () => [...root.querySelectorAll('.ot-req-error')].map((e) => e.closest('label')?.firstChild?.textContent?.trim());
  const settle = async () => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };
  return { form: fixture.componentInstance, root, labels, errors, settle };
}

describe('Form xuất hóa đơn', () => {
  for (const type of ['individual', 'company'] as const) {
    it(`${type === 'company' ? 'doanh nghiệp' : 'cá nhân'}: mọi ô bắt buộc có dấu * đỏ ở nhãn`, async () => {
      const { labels } = await render(type);

      expect(labels().length).toBe(4);
      for (const label of labels()) {
        expect(label.querySelector('input')?.required).toBe(true);
        expect(label.querySelector('.ot-req')?.textContent).toBe('*');
      }
    });
  }

  it('không có dòng chú thích dấu *, chưa bấm gửi thì chưa báo lỗi', async () => {
    const { root, errors } = await render('individual');

    expect(root.textContent).not.toContain('là bắt buộc');
    expect(errors()).toEqual([]);
  });

  it('bấm gửi khi còn ô trống: báo "Không được bỏ trống" đúng ô trống và chặn gửi', async () => {
    const { form, errors, root, settle } = await render('company', { buyerName: 'Công ty A', email: 'ketoan@a.vn' });

    expect(form.validate()).toBe(false);
    await settle();

    expect(errors()).toEqual(['Mã số thuế', 'Địa chỉ công ty']);
    expect(root.querySelector('.ot-req-error')?.textContent).toBe('Không được bỏ trống');
    expect(document.activeElement?.getAttribute('aria-invalid')).toBe('true');
  });

  it('rời một ô mà bỏ trống thì báo lỗi ngay ở ô đó', async () => {
    const { labels, errors, settle } = await render('individual');

    labels()[1].querySelector('input')!.dispatchEvent(new Event('blur'));
    await settle();

    expect(errors()).toEqual(['Số CCCD']);
  });

  it('điền đủ thì cho gửi, không báo lỗi', async () => {
    const { form, errors, settle } = await render('individual', { buyerName: 'An', nationalId: '079200000001', phone: '0912345678', email: 'an@a.vn' });

    expect(form.validate()).toBe(true);
    await settle();
    expect(errors()).toEqual([]);
  });
});
