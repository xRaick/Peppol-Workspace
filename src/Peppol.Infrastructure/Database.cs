using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Peppol.Core;
namespace Peppol.Infrastructure;

public sealed class Database(DbContextOptions<Database> options) : DbContext(options)
{
    public DbSet<StoredDocument> Documents => Set<StoredDocument>();
    public DbSet<Artifact> Artifacts => Set<Artifact>();
    public DbSet<AuditEvent> Events => Set<AuditEvent>();
    public DbSet<SendAttempt> Attempts => Set<SendAttempt>();
    public DbSet<WorkItem> Jobs => Set<WorkItem>();
    public DbSet<InboxMessage> Inbox => Set<InboxMessage>();
    public DbSet<AppSetting> Settings => Set<AppSetting>();
    public DbSet<PartnerPolicy> PartnerPolicies => Set<PartnerPolicy>();
    public DbSet<EmailTest> EmailTests => Set<EmailTest>();
    public DbSet<InboxNotification> InboxNotifications=>Set<InboxNotification>();
    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<PartnerPolicy>().HasKey(x=>new{x.Environment,x.Identifier});m.Entity<PartnerPolicy>().Property(x=>x.Identifier).HasMaxLength(256);
        m.Entity<PartnerPolicy>().Property(x=>x.InvoiceEmail).HasMaxLength(254);
        m.Entity<InboxNotification>().Property(x=>x.Mailbox).HasMaxLength(320);m.Entity<InboxNotification>().Property(x=>x.State).HasMaxLength(32);
        m.Entity<InboxNotification>().HasIndex(x=>new{x.Environment,x.DocumentId,x.Mailbox}).IsUnique();
        m.Entity<InboxNotification>().HasOne<StoredDocument>().WithMany().HasForeignKey(x=>x.DocumentId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<EmailTest>().Property(x=>x.ActiveKey).HasMaxLength(16);m.Entity<EmailTest>().HasIndex(x=>x.ActiveKey).IsUnique().HasFilter("[ActiveKey] IS NOT NULL");
        m.Entity<StoredDocument>().Property(x=>x.Version).IsRowVersion();
        m.Entity<StoredDocument>().Property(x=>x.Amount).HasPrecision(20,4);
        m.Entity<StoredDocument>().Property(x=>x.OriginalHash).HasMaxLength(64);
        m.Entity<StoredDocument>().Property(x=>x.Direction).HasMaxLength(16);
        m.Entity<StoredDocument>().HasIndex(x=>new{x.Environment,x.Direction,x.OriginalHash}).IsUnique();
        m.Entity<Artifact>().HasOne<StoredDocument>().WithMany().HasForeignKey(x=>x.DocumentId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<SendAttempt>().Property(x=>x.ActiveKey).HasMaxLength(80);
        m.Entity<SendAttempt>().HasIndex(x=>x.ActiveKey).IsUnique().HasFilter("[ActiveKey] IS NOT NULL");
        m.Entity<SendAttempt>().Property(x=>x.OperationId).HasMaxLength(200);
        m.Entity<SendAttempt>().HasIndex(x=>new{x.Environment,x.OperationId});
        m.Entity<InboxMessage>().Property(x=>x.Hash).HasMaxLength(64);
        m.Entity<InboxMessage>().HasIndex(x=>new{x.Environment,x.Hash}).IsUnique();
        m.Entity<AppSetting>().HasKey(x=>x.Key);m.Entity<AppSetting>().Property(x=>x.Key).HasMaxLength(150);
        m.Entity<AuditEvent>().ToTable("Events",t=>t.HasTrigger("AuditAppendOnly"));
        m.Entity<WorkItem>().Property(x=>x.State).HasMaxLength(20);m.Entity<WorkItem>().HasIndex(x=>new{x.State,x.AvailableUtc});
    }
    public override Task<int> SaveChangesAsync(CancellationToken token=default)
    {
        if(ChangeTracker.Entries<AuditEvent>().Any(x=>x.State is EntityState.Modified or EntityState.Deleted))throw new InvalidOperationException("Audit events are append-only.");
        return base.SaveChangesAsync(token);
    }
    public void Audit(StoredDocument? d,string actor,string action,string details,Peppol.Contracts.DeliveryEnvironment env=default)=>Events.Add(new AuditEvent{DocumentId=d?.Id,Environment=d?.Environment??env,Actor=actor,Action=action,Details=details});
}

[DbContext(typeof(Database))]
[Migration("20261203000500_PartnerInvoiceEmail")]
public sealed class PartnerInvoiceEmail : Migration
{
    protected override void Up(MigrationBuilder builder) =>
        builder.AddColumn<string>("InvoiceEmail","PartnerPolicies",schema:"dbo",type:"nvarchar(254)",maxLength:254,nullable:false,defaultValue:"");

    protected override void Down(MigrationBuilder builder) =>
        throw new NotSupportedException("Retain maintained invoice contacts during application rollback.");
}

[DbContext(typeof(Database))]
[Migration("20261125000400_InboxInvoiceProcessing")]
public sealed class InboxInvoiceProcessing : Migration
{
    protected override void Up(MigrationBuilder builder) =>
        builder.AddColumn<bool>("InboxProcessed","Documents",schema:"dbo",type:"bit",nullable:false,defaultValue:false);

    protected override void Down(MigrationBuilder builder) =>
        throw new NotSupportedException("Retain invoice processing status and audit history during application rollback.");
}

[DbContext(typeof(Database))]
[Migration("20261109000300_InboxNotifications")]
public sealed class InboxNotificationsMigration:Migration
{
    protected override void Up(MigrationBuilder builder){using var stream=typeof(InboxNotificationsMigration).Assembly.GetManifestResourceStream("Peppol.Infrastructure.Migrations.003.sql")!;using var reader=new StreamReader(stream);builder.Sql(reader.ReadToEnd());}
    protected override void Down(MigrationBuilder builder)=>throw new NotSupportedException("Retain notification delivery evidence during application rollback.");
}

[DbContext(typeof(Database))]
[Migration("20261022000200_PartnersAndEmailTests")]
public sealed class PartnersAndEmailTests:Migration
{
    protected override void Up(MigrationBuilder builder)
    {
        using var stream=typeof(PartnersAndEmailTests).Assembly.GetManifestResourceStream("Peppol.Infrastructure.Migrations.002.sql")!;using var reader=new StreamReader(stream);builder.Sql(reader.ReadToEnd());
    }
    protected override void Down(MigrationBuilder builder)=>throw new NotSupportedException("Additive migration: retain diagnostic and policy evidence during rollback.");
}

[DbContext(typeof(Database))]
[Migration("202610210001_Initial")]
public sealed class Initial : Migration
{
    protected override void Up(MigrationBuilder builder)
    {
        using var stream=typeof(Initial).Assembly.GetManifestResourceStream("Peppol.Infrastructure.Migrations.001.sql")!;
        var sql=new StreamReader(stream).ReadToEnd();
        foreach(var batch in System.Text.RegularExpressions.Regex.Split(sql,@"^GO\s*$",System.Text.RegularExpressions.RegexOptions.Multiline|System.Text.RegularExpressions.RegexOptions.IgnoreCase))if(!string.IsNullOrWhiteSpace(batch))builder.Sql(batch);
    }
    protected override void Down(MigrationBuilder builder)=>throw new NotSupportedException("Restore a backup to roll back. Archive deletion is not supported.");
}
