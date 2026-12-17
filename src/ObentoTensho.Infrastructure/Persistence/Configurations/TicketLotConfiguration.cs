using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ObentoTensho.Core.Auth.Domain;
using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.Infrastructure.Persistence.Configurations;

internal sealed class TicketLotConfiguration : IEntityTypeConfiguration<TicketLot>
{
    public void Configure(EntityTypeBuilder<TicketLot> builder)
    {
        builder.ToTable("TicketLots", table => table.HasCheckConstraint("CK_TicketLots_RemainingCount", "[RemainingCount] >= 0"));

        builder.HasKey(l => l.LedgerId);
        builder.Property(l => l.LedgerId).ValueGeneratedNever();
        builder.HasOne(l => l.Entry).WithOne().HasForeignKey<TicketLot>(l => l.LedgerId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<User>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.NoAction);

        // FIFO theo hạn, số dư theo khách; việc định kỳ tìm lô hết hạn còn vé
        builder.HasIndex(l => new { l.UserId, l.ExpiresAtUtc }).HasFilter("[RemainingCount] > 0");
        builder.HasIndex(l => l.ExpiresAtUtc).HasFilter("[RemainingCount] > 0");
    }
}
