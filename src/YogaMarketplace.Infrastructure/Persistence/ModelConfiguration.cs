using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using YogaMarketplace.Domain;

namespace YogaMarketplace.Infrastructure.Persistence;

internal static class ModelConfiguration
{
    public static void Configure(ModelBuilder modelBuilder, bool sqlite = false)
    {
        ConfigureCategory(modelBuilder.Entity<Category>());
        ConfigureState(modelBuilder.Entity<State>());
        ConfigureCity(modelBuilder.Entity<City>());
        ConfigureArea(modelBuilder.Entity<Area>());
        ConfigureUser(modelBuilder.Entity<User>());
        ConfigureUserBlockEvent(modelBuilder.Entity<UserBlockEvent>());
        ConfigureRefreshToken(modelBuilder.Entity<RefreshToken>());
        ConfigureProvider(modelBuilder.Entity<Provider>());
        ConfigureProviderPhoto(modelBuilder.Entity<ProviderPhoto>());
        ConfigureProviderCertificate(modelBuilder.Entity<ProviderCertificate>());
        ConfigureService(modelBuilder.Entity<Service>());
        ConfigureSlot(modelBuilder.Entity<AvailabilitySlot>());
        ConfigureBooking(modelBuilder.Entity<Booking>());
        ConfigureCheckout(modelBuilder.Entity<CheckoutIntent>(), sqlite);
        ConfigurePayment(modelBuilder.Entity<Payment>(), sqlite);
        ConfigureWebhookEvent(modelBuilder.Entity<WebhookEvent>());
        ConfigureReview(modelBuilder.Entity<Review>());
        ConfigurePayout(modelBuilder.Entity<PayoutPending>());
        ConfigureSettings(modelBuilder.Entity<PlatformSettings>());
        ConfigureSettingsAudit(modelBuilder.Entity<SettingsAudit>());
        ConfigureContentPage(modelBuilder.Entity<ContentPage>());
        ConfigureBackgroundJob(modelBuilder.Entity<BackgroundJob>(), sqlite);
        ConfigureOtp(modelBuilder.Entity<OtpChallenge>(), sqlite);
        ConfigureOtpPhoneLock(modelBuilder.Entity<OtpPhoneLock>());
        ConfigureCreditPack(modelBuilder.Entity<CreditPack>());
        ConfigureCreditBatch(modelBuilder.Entity<CreditBatch>(), sqlite);
        ConfigureCreditLedger(modelBuilder.Entity<CreditLedgerEntry>());
        ConfigureCreditAccount(modelBuilder.Entity<CreditAccount>());
        ConfigureReconciliationRun(modelBuilder.Entity<ReconciliationRun>(), sqlite);
        ConfigureReconciliationItem(modelBuilder.Entity<ReconciliationItem>(), sqlite);
        ConfigureConsent(modelBuilder.Entity<ConsentRecord>());
        ConfigureErrorEvent(modelBuilder.Entity<ErrorEvent>(), sqlite);
        ConfigureNotificationTemplate(modelBuilder.Entity<NotificationTemplate>(), sqlite);
        ConfigureNotificationOutbox(modelBuilder.Entity<NotificationOutbox>());
    }

    private static void ConfigureNotificationTemplate(EntityTypeBuilder<NotificationTemplate> entity, bool sqlite)
    {
        entity.Property(t => t.EventKey).HasMaxLength(NotificationTemplate.EventKeyMax);
        entity.Property(t => t.Channel).HasConversion<string>().HasMaxLength(16);
        entity.Property(t => t.Subject).HasMaxLength(NotificationTemplate.SubjectMax);
        entity.Property(t => t.Body).HasMaxLength(NotificationTemplate.BodyMax);
        entity.Property(t => t.DltTemplateId).HasMaxLength(NotificationTemplate.DltTemplateIdMax);
        entity.HasIndex(t => new { t.EventKey, t.Channel, t.CategoryId }, "IX_NotificationTemplates_OneActivePerEventChannelCategory")
            .IsUnique()
            .HasFilter(sqlite ? "\"IsActive\" = 1" : "[IsActive] = 1");
        entity.HasOne<Category>().WithMany().HasForeignKey(t => t.CategoryId).OnDelete(DeleteBehavior.Restrict);
        entity.HasData(NotificationTemplateDefaults.All());
    }

    private static void ConfigureNotificationOutbox(EntityTypeBuilder<NotificationOutbox> entity)
    {
        entity.ToTable("NotificationOutbox");
        entity.Property(o => o.EventKey).HasMaxLength(NotificationTemplate.EventKeyMax);
        entity.Property(o => o.Channel).HasConversion<string>().HasMaxLength(16);
        entity.Property(o => o.Recipient).HasMaxLength(NotificationOutbox.RecipientMax);
        entity.Property(o => o.Data).HasMaxLength(NotificationOutbox.DataMax);
        entity.Property(o => o.Status).HasConversion<string>().HasMaxLength(16);
        entity.Property(o => o.LastError).HasMaxLength(NotificationOutbox.LastErrorMax);
        entity.HasIndex(o => new { o.Status, o.CreatedAt });
    }

    private static void ConfigureConsent(EntityTypeBuilder<ConsentRecord> entity)
    {
        entity.Property(c => c.Purpose).HasConversion<string>().HasMaxLength(16);
        entity.Property(c => c.IpHash).HasMaxLength(ConsentRules.IpHashLength);
        entity.HasIndex(c => new { c.UserId, c.Purpose, c.PolicyVersion }).IsUnique();
        entity.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureReconciliationRun(EntityTypeBuilder<ReconciliationRun> entity, bool sqlite)
    {
        entity.Property(r => r.Status).HasConversion<string>().HasMaxLength(16);
        entity.Property(r => r.Error).HasMaxLength(1000);
        entity.HasIndex(r => r.MarketDate);
        entity.HasIndex(r => r.MarketDate, ReconciliationRules.OneCompletedRunPerDayIndex)
            .IsUnique()
            .HasFilter("[Status] = 'Completed'");
        if (sqlite)
            // SQLite cannot compare DateTimeOffset text; the admin list sorts on this in SQL.
            entity.Property(r => r.StartedAt).HasConversion<DateTimeOffsetToBinaryConverter>();
    }

    private static void ConfigureReconciliationItem(EntityTypeBuilder<ReconciliationItem> entity, bool sqlite)
    {
        if (sqlite)
            entity.Property(i => i.CreatedAt).HasConversion<DateTimeOffsetToBinaryConverter>();
        entity.Property(i => i.Type).HasConversion<string>().HasMaxLength(24);
        entity.Property(i => i.Status).HasConversion<string>().HasMaxLength(16);
        entity.Property(i => i.GatewayPaymentId).HasMaxLength(80);
        entity.Property(i => i.GatewayRefundId).HasMaxLength(80);
        entity.Property(i => i.Reference).HasMaxLength(120);
        entity.Property(i => i.DatabaseValue).HasMaxLength(80);
        entity.Property(i => i.GatewayValue).HasMaxLength(80);
        entity.Property(i => i.Detail).HasMaxLength(ReconciliationRules.DetailMax);
        entity.Property(i => i.ResolutionNote).HasMaxLength(ReconciliationRules.NoteMax);
        entity.HasIndex(i => new { i.RunId, i.Type });
        entity.HasIndex(i => new { i.Status, i.Type });
        entity.HasOne<ReconciliationRun>().WithMany().HasForeignKey(i => i.RunId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<User>().WithMany().HasForeignKey(i => i.ResolvedByUserId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureCreditPack(EntityTypeBuilder<CreditPack> entity)
    {
        entity.Property(p => p.Name).HasMaxLength(CreditPackRules.NameMax);
        entity.Property(p => p.Price).HasPrecision(10, 2);
        entity.Property(p => p.PriceCap).HasPrecision(10, 2);
        entity.Property(p => p.Version).HasDefaultValue(1).IsConcurrencyToken();
        entity.HasIndex(p => p.IsActive);
    }

    private static void ConfigureCreditBatch(EntityTypeBuilder<CreditBatch> entity, bool sqlite)
    {
        entity.Property(b => b.PackName).HasMaxLength(CreditPackRules.NameMax);
        entity.Property(b => b.Price).HasPrecision(10, 2);
        entity.Property(b => b.PriceCap).HasPrecision(10, 2);
        entity.Property(b => b.Currency).HasMaxLength(8);
        entity.Property(b => b.GatewayRefundId).HasMaxLength(80);
        entity.Property(b => b.PayBasis).HasConversion<string>().HasMaxLength(24);
        entity.Property(b => b.LateCancel).HasConversion<string>().HasMaxLength(24);
        entity.Property(b => b.ReferenceSessionPrice).HasPrecision(10, 2);
        entity.Property(b => b.RefundFee).HasPrecision(10, 2);
        entity.Property(b => b.RefundedAmount).HasPrecision(10, 2);
        entity.Property(b => b.GatewayPaymentId).HasMaxLength(80);
        entity.Ignore(b => b.Terms);
        entity.HasIndex(b => b.CheckoutIntentId).IsUnique();
        entity.HasIndex(b => b.GatewayPaymentId).IsUnique();
        entity.HasIndex(b => new { b.CustomerId, b.ExpiresAt });
        if (sqlite)
        {
            // SQLite cannot compare DateTimeOffset text; the expiry job filters on this in SQL.
            entity.Property(b => b.ExpiresAt).HasConversion<DateTimeOffsetToBinaryConverter>();
        }

        entity.HasOne<User>().WithMany().HasForeignKey(b => b.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CreditPack>().WithMany().HasForeignKey(b => b.PackId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CheckoutIntent>().WithMany().HasForeignKey(b => b.CheckoutIntentId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureCreditLedger(EntityTypeBuilder<CreditLedgerEntry> entity)
    {
        entity.ToTable("CreditLedger");
        entity.Property(e => e.Kind).HasConversion<string>().HasMaxLength(16);
        entity.HasIndex(e => new { e.BatchId, e.Kind });
        entity.HasIndex(e => e.CustomerId);
        entity.HasIndex(e => e.BookingId, "IX_CreditLedger_OneUsePerBooking").IsUnique().HasFilter("Kind = 'Use'");
        entity.HasIndex(e => e.BookingId, "IX_CreditLedger_OneReturnPerBooking").IsUnique().HasFilter("Kind = 'Return'");
        entity.HasIndex(e => e.BatchId, "IX_CreditLedger_OnePurchasePerBatch").IsUnique().HasFilter("Kind = 'Purchase'");
        entity.HasIndex(e => e.BatchId, "IX_CreditLedger_OneExpirePerBatch").IsUnique().HasFilter("Kind = 'Expire'");
        entity.HasIndex(e => e.BatchId, "IX_CreditLedger_OneRefundPerBatch").IsUnique().HasFilter("Kind = 'Refund'");

        entity.HasOne<CreditBatch>().WithMany().HasForeignKey(e => e.BatchId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<User>().WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Booking>().WithMany().HasForeignKey(e => e.BookingId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureCreditAccount(EntityTypeBuilder<CreditAccount> entity)
    {
        entity.HasKey(a => a.CustomerId);
        entity.Property(a => a.Version).HasDefaultValue(1).IsConcurrencyToken();
        entity.HasOne<User>().WithOne().HasForeignKey<CreditAccount>(a => a.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureCategory(EntityTypeBuilder<Category> entity)
    {
        entity.Property(c => c.Name).HasMaxLength(80);
        entity.Property(c => c.Slug).HasMaxLength(40);
        entity.HasIndex(c => c.Slug).IsUnique();
    }

    private static void ConfigureState(EntityTypeBuilder<State> entity)
    {
        entity.Property(s => s.Name).HasMaxLength(CatalogRules.StateNameMax);
        entity.Property(s => s.Code).HasMaxLength(CatalogRules.StateCodeMax);
        entity.HasIndex(s => s.Name).IsUnique();
        entity.HasIndex(s => s.Code).IsUnique();
    }

    private static void ConfigureCity(EntityTypeBuilder<City> entity)
    {
        entity.Property(c => c.Name).HasMaxLength(CatalogRules.CityNameMax);
        entity.Property(c => c.Slug).HasMaxLength(CatalogRules.SlugMax);
        entity.HasIndex(c => c.Slug).IsUnique();
        entity.HasIndex(c => new { c.StateId, c.Name }).IsUnique();
        entity.HasOne(c => c.State).WithMany().HasForeignKey(c => c.StateId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureArea(EntityTypeBuilder<Area> entity)
    {
        entity.Property(a => a.Name).HasMaxLength(80);
        entity.Property(a => a.Pincode).HasMaxLength(6);
        entity.Property(a => a.Latitude).HasPrecision(9, 6);
        entity.Property(a => a.Longitude).HasPrecision(9, 6);
        entity.HasOne(a => a.City).WithMany().HasForeignKey(a => a.CityId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(a => new { a.CityId, a.Name }).IsUnique();
    }

    private static void ConfigureUser(EntityTypeBuilder<User> entity)
    {
        entity.Property(u => u.Phone).HasMaxLength(16);
        entity.Property(u => u.Name).HasMaxLength(80);
        entity.Property(u => u.Email).HasMaxLength(200);
        entity.Property(u => u.Role).HasConversion<string>().HasMaxLength(16);
        entity.Property(u => u.Gender).HasConversion<string>().HasMaxLength(16);
        entity.Property(u => u.HomeLine1).HasMaxLength(160);
        entity.Property(u => u.HomeArea).HasMaxLength(80);
        entity.Property(u => u.HomeCity).HasMaxLength(60);
        entity.Property(u => u.HomePin).HasMaxLength(6);
        entity.Property(u => u.HomeLandmark).HasMaxLength(160);
        entity.HasOne(u => u.PreferredCity).WithMany().HasForeignKey(u => u.PreferredCityId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(u => u.IsBlocked).HasDefaultValue(false).IsConcurrencyToken();
        entity.Property(u => u.BlockedReason).HasMaxLength(UserBlocking.ReasonMax);
        entity.HasIndex(u => u.Phone).IsUnique();
        entity.HasIndex(u => u.PreferredCityId);
    }

    private static void ConfigureUserBlockEvent(EntityTypeBuilder<UserBlockEvent> entity)
    {
        entity.Property(e => e.Action).HasConversion<string>().HasMaxLength(16);
        entity.Property(e => e.Reason).HasMaxLength(UserBlocking.ReasonMax);
        entity.HasIndex(e => new { e.UserId, e.CreatedAt });

        entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<User>().WithMany().HasForeignKey(e => e.AdminUserId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureRefreshToken(EntityTypeBuilder<RefreshToken> entity)
    {
        entity.Property(t => t.TokenHash).HasMaxLength(64);
        entity.HasIndex(t => t.TokenHash).IsUnique();
        entity.HasIndex(t => t.FamilyId);
        entity.HasIndex(t => new { t.UserId, t.RevokedAt });
        entity.Property(t => t.RevokedAt).IsConcurrencyToken();
        entity.Property(t => t.RevokeReason).HasConversion<string>().HasMaxLength(16);
        entity.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureProviderPhoto(EntityTypeBuilder<ProviderPhoto> entity)
    {
        entity.Property(p => p.StorageKey).HasMaxLength(200);
        entity.Property(p => p.ContentType).HasMaxLength(40);
        entity.HasIndex(p => new { p.ProviderId, p.SortOrder });
        entity.HasOne<Provider>().WithMany(p => p.Photos).HasForeignKey(p => p.ProviderId).OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureProviderCertificate(EntityTypeBuilder<ProviderCertificate> entity)
    {
        entity.Property(c => c.Title).HasMaxLength(ProviderMediaRules.CertificateTitleMax);
        entity.Property(c => c.StorageKey).HasMaxLength(200);
        entity.Property(c => c.ContentType).HasMaxLength(40);
        entity.Property(c => c.Status).HasConversion<string>().HasMaxLength(16);
        entity.Property(c => c.RejectionReason).HasMaxLength(ProviderMediaRules.ReasonMax);
        entity.HasIndex(c => new { c.ProviderId, c.Status });
        entity.HasIndex(c => new { c.Status, c.CreatedAt });
        entity.HasOne(c => c.Provider).WithMany(p => p.Certificates).HasForeignKey(c => c.ProviderId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<User>().WithMany().HasForeignKey(c => c.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureProvider(EntityTypeBuilder<Provider> entity)
    {
        entity.Property(p => p.DisplayName).HasMaxLength(80);
        entity.Property(p => p.Bio).HasMaxLength(1000);
        entity.Property(p => p.StudioAddress).HasMaxLength(300);
        entity.Property(p => p.GoogleMeetLink).HasMaxLength(300);
        entity.Property(p => p.RejectionReason).HasMaxLength(300);
        entity.Property(p => p.IntroVideoId).HasMaxLength(ProviderMediaRules.YouTubeIdLength);
        entity.Property(p => p.Status).HasConversion<string>().HasMaxLength(16);
        entity.Property(p => p.HomeRate).HasPrecision(10, 2);
        entity.Property(p => p.StudioRate).HasPrecision(10, 2);
        entity.Property(p => p.OnlineRate).HasPrecision(10, 2);
        entity.HasIndex(p => p.UserId).IsUnique();
        entity.HasIndex(p => new { p.Status, p.AreaId });

        entity.HasOne(p => p.User)
            .WithOne(u => u.Provider)
            .HasForeignKey<Provider>(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(p => p.Area)
            .WithMany()
            .HasForeignKey(p => p.AreaId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureService(EntityTypeBuilder<Service> entity)
    {
        entity.Property(s => s.Title).HasMaxLength(120);
        entity.Property(s => s.TrialEnabled).HasDefaultValue(false);
        entity.Property(s => s.TrialPrice).HasPrecision(10, 2);
        entity.HasIndex(s => new { s.ProviderId, s.CategoryId }).IsUnique();

        entity.HasOne(s => s.Provider)
            .WithMany(p => p.Services)
            .HasForeignKey(s => s.ProviderId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne(s => s.Category)
            .WithMany()
            .HasForeignKey(s => s.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureSlot(EntityTypeBuilder<AvailabilitySlot> entity)
    {
        entity.Property(s => s.Mode).HasConversion<string>().HasMaxLength(16);
        entity.HasIndex(s => new { s.ProviderId, s.Mode, s.Date, s.StartTime }).IsUnique();

        entity.HasOne(s => s.Provider)
            .WithMany(p => p.Slots)
            .HasForeignKey(s => s.ProviderId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureBooking(EntityTypeBuilder<Booking> entity)
    {
        entity.Property(b => b.Mode).HasConversion<string>().HasMaxLength(16);
        entity.Property(b => b.Status).HasConversion<string>().HasMaxLength(32).IsConcurrencyToken();
        entity.Property(b => b.Amount).HasPrecision(10, 2);
        entity.Property(b => b.HomeAddress).HasMaxLength(300);
        entity.Property(b => b.Landmark).HasMaxLength(160);
        entity.Property(b => b.HomeArea).HasMaxLength(80);
        entity.Property(b => b.MeetLinkSnapshot).HasMaxLength(300);
        entity.Property(b => b.StudioAddressSnapshot).HasMaxLength(300);
        entity.Property(b => b.CancelledBy).HasConversion<string>().HasMaxLength(16);
        entity.Property(b => b.CancelReason).HasMaxLength(BookingRules.CancelReasonMax);
        entity.Property(b => b.LateCancelFee).HasPrecision(10, 2);
        entity.Property(b => b.CommissionPercent).HasPrecision(5, 2).HasDefaultValue(0m);
        entity.Property(b => b.ConvenienceFee).HasPrecision(10, 2).HasDefaultValue(0m);
        entity.Property(b => b.IsTrial).HasDefaultValue(false);
        entity.Property(b => b.TrialConsumed).HasDefaultValue(false);
        entity.HasIndex(b => new { b.CustomerId, b.ProviderId })
            .HasDatabaseName("IX_Bookings_OneConsumedTrial")
            .IsUnique()
            .HasFilter("TrialConsumed = 1");
        entity.Property(b => b.CancelFreeWindowHours).HasDefaultValue(0);
        entity.Property(b => b.LateCancelFeeType).HasConversion<string>().HasMaxLength(16).HasDefaultValue(LateCancelFeeType.Percent);
        entity.Property(b => b.LateCancelFeeValue).HasPrecision(10, 2).HasDefaultValue(0m);
        entity.HasIndex(b => new { b.ProviderId, b.Status });
        entity.HasIndex(b => b.CustomerId);
        entity.HasIndex(b => new { b.CustomerId, b.Status });
        // Keep this list aligned with BookingRules.OccupiesSlot so a slot cannot be double-booked.
        entity.HasIndex(b => b.SlotId)
            .IsUnique()
            .HasFilter("Status IN ('PendingAccept', 'Upcoming', 'Completed', 'NoShow')");

        entity.HasOne(b => b.Customer).WithMany().HasForeignKey(b => b.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(b => b.Provider).WithMany().HasForeignKey(b => b.ProviderId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(b => b.Service).WithMany().HasForeignKey(b => b.ServiceId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(b => b.Slot).WithMany().HasForeignKey(b => b.SlotId).OnDelete(DeleteBehavior.Restrict);

        entity.Property(b => b.CreditValue).HasPrecision(10, 2);
        entity.HasOne<CreditBatch>().WithMany().HasForeignKey(b => b.CreditBatchId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurePayment(EntityTypeBuilder<Payment> entity, bool sqlite)
    {
        entity.Property(p => p.Amount).HasPrecision(10, 2);
        entity.Property(p => p.RefundedAmount).HasPrecision(10, 2);
        entity.Property(p => p.Status).HasConversion<string>().HasMaxLength(24).IsConcurrencyToken();
        entity.Property(p => p.Gateway).HasMaxLength(40);
        entity.Property(p => p.GatewayOrderId).HasMaxLength(80);
        entity.Property(p => p.GatewayPaymentId).HasMaxLength(80);
        entity.Property(p => p.GatewayRefundId).HasMaxLength(80);
        entity.Property(p => p.RefundStatus).HasConversion<string>().HasMaxLength(16);
        entity.HasIndex(p => p.BookingId).IsUnique();
        // Payments are inserted only after capture, with a gateway id. The filter keeps
        // SQL Server able to store a row that has not been assigned an id yet.
        entity.HasIndex(p => p.GatewayPaymentId)
            .IsUnique()
            .HasFilter(sqlite ? "\"GatewayPaymentId\" IS NOT NULL" : "[GatewayPaymentId] IS NOT NULL");

        entity.HasOne(p => p.Booking)
            .WithOne(b => b.Payment)
            .HasForeignKey<Payment>(p => p.BookingId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureWebhookEvent(EntityTypeBuilder<WebhookEvent> entity)
    {
        entity.Property(e => e.Provider).HasMaxLength(40);
        entity.Property(e => e.EventId).HasMaxLength(120);
        entity.Property(e => e.EventType).HasMaxLength(80);
        entity.Property(e => e.GatewayPaymentId).HasMaxLength(80);
        entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(16);
        entity.Property(e => e.Error).HasMaxLength(500);
        entity.HasIndex(e => new { e.Provider, e.EventId }).IsUnique();
        entity.HasIndex(e => new { e.GatewayPaymentId, e.Status });
    }

    private static void ConfigureCheckout(EntityTypeBuilder<CheckoutIntent> entity, bool sqlite)
    {
        entity.Property(c => c.Kind).HasConversion<string>().HasMaxLength(16).HasDefaultValue(CheckoutKind.Booking);
        entity.Property(c => c.UsesCredit).HasDefaultValue(false);
        entity.Property(c => c.GatewayPaymentId).HasMaxLength(80);
        entity.HasIndex(c => c.GatewayPaymentId)
            .IsUnique()
            .HasFilter(sqlite ? "\"GatewayPaymentId\" IS NOT NULL" : "[GatewayPaymentId] IS NOT NULL");
        entity.HasOne<CreditPack>().WithMany().HasForeignKey(c => c.PackId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(c => c.Mode).HasConversion<string>().HasMaxLength(16);
        entity.Property(c => c.Status).HasConversion<string>().HasMaxLength(16);
        entity.Property(c => c.Amount).HasPrecision(10, 2);
        entity.Property(c => c.PackPriceCap).HasPrecision(10, 2);
        entity.Property(c => c.ConvenienceFee).HasPrecision(10, 2).HasDefaultValue(0m);
        entity.Property(c => c.IsTrial).HasDefaultValue(false);
        entity.Property(c => c.CommissionPercent).HasPrecision(5, 2).HasDefaultValue(0m);
        entity.Property(c => c.CancelFreeWindowHours).HasDefaultValue(0);
        entity.Property(c => c.LateCancelFeeType).HasConversion<string>().HasMaxLength(16).HasDefaultValue(LateCancelFeeType.Percent);
        entity.Property(c => c.LateCancelFeeValue).HasPrecision(10, 2).HasDefaultValue(0m);
        entity.Property(c => c.Currency).HasMaxLength(8);
        entity.Property(c => c.HomeAddress).HasMaxLength(300);
        entity.Property(c => c.Landmark).HasMaxLength(160);
        entity.Property(c => c.HomeArea).HasMaxLength(80);
        entity.Property(c => c.Gateway).HasMaxLength(40);
        entity.Property(c => c.GatewayOrderId).HasMaxLength(80);
        entity.HasIndex(c => c.GatewayOrderId).IsUnique();
        entity.HasIndex(c => new { c.CustomerId, c.Status });

        entity.HasOne<User>().WithMany().HasForeignKey(c => c.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Provider>().WithMany().HasForeignKey(c => c.ProviderId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Service>().WithMany().HasForeignKey(c => c.ServiceId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<AvailabilitySlot>().WithMany().HasForeignKey(c => c.SlotId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Booking>().WithMany().HasForeignKey(c => c.BookingId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureReview(EntityTypeBuilder<Review> entity)
    {
        entity.Property(r => r.Comment).HasMaxLength(1000);
        entity.HasIndex(r => r.BookingId).IsUnique();
        entity.HasIndex(r => r.ProviderId);

        entity.HasOne(r => r.Booking)
            .WithOne(b => b.Review)
            .HasForeignKey<Review>(r => r.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>().WithMany().HasForeignKey(r => r.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Provider>().WithMany().HasForeignKey(r => r.ProviderId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurePayout(EntityTypeBuilder<PayoutPending> entity)
    {
        entity.ToTable("PayoutsPending");
        entity.Property(p => p.GrossAmount).HasPrecision(10, 2);
        entity.Property(p => p.FeeAmount).HasPrecision(10, 2);
        entity.Property(p => p.NetAmount).HasPrecision(10, 2);
        entity.Property(p => p.FeePercent).HasPrecision(5, 2);
        entity.Property(p => p.Status).HasConversion<string>().HasMaxLength(16);
        entity.HasIndex(p => p.BookingId).IsUnique();
        entity.HasIndex(p => p.ExportBatchId);

        entity.HasOne(p => p.Booking)
            .WithOne(b => b.Payout)
            .HasForeignKey<PayoutPending>(p => p.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Provider>().WithMany().HasForeignKey(p => p.ProviderId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureSettings(EntityTypeBuilder<PlatformSettings> entity)
    {
        entity.ToTable("PlatformSettings");
        entity.Property(s => s.Currency).HasMaxLength(8);
        entity.Property(s => s.PolicyNote).HasMaxLength(PlatformSettingsRules.PolicyNoteMax);
        entity.Property(s => s.TimeZoneId).HasMaxLength(MarketClock.TimeZoneIdMax).HasDefaultValue(MarketClock.DefaultTimeZoneId);
        entity.Property(s => s.NearestCityMaxKm).HasPrecision(7, 2).HasDefaultValue(PlatformSettingsRules.DefaultNearestCityMaxKm);
        entity.Property(s => s.CommissionPercent).HasPrecision(5, 2);
        entity.Property(s => s.ConvenienceFee).HasPrecision(10, 2).HasDefaultValue(0m);
        entity.Property(s => s.LateCancelFeeType).HasConversion<string>().HasMaxLength(16).HasDefaultValue(LateCancelFeeType.Percent);
        entity.Property(s => s.LateCancelFeeValue).HasPrecision(10, 2);
        entity.Property(s => s.PayoutCycle).HasConversion<string>().HasMaxLength(16).HasDefaultValue(PayoutCycle.Weekly);
        entity.Property(s => s.BannerTitle).HasMaxLength(PlatformSettingsRules.BannerTitleMax);
        entity.Property(s => s.BannerSubtitle).HasMaxLength(PlatformSettingsRules.BannerSubtitleMax);
        entity.Property(s => s.BannerOffer).HasMaxLength(PlatformSettingsRules.BannerOfferMax);
        entity.Property(s => s.Version).HasDefaultValue(1).IsConcurrencyToken();
        entity.Property(s => s.CreditConvenienceFee).HasDefaultValue(false);
        entity.Property(s => s.CreditPayBasis).HasConversion<string>().HasMaxLength(24).HasDefaultValue(CreditPayBasis.PackPerSession);
        entity.Property(s => s.CreditLateCancel).HasConversion<string>().HasMaxLength(24).HasDefaultValue(CreditLateCancel.PayInstructorShare);
        entity.Property(s => s.PackReferenceSessionPrice).HasPrecision(10, 2).HasDefaultValue(PlatformSettingsRules.DefaultPackReferenceSessionPrice);
        entity.Property(s => s.PackRefundFee).HasPrecision(10, 2).HasDefaultValue(0m);
        entity.Property(s => s.ReconciliationTime).HasDefaultValue(PlatformSettingsRules.DefaultReconciliationTime);
        entity.Property(s => s.WebhookStuckMinutes).HasDefaultValue(PlatformSettingsRules.DefaultWebhookStuckMinutes);
        entity.Property(s => s.RefundPendingHours).HasDefaultValue(PlatformSettingsRules.DefaultRefundPendingHours);
        entity.Property(s => s.PolicyVersion).HasDefaultValue(1);
        entity.Property(s => s.WebhookPayloadRetentionDays).HasDefaultValue(PlatformSettingsRules.DefaultWebhookPayloadRetentionDays);
        entity.Property(s => s.CreditExpiryTime).HasDefaultValue(PlatformSettingsRules.DefaultDailyJobTime);
        entity.Property(s => s.WebhookCleanupTime).HasDefaultValue(PlatformSettingsRules.DefaultDailyJobTime);
        entity.Property(s => s.EmailAlertsEnabled).HasDefaultValue(false);
        entity.Property(s => s.ErrorAlertEmail).HasMaxLength(PlatformSettingsRules.ErrorAlertEmailMax);
        entity.Property(s => s.ErrorAlertThrottleMinutes).HasDefaultValue(PlatformSettingsRules.DefaultErrorAlertThrottleMinutes);
        entity.Property(s => s.ErrorAlertCheckMinutes).HasDefaultValue(PlatformSettingsRules.DefaultErrorAlertCheckMinutes);
        entity.Property(s => s.ErrorEventRetentionDays).HasDefaultValue(PlatformSettingsRules.DefaultErrorEventRetentionDays);
        entity.Property(s => s.EmailNotificationsEnabled).HasDefaultValue(false);
        entity.Property(s => s.NotificationMaxAttempts).HasDefaultValue(PlatformSettingsRules.DefaultNotificationMaxAttempts);
        entity.Property(s => s.OtpMaxSendsPerPhone).HasDefaultValue(PlatformSettingsRules.DefaultOtpMaxSendsPerPhone);
        entity.Property(s => s.OtpMaxWrongCodesPerPhone).HasDefaultValue(PlatformSettingsRules.DefaultOtpMaxWrongCodesPerPhone);
        entity.Property(s => s.OtpLockMinutes).HasDefaultValue(PlatformSettingsRules.DefaultOtpLockMinutes);
    }

    private static void ConfigureErrorEvent(EntityTypeBuilder<ErrorEvent> entity, bool sqlite)
    {
        entity.Property(e => e.ErrorType).HasMaxLength(ErrorEvent.ErrorTypeMax);
        entity.Property(e => e.Level).HasMaxLength(ErrorEvent.LevelMax);
        entity.Property(e => e.Source).HasMaxLength(ErrorEvent.SourceMax);
        entity.Property(e => e.LastMessage).HasMaxLength(ErrorEvent.MessageMax);
        entity.Property(e => e.LastCorrelationId).HasMaxLength(ErrorEvent.CorrelationIdMax);
        entity.HasIndex(e => e.ErrorType).IsUnique();
        entity.HasIndex(e => e.LastSeenAt);
        if (sqlite)
        {
            // SQLite cannot compare DateTimeOffset text; the alert job and admin list filter and sort on these in SQL.
            entity.Property(e => e.LastSeenAt).HasConversion<DateTimeOffsetToBinaryConverter>();
            entity.Property(e => e.LastAlertedAt).HasConversion<DateTimeOffsetToBinaryConverter>();
        }
    }

    private static void ConfigureSettingsAudit(EntityTypeBuilder<SettingsAudit> entity)
    {
        entity.Property(a => a.Field).HasMaxLength(40);
        entity.Property(a => a.OldValue).HasMaxLength(PlatformSettingsRules.PolicyNoteMax);
        entity.Property(a => a.NewValue).HasMaxLength(PlatformSettingsRules.PolicyNoteMax);
        entity.HasIndex(a => a.ChangedAt);
        entity.HasOne<User>().WithMany().HasForeignKey(a => a.AdminUserId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureContentPage(EntityTypeBuilder<ContentPage> entity)
    {
        entity.HasKey(p => p.Slug);
        entity.Property(p => p.Slug).HasMaxLength(ContentPageRules.SlugMax);
        entity.Property(p => p.Title).HasMaxLength(ContentPageRules.TitleMax);
        entity.Property(p => p.Body).HasMaxLength(ContentPageRules.BodyMax);
        entity.Property(p => p.Version).HasDefaultValue(1).IsConcurrencyToken();
        entity.HasOne<User>().WithMany().HasForeignKey(p => p.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasData(ContentPageDefaults.All());
    }

    private static void ConfigureBackgroundJob(EntityTypeBuilder<BackgroundJob> entity, bool sqlite)
    {
        entity.Property(j => j.Type).HasMaxLength(80);
        entity.Property(j => j.Payload).HasMaxLength(4000);
        entity.Property(j => j.Status).HasConversion<string>().HasMaxLength(16);
        entity.Property(j => j.LastError).HasMaxLength(1000);
        entity.Property(j => j.LockedBy).HasMaxLength(80);
        entity.Property(j => j.RecurringType).HasMaxLength(80);
        entity.HasIndex(j => new { j.Status, j.RunAt });
        entity.HasIndex(j => j.RecurringType, "IX_BackgroundJobs_OneQueuedRunPerRecurringJob")
            .IsUnique()
            .HasFilter(sqlite ? "\"RecurringType\" IS NOT NULL" : "[RecurringType] IS NOT NULL");
        if (sqlite)
        {
            // SQLite cannot compare DateTimeOffset text; the runner filters on these in SQL.
            entity.Property(j => j.RunAt).HasConversion<DateTimeOffsetToBinaryConverter>();
            entity.Property(j => j.LockedUntil).HasConversion<DateTimeOffsetToBinaryConverter>();
        }
    }

    private static void ConfigureOtp(EntityTypeBuilder<OtpChallenge> entity, bool sqlite)
    {
        if (sqlite)
            // SQLite cannot compare DateTimeOffset text; the per-phone limits filter on this in SQL.
            entity.Property(c => c.CreatedAt).HasConversion<DateTimeOffsetToBinaryConverter>();
        entity.Property(c => c.Phone).HasMaxLength(16);
        entity.Property(c => c.CodeHash).HasMaxLength(64);
        entity.Property(c => c.PendingName).HasMaxLength(80);
        entity.Property(c => c.PendingGender).HasConversion<string>().HasMaxLength(16);
        entity.Property(c => c.IntendedRole).HasConversion<string>().HasMaxLength(16);
        entity.Property(c => c.ConsentAccepted).HasDefaultValue(false);
        entity.HasIndex(c => new { c.Phone, c.CreatedAt });
    }

    private static void ConfigureOtpPhoneLock(EntityTypeBuilder<OtpPhoneLock> entity)
    {
        entity.HasKey(l => l.Phone);
        entity.Property(l => l.Phone).HasMaxLength(16);
    }
}
