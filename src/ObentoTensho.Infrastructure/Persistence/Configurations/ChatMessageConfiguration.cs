using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ObentoTensho.Core.Auth.Domain;
using ObentoTensho.Core.Chat.Domain;

namespace ObentoTensho.Infrastructure.Persistence.Configurations;

// Xóa cuộc chat (dọn 90 ngày, xóa tài khoản) thì xóa luôn tin
internal sealed class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        builder.ToTable("ChatMessages");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Sender).HasConversion<byte>().HasColumnType("tinyint");
        builder.Property(m => m.Text).HasColumnType("nvarchar(2000)").IsRequired();
        builder.HasOne<ChatConversation>().WithMany().HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Staff>().WithMany().HasForeignKey(m => m.StaffId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(m => new { m.ConversationId, m.Id });
    }
}
