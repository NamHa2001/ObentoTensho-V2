import { MAX_TICKS, MIN_MOVE_GAP, mulberry32, replay, SushiCatchRun } from './sushi-catch';

// Cùng bộ số với tests/ObentoTensho.UnitTests/Gaming/SushiCatchTests.cs: lệch một số là máy chủ chấm khác điểm khách thấy
describe('Hứng sushi khớp luật máy chủ', () => {
  it('bộ sinh số ngẫu nhiên ra đúng dãy của máy chủ', () => {
    const next = mulberry32(42);
    expect([next(), next(), next()]).toEqual([2581720956, 1925393290, 3661312704]);
  });

  it('phát lại cho cùng điểm với máy chủ', () => {
    expect(replay(42, [])).toEqual({ score: 120, ticks: MAX_TICKS, caught: 10, lives: 3 });
    expect(replay(42, [5, 0, 40, 4, 80, 1, 120, 3, 200, 2, 300, 0, 500, 4])).toEqual({ score: 186, ticks: MAX_TICKS, caught: 16, lives: 1 });
    expect(replay(4294967295, [0, 1, 2, 3])).toEqual({ score: 186, ticks: 870, caught: 14, lives: 0 });
  });

  it('ván chơi thật ghi thao tác đúng luật và phát lại ra đúng điểm đã thấy', () => {
    const run = new SushiCatchRun(7);
    const press = mulberry32(99);
    while (!run.over) {
      if (press() % 3 === 0) {
        run.move(press() % 5);
      }

      run.step();
    }

    for (let i = 2; i < run.moves.length; i += 2) {
      expect(run.moves[i] - run.moves[i - 2]).toBeGreaterThanOrEqual(MIN_MOVE_GAP);
    }

    expect(run.moves.length).toBeGreaterThan(0);
    expect(replay(7, run.moves)).toEqual({ score: run.score, ticks: run.tick, caught: run.caught, lives: run.lives });
  });
});
