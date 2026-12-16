import { afterNextRender, Component, ElementRef, inject, Injector, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

export interface InvoiceBuyer {
  buyerType: 'individual' | 'company';
  buyerName: string;
  nationalId: string;
  taxCode: string;
  address: string;
  email: string;
  phone: string;
  note: string;
}

export function emptyBuyer(): InvoiceBuyer {
  return { buyerType: 'individual', buyerName: '', nationalId: '', taxCode: '', address: '', email: '', phone: '', note: '' };
}

// Gửi API: ô trống thành null, bỏ trường không thuộc loại người mua đã chọn
export function buyerBody(b: InvoiceBuyer): Record<string, string | null> {
  const v = (s: string) => s.trim() || null;
  const company = b.buyerType === 'company';
  return {
    buyerType: b.buyerType,
    buyerName: b.buyerName.trim(),
    nationalId: company ? null : v(b.nationalId),
    taxCode: company ? v(b.taxCode) : null,
    address: v(b.address),
    email: v(b.email),
    phone: v(b.phone),
    note: v(b.note),
  };
}

type Field = { key: 'buyerName' | 'nationalId' | 'taxCode' | 'address' | 'email' | 'phone'; label: string; type?: string; inputmode?: string; autocomplete?: string; max?: number; placeholder?: string };

// Mọi ô trên form đều bắt buộc (chủ quán 2026-11-13; máy chủ kiểm lại ở InvoiceBuyerRequestValidator)
const FIELDS: Record<InvoiceBuyer['buyerType'], Field[]> = {
  company: [
    { key: 'buyerName', label: $localize`Tên công ty`, max: 200, autocomplete: 'organization' },
    { key: 'taxCode', label: $localize`Mã số thuế`, inputmode: 'numeric', max: 14, placeholder: $localize`10 số, chi nhánh thêm -xxx` },
    { key: 'address', label: $localize`Địa chỉ công ty`, max: 300, autocomplete: 'street-address' },
    { key: 'email', label: $localize`Email nhận hóa đơn`, type: 'email', max: 150 },
  ],
  individual: [
    { key: 'buyerName', label: $localize`Họ tên người mua`, max: 200, autocomplete: 'name' },
    { key: 'nationalId', label: $localize`Số CCCD`, inputmode: 'numeric', max: 12, placeholder: $localize`12 số` },
    { key: 'phone', label: $localize`Số điện thoại`, type: 'tel' },
    { key: 'email', label: $localize`Email nhận hóa đơn`, type: 'email', max: 150 },
  ],
};

// Thông tin xuất hóa đơn, dùng chung cho trang đặt món của khách và bước thanh toán tại bàn của quán.
// Ô bắt buộc có dấu * đỏ; bỏ trống thì báo "Không được bỏ trống" khi rời ô hoặc khi bấm gửi (validate)
@Component({
  selector: 'ot-invoice-form',
  imports: [FormsModule],
  // Trình đọc màn hình đã đọc "bắt buộc" từ thuộc tính required nên dấu * ẩn với nó
  styles: '.ot-req { color: var(--ot-danger); font-weight: 600; } .ot-req-error { margin-top: 4px; color: var(--ot-danger); font-size: 14px; font-weight: 400; }',
  template: `
    @let b = model();
    <div class="grid gap-3">
      <div class="flex flex-wrap gap-4" role="radiogroup" aria-label="Loại hóa đơn" i18n-aria-label>
        <label class="flex items-center gap-2 font-normal"><input type="radio" value="individual" [ngModelOptions]="{ standalone: true }" [(ngModel)]="b.buyerType" /> <span i18n>Cá nhân</span></label>
        <label class="flex items-center gap-2 font-normal"><input type="radio" value="company" [ngModelOptions]="{ standalone: true }" [(ngModel)]="b.buyerType" /> <span i18n>Doanh nghiệp</span></label>
      </div>
      @for (f of fields[b.buyerType]; track f.key) {
        @let bad = showError(f.key);
        <label>
          {{ f.label }} <span class="ot-req" aria-hidden="true">*</span>
          <input
            class="ot-input"
            required
            [type]="f.type ?? 'text'"
            [attr.inputmode]="f.inputmode ?? null"
            [attr.autocomplete]="f.autocomplete ?? null"
            [attr.maxlength]="f.max ?? null"
            [attr.placeholder]="f.placeholder ?? null"
            [attr.aria-invalid]="bad"
            [attr.aria-describedby]="bad ? 'ot-invoice-' + f.key + '-error' : null"
            [ngModelOptions]="{ standalone: true }"
            [(ngModel)]="b[f.key]"
            (blur)="touch(f.key)"
          />
          @if (bad) { <p class="ot-req-error" [id]="'ot-invoice-' + f.key + '-error'" i18n>Không được bỏ trống</p> }
        </label>
      }
    </div>
  `,
})
export class InvoiceForm {
  readonly model = input.required<InvoiceBuyer>();
  protected readonly fields = FIELDS;
  private readonly touched = signal<ReadonlySet<string>>(new Set());
  private readonly checked = signal(false);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  // Trước khi gửi: còn ô trống thì hiện lỗi ở mọi ô trống, đưa con trỏ vào ô trống đầu tiên và trả false
  validate(): boolean {
    this.checked.set(true);
    const missing = FIELDS[this.model().buyerType].find((f) => !this.model()[f.key].trim());
    if (missing) {
      afterNextRender(() => this.host.nativeElement.querySelector<HTMLInputElement>('input[aria-invalid="true"]')?.focus(), { injector: this.injector });
    }
    return !missing;
  }

  protected showError(key: Field['key']): boolean {
    return (this.checked() || this.touched().has(key)) && !this.model()[key].trim();
  }

  protected touch(key: Field['key']): void {
    this.touched.update((set) => new Set(set).add(key));
  }
}
