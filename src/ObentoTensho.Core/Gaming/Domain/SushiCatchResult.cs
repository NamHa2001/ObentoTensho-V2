namespace ObentoTensho.Core.Gaming.Domain;

// Ticks: số nhịp đã chơi (hết giờ = MaxTicks, hết mạng thì ít hơn)
public sealed record SushiCatchResult(int Score, int Ticks, int Caught, int LivesLeft);
