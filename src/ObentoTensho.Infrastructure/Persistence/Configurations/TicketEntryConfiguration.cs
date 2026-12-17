using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Auth.Domain;
using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.Infrastructure.Persistence.Configurations;

internal sealed class TicketEntryConfiguration : IEntityTypeConfiguration<TicketEntry>
{
    public void Configure(EntityTypeBuilder<TicketEntry> builder)
    {
        var maxType = (byte)Enum.GetValues<TicketTransactionType>().Max();
        builder.ToTable("TicketLedger", table =>
        {
            table.HasCheckConstraint("CK_TicketLedger_Type", $"[Type] BETWEEN 0 AND {maxType}");
            table.HasCheckConstraint("CK_TicketLedger_Delta", "[Delta] <> 0");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Type).HasConversion<byte>().HasColumnType("tinyint");
        builder.Property(e => e.ReferenceId).HasColumnType("varchar(100)");
        builder.Property(e => e.Note).HasColumnType("nvarchar(300)");

        // Sổ cái không bao giờ bị xóa theo người dùng (người dùng chỉ được ẩn danh hóa)
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.NoAction);

        // BR-GAM-01: mỗi sự kiện chỉ ghi một lần
        builder.HasIndex(e => new { e.UserId, e.Type, e.ReferenceId }).IsUnique();
        builder.HasIndex(e => new { e.UserId, e.Id });
    }
}
