import { afterNextRender, Component, DestroyRef, effect, ElementRef, inject, input, model, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Schemas } from '@ot/api';
import { LocateFixed, LucideAngularModule, MapPin } from 'lucide-angular';
import { catchError, debounceTime, Observable, of, Subject, switchMap } from 'rxjs';

import { Api } from '../core/api';
import { LatLng, Leaflet, LeafletMap, LeafletMarker, loadLeaflet } from './leaflet';

export type Pin = LatLng;

// Có toạ độ thì ghim luôn; gợi ý Google chỉ có placeId, chọn rồi mới hỏi toạ độ
type Suggestion = Schemas['AddressSuggestionDto'];

interface PhotonFeature {
  properties: Record<string, string | undefined>;
}

// Chưa có toạ độ quán thì mở bản đồ ở trung tâm TP.HCM
const FALLBACK_CENTER: Pin = { lat: 10.7769, lng: 106.7009 };
const PHOTON = 'https://photon.komoot.io';

// Địa chỉ giao hàng như các app giao đồ ăn: gõ thì hiện gợi ý (qua máy chủ của quán: Google Places khi có khóa, chưa có thì
// Photon/OpenStreetMap), chọn gợi ý thì ghim lên bản đồ;
// khách kéo ghim hoặc chạm bản đồ để chỉnh đúng cửa nhà. Phí ship tính theo điểm ghim nên nhà trong hẻm vẫn tính đúng.
@Component({
  selector: 'ot-address-picker',
  imports: [FormsModule, LucideAngularModule],
  template: `
    <label class="relative block">
      <span i18n>Địa chỉ giao hàng</span>
      <input
        class="ot-input"
        name="address"
        autocomplete="street-address"
        maxlength="300"
        placeholder="Số nhà, đường, phường/xã, quận/huyện"
        i18n-placeholder
        role="combobox"
        aria-autocomplete="list"
        aria-controls="ot-address-suggest"
        [attr.aria-expanded]="open() && suggestions().length > 0"
        [attr.aria-activedescendant]="active() >= 0 ? 'ot-address-option-' + active() : null"
        [ngModel]="address()"
        (ngModelChange)="type($event)"
        (focus)="open.set(true)"
        (blur)="open.set(false)"
        (keydown.escape)="open.set(false)"
        (keydown.enter)="enter($event)"
        (keydown.arrowdown)="move($event, 1)"
        (keydown.arrowup)="move($event, -1)"
      />
      @if (open() && suggestions().length > 0) {
        <ul id="ot-address-suggest" class="ot-suggest" role="listbox" aria-label="Địa chỉ gợi ý" i18n-aria-label>
          @for (s of suggestions(); track $index; let i = $index) {
            <li [id]="'ot-address-option-' + i" role="option" [attr.aria-selected]="i === active()" [class.ot-suggest-active]="i === active()">
              <button type="button" (mousedown)="$event.preventDefault()" (click)="choose(s)"><lucide-icon class="shrink-0 text-muted" [img]="icons.pin" [size]="16" /><span>{{ s.label }}</span></button>
            </li>
          }
        </ul>
      }
    </label>
    <div class="ot-map-wrap mt-3">
      <div #map class="ot-map" role="application" aria-label="Bản đồ ghim vị trí nhận hàng" i18n-aria-label></div>
      <span #pinIcon hidden><lucide-icon class="ot-map-pin" [img]="icons.pin" [size]="40" /></span>
      @if (failed()) {
        <p class="ot-map-msg" i18n>Chưa tải được bản đồ. Bạn vẫn có thể nhập địa chỉ bằng chữ.</p>
      } @else {
        <button type="button" class="ot-map-locate" [disabled]="locating()" (click)="locate()"><lucide-icon [img]="icons.locate" [size]="18" /> @if (locating()) { <ng-container i18n>Đang tìm…</ng-container> } @else { <ng-container i18n>Vị trí của tôi</ng-container> }</button>
      }
    </div>
    <p class="mt-2 text-sm text-muted">
      @if (pin()) { <ng-container i18n>Đã ghim vị trí nhận hàng. Chưa đúng cửa nhà thì kéo ghim hoặc chạm vào bản đồ.</ng-container> } @else { <ng-container i18n>Chọn một địa chỉ gợi ý hoặc chạm vào bản đồ để ghim đúng chỗ nhận hàng.</ng-container> }
    </p>
    @if (notFound()) {
      <p class="ot-error mt-1 text-sm" i18n>Không tìm thấy địa chỉ này trên bản đồ. Bạn ghi thêm phường/xã, quận/huyện, hoặc chạm vào bản đồ để ghim đúng chỗ.</p>
    }
    @if (locateError(); as e) {
      <p class="ot-error mt-1 text-sm">{{ e }}</p>
    }
  `,
})
export class AddressPicker {
  readonly address = model('');
  readonly pin = model<Pin | null>(null);
  readonly center = input<Pin | null>(null);

  protected readonly icons = { pin: MapPin, locate: LocateFixed };
  protected readonly suggestions = signal<Suggestion[]>([]);
  protected readonly open = signal(false);
  // Gợi ý đang chọn bằng phím mũi tên; -1: chưa chọn, Enter lấy gợi ý đầu tiên
  protected readonly active = signal(-1);
  protected readonly notFound = signal(false);
  protected readonly failed = signal(false);
  protected readonly locating = signal(false);
  protected readonly locateError = signal<string | null>(null);
  private readonly host = viewChild.required<ElementRef<HTMLElement>>('map');
  // Ghim trên bản đồ là icon MapPin của lucide, nhân bản từ phần tử ẩn trong template
  private readonly pinIcon = viewChild.required<ElementRef<HTMLElement>>('pinIcon');
  private readonly typed = new Subject<string>();
  private readonly api = inject(Api);
  // Một phiên gõ tới lúc chọn gợi ý: Google tính cả phiên là một lượt
  private session = crypto.randomUUID();
  private leaflet: Leaflet | null = null;
  private view: LeafletMap | null = null;
  private marker: LeafletMarker | null = null;
  private resize: ResizeObserver | null = null;

  constructor() {
    const destroyRef = inject(DestroyRef);
    this.typed
      .pipe(
        debounceTime(400),
        switchMap((q) => (q.trim().length < 3 ? of([]) : this.search(q.trim()))),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe((list) => {
        this.suggestions.set(list);
        this.active.set(-1);
      });

    afterNextRender(() => {
      loadLeaflet()
        .then((leaflet) => this.draw(leaflet))
        .catch(() => this.failed.set(true));
    });
    destroyRef.onDestroy(() => {
      this.resize?.disconnect();
      this.view?.remove();
    });

    // Toạ độ quán tải xong sau khi bản đồ đã mở thì dời về quán (khi khách chưa ghim)
    effect(() => {
      const center = this.center();
      if (center && !untracked(this.pin)) {
        this.view?.setView([center.lat, center.lng], 15);
      }
    });
  }

  protected type(value: string): void {
    this.address.set(value);
    this.notFound.set(false);
    this.open.set(true);
    this.typed.next(value);
  }

  // Enter: chọn gợi ý đang sáng (mặc định gợi ý đầu) rồi ghim lên bản đồ. Chặn Enter gửi form đặt món;
  // gợi ý chưa kịp hiện (vừa gõ xong) thì tìm ngay. Đang gõ tiếng Việt (bộ gõ chưa chốt chữ) thì bỏ qua
  protected enter(event: Event): void {
    if ((event as KeyboardEvent).isComposing) {
      return;
    }

    event.preventDefault();
    const list = this.suggestions();
    if (this.open() && list.length > 0) {
      this.choose(list[Math.max(this.active(), 0)]);
      return;
    }

    const q = this.address().trim();
    if (q.length >= 3) {
      this.search(q).subscribe((found) => (found.length > 0 ? this.choose(found[0]) : this.notFound.set(true)));
    }
  }

  protected move(event: Event, step: number): void {
    const count = this.suggestions().length;
    if (!this.open() || count === 0) {
      return;
    }

    event.preventDefault();
    this.active.update((i) => (i < 0 ? (step > 0 ? 0 : count - 1) : (i + step + count) % count));
  }

  protected choose(s: Suggestion): void {
    this.address.set(s.label);
    this.open.set(false);
    this.notFound.set(false);
    this.active.set(-1);
    this.suggestions.set([]);
    const session = this.session;
    this.session = crypto.randomUUID();
    if (s.latitude != null && s.longitude != null) {
      this.place({ lat: s.latitude, lng: s.longitude }, 17);
    } else if (s.placeId) {
      this.api.post<Suggestion>('orders/address-place', { placeId: s.placeId, sessionToken: session }).subscribe({
        next: (found) => found.latitude != null && found.longitude != null && this.place({ lat: found.latitude, lng: found.longitude }, 17),
        error: () => this.notFound.set(true),
      });
    }
  }

  protected locate(): void {
    this.locateError.set(null);
    if (!('geolocation' in navigator)) {
      this.locateError.set($localize`Trình duyệt không hỗ trợ lấy vị trí.`);
      return;
    }

    this.locating.set(true);
    navigator.geolocation.getCurrentPosition(
      (p) => {
        this.locating.set(false);
        const pin = { lat: p.coords.latitude, lng: p.coords.longitude };
        this.place(pin, 17);
        if (!this.address().trim()) {
          this.reverse(pin);
        }
      },
      () => {
        this.locating.set(false);
        this.locateError.set($localize`Không lấy được vị trí. Hãy cho phép trình duyệt truy cập vị trí hoặc chạm vào bản đồ để ghim.`);
      },
      { enableHighAccuracy: true, timeout: 10000 },
    );
  }

  private draw(leaflet: Leaflet): void {
    this.leaflet = leaflet;
    const start = this.pin() ?? this.center() ?? FALLBACK_CENTER;
    this.view = leaflet.map(this.host().nativeElement, { zoomControl: true }).setView([start.lat, start.lng], this.pin() ? 17 : 15);
    // Ô nền từ máy chủ OpenStreetMap Pháp (kiểu HOT, nhãn theo tên địa phương): một số nhà mạng trong nước chặn tên miền openstreetmap.org
    leaflet.tileLayer('https://{s}.tile.openstreetmap.fr/hot/{z}/{x}/{y}.png', { subdomains: 'abc', maxZoom: 19, attribution: '&copy; OpenStreetMap, OSM France' }).addTo(this.view);
    this.view.on('click', (e) => this.place({ lat: e.latlng.lat, lng: e.latlng.lng }));
    const pin = this.pin();
    if (pin) {
      this.place(pin);
    }

    // Khung bản đồ vừa hiện ra hoặc đổi cỡ (xoay màn hình, mở phần giao hàng) thì Leaflet đo lại để không bị ô xám
    this.resize = new ResizeObserver(() => this.view?.invalidateSize());
    this.resize.observe(this.host().nativeElement);
  }

  private place(pin: Pin, zoom?: number): void {
    this.pin.set({ lat: round(pin.lat), lng: round(pin.lng) });
    if (!this.view || !this.leaflet) {
      return;
    }

    if (this.marker) {
      this.marker.setLatLng([pin.lat, pin.lng]);
    } else {
      const icon = this.leaflet.divIcon({ className: '', html: this.pinIcon().nativeElement.firstElementChild!.cloneNode(true), iconSize: [40, 40], iconAnchor: [20, 37] });
      this.marker = this.leaflet.marker([pin.lat, pin.lng], { draggable: true, icon, keyboard: false }).addTo(this.view);
      this.marker.on('dragend', () => {
        const at = this.marker!.getLatLng();
        this.pin.set({ lat: round(at.lat), lng: round(at.lng) });
      });
    }

    this.view.setView([pin.lat, pin.lng], zoom ?? Math.max(this.view.getZoom(), 16));
  }

  // Máy chủ lo ưu tiên quanh quán, chỉ trong Việt Nam, giữ số nhà khách gõ; lỗi hoặc quá giới hạn thì như không có gợi ý
  private search(q: string): Observable<Suggestion[]> {
    return this.api.post<Suggestion[]>('orders/address-suggestions', { query: q, sessionToken: this.session }).pipe(catchError(() => of([])));
  }

  private reverse(pin: Pin): void {
    // eslint-disable-next-line no-restricted-globals -- dịch vụ đổi toạ độ ra địa chỉ bên ngoài (Photon)
    fetch(`${PHOTON}/reverse?lang=default&lat=${pin.lat}&lon=${pin.lng}`)
      .then((r) => (r.ok ? r.json() : { features: [] }))
      .then((body: { features?: PhotonFeature[] }) => {
        const first = body.features?.[0];
        if (first && !this.address().trim()) {
          this.address.set(toLabel(first));
        }
      })
      .catch(() => undefined);
  }
}

function round(value: number): number {
  return Math.round(value * 1e6) / 1e6;
}

function toLabel(f: PhotonFeature): string {
  const p = f.properties;
  const street = [p['housenumber'], p['street']].filter(Boolean).join(' ');
  // Tên địa phương tiếng Việt (lang=default); bỏ "khu phố" cho gọn
  const parts = [p['name'] !== p['street'] ? p['name'] : undefined, street, p['district'], p['city'] ?? p['state']];
  return parts.filter((v, i): v is string => !!v && parts.indexOf(v) === i).join(', ');
}
