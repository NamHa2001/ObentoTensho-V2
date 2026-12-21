import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Schemas } from '@ot/api';
import { LucideAngularModule, Ticket, Trophy } from 'lucide-angular';
import { Observable, retry, timer } from 'rxjs';

import { Api } from '../../core/api';
import { Auth } from '../../core/auth';
import { errorCode, errorText, Submit } from '../../shared/form';
import { imageUrl, VnDatePipe } from '../../shared/format';
import { SushiCatchRun } from './sushi-catch';
import { SushiStage } from './stage';

const GAME = 'sushi-catch';
const BOARD_STEP = 20;
type Tab = 'play' | 'board' | 'tickets' | 'rules';
type Mode = 'ranked' | 'practice';

// docs/srs/21 §11: chơi, bảng xếp hạng, vé và thể lệ chia tab. Khách chưa đăng nhập chơi thử và xem bảng xếp hạng
@Component({
  selector: 'ot-game',
  imports: [FormsModule, RouterLink, LucideAngularModule, VnDatePipe, SushiStage],
  template: `
    <div class="ot-page ot-page-wide">
      <h1 i18n>Hứng sushi</h1>
      @if (settings() === null) {
        <p class="mt-3 text-muted" i18n>Đang tải…</p>
      } @else if (!enabled()) {
        <div class="ot-panel mt-4 text-center"><p class="font-medium" i18n>Mini game đang tạm đóng</p><p class="mt-1 text-sm text-muted" i18n>Quán sẽ mở lại sớm, bạn quay lại sau nhé.</p></div>
      } @else {
        <div class="ot-scroll-row mt-3" role="tablist" style="margin-inline: 0; padding-inline: 0">
          @for (t of tabs; track t.key) {
            <button type="button" role="tab" class="ot-chip" [class.ot-chip-active]="tab() === t.key" [attr.aria-selected]="tab() === t.key" [disabled]="playing() !== null" (click)="openTab(t.key)">{{ t.label }}</button>
          }
        </div>

        @switch (tab()) {
          @case ('play') {
            <section class="ot-panel mt-2">
              @if (playing(); as p) {
                <ot-sushi-stage [seed]="p.seed" (finished)="finish($event)" />
              } @else {
                @if (result(); as r) {
                  <div class="mb-4 rounded-lg bg-surface-2 px-5 py-4 text-center">
                    <p class="font-heading text-3xl tabular-nums text-primary" i18n>{{ r.score }} điểm</p>
                    <p class="mt-1 text-sm">{{ r.message }}</p>
                  </div>
                }
                @if (form.error(); as e) { <p class="ot-error mb-3">{{ e }}</p> }

                @if (!auth.profile()) {
                  <p i18n>Đăng nhập để dùng vé chơi tính điểm và lên bảng xếp hạng. Chưa đăng nhập vẫn chơi thử được.</p>
                  <div class="mt-4 flex flex-wrap gap-3">
                    <a class="ot-btn ot-btn-primary" routerLink="/dang-nhap" [queryParams]="{ next: '/choi-game' }" i18n>Đăng nhập</a>
                    <button type="button" class="ot-btn ot-btn-outline" (click)="practice()" i18n>Chơi thử</button>
                  </div>
                } @else if (!auth.profile()!.isEmailVerified) {
                  <p i18n>Xác thực email để nhận vé và chơi tính điểm.</p>
                  <div class="mt-4 flex flex-wrap gap-3">
                    <a class="ot-btn ot-btn-primary" routerLink="/xac-minh-email" i18n>Xác thực email</a>
                    <button type="button" class="ot-btn ot-btn-outline" (click)="practice()" i18n>Chơi thử</button>
                  </div>
                } @else {
                  @if (summary(); as s) {
                    <div class="flex flex-wrap items-center gap-4">
                      <span class="flex items-center gap-2"><lucide-icon class="text-primary" [img]="icons.ticket" [size]="22" /><span class="font-heading text-2xl tabular-nums">{{ s.balance }}</span><span class="text-muted" i18n>vé</span></span>
                      @if (!s.dailyClaimed) { <button type="button" class="ot-btn ot-btn-outline min-h-10" [disabled]="form.busy()" (click)="claimDaily()" i18n>Nhận vé hôm nay</button> }
                    </div>
                    @if (s.expiringTickets > 0) { <p class="mt-1 text-sm text-muted" i18n>{{ s.expiringTickets }} vé hết hạn ngày {{ s.nextExpiryAtUtc | vnDate }}.</p> }
                  }

                  @if (nickname(); as n) {
                    @if (n.nickname && !renaming()) {
                      <p class="mt-3 text-sm text-muted"><ng-container i18n>Tên trên bảng xếp hạng: <b class="text-ink">{{ n.nickname }}</b></ng-container>
                        @if (!n.nextChangeAtUtc) { · <button type="button" class="underline" (click)="renaming.set(true)" i18n>Đổi</button> }
                      </p>
                    } @else {
                      <form class="mt-4" (ngSubmit)="saveNickname()">
                        <label class="block font-medium" for="nick" i18n>Biệt danh trên bảng xếp hạng</label>
                        <p class="text-sm text-muted" i18n>3–20 ký tự, không dùng tên thật hay số điện thoại. Đổi được 30 ngày một lần.</p>
                        <div class="mt-2 flex flex-wrap gap-2">
                          <input id="nick" name="nick" class="ot-input min-w-0 flex-1" [(ngModel)]="nickInput" minlength="3" maxlength="20" required autocomplete="off" />
                          <button type="submit" class="ot-btn ot-btn-primary" [disabled]="form.busy()" i18n>Lưu</button>
                        </div>
                      </form>
                    }
                  }

                  <div class="mt-5 flex flex-wrap gap-3">
                    <button type="button" class="ot-btn ot-btn-primary" [disabled]="form.busy() || !canPlay()" (click)="play()" i18n>Chơi (dùng 1 vé)</button>
                    <button type="button" class="ot-btn ot-btn-outline" (click)="practice()" i18n>Chơi thử</button>
                  </div>
                  @if (summary()?.balance === 0) { <p class="mt-2 text-sm text-muted" i18n>Hết vé. Nhận thêm vé mỗi ngày, khi đơn mang về hoàn thành hoặc khi đến quán theo đặt bàn.</p> }
                }
              }
            </section>
          }

          @case ('board') {
            <section class="ot-panel mt-2">
              <div class="flex flex-wrap items-center justify-between gap-3">
                <div class="ot-scroll-row" style="margin-inline: 0; padding-inline: 0">
                  <button type="button" class="ot-chip" [class.ot-chip-active]="season() === 'current'" (click)="loadBoard('current')" i18n>Mùa này</button>
                  <button type="button" class="ot-chip" [class.ot-chip-active]="season() === 'previous'" (click)="loadBoard('previous')" i18n>Mùa trước</button>
                </div>
                @if (board(); as b) { <span class="text-sm text-muted">{{ b.startsAtUtc | vnDate }} – {{ lastDay(b.endsAtUtc) | vnDate }} · <ng-container i18n>{{ b.players }} người chơi</ng-container></span> }
              </div>
              @if (board()?.me; as me) {
                <p class="mt-3 rounded-lg bg-surface-2 px-4 py-3" i18n>Bạn đang hạng <b>{{ me.rank }}</b> với <b>{{ me.score }}</b> điểm</p>
              }
              @if (boardError(); as e) { <p class="ot-error mt-3">{{ e }}</p> }
              <ol class="mt-2">
                @for (e of shownTop(); track e.rank) {
                  <li class="flex items-center gap-3 border-b border-line py-3 last:border-b-0" [class.font-medium]="e.isMe">
                    <span class="w-8 shrink-0 text-center tabular-nums" [class.text-primary]="e.rank <= 3">@if (e.rank <= 3) { <lucide-icon class="inline" [img]="icons.trophy" [size]="18" /> } @else { {{ e.rank }} }</span>
                    @if (avatar(e); as url) { <img class="size-9 shrink-0 rounded-full object-cover" [src]="url" alt="" loading="lazy" /> } @else { <span class="size-9 shrink-0 rounded-full bg-surface-2"></span> }
                    <span class="min-w-0 flex-1 truncate">{{ e.nickname || anonymous }}</span>
                    <b class="tabular-nums">{{ e.score }}</b>
                  </li>
                } @empty {
                  <li class="py-3 text-muted" i18n>Chưa có ai ghi điểm trong mùa này.</li>
                }
              </ol>
              @if (shownTop().length < (board()?.top?.length ?? 0)) { <button type="button" class="ot-btn ot-btn-outline mt-3 w-full" (click)="boardShown.set(boardShown() + step)" i18n>Xem thêm</button> }
            </section>
          }

          @case ('tickets') {
            <section class="ot-panel mt-2">
              @if (!auth.profile()) {
                <p class="text-muted" i18n>Đăng nhập để xem vé chơi của bạn.</p>
              } @else {
                <ul>
                  @for (h of history(); track h.id) {
                    <li class="flex justify-between gap-3 border-b border-line py-3 last:border-b-0"><span>{{ ticketTypes[h.type] || h.type }}<small class="block text-muted">{{ h.createdAtUtc | vnDate: true }}</small></span><b class="shrink-0 tabular-nums" [class.text-success]="h.delta > 0">{{ h.delta > 0 ? '+' : '' }}{{ h.delta }}</b></li>
                  } @empty {
                    <li class="text-muted" i18n>Chưa có giao dịch vé.</li>
                  }
                </ul>
                @if (history().length < historyTotal()) { <button type="button" class="ot-btn ot-btn-outline mt-3 w-full" (click)="moreHistory()" i18n>Xem thêm</button> }
              }
            </section>
          }

          @case ('rules') {
            <section class="ot-panel ot-prose mt-2">
              <ul>
                <li i18n>Mỗi ván dài tối đa 60 giây. Bát đứng ở đáy, chạm vào làn để đưa bát sang.</li>
                <li i18n>Sushi được 10 điểm, sushi vàng 30 điểm. Hứng liên tiếp được cộng thêm tới 20 điểm mỗi món; để rơi một món là mất chuỗi.</li>
                <li i18n>Hứng phải wasabi mất 1 mạng. Hết 3 mạng là hết ván.</li>
                <li i18n>Mỗi ván tính điểm dùng 1 vé. Rời trang giữa ván thì mất lượt và không hoàn vé.</li>
                <li i18n>Mỗi ngày có giới hạn số ván tính điểm; hai ván cách nhau vài giây. Chơi thử không cần vé, không lên bảng xếp hạng.</li>
                <li i18n>Bảng xếp hạng lấy điểm cao nhất của mỗi người trong mùa; bằng điểm thì ai đạt trước xếp trên. Mùa tính {{ periodText() }}.</li>
                <li i18n>Máy chủ chấm lại từng ván. Ván có dấu hiệu bất thường không được tính.</li>
              </ul>
            </section>
          }
        }
      }
    </div>
  `,
})
export class Game {
  private readonly api = inject(Api);
  protected readonly auth = inject(Auth);
  protected readonly form = new Submit();
  protected readonly icons = { ticket: Ticket, trophy: Trophy };
  protected readonly step = BOARD_STEP;
  protected readonly anonymous = $localize`Người chơi`;
  protected readonly tabs: { key: Tab; label: string }[] = [
    { key: 'play', label: $localize`Chơi` },
    { key: 'board', label: $localize`Bảng xếp hạng` },
    { key: 'tickets', label: $localize`Vé của tôi` },
    { key: 'rules', label: $localize`Thể lệ` },
  ];
  protected readonly ticketTypes: Record<string, string> = {
    daily_login: $localize`Nhận vé hằng ngày`,
    order: $localize`Vé từ đơn hàng`,
    check_in: $localize`Vé khi đến quán`,
    referral: $localize`Vé mời bạn`,
    share: $localize`Vé chia sẻ`,
    admin: $localize`Quán tặng vé`,
    spend: $localize`Chơi một ván`,
    expired: $localize`Vé hết hạn`,
    revoke: $localize`Thu hồi vé`,
    refund: $localize`Hoàn vé`,
  };

  protected readonly settings = toSignal(this.api.getOr<Record<string, string> | null>('public/settings', {}), { initialValue: null });
  protected readonly enabled = computed(() => this.settings()?.['game.enabled'] === 'true');
  protected readonly periodText = computed(() => (this.settings()?.['game.leaderboardPeriod'] === 'month' ? $localize`theo tháng` : $localize`theo tuần, từ thứ Hai`));
  protected readonly tab = signal<Tab>('play');
  protected readonly summary = signal<Schemas['TicketSummaryDto'] | null>(null);
  protected readonly nickname = signal<Schemas['NicknameDto'] | null>(null);
  protected readonly renaming = signal(false);
  protected nickInput = '';
  protected readonly playing = signal<{ seed: number; mode: Mode; session?: Schemas['GameSessionDto'] } | null>(null);
  protected readonly result = signal<{ score: number; message: string } | null>(null);
  protected readonly season = signal<'current' | 'previous'>('current');
  protected readonly board = signal<Schemas['LeaderboardDto'] | null>(null);
  protected readonly boardError = signal<string | null>(null);
  protected readonly boardShown = signal(BOARD_STEP);
  protected readonly shownTop = computed(() => this.board()?.top.slice(0, this.boardShown()) ?? []);
  protected readonly history = signal<Schemas['TicketEntryDto'][]>([]);
  protected readonly historyTotal = signal(0);
  private historyPage = 0;
  protected readonly canPlay = computed(() => (this.summary()?.balance ?? 0) > 0 && !!this.nickname()?.nickname);

  constructor() {
    // Hồ sơ có thể tải xong sau khi mở trang
    effect(() => {
      if (this.auth.profile()?.isEmailVerified) {
        untracked(() => this.loadAccount());
      }
    });
  }

  protected openTab(tab: Tab): void {
    this.tab.set(tab);
    if (tab === 'board' && !this.board()) {
      this.loadBoard('current');
    } else if (tab === 'tickets' && this.auth.profile() && this.historyPage === 0) {
      this.moreHistory();
    }
  }

  protected loadBoard(season: 'current' | 'previous'): void {
    this.season.set(season);
    this.boardError.set(null);
    this.boardShown.set(BOARD_STEP);
    this.api.get<Schemas['LeaderboardDto']>(`games/${GAME}/leaderboard`, { season, top: 100 }).subscribe({
      next: (b) => this.board.set(b),
      error: (e: unknown) => {
        this.board.set(null);
        this.boardError.set(errorText(e));
      },
    });
  }

  protected moreHistory(): void {
    this.historyPage += 1;
    this.api.getPage<Schemas['TicketEntryDto']>('account/tickets/history', { page: this.historyPage, pageSize: 20 }).subscribe({
      next: (r) => {
        this.history.update((h) => [...h, ...r.data]);
        this.historyTotal.set(r.meta.total);
      },
      error: () => (this.historyPage -= 1),
    });
  }

  protected claimDaily(): void {
    this.form.run(this.api.post<Schemas['DailyTicketDto']>('account/tickets/daily'), () => this.loadAccount());
  }

  protected saveNickname(): void {
    this.form.labels = { nickname: $localize`Biệt danh` };
    this.form.run(this.api.put<Schemas['NicknameDto']>('account/nickname', { nickname: this.nickInput.trim() }), (n) => {
      this.nickname.set(n);
      this.renaming.set(false);
    });
  }

  protected practice(): void {
    this.result.set(null);
    this.form.error.set(null);
    this.playing.set({ seed: crypto.getRandomValues(new Uint32Array(1))[0], mode: 'practice' });
  }

  protected play(): void {
    this.result.set(null);
    this.form.run(this.api.post<Schemas['GameSessionDto']>(`games/${GAME}/sessions`), (session) => {
      this.summary.update((s) => (s ? { ...s, balance: session.ticketsLeft } : s));
      this.playing.set({ seed: session.seed, mode: 'ranked', session });
    }, (e) => {
      // Lượt cũ còn mở (vừa tải lại trang giữa ván): báo rõ phải chờ lượt cũ hết hạn
      if (errorCode(e) === 'GAME_SESSION_OPEN') {
        this.form.error.set($localize`Bạn còn một ván chưa nộp điểm. Chờ khoảng 2 phút để ván đó hết hạn rồi chơi lại.`);
        return true;
      }

      return false;
    });
  }

  protected finish(run: SushiCatchRun): void {
    const current = this.playing();
    this.playing.set(null);
    if (current?.mode !== 'ranked' || !current.session) {
      this.result.set({ score: run.score, message: $localize`Ván chơi thử, không tính điểm.` });
      return;
    }

    // Mất mạng lúc nộp: gửi lại cùng khóa, máy chủ trả đúng kết quả lần trước
    const key = crypto.randomUUID();
    const submit: Observable<Schemas['GameResultDto']> = this.api
      .post<Schemas['GameResultDto']>(`games/sessions/${current.session.sessionId}/submit`, { score: run.score, moves: run.moves }, { 'Idempotency-Key': key })
      .pipe(retry({ count: 3, delay: (e: HttpErrorResponse, n) => {
        if (e.status === 0 || e.status >= 500) {
          return timer(1000 * n);
        }

        throw e;
      } }));
    this.form.run(submit, (r) => {
      this.result.set({ score: run.score, message: this.statusText(r.status) });
      this.board.set(null);
      this.loadAccount();
    }, () => {
      this.result.set({ score: run.score, message: $localize`Chưa nộp được điểm của ván này.` });
      return false;
    });
  }

  private statusText(status: Schemas['GameResultDto']['status']): string {
    switch (status) {
      case 'accepted':
        return $localize`Đã ghi điểm. Xem hạng của bạn ở tab Bảng xếp hạng.`;
      case 'flagged':
        return $localize`Ván này cần quán kiểm tra lại trước khi tính điểm.`;
      default:
        return $localize`Ván này không được tính điểm.`;
    }
  }

  private loadAccount(): void {
    this.api.getOr<Schemas['TicketSummaryDto'] | null>('account/tickets', null).subscribe((s) => this.summary.set(s));
    this.api.getOr<Schemas['NicknameDto'] | null>('account/nickname', null).subscribe((n) => {
      this.nickname.set(n);
      this.nickInput = n?.nickname ?? '';
    });
  }

  protected avatar(entry: Schemas['LeaderboardEntryDto']): string | null {
    return imageUrl(entry.avatar);
  }

  // Ngày kết thúc của mùa là mốc mở mùa sau; hiển thị ngày cuối cùng còn tính
  protected lastDay(endsAtUtc: string): string {
    return new Date(new Date(endsAtUtc).getTime() - 1).toISOString();
  }
}
