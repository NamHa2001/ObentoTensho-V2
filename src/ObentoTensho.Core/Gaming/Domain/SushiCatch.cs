namespace ObentoTensho.Core.Gaming.Domain;

// docs/srs/21 BR-GAM-04 (a): game "Hứng sushi" chạy tất định theo seed để máy chủ phát lại và chấm điểm.
// 5 làn, 20 nhịp/giây, tối đa 60 giây. Món rơi theo lịch sinh từ seed; khay ở đáy, khách bấm làn để chuyển khay.
// Chỉ dùng số nguyên 32 bit: bản TypeScript ở giao diện khách phải chép đúng từng bước (Math.imul, >>> 0)
// và cho ra cùng điểm với cùng seed + chuỗi thao tác. Đổi luật ở đây là đổi cả hai bên cùng lúc.
public static class SushiCatch
{
    public const string Key = "sushi-catch";
    public const int Lanes = 5;
    public const int TicksPerSecond = 20;
    public const int MaxTicks = 60 * TicksPerSecond;
    public const int StartLane = 2;
    public const int Lives = 3;

    // Hai lần chuyển khay cách nhau ít nhất 2 nhịp (100 ms); client không gửi được nhanh hơn
    public const int MinMoveGap = 2;
    public const int MaxMoves = MaxTicks / MinMoveGap;

    public const int SushiPoints = 10;
    public const int GoldenPoints = 30;
    public const int MaxComboBonus = 20;

    // moves: cặp phẳng [nhịp, làn, nhịp, làn, …]; khay chuyển sang làn đó từ đầu nhịp đó.
    // Trả null nếu chuỗi thao tác sai luật (client chuẩn không tạo ra được)
    public static SushiCatchResult? Replay(uint seed, IReadOnlyList<int> moves)
    {
        ArgumentNullException.ThrowIfNull(moves);
        if (!ValidMoves(moves))
        {
            return null;
        }

        var rng = new Mulberry32(seed);
        var run = new Run();
        var nextMove = 0;
        var nextSpawn = 10;

        for (var tick = 0; tick < MaxTicks; tick++)
        {
            if (nextMove < moves.Count && moves[nextMove] == tick)
            {
                run.Lane = moves[nextMove + 1];
                nextMove += 2;
            }

            if (tick == nextSpawn)
            {
                var roll = rng.Next();
                var kindRoll = (int)((roll >> 8) % 100);
                var kind = kindRoll < 8 ? SushiKind.Golden : kindRoll < 24 ? SushiKind.Wasabi : SushiKind.Sushi;
                run.Falling.Add((tick + FallTicks(tick), (int)(roll % Lanes), kind));
                nextSpawn = tick + SpawnInterval(tick);
            }

            run.Land(tick);
            if (run.Lives == 0)
            {
                // Thao tác sau lúc hết mạng là sai luật: client chuẩn đã dừng ghi
                return nextMove < moves.Count ? null : new SushiCatchResult(run.Score, tick + 1, run.Caught, run.Lives);
            }
        }

        return new SushiCatchResult(run.Score, MaxTicks, run.Caught, run.Lives);
    }

    // Món sinh dày dần: 20 nhịp một món lúc đầu, xuống 8 nhịp ở cuối ván
    public static int SpawnInterval(int tick) => Math.Max(8, 20 - (tick / 100));

    // Món rơi nhanh dần: 40 nhịp (2 giây) lúc đầu, xuống 24 nhịp
    public static int FallTicks(int tick) => Math.Max(24, 40 - (tick / 75));

    private static bool ValidMoves(IReadOnlyList<int> moves)
    {
        if (moves.Count % 2 != 0 || moves.Count > MaxMoves * 2)
        {
            return false;
        }

        var last = -MinMoveGap;
        for (var i = 0; i < moves.Count; i += 2)
        {
            var (tick, lane) = (moves[i], moves[i + 1]);
            if (tick < 0 || tick >= MaxTicks || tick - last < MinMoveGap || lane < 0 || lane >= Lanes)
            {
                return false;
            }

            last = tick;
        }

        return true;
    }

    private sealed class Run
    {
        public List<(int Lands, int Lane, SushiKind Kind)> Falling { get; } = [];

        public int Lane { get; set; } = StartLane;

        public int Lives { get; private set; } = SushiCatch.Lives;

        public int Score { get; private set; }

        public int Caught { get; private set; }

        private int _combo;

        // Món chạm đáy đúng nhịp này, theo thứ tự sinh ra
        public void Land(int tick)
        {
            for (var i = 0; i < Falling.Count;)
            {
                var item = Falling[i];
                if (item.Lands != tick)
                {
                    i++;
                    continue;
                }

                Falling.RemoveAt(i);
                var hit = item.Lane == Lane;
                if (item.Kind == SushiKind.Wasabi)
                {
                    if (hit)
                    {
                        Lives--;
                        _combo = 0;
                    }
                }
                else if (hit)
                {
                    Score += (item.Kind == SushiKind.Golden ? GoldenPoints : SushiPoints) + Math.Min(_combo * 2, MaxComboBonus);
                    _combo++;
                    Caught++;
                }
                else
                {
                    _combo = 0;
                }
            }
        }
    }

    private enum SushiKind
    {
        Sushi,
        Golden,
        Wasabi
    }
}
