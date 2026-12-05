using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ObentoTensho.Core.Auth.Domain;
using ObentoTensho.Core.Chat.Domain;

namespace ObentoTensho.Infrastructure.Persistence.Configurations;

// docs/srs/24 §16.3: bảng riêng cho chatbot, không tham chiếu tới bảng nghiệp vụ cũ ngoài tài khoản khách và nhân viên
internal sealed class ChatConversationConfiguration : IEntityTypeConfiguration<ChatConversation>
{
    public void Configure(EntityTypeBuilder<ChatConversation> builder)
    {
        builder.ToTable("ChatConversations");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.TokenHash).HasColumnType("char(64)").IsRequired();
        builder.Property(c => c.Status).HasConversion<byte>().HasColumnType("tinyint");
        builder.Property(c => c.CallbackName).HasColumnType("nvarchar(100)");
        builder.Property(c => c.CallbackPhone).HasColumnType("varchar(20)");
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.CustomerId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Staff>().WithMany().HasForeignKey(c => c.CallbackDoneBy).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(c => new { c.Status, c.LastMessageAtUtc });
        builder.HasIndex(c => c.LastMessageAtUtc);
        builder.HasIndex(c => c.CustomerId).HasFilter("[CustomerId] IS NOT NULL");
    }
}
