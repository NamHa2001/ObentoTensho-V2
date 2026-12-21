namespace ObentoTensho.Core.Gaming.Domain;

// Bộ sinh số mulberry32 (miền công cộng): cùng seed ra cùng dãy ở C# (uint tràn số) và JavaScript (Math.imul)
public struct Mulberry32(uint seed)
{
    private uint _state = seed;

    public uint Next()
    {
        unchecked
        {
            _state += 0x6D2B79F5;
            var t = _state;
            t = (t ^ (t >> 15)) * (t | 1);
            t ^= t + ((t ^ (t >> 7)) * (t | 61));
            return t ^ (t >> 14);
        }
    }
}
