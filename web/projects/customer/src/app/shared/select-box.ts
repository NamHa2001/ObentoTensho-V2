import { Component } from '@angular/core';
import { ChevronDown, LucideAngularModule } from 'lucide-angular';

// Ô chọn của form: bỏ mũi tên mặc định của trình duyệt, dùng icon lucide như bộ lọc ở trang Thực đơn
@Component({
  selector: 'ot-select',
  imports: [LucideAngularModule],
  host: { class: 'ot-select' },
  template: `<ng-content /><lucide-icon class="ot-select-arrow" [img]="down" [size]="18" aria-hidden="true" />`,
})
export class SelectBox {
  protected readonly down = ChevronDown;
}
