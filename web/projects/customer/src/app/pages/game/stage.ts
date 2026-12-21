import { Component, DestroyRef, HostListener, inject, input, OnInit, output, signal } from '@angular/core';
import { Fish, Flame, Heart, LucideAngularModule, Soup, Sparkles } from 'lucide-angular';

import { Falling, LANES, LIVES, MAX_TICKS, SushiCatchRun, TICK_MS, TICKS_PER_SECOND } from './sushi-catch';

const COUNTDOWN_MS = 3000;
// Tab bị ẩn rồi mở lại: không chạy bù cả quãng, coi như tạm dừng
const MAX_FRAME_MS = 250;

interface View {
  items: (Falling & { y: number })[];
  lane: number;
  score: number;
  lives: number;
  secondsLeft: number;
  countdown: number;
}

// Màn chơi "Hứng sushi": món rơi theo 5 làn, chạm làn để đưa bát sang. Vẽ bằng icon lucide, nhịp cố định 20 lần/giây như máy chủ
@Component({
  selector: 'ot-sushi-stage',
  host: { class: 'mx-auto block max-w-md' },
  imports: [LucideAngularModule],
  template: `
    @let v = view();
    <div class="mb-2 flex items-center justify-between gap-3">
      <span class="flex gap-1 text-danger" aria-label="{{ v.lives }} mạng" i18n-aria-label>
        @for (l of hearts; track l) { <lucide-icon [img]="icons.heart" [size]="20" [attr.fill]="l < v.lives ? 'currentColor' : 'none'" /> }
      </span>
      <span class="font-heading text-xl tabular-nums" i18n>{{ v.score }} điểm</span>
      <span class="tabular-nums text-muted" i18n>{{ v.secondsLeft }} giây</span>
    </div>
    <div class="relative h-[min(60vh,480px)] touch-manipulation select-none overflow-hidden rounded-lg border border-line bg-surface-2">
      <div class="absolute inset-0 grid grid-cols-5">
        @for (l of lanes; track l) {
          <button type="button" class="h-full border-line not-last:border-r" [class.bg-surface]="l === v.lane" [attr.aria-label]="laneLabel(l)" (pointerdown)="move(l)"></button>
        }
      </div>
      @for (item of v.items; track item.id) {
        <span class="pointer-events-none absolute flex size-10 -translate-x-1/2 items-center justify-center rounded-full bg-surface shadow-sm" [style.left.%]="(item.lane + 0.5) * 20" [style.top]="'calc(' + item.y + ' * (100% - 96px))'">
          <lucide-icon [img]="kindIcon[item.kind]" [size]="22" [class]="kindClass[item.kind]" />
        </span>
      }
      <span class="pointer-events-none absolute bottom-2 flex -translate-x-1/2 text-primary transition-[left] duration-75" [style.left.%]="(v.lane + 0.5) * 20">
        <lucide-icon [img]="icons.bowl" [size]="44" />
      </span>
      @if (v.countdown > 0) {
        <div class="pointer-events-none absolute inset-0 flex items-center justify-center font-heading text-6xl text-primary">{{ v.countdown }}</div>
      }
    </div>
    <p class="mt-2 text-center text-sm text-muted" i18n>Chạm vào làn (hoặc phím ← →) để đưa bát sang. Hứng sushi, né wasabi.</p>
  `,
})
export class SushiStage implements OnInit {
  readonly seed = input.required<number>();
  readonly finished = output<SushiCatchRun>();

  protected readonly lanes = Array.from({ length: LANES }, (_, i) => i);
  protected readonly hearts = Array.from({ length: LIVES }, (_, i) => i);
  protected readonly icons = { heart: Heart, bowl: Soup };
  protected readonly kindIcon = { sushi: Fish, golden: Sparkles, wasabi: Flame };
  protected readonly kindClass = { sushi: 'text-primary', golden: 'text-accent', wasabi: 'text-success' };
  protected readonly view = signal<View>({ items: [], lane: 2, score: 0, lives: LIVES, secondsLeft: MAX_TICKS / TICKS_PER_SECOND, countdown: 3 });

  private run!: SushiCatchRun;
  private frame = 0;
  private started = 0;
  private last = 0;
  private carry = 0;

  constructor() {
    inject(DestroyRef).onDestroy(() => cancelAnimationFrame(this.frame));
  }

  ngOnInit(): void {
    this.run = new SushiCatchRun(this.seed());
    this.frame = requestAnimationFrame((t) => this.loop(t));
  }

  protected laneLabel(lane: number): string {
    return $localize`Làn ${lane + 1}:lane:`;
  }

  protected move(lane: number): void {
    if (this.view().countdown === 0) {
      this.run.move(lane);
    }
  }

  @HostListener('document:keydown', ['$event'])
  protected key(event: KeyboardEvent): void {
    const delta = event.key === 'ArrowLeft' ? -1 : event.key === 'ArrowRight' ? 1 : 0;
    if (delta !== 0 && this.run) {
      event.preventDefault();
      this.move(Math.min(LANES - 1, Math.max(0, this.run.target + delta)));
    }
  }

  private loop(now: number): void {
    this.started ||= now;
    const countdown = Math.ceil((COUNTDOWN_MS - (now - this.started)) / 1000);
    if (countdown > 0) {
      this.last = now;
      this.view.update((v) => ({ ...v, countdown }));
      this.frame = requestAnimationFrame((t) => this.loop(t));
      return;
    }

    this.carry += Math.min(now - this.last, MAX_FRAME_MS);
    this.last = now;
    while (this.carry >= TICK_MS && !this.run.over) {
      this.run.step();
      this.carry -= TICK_MS;
    }

    this.render();
    if (this.run.over) {
      this.finished.emit(this.run);
      return;
    }

    this.frame = requestAnimationFrame((t) => this.loop(t));
  }

  // Vị trí món nội suy giữa hai nhịp cho mượt; luật chỉ tính theo nhịp nguyên
  private render(): void {
    const run = this.run;
    const at = run.tick + this.carry / TICK_MS;
    this.view.set({
      items: run.falling.map((f) => ({ ...f, y: Math.min(1, Math.max(0, (at - f.spawned) / (f.lands - f.spawned))) })),
      lane: run.target,
      score: run.score,
      lives: run.lives,
      secondsLeft: Math.ceil((MAX_TICKS - run.tick) / TICKS_PER_SECOND),
      countdown: 0,
    });
  }
}
