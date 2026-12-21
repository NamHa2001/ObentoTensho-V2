// Bản chép từng bước của SushiCatch.cs (docs/srs/21 BR-GAM-04a): máy chủ phát lại seed + chuỗi thao tác và so điểm.
// Chỉ dùng số nguyên 32 bit (Math.imul, >>> 0). Đổi luật ở đây là đổi cả SushiCatch.cs; sushi-catch.spec.ts giữ cùng bộ số với SushiCatchTests
export const LANES = 5;
export const TICKS_PER_SECOND = 20;
export const TICK_MS = 1000 / TICKS_PER_SECOND;
export const MAX_TICKS = 60 * TICKS_PER_SECOND;
export const START_LANE = 2;
export const LIVES = 3;
export const MIN_MOVE_GAP = 2;

const SUSHI_POINTS = 10;
const GOLDEN_POINTS = 30;
const MAX_COMBO_BONUS = 20;
const FIRST_SPAWN = 10;

export type SushiKind = 'sushi' | 'golden' | 'wasabi';

export interface Falling {
  id: number;
  spawned: number;
  lands: number;
  lane: number;
  kind: SushiKind;
}

export function mulberry32(seed: number): () => number {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return (t ^ (t >>> 14)) >>> 0;
  };
}

export const spawnInterval = (tick: number) => Math.max(8, 20 - Math.floor(tick / 100));
export const fallTicks = (tick: number) => Math.max(24, 40 - Math.floor(tick / 75));

// Một ván: gọi step() mỗi nhịp; move() ghi thao tác cho nhịp kế tiếp, giữ khoảng cách tối thiểu như máy chủ kiểm
export class SushiCatchRun {
  readonly moves: number[] = [];
  readonly falling: Falling[] = [];
  tick = 0;
  lane = START_LANE;
  lives = LIVES;
  score = 0;
  caught = 0;
  combo = 0;
  private readonly rng: () => number;
  private nextSpawn = FIRST_SPAWN;
  private nextId = 0;
  private pending: number | null = null;

  constructor(seed: number) {
    this.rng = mulberry32(seed);
  }

  get over(): boolean {
    return this.lives === 0 || this.tick >= MAX_TICKS;
  }

  // Làn khay sẽ đứng ở nhịp kế tiếp (tính cả thao tác đang chờ)
  get target(): number {
    return this.pending ?? this.lane;
  }

  move(lane: number): void {
    if (!this.over && lane >= 0 && lane < LANES) {
      this.pending = lane;
    }
  }

  step(): void {
    if (this.over) {
      return;
    }

    const last = this.moves.length > 0 ? this.moves[this.moves.length - 2] : -MIN_MOVE_GAP;
    if (this.pending !== null && this.tick - last >= MIN_MOVE_GAP) {
      if (this.pending !== this.lane) {
        this.moves.push(this.tick, this.pending);
        this.lane = this.pending;
      }

      this.pending = null;
    }

    this.simulate();
  }

  // Phát lại chuỗi thao tác đã ghi sẵn (dùng cho test so khớp với máy chủ)
  applyRecorded(lane: number): void {
    this.lane = lane;
  }

  simulate(): void {
    const tick = this.tick;
    if (tick === this.nextSpawn) {
      const roll = this.rng();
      const kindRoll = (roll >>> 8) % 100;
      const kind: SushiKind = kindRoll < 8 ? 'golden' : kindRoll < 24 ? 'wasabi' : 'sushi';
      this.falling.push({ id: this.nextId++, spawned: tick, lands: tick + fallTicks(tick), lane: roll % LANES, kind });
      this.nextSpawn = tick + spawnInterval(tick);
    }

    this.land(tick);
    this.tick = tick + 1;
  }

  private land(tick: number): void {
    for (let i = 0; i < this.falling.length; ) {
      const item = this.falling[i];
      if (item.lands !== tick) {
        i++;
        continue;
      }

      this.falling.splice(i, 1);
      const hit = item.lane === this.lane;
      if (item.kind === 'wasabi') {
        if (hit) {
          this.lives--;
          this.combo = 0;
        }
      } else if (hit) {
        this.score += (item.kind === 'golden' ? GOLDEN_POINTS : SUSHI_POINTS) + Math.min(this.combo * 2, MAX_COMBO_BONUS);
        this.combo++;
        this.caught++;
      } else {
        this.combo = 0;
      }
    }
  }
}

export function replay(seed: number, moves: readonly number[]): { score: number; ticks: number; caught: number; lives: number } {
  const run = new SushiCatchRun(seed);
  let next = 0;
  while (!run.over) {
    if (next < moves.length && moves[next] === run.tick) {
      run.applyRecorded(moves[next + 1]);
      next += 2;
    }

    run.simulate();
  }

  return { score: run.score, ticks: run.tick, caught: run.caught, lives: run.lives };
}
