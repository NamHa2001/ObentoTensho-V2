import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Schemas } from '@ot/api';

import { Api } from '../core/api';
import { Submit, altOf, errorCode } from '../shared/ui';

const SETTING_GROUPS: Record<string, string> = { restaurant: 'Thông tin quán', social: 'Mạng xã hội', payment: 'Thanh toán', reservation: 'Đặt bàn', order: 'Đặt món', delivery: 'Giao hàng', loyalty: 'Điểm thưởng', voucher: 'Voucher', notification: 'Thông báo', email: 'Email', otp: 'Mã OTP', i18n: 'Ngôn ngữ', seo: 'SEO', security: 'Bảo mật', content: 'Nội dung', media: 'Hình ảnh', report: 'Báo cáo', revenue: 'Doanh thu', chat: 'Trợ lý chat' };

type Setting = Schemas['SettingDto'];

// Câu dài hiện trọn trong ô nhiều dòng thay vì bị cắt trong ô một dòng
const LONG_TEXT = new Set(['chat.greeting', 'chat.fallbackText', 'seo.defaultDescription']);

const CHOICE_LABELS: Record<string, string> = { email: 'Email', sms: 'SMS', zalo: 'Zalo', vi: 'Tiếng Việt', en: 'English', ja: '日本語', off: 'Tắt', preview: 'Chỉ người thử', on: 'Bật cho mọi khách' };

// Giải thích lựa chọn đang chọn, theo "khóa=giá trị" (ô chọn nhiều: theo khóa)
const CHOICE_HINTS: Record<string, string> = {
  'i18n.enabledLocales': 'Tiếng Việt luôn bật. Muốn bật thêm ngôn ngữ thì thực đơn và trang tĩnh phải được dịch và duyệt đủ ở trang Bản dịch trước.',
  'chat.mode=off': 'Khách không thấy nút chat.',
  'chat.mode=preview': 'Nút chat chỉ hiện khi mở trang khách bằng link có ?chat=preview, để chủ quán và nhân viên thử trước. Khách bình thường không thấy.',
  'chat.mode=on': 'Mọi khách đều thấy nút chat ở góc dưới phải.',
};

const KIND_NAMES: Record<string, string> = { menu_item: 'món', menu_category: 'danh mục', option_group: 'nhóm tùy chọn', option: 'tùy chọn', static_page: 'trang tĩnh' };

// Máy chủ chặn bật ngôn ngữ chưa dịch đủ (LOCALE_NOT_READY) và trả danh sách "en:menu_item:12"; gom thành câu đọc được
export function localeNotReadyText(entries: readonly string[]): string {
  const byLang = new Map<string, Map<string, number>>();
  for (const entry of entries) {
    const [lang, kind] = entry.split(':');
    const kinds = byLang.get(lang) ?? new Map<string, number>();
    kinds.set(kind, (kinds.get(kind) ?? 0) + 1);
    byLang.set(lang, kinds);
  }

  const parts = [...byLang].map(([lang, kinds]) => `${CHOICE_LABELS[lang] ?? lang}: ${[...kinds].map(([kind, n]) => `${n} ${KIND_NAMES[kind] ?? kind}`).join(', ')}`);
  return `Chưa bật được ngôn ngữ mới vì còn nội dung chưa dịch hoặc chưa duyệt (${parts.join('; ')}). Vào trang Bản dịch để dịch, duyệt rồi bật lại.`;
}

// Giá trị luôn bật của ô chọn nhiều: tiếng Việt là ngôn ngữ gốc nên không tắt được
const LOCKED_CHOICE: Record<string, string> = { 'i18n.enabledLocales': 'vi' };

function listOf(value: string | undefined): string[] {
  return (value ?? '').split(',').map((v) => v.trim()).filter(Boolean);
}

// Bật/tắt một giá trị của ô chọn nhiều; kết quả theo thứ tự của danh sách lựa chọn, giá trị luôn bật không tắt được
export function toggleListValue(value: string | undefined, choices: readonly string[], choice: string, locked?: string): string {
  const chosen = new Set(listOf(value));
  if (locked) chosen.add(locked);
  if (choice !== locked) {
    if (chosen.has(choice)) chosen.delete(choice);
    else chosen.add(choice);
  }

  return choices.filter((c) => chosen.has(c)).join(',');
}

@Component({
  selector: 'ot-settings',
  imports: [FormsModule, RouterLink],
  template: `
    <div class="a-head"><h1>Cài đặt</h1></div>
    <!-- Lỗi khi chưa tải được nhóm nào; lỗi lúc lưu hiện cạnh nút Lưu -->
    @if (groups().length === 0 && form.error(); as e) { <p class="ot-error mb-3">{{ e }}</p> }
    <!-- Mỗi nhóm cài đặt một tab, không dồn mọi nhóm vào một trang dài -->
    <div class="a-settings">
    <nav class="ot-scroll-row a-settings-nav" role="tablist" aria-label="Nhóm cài đặt">
      @for (g of groups(); track g.key) { <button type="button" role="tab" class="ot-chip" [class.ot-chip-active]="current() === g.key" [attr.aria-selected]="current() === g.key" (click)="tab.set(g.key)">{{ g.title }}</button> }
    </nav>
    <form class="min-w-0" (ngSubmit)="save()">
      @for (g of groups(); track g.key) {
        <section class="a-card" role="tabpanel" [hidden]="current() !== g.key">
          <header class="a-card-h">{{ g.title }}</header>
          <div class="a-card-b grid gap-4">
            @for (s of g.items; track s.key) {
              @if (s.type === 'bool') {
                <label class="flex items-center gap-2"><input type="checkbox" [name]="s.key" [ngModel]="m[s.key] === 'true'" (ngModelChange)="m[s.key] = $event ? 'true' : 'false'" /> {{ s.description || s.key }}</label>
              } @else if (s.type === 'image') {
                <label class="a-file">{{ s.description || s.key }}@if (s.protected) { <small class="ml-1 font-normal text-muted">(cần xác thực lại)</small> }<span class="ot-btn ot-btn-outline mt-1 flex w-fit">Chọn ảnh</span><input class="sr-only" type="file" accept="image/*" (change)="upload($event, s.key)" /></label>
                @if (m[s.key]) { <p class="-mt-2 text-sm text-muted">Đã có ảnh. <button type="button" class="text-danger" (click)="m[s.key] = ''">Bỏ ảnh</button></p> }
              } @else if (s.type === 'choice') {
                <!-- Lựa chọn dạng nút: không có danh sách xổ xuống tràn màn hình điện thoại, chữ tiếng Việt thay mã -->
                <div>
                  <p class="font-medium">{{ s.description || s.key }}</p>
                  <div class="a-choice" role="radiogroup" [attr.aria-label]="s.description || s.key">
                    @for (c of s.choices; track c) { <button type="button" role="radio" class="ot-chip" [class.ot-chip-active]="m[s.key] === c" [attr.aria-checked]="m[s.key] === c" (click)="m[s.key] = c">{{ choiceLabels[c] ?? c }}</button> }
                  </div>
                  @if (choiceHints[s.key + '=' + m[s.key]]; as hint) { <p class="mt-2 text-sm text-muted">{{ hint }}</p> }
                </div>
              } @else if (s.type === 'list') {
                <!-- Chọn nhiều giá trị: mỗi giá trị một nút bật/tắt, lưu dạng "vi,en,ja" theo thứ tự của danh sách -->
                <div>
                  <p class="font-medium">{{ s.description || s.key }}</p>
                  <div class="a-choice" role="group" [attr.aria-label]="s.description || s.key">
                    @for (c of s.choices; track c) { <button type="button" class="ot-chip" [class.ot-chip-active]="has(s.key, c)" [attr.aria-pressed]="has(s.key, c)" [disabled]="locked[s.key] === c" (click)="toggle(s, c)">{{ choiceLabels[c] ?? c }}</button> }
                  </div>
                  @if (choiceHints[s.key]; as hint) { <p class="mt-2 text-sm text-muted">{{ hint }} @if (s.key === 'i18n.enabledLocales') { <a class="underline" routerLink="/translations">Mở trang Bản dịch</a> }</p> }
                </div>
              } @else if (longText.has(s.key)) {
                <label>{{ s.description || s.key }}<textarea class="ot-input resize-y [field-sizing:content]" rows="2" [name]="s.key" [(ngModel)]="m[s.key]"></textarea></label>
              } @else {
                <label>{{ s.description || s.key }}@if (s.protected) { <small class="ml-1 font-normal text-muted">(cần xác thực lại)</small> }<input class="ot-input" [type]="s.type === 'number' || s.type === 'percent' ? 'number' : s.type === 'time' ? 'time' : 'text'" [attr.step]="s.type === 'percent' ? '0.01' : null" [name]="s.key" [(ngModel)]="m[s.key]" /></label>
              }
            }
            @if (g.key === 'email') {
              <div>
                <button type="button" class="ot-btn ot-btn-outline" (click)="test()">Gửi email thử</button>
                <p class="mt-2 text-sm text-muted">Gửi một thư tới email tài khoản của bạn để kiểm tra quán gửi thư được.</p>
                @if (notice(); as n) { <p class="mt-2 font-medium" role="status">{{ n }}</p> }
              </div>
            }
          </div>
          <!-- Nút lưu ở cuối từng nhóm: nhóm dài trên điện thoại không phải cuộn ngược lên đầu trang -->
          <footer class="flex flex-wrap items-center justify-end gap-3 border-t border-line px-5 py-4">
            @if (form.error(); as e) { <p class="ot-error mr-auto" role="alert">{{ e }}</p> }
            @if (saved()) { <p class="mr-auto font-medium" role="status">Đã lưu.</p> }
            <button class="ot-btn ot-btn-primary" [disabled]="form.busy()">Lưu thay đổi</button>
          </footer>
        </section>
      }
    </form>
    </div>
  `,
})
export class Settings {
  private readonly api = inject(Api);
  protected readonly items = signal<Setting[]>([]);
  protected readonly form = new Submit();
  protected readonly choiceLabels = CHOICE_LABELS;
  protected readonly choiceHints = CHOICE_HINTS;
  protected readonly longText = LONG_TEXT;
  protected readonly locked = LOCKED_CHOICE;
  protected readonly saved = signal(false);
  protected readonly notice = signal<string | null>(null);
  protected readonly groups = computed(() => {
    const map = new Map<string, Setting[]>();
    for (const item of this.items()) {
      const prefix = item.key.split('.')[0];
      map.set(prefix, [...(map.get(prefix) ?? []), item]);
    }

    return [...map].map(([prefix, items]) => ({ key: prefix, title: SETTING_GROUPS[prefix] ?? prefix, items }));
  });
  // Tab đang mở; mở trang bằng ?nhom=delivery để vào thẳng một nhóm
  protected readonly tab = signal(inject(ActivatedRoute).snapshot.queryParamMap.get('nhom') ?? '');
  protected readonly current = computed(() => (this.groups().some((g) => g.key === this.tab()) ? this.tab() : (this.groups()[0]?.key ?? '')));
  protected m: Record<string, string> = {};
  private original: Record<string, string> = {};

  constructor() {
    this.form.run(this.api.get<Setting[]>('settings'), (s) => {
      this.items.set(s);
      for (const x of s) this.m[x.key] = x.value ?? '';
      this.original = { ...this.m };
    });
  }

  protected upload(event: Event, key: string): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (file) {
      const data = new FormData();
      data.append('file', file);
      data.append('altText', altOf(file));
      this.form.run(this.api.post<{ id: string }>('images', data), (image) => (this.m[key] = image.id));
    }
  }

  // Chỉ gửi khóa có đổi để khóa cần xác thực lại không bị hỏi oan
  protected save(): void {
    this.saved.set(false);
    const values = Object.fromEntries(Object.entries(this.m).map(([k, v]) => [k, String(v ?? '')]).filter(([k, v]) => v !== this.original[k]));
    this.form.run(
      this.api.put('settings', { values }),
      () => {
        this.original = { ...this.m };
        this.saved.set(true);
      },
      (e) => {
        if (errorCode(e) !== 'LOCALE_NOT_READY') return false;
        const entries = (e as { error?: { errors?: Record<string, string[]> } }).error?.errors?.['i18n.enabledLocales'] ?? [];
        this.form.error.set(localeNotReadyText(entries));
        return true;
      },
    );
  }

  protected has(key: string, choice: string): boolean {
    return listOf(this.m[key]).includes(choice);
  }

  protected toggle(setting: Setting, choice: string): void {
    this.m[setting.key] = toggleListValue(this.m[setting.key], setting.choices ?? [], choice, LOCKED_CHOICE[setting.key]);
  }

  protected test(): void {
    this.saved.set(false);
    this.form.run(this.api.post('settings/test-email'), () => this.notice.set('Đã gửi email thử.'));
  }
}
