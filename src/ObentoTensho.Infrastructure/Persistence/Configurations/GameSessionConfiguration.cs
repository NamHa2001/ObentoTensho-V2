using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Auth.Domain;
using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.Infrastructure.Persistence.Configurations;

internal sealed class GameSessionConfiguration : IEntityTypeConfiguration<GameSession>
{
    public void Configure(EntityTypeBuilder<GameSession> builder)
    {
        var maxStatus = (byte)Enum.GetValues<GameSessionStatus>().Max();
        builder.ToTable("GameSessions", table =>
        {
            table.HasCheckConstraint("CK_GameSessions_Status", $"[Status] BETWEEN 0 AND {maxStatus}");
            table.HasCheckConstraint("CK_GameSessions_Score", "[Score] IS NULL OR [Score] >= 0");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.GameKey).HasColumnType("varchar(30)");
        builder.Property(s => s.Status).HasConversion<byte>().HasColumnType("tinyint");
        builder.Property(s => s.Reason).HasColumnType("varchar(30)");
        builder.Property(s => s.IdempotencyKey).HasColumnType("varchar(64)");

        // Lượt chơi gắn với sổ cái vé nên không xóa theo người dùng (người dùng chỉ được ẩn danh hóa)
        builder.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.NoAction);

        // BR-GAM-02: tối đa một lượt đang mở mỗi game
        builder.HasIndex(s => new { s.UserId, s.GameKey })
            .IsUnique()
            .HasFilter($"[Status] = {(byte)GameSessionStatus.Started}")
            .HasDatabaseName("IX_GameSessions_Open");
        builder.HasIndex(s => new { s.UserId, s.GameKey, s.StartedAtUtc });
        builder.HasIndex(s => s.ExpiresAtUtc).HasFilter($"[Status] = {(byte)GameSessionStatus.Started}");
    }
}
