using EBikeRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EBikeRental.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Bike> Bikes => Set<Bike>();
    public DbSet<BikeModel> BikeModels => Set<BikeModel>();
    public DbSet<BikePhoto> BikePhotos => Set<BikePhoto>();
    public DbSet<BikeRequest> BikeRequests => Set<BikeRequest>();
    public DbSet<Battery> Batteries => Set<Battery>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AdminAccount> AdminAccounts => Set<AdminAccount>();
    public DbSet<PhoneCallVerification> PhoneCallVerifications => Set<PhoneCallVerification>();
    public DbSet<UserVerification> UserVerifications => Set<UserVerification>();
    public DbSet<UserSensitive> UserSensitives => Set<UserSensitive>();
    public DbSet<LegalDocument> LegalDocuments => Set<LegalDocument>();
    public DbSet<UserAcceptance> UserAcceptances => Set<UserAcceptance>();
    public DbSet<SignableDocument> SignableDocuments => Set<SignableDocument>();
    public DbSet<DocumentSignature> DocumentSignatures => Set<DocumentSignature>();
    public DbSet<SigningEvent> SigningEvents => Set<SigningEvent>();
    public DbSet<Rental> Rentals => Set<Rental>();
    public DbSet<RentalBattery> RentalBatteries => Set<RentalBattery>();
    public DbSet<RentalAct> RentalActs => Set<RentalAct>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
