import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Schemas } from '@ot/api';
import { map, Observable, shareReplay } from 'rxjs';

import { Api } from '../core/api';
import { errorText, Submit } from '../shared/ui';

interface TranslateKind {
  value: string;
  label: string;
  list: string;
  name: string;
  key?: string;
  menu?: string;
  // source: trường bản Việt tương ứng (mặc định trùng key)
  fields: { key: string; label: string; area?: boolean; source?: string }[];
  flatten?: boolean;
  // Danh sách thiếu nội dung bản Việt, phải đọc chi tiết `${list}/${key}`
  detail?: boolean;
  // Tên loại trong tiến độ dịch (BR-I18N-06)
  progress: string;
}

const MENU_ALL = [{ key: 'name', label: 'Tên', source: 'nameVi' }, { key: 'shortDesc', label: 'Mô tả ngắn' }, { key: 'fullDescHtml', label: 'Mô tả (HTML)', area: true }];
const MENU_NAME = [{ key: 'name', label: 'Tên' }];
const TRANSLATE: TranslateKind[] = [
  { value: 'items', label: 'Món ăn', list: 'menu/items', name: 'nameVi', menu: 'items', fields: MENU_ALL, progress: 'menu_item' },
  { value: 'categories', label: 'Danh mục món', list: 'menu/categories', name: 'name', menu: 'categories', fields: MENU_NAME, progress: 'menu_category' },
  { value: 'option-groups', label: 'Nhóm tùy chọn', list: 'menu/option-groups', name: 'name', menu: 'option-groups', fields: MENU_NAME, progress: 'option_group' },
  { value: 'options', label: 'Tùy chọn', list: 'menu/option-groups', name: 'name', menu: 'options', fields: MENU_NAME, flatten: true, progress: 'option' },
  { value: 'promotion', label: 'Khuyến mãi', list: 'promotions', name: 'title', fields: [{ key: 'title', label: 'Tiêu đề' }, { key: 'bodyHtml', label: 'Nội dung (HTML)', area: true, source: 'descriptionHtml' }], progress: 'promotion' },
  { value: 'banner', label: 'Banner', list: 'banners', name: 'title', fields: [{ key: 'title', label: 'Tiêu đề' }, { key: 'summary', label: 'Dòng phụ', source: 'subtitle' }, { key: 'ctaText', label: 'Chữ trên nút' }], progress: 'banner' },
  { value: 'gallery', label: 'Không gian', list: 'gallery', name: 'caption', fields: [{ key: 'title', label: 'Chú thích', source: 'caption' }], progress: 'gallery' },
  { value: 'news', label: 'Tin tức', list: 'news', name: 'title', detail: true, fields: [{ key: 'title', label: 'Tiêu đề' }, { key: 'summary', label: 'Tóm tắt' }, { key: 'bodyHtml', label: 'Nội dung (HTML)', area: true, source: 'contentHtml' }, { key: 'metaTitle', label: 'Tiêu đề SEO' }, { key: 'metaDescription', label: 'Mô tả SEO' }], progress: 'news' },
  { value: 'static_page', label: 'Trang tĩnh', list: 'pages', name: 'slug', key: 'slug', detail: true, fields: [{ key: 'title', label: 'Tiêu đề' }, { key: 'bodyHtml', label: 'Nội dung (HTML)', area: true, source: 'contentHtml' }], progress: 'static_page' },
];

const PROGRESS_LABELS: Record<string, string> = Object.fromEntries(TRANSLATE.map((k) => [k.progress, k.label]));

type Row = Record<string, unknown>;

// Bản dịch món ăn và nội dung khác nhau ở các trường nội dung, giống nhau ở ngôn ngữ và trạng thái duyệt
interface Translation extends Row {
  lang: string;
  status: string;
  outdated: boolean;
}

interface Missing {
  kind: TranslateKind;
  key: string;
  name: string;
}

// Mục chặn bật ngôn ngữ dạng "loai:ma" (menu_item:12, static_page:about) → loại nhập bản dịch và mã mục
export function parseBlocking(entry: string): { kind: TranslateKind; key: string } | null {
  const at = entry.indexOf(':');
  const kind = TRANSLATE.find((k) => k.progress === entry.slice(0, at));
  return at > 0 && kind ? { kind, key: entry.slice(at + 1) } : null;
}

// Ô trống gửi null; riêng Tên của thực đơn là bắt buộc nên gửi chuỗi rỗng để máy chủ báo "bắt buộc" thay vì "sai định dạng"
export function translationBody(menu: boolean, model: Record<string, string | null>, approve: boolean): Record<string, unknown> {
  const empty = menu ? { name: '', shortDesc: null, fullDescHtml: null } : { title: null, summary: null, bodyHtml: null, ctaText: null, metaTitle: null, metaDescription: null };
  const filled = Object.fromEntries(Object.entries(model).map(([k, v]) => [k, v || (menu && k === 'name' ? '' : null)]));
  return { ...empty, ...filled, approve };
}

@Component({
  selector: 'ot-translations',
  imports: [FormsModule],
  template: `
    <h1>Bản dịch</h1>
    <!-- Mỗi ngôn ngữ một tab, form nhập bản dịch một tab riêng -->
    <div class="ot-scroll-row mb-4" role="tablist" style="margin-inline: 0; padding-inline: 0">
      @for (t of tabs; track t.key) { <button type="button" role="tab" class="ot-chip" [class.ot-chip-active]="tab() === t.key" [attr.aria-selected]="tab() === t.key" (click)="tab.set(t.key)">{{ t.label }}</button> }
    </div>
    @for (lang of langs; track lang) {
      @if (tab() === lang && data()[lang]; as p) {
        <h2 class="text-lg">{{ p.enabled ? 'Đang bật' : 'Chưa bật' }} · {{ p.ready ? 'Đủ điều kiện' : 'Chưa đủ' }}</h2>
        <div class="a-table mb-4"><table class="w-full text-sm"><tr class="bg-surface-2 text-left"><th class="p-2">Loại</th><th class="p-2">Tổng</th><th class="p-2">Đã duyệt</th><th class="p-2">Lỗi thời</th><th class="p-2">Nháp</th><th class="p-2">Thiếu</th></tr>@for (k of p.kinds; track k.kind) { <tr class="border-b border-line"><td class="p-2">{{ kindLabel(k.kind) }}</td><td class="p-2">{{ k.total }}</td><td class="p-2">{{ k.approved }}</td><td class="p-2">{{ k.outdated }}</td><td class="p-2">{{ k.draft }}</td><td class="p-2">{{ k.missing }}</td></tr> }</table></div>
        @if (p.blocking.length > 0) {
          <h2 class="text-lg">Cần dịch và duyệt trước khi bật ({{ p.blocking.length }})</h2>
          <p class="text-sm text-muted">Bấm vào từng mục để mở ô nhập bản dịch.</p>
          @if (missing()[lang]; as list) {
            <ul class="mb-4">
              @for (m of list; track m.kind.value + ':' + m.key) { <li><button type="button" class="ot-btn ot-btn-outline mb-1" (click)="openMissing(m, lang)">{{ m.kind.label }}: {{ m.name }}</button></li> }
            </ul>
          } @else { <p class="text-sm text-muted">Đang tải danh sách…</p> }
        }
      }
    }

    <form class="ot-stack max-w-xl" [hidden]="tab() !== 'edit'" (ngSubmit)="save()">
      <label>Loại nội dung<select class="ot-input" name="kind" [ngModel]="kind().value" (ngModelChange)="pickKind($event)">@for (k of kinds; track k.value) { <option [value]="k.value">{{ k.label }}</option> }</select></label>
      <label>Mục<select class="ot-input" name="item" [ngModel]="itemKey()" (ngModelChange)="pickItem($event)"><option [ngValue]="null">Chọn mục</option>@for (r of rows(); track r.key) { <option [ngValue]="r.key">{{ r.name }}</option> }</select></label>
      <label>Ngôn ngữ<select class="ot-input" name="lang" [ngModel]="lang()" (ngModelChange)="pickLang($event)">@for (l of langs; track l) { <option [value]="l">{{ l === 'en' ? 'Tiếng Anh' : 'Tiếng Nhật' }}</option> }</select></label>
      @if (itemKey() !== null) {
        @if (status(); as st) { <p class="text-sm text-muted">Hiện tại: {{ st }}</p> }
        @for (f of kind().fields; track f.key) {
          <!-- Ô có bản Việt trống thì không cần dịch nên ẩn -->
          @if (sourceText(f); as src) {
            <div>
              <label [for]="'tr-' + f.key">{{ f.label }}</label>
              <p class="text-sm text-muted" style="white-space: pre-wrap">Bản tiếng Việt: {{ src }}</p>
              @if (f.area) { <textarea class="ot-input" rows="6" [id]="'tr-' + f.key" [name]="f.key" [(ngModel)]="model[f.key]"></textarea> } @else { <input class="ot-input" [id]="'tr-' + f.key" [name]="f.key" [(ngModel)]="model[f.key]" /> }
            </div>
          }
        }
        <label class="flex items-center gap-2"><input type="checkbox" name="approve" [(ngModel)]="approve" /> Duyệt bản dịch này</label>
        @if (form.error(); as e) { <p class="ot-error">{{ e }}</p> }
        @if (saved()) { <p>Đã lưu.</p> }
        <button class="ot-btn ot-btn-primary" [disabled]="form.busy()">Lưu bản dịch</button>
      }
    </form>
  `,
})
export class Translations {
  private readonly api = inject(Api);
  protected readonly langs = ['en', 'ja'];
  protected readonly tabs = [{ key: 'en', label: 'Tiếng Anh' }, { key: 'ja', label: 'Tiếng Nhật' }, { key: 'edit', label: 'Nhập bản dịch' }];
  protected readonly tab = signal('en');
  protected readonly kinds = TRANSLATE;
  protected readonly form = new Submit();
  protected readonly data = signal<Record<string, Schemas['TranslationProgressDto']>>({});
  protected readonly missing = signal<Record<string, Missing[]>>({});
  protected readonly kind = signal(TRANSLATE[0]);
  protected readonly rows = signal<{ key: string; name: string }[]>([]);
  protected readonly itemKey = signal<string | null>(null);
  protected readonly source = signal<Row | null>(null);
  protected readonly lang = signal('en');
  protected readonly status = signal<string | null>(null);
  protected readonly saved = signal(false);
  protected model: Record<string, string | null> = {};
  protected approve = false;
  // Danh sách của mỗi loại tải một lần, dùng cho ô chọn mục, bản Việt và tên mục còn thiếu
  private readonly lists = new Map<string, Observable<Row[]>>();

  constructor() {
    this.loadProgress();
    this.pickKind(TRANSLATE[0].value);
  }

  protected kindLabel(kind: string): string {
    return PROGRESS_LABELS[kind] ?? kind;
  }

  private list(kind: TranslateKind): Observable<Row[]> {
    let cached = this.lists.get(kind.value);
    if (!cached) {
      cached = this.api.raw<Row[]>(kind.list, { page: 1, pageSize: 100 }).pipe(
        map((r) => (kind.flatten ? r.data.flatMap((g) => g['options'] as Row[]) : r.data)),
        shareReplay(1),
      );
      this.lists.set(kind.value, cached);
    }

    return cached;
  }

  private loadProgress(): void {
    for (const lang of this.langs) {
      this.api.get<Schemas['TranslationProgressDto']>('translations/progress', { lang }).subscribe({
        next: (p) => {
          this.data.update((d) => ({ ...d, [lang]: p }));
          this.loadMissing(lang, p.blocking);
        },
        error: () => undefined,
      });
    }
  }

  private loadMissing(lang: string, blocking: string[]): void {
    const parsed = blocking.map(parseBlocking).filter((b) => b !== null);
    const kinds = [...new Set(parsed.map((b) => b.kind))];
    const names = new Map<string, string>();
    let pending = kinds.length;
    const done = () => this.missing.update((m) => ({ ...m, [lang]: parsed.map((b) => ({ ...b, name: names.get(`${b.kind.value}:${b.key}`) ?? `#${b.key}` })) }));
    if (pending === 0) {
      done();
    }

    for (const kind of kinds) {
      this.list(kind).subscribe({
        next: (rows) => rows.forEach((r) => names.set(`${kind.value}:${String(r[kind.key ?? 'id'])}`, String(r[kind.name] ?? r[kind.key ?? 'id']))),
        error: () => --pending === 0 && done(),
        complete: () => --pending === 0 && done(),
      });
    }
  }

  protected openMissing(m: Missing, lang: string): void {
    this.tab.set('edit');
    this.pickKind(m.kind.value);
    this.lang.set(lang);
    this.pickItem(m.key);
  }

  protected sourceText(f: TranslateKind['fields'][number]): string | null {
    const value = this.source()?.[f.source ?? f.key];
    return typeof value === 'string' && value.trim() ? value : null;
  }

  protected pickKind(value: string): void {
    const kind = TRANSLATE.find((k) => k.value === value) ?? TRANSLATE[0];
    this.kind.set(kind);
    this.itemKey.set(null);
    this.source.set(null);
    this.rows.set([]);
    // Mỗi loại nội dung có danh sách khác nhau; chỉ đọc trường khoá và tên khai báo trong TRANSLATE
    this.list(kind).subscribe({
      next: (data) => this.rows.set(data.filter((x) => x[kind.name]).map((x) => ({ key: String(x[kind.key ?? 'id']), name: String(x[kind.name]) }))),
      error: () => this.rows.set([]),
    });
  }

  protected pickItem(key: string | null): void {
    this.itemKey.set(key);
    this.loadSource();
    this.loadCurrent();
  }

  protected pickLang(lang: string): void {
    this.lang.set(lang);
    this.loadCurrent();
  }

  private path(): string {
    const kind = this.kind();
    return kind.menu ? `menu/${kind.menu}/${this.itemKey()}/translations` : `translations/${kind.value}/${this.itemKey()}`;
  }

  private loadSource(): void {
    const kind = this.kind();
    const key = this.itemKey();
    this.source.set(null);
    if (key === null) {
      return;
    }

    const found = kind.detail ? this.api.get<Row>(`${kind.list}/${key}`) : this.list(kind).pipe(map((rows) => rows.find((r) => String(r[kind.key ?? 'id']) === key) ?? {}));
    found.subscribe({ next: (r) => this.source.set(r), error: () => this.source.set({}) });
  }

  private loadCurrent(): void {
    this.model = {};
    this.status.set(null);
    this.saved.set(false);
    this.form.error.set(null);
    this.approve = false;
    if (this.itemKey() === null) {
      return;
    }

    this.api.get<Translation[]>(this.path()).subscribe({
      next: (list) => {
        const found = list.find((t) => t.lang === this.lang());
        for (const f of this.kind().fields) {
          this.model[f.key] = (found?.[f.key] as string | null | undefined) ?? '';
        }

        this.approve = found?.status === 'approved' && !found?.outdated;
        this.status.set(found ? `${found.status === 'approved' ? 'Đã duyệt' : 'Nháp'}${found.outdated ? ' · lỗi thời' : ''}` : 'Chưa dịch');
      },
      error: (e: unknown) => this.form.error.set(errorText(e)),
    });
  }

  protected save(): void {
    this.saved.set(false);
    this.form.run(this.api.put(`${this.path()}/${this.lang()}`, translationBody(!!this.kind().menu, this.model, this.approve)), () => {
      this.saved.set(true);
      this.loadProgress();
    });
  }
}
