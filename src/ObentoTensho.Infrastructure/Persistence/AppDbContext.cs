using Microsoft.EntityFrameworkCore;
using ObentoTensho.Core.Audit.Domain;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Customers.Domain;
using ObentoTensho.Core.Reports.Domain;
using ObentoTensho.Core.Settings.Domain;
using ObentoTensho.Core.Auth.Domain;
using ObentoTensho.Core.Content.Domain;
using ObentoTensho.Core.Localization.Domain;
using ObentoTensho.Core.Gaming.Domain;
using ObentoTensho.Core.Loyalty.Domain;
using ObentoTensho.Core.Media.Domain;
using ObentoTensho.Core.Menu.Domain;
using ObentoTensho.Core.Notifications.Domain;
using ObentoTensho.Core.Invoices.Domain;
using ObentoTensho.Core.Orders.Domain;
using ObentoTensho.Core.Promotions.Domain;
using ObentoTensho.Core.Reservations.Domain;
using ObentoTensho.Core.Tables.Domain;
using ObentoTensho.Core.Verification.Domain;
using ObentoTensho.Core.Vouchers.Domain;
using ObentoTensho.Infrastructure.Messaging;
using ObentoTensho.Infrastructure.Persistence.Conversions;

namespace ObentoTensho.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Staff> StaffMembers => Set<Staff>();

    public DbSet<StaffRecoveryCode> StaffRecoveryCodes => Set<StaffRecoveryCode>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<Jobs.JobRun> JobRuns => Set<Jobs.JobRun>();

    public DbSet<EmailLog> EmailLogs => Set<EmailLog>();

    public DbSet<TableArea> TableAreas => Set<TableArea>();

    public DbSet<DiningTable> Tables => Set<DiningTable>();

    public DbSet<OpeningHour> OpeningHours => Set<OpeningHour>();

    public DbSet<SpecialHour> SpecialHours => Set<SpecialHour>();

    public DbSet<ServiceSlot> ServiceSlots => Set<ServiceSlot>();

    public DbSet<BlockedDate> BlockedDates => Set<BlockedDate>();

    public DbSet<Reservation> Reservations => Set<Reservation>();

    public DbSet<ReservationStatusHistory> ReservationStatusHistory => Set<ReservationStatusHistory>();

    public DbSet<SlotDayCapacity> SlotDayCapacity => Set<SlotDayCapacity>();

    public DbSet<DailyCounter> DailyCounters => Set<DailyCounter>();

    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();

    public DbSet<MenuCategory> MenuCategories => Set<MenuCategory>();

    public DbSet<MenuItem> MenuItems => Set<MenuItem>();

    public DbSet<OptionGroup> OptionGroups => Set<OptionGroup>();

    public DbSet<MenuOption> Options => Set<MenuOption>();

    public DbSet<MenuItemOptionGroup> MenuItemOptionGroups => Set<MenuItemOptionGroup>();

    public DbSet<MenuItemImage> MenuItemImages => Set<MenuItemImage>();

    public DbSet<MenuItemTranslation> MenuItemTranslations => Set<MenuItemTranslation>();

    public DbSet<MenuCategoryTranslation> MenuCategoryTranslations => Set<MenuCategoryTranslation>();

    public DbSet<OptionGroupTranslation> OptionGroupTranslations => Set<OptionGroupTranslation>();

    public DbSet<OptionTranslation> OptionTranslations => Set<OptionTranslation>();

    public DbSet<PromotionTranslation> PromotionTranslations => Set<PromotionTranslation>();

    public DbSet<BannerTranslation> BannerTranslations => Set<BannerTranslation>();

    public DbSet<GalleryTranslation> GalleryTranslations => Set<GalleryTranslation>();

    public DbSet<NewsTranslation> NewsTranslations => Set<NewsTranslation>();

    public DbSet<StaticPageTranslation> StaticPageTranslations => Set<StaticPageTranslation>();

    public DbSet<LoyaltyEntry> LoyaltyPoints => Set<LoyaltyEntry>();

    public DbSet<LoyaltyLot> LoyaltyLots => Set<LoyaltyLot>();

    public DbSet<TicketEntry> TicketLedger => Set<TicketEntry>();

    public DbSet<TicketLot> TicketLots => Set<TicketLot>();

    public DbSet<GameSession> GameSessions => Set<GameSession>();

    public DbSet<LoyaltyAdjustment> LoyaltyAdjustments => Set<LoyaltyAdjustment>();

    public DbSet<StoredImage> Images => Set<StoredImage>();

    public DbSet<DataExport> DataExports => Set<DataExport>();

    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    public DbSet<DailyStat> DailyStats => Set<DailyStat>();

    public DbSet<NewsletterSubscriber> NewsletterSubscribers => Set<NewsletterSubscriber>();

    public DbSet<NewsletterCampaign> NewsletterCampaigns => Set<NewsletterCampaign>();

    public DbSet<NewsletterRecipient> NewsletterRecipients => Set<NewsletterRecipient>();

    public DbSet<ConsentRecord> ConsentRecords => Set<ConsentRecord>();

    public DbSet<Review> Reviews => Set<Review>();

    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();

    public DbSet<ChatConversation> ChatConversations => Set<ChatConversation>();

    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    public DbSet<NewsCategory> NewsCategories => Set<NewsCategory>();

    public DbSet<NewsArticle> News => Set<NewsArticle>();

    public DbSet<SlugRedirect> SlugRedirects => Set<SlugRedirect>();

    public DbSet<StaticPage> StaticPages => Set<StaticPage>();

    public DbSet<StaticPageVersion> StaticPageVersions => Set<StaticPageVersion>();

    public DbSet<Banner> Banners => Set<Banner>();

    public DbSet<GalleryItem> Gallery => Set<GalleryItem>();

    public DbSet<Promotion> Promotions => Set<Promotion>();

    public DbSet<Voucher> Vouchers => Set<Voucher>();

    public DbSet<UserVoucher> UserVouchers => Set<UserVoucher>();

    public DbSet<RedeemReward> RedeemRewards => Set<RedeemReward>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<InvoiceRequest> InvoiceRequests => Set<InvoiceRequest>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    public DbSet<OrderItemOption> OrderItemOptions => Set<OrderItemOption>();

    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // DB-01: datetime2(3), luôn UTC
        configurationBuilder.Properties<DateTime>().HaveColumnType("datetime2(3)").HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveColumnType("datetime2(3)").HaveConversion<NullableUtcDateTimeConverter>();

        // Giờ địa phương trong ngày (giờ mở cửa, ca) chỉ cần tới giây
        configurationBuilder.Properties<TimeOnly>().HaveColumnType("time(0)");
        configurationBuilder.Properties<TimeOnly?>().HaveColumnType("time(0)");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
