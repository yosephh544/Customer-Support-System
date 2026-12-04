using Infrustructure.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Implementation.Datas;

public class ApplicationDbContext : IdentityUserContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);
        optionsBuilder.ConfigureWarnings(w => w
            .Ignore(RelationalEventId.PendingModelChangesWarning)
            // Soft-delete filters intentionally exclude deactivated principals.
            .Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)
            .Ignore(new EventId(10628))
            .Ignore(new EventId(20411)));
    }

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectModule> ProjectModules => Set<ProjectModule>();
    public DbSet<ContactPerson> ContactPersons => Set<ContactPerson>();
    public DbSet<SupportAssignment> SupportAssignments => Set<SupportAssignment>();
    public DbSet<WeeklySchedule> WeeklySchedules => Set<WeeklySchedule>();
    public DbSet<ScheduleItem> ScheduleItems => Set<ScheduleItem>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<TicketNumberCounter> TicketNumberCounters => Set<TicketNumberCounter>();
    public DbSet<ClientAccount> ClientAccounts => Set<ClientAccount>();
    public DbSet<ClientFollowUp> ClientFollowUps => Set<ClientFollowUp>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketMessage> TicketMessages => Set<TicketMessage>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<PortalServiceRequest> PortalServiceRequests => Set<PortalServiceRequest>();
    public DbSet<ServiceCatalogItem> ServiceCatalogItems => Set<ServiceCatalogItem>();
    public DbSet<OrganizationServiceSubscription> OrganizationServiceSubscriptions => Set<OrganizationServiceSubscription>();
    public DbSet<OrganizationContract> OrganizationContracts => Set<OrganizationContract>();
    public DbSet<OrganizationProject> OrganizationProjects => Set<OrganizationProject>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Customize ASP.NET Identity tables - Remove "AspNet" prefix completely and use Role enum
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("Users");
            entity.Property(u => u.FullName).HasMaxLength(150);
            entity.HasIndex(u => u.Role);
            entity.HasIndex(u => u.Email);
            entity.HasIndex(u => u.OrganizationId);

            entity.HasOne(u => u.Organization)
                  .WithMany()
                  .HasForeignKey(u => u.OrganizationId)
                  .OnDelete(DeleteBehavior.Restrict);

            // Remove unnecessary default Identity columns from the Users table
            entity.Ignore(u => u.NormalizedEmail);
            entity.Ignore(u => u.EmailConfirmed);
            entity.Ignore(u => u.SecurityStamp);
            entity.Ignore(u => u.ConcurrencyStamp);
            entity.Ignore(u => u.PhoneNumberConfirmed);
            entity.Ignore(u => u.TwoFactorEnabled);
            // LockoutEnd and LockoutEnabled stay mapped so failed sign-in lockouts are saved.
        });

        builder.Entity<IdentityUserClaim<string>>(entity =>
        {
            entity.ToTable("UserClaims");
        });

        builder.Entity<IdentityUserLogin<string>>(entity =>
        {
            entity.ToTable("UserLogins");
        });

        builder.Entity<IdentityUserToken<string>>(entity =>
        {
            entity.ToTable("UserTokens");
        });

        // 1. Organizations
        builder.Entity<Organization>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Name).IsRequired().HasMaxLength(150);
        });

        builder.Entity<ServiceCatalogItem>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).IsRequired().HasMaxLength(150);
            entity.Property(item => item.Description).HasMaxLength(500);
            entity.HasIndex(item => item.Name).IsUnique();
        });

        builder.Entity<OrganizationServiceSubscription>(entity =>
        {
            entity.HasKey(subscription => new { subscription.OrganizationId, subscription.ServiceCatalogItemId });
            entity.HasOne(subscription => subscription.Organization)
                .WithMany(organization => organization.ServiceSubscriptions)
                .HasForeignKey(subscription => subscription.OrganizationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(subscription => subscription.ServiceCatalogItem)
                .WithMany(item => item.Subscriptions)
                .HasForeignKey(subscription => subscription.ServiceCatalogItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<OrganizationContract>(entity =>
        {
            entity.HasKey(contract => contract.Id);
            entity.Property(contract => contract.DocumentFileName).IsRequired().HasMaxLength(255);
            entity.Property(contract => contract.DocumentContentType).IsRequired().HasMaxLength(100);
            entity.HasOne(contract => contract.Organization)
                .WithMany(organization => organization.Contracts)
                .HasForeignKey(contract => contract.OrganizationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(contract => contract.Project)
                .WithMany(project => project.Contracts)
                .HasForeignKey(contract => contract.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(contract => new { contract.OrganizationId, contract.ProjectId, contract.Status, contract.EndDate });
        });

        // 2. Projects
        builder.Entity<Project>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Name).IsRequired().HasMaxLength(150);
            entity.Property(p => p.ContactPersonName).HasMaxLength(120);
            entity.Property(p => p.ContactPersonPhone).HasMaxLength(30);
            entity.Property(p => p.SecondaryContactPersonName).HasMaxLength(120);
            entity.Property(p => p.SecondaryContactPersonPhone).HasMaxLength(30);
        });

        // 2b. OrganizationProjects (shared projects across organizations)
        builder.Entity<Organization>()
            .HasMany(o => o.Projects)
            .WithMany(p => p.Organizations)
            .UsingEntity<OrganizationProject>(
                link => link.HasOne(l => l.Project)
                    .WithMany()
                    .HasForeignKey(l => l.ProjectId)
                    .OnDelete(DeleteBehavior.Cascade),
                link => link.HasOne(l => l.Organization)
                    .WithMany()
                    .HasForeignKey(l => l.OrganizationId)
                    .OnDelete(DeleteBehavior.Cascade),
                link =>
                {
                    link.HasKey(l => new { l.OrganizationId, l.ProjectId });
                    link.HasIndex(l => l.ProjectId);
                });

        // 3. ProjectModules
        builder.Entity<ProjectModule>(entity =>
        {
            entity.HasKey(pm => pm.Id);
            entity.Property(pm => pm.Name).IsRequired().HasMaxLength(150);
            entity.Property(pm => pm.Version).HasMaxLength(50);
            entity.Property(pm => pm.Description).HasMaxLength(500);
            entity.Property(pm => pm.ContactPersonName).HasMaxLength(120);
            entity.Property(pm => pm.ContactPersonPhone).HasMaxLength(30);
            entity.Property(pm => pm.SecondaryContactPersonName).HasMaxLength(120);
            entity.Property(pm => pm.SecondaryContactPersonPhone).HasMaxLength(30);

            entity.HasOne(pm => pm.Project)
                  .WithMany(p => p.ProjectModules)
                  .HasForeignKey(pm => pm.ProjectId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(pm => pm.ProjectId);
        });

        // 5. ContactPersons
        builder.Entity<ContactPerson>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.FullName).IsRequired().HasMaxLength(120);
            entity.Property(c => c.Phone).IsRequired().HasMaxLength(30);

            entity.HasOne(c => c.Organization)
                  .WithMany(o => o.ContactPersons)
                  .HasForeignKey(c => c.OrganizationId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(c => c.Project)
                  .WithMany(p => p.ContactPersons)
                  .HasForeignKey(c => c.ProjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.ProjectModule)
                  .WithMany(pm => pm.ContactPersons)
                  .HasForeignKey(c => c.ProjectModuleId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(c => c.OrganizationId);
            entity.HasIndex(c => c.ProjectId);
            entity.HasIndex(c => c.ProjectModuleId);
        });

        // 6. SupportAssignments
        builder.Entity<SupportAssignment>(entity =>
        {
            entity.HasKey(sa => sa.Id);

            entity.HasOne(sa => sa.User)
                  .WithMany()
                  .HasForeignKey(sa => sa.UserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(sa => sa.Project)
                  .WithMany(p => p.SupportAssignments)
                  .HasForeignKey(sa => sa.ProjectId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(sa => sa.ProjectModule)
                  .WithMany(pm => pm.SupportAssignments)
                  .HasForeignKey(sa => sa.ProjectModuleId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(sa => new { sa.UserId, sa.ProjectId });
        });

        // 7. WeeklySchedules
        builder.Entity<WeeklySchedule>(entity =>
        {
            entity.HasKey(ws => ws.Id);
            entity.HasIndex(ws => new { ws.Year, ws.WeekNumber });
        });

        // 8. ScheduleItems
        builder.Entity<ScheduleItem>(entity =>
        {
            entity.HasKey(si => si.Id);

            entity.HasOne(si => si.WeeklySchedule)
                  .WithMany(ws => ws.ScheduleItems)
                  .HasForeignKey(si => si.WeeklyScheduleId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(si => si.AssignedUser)
                  .WithMany()
                  .HasForeignKey(si => si.AssignedUserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(si => si.ContactPerson)
                  .WithMany(cp => cp.ScheduleItems)
                  .HasForeignKey(si => si.ContactPersonId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(si => si.AssignedUserId);
            entity.HasIndex(si => si.Status);
            entity.HasIndex(si => si.RescheduledFromItemId);
            entity.Property(si => si.RescheduleCount).HasDefaultValue(0);
        });

        // 9. Feedbacks
        builder.Entity<Feedback>(entity =>
        {
            entity.HasKey(f => f.Id);

            entity.HasOne(f => f.ScheduleItem)
                  .WithOne(si => si.Feedback)
                  .HasForeignKey<Feedback>(f => f.ScheduleItemId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(f => f.ScheduleItemId).IsUnique();

            entity.ToTable(t => t.HasCheckConstraint("CK_Feedback_Rating", "[Rating] >= 1 AND [Rating] <= 5"));
        });

        // 10. Notifications
        builder.Entity<Notification>(entity =>
        {
            entity.HasKey(n => n.Id);
            entity.Property(n => n.UserId).IsRequired().HasMaxLength(450);
            entity.Property(n => n.Title).IsRequired().HasMaxLength(150);
            entity.Property(n => n.Message).IsRequired().HasMaxLength(1000);
            entity.Property(n => n.Type).IsRequired().HasMaxLength(50);
            entity.HasIndex(n => new { n.UserId, n.IsRead });
            entity.HasIndex(n => n.CreatedAt);
        });

        // Customer Relations owns each organization-project pair after the sale.
        builder.Entity<ClientAccount>(entity =>
        {
            entity.HasKey(account => account.Id);
            entity.HasIndex(account => new { account.OrganizationId, account.ProjectId }).IsUnique();
            entity.HasIndex(account => account.RelationshipManagerUserId);
            entity.HasIndex(account => account.PromotionStatus);
            entity.HasOne(account => account.Organization).WithMany().HasForeignKey(account => account.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(account => account.Project).WithMany().HasForeignKey(account => account.ProjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(account => account.RelationshipManager).WithMany().HasForeignKey(account => account.RelationshipManagerUserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ClientFollowUp>(entity =>
        {
            entity.HasKey(followUp => followUp.Id);
            entity.HasOne(followUp => followUp.ClientAccount).WithMany(account => account.FollowUps).HasForeignKey(followUp => followUp.ClientAccountId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(followUp => followUp.RecordedByUser).WithMany().HasForeignKey(followUp => followUp.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        // Ticket numbers are handed out from one counter row per month, so two tickets
        // created at the same moment can never receive the same number.
        builder.Entity<TicketNumberCounter>(entity =>
        {
            entity.ToTable("TicketNumberCounters");
            entity.HasKey(counter => counter.Period);
            entity.Property(counter => counter.Period).HasMaxLength(20);
        });

        // 11. SystemSettings
        builder.Entity<SystemSetting>(entity =>
        {
            entity.HasKey(s => s.Key);
            entity.Property(s => s.Key).HasMaxLength(150);
            entity.Property(s => s.Value).IsRequired().HasMaxLength(500);
            entity.Property(s => s.UpdatedBy).HasMaxLength(450);
        });

        // 12. Tickets
        builder.Entity<Ticket>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.TicketNumber).IsRequired().HasMaxLength(50);
            entity.Property(t => t.Title).IsRequired().HasMaxLength(200);
            entity.Property(t => t.Description).IsRequired().HasMaxLength(4000);
            entity.Property(t => t.ResolutionSummary).HasMaxLength(2000);

            entity.HasOne(t => t.Organization)
                  .WithMany()
                  .HasForeignKey(t => t.OrganizationId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.Project)
                  .WithMany()
                  .HasForeignKey(t => t.ProjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.ProjectModule)
                  .WithMany()
                  .HasForeignKey(t => t.ProjectModuleId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.ContactPerson)
                  .WithMany()
                  .HasForeignKey(t => t.ContactPersonId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.AssignedToUser)
                  .WithMany()
                  .HasForeignKey(t => t.AssignedToUserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.EscalatedFromFeedback)
                  .WithOne(f => f.EscalatedTicket)
                  .HasForeignKey<Ticket>(t => t.EscalatedFromFeedbackId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(t => t.TicketNumber).IsUnique();
            entity.HasIndex(t => t.OrganizationId);
            entity.HasIndex(t => t.ProjectId);
            entity.HasIndex(t => t.AssignedToUserId);
            entity.HasIndex(t => t.Status);
            entity.HasIndex(t => t.Priority);
            entity.HasIndex(t => t.SlaDeadline);
        });

        // 13. TicketMessages
        builder.Entity<TicketMessage>(entity =>
        {
            entity.HasKey(tm => tm.Id);
            entity.Property(tm => tm.Message).IsRequired().HasMaxLength(4000);
            entity.Property(tm => tm.AttachmentUrl).HasMaxLength(1000);

            entity.HasOne(tm => tm.Ticket)
                  .WithMany(t => t.Messages)
                  .HasForeignKey(tm => tm.TicketId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(tm => tm.SenderUser)
                  .WithMany()
                  .HasForeignKey(tm => tm.SenderUserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(tm => tm.TicketId);
        });

        // 14. Campaigns
        builder.Entity<Campaign>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Title).IsRequired().HasMaxLength(150);
            entity.Property(c => c.TargetRegion).IsRequired().HasMaxLength(100);
            entity.Property(c => c.Description).HasMaxLength(1000);
            entity.HasIndex(c => c.Status);
            entity.HasIndex(c => c.StartDate);
        });

        // 15. Leads & Opportunities
        builder.Entity<Lead>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.Property(l => l.FullName).IsRequired().HasMaxLength(120);
            entity.Property(l => l.OrganizationName).IsRequired().HasMaxLength(150);
            entity.Property(l => l.Email).IsRequired().HasMaxLength(100);
            entity.Property(l => l.PhoneNumber).IsRequired().HasMaxLength(30);
            entity.Property(l => l.Region).IsRequired().HasMaxLength(100);
            entity.Property(l => l.InterestedModules).HasMaxLength(500);
            entity.Property(l => l.Notes).HasMaxLength(2000);
            entity.Property(l => l.LostReason).HasMaxLength(500);

            entity.HasOne(l => l.Campaign)
                  .WithMany(c => c.Leads)
                  .HasForeignKey(l => l.CampaignId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(l => l.ConvertedOrganization)
                  .WithMany()
                  .HasForeignKey(l => l.ConvertedOrganizationId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(l => l.AssignedSalesUser)
                  .WithMany()
                  .HasForeignKey(l => l.AssignedSalesUserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(l => l.ExistingOrganization)
                  .WithMany()
                  .HasForeignKey(l => l.ExistingOrganizationId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(l => l.Project)
                  .WithMany()
                  .HasForeignKey(l => l.ProjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(l => l.Stage);
            entity.HasIndex(l => l.Source);
            entity.HasIndex(l => l.CampaignId);
            entity.HasIndex(l => l.AssignedSalesUserId);
            entity.HasIndex(l => l.ConvertedOrganizationId);
        });

        // 16. PortalServiceRequests
        builder.Entity<PortalServiceRequest>(entity =>
        {
            entity.HasKey(psr => psr.Id);
            entity.Property(psr => psr.Title).IsRequired().HasMaxLength(150);
            entity.Property(psr => psr.Description).IsRequired().HasMaxLength(2000);
            entity.Property(psr => psr.ReviewNotes).HasMaxLength(1000);

            entity.HasOne(psr => psr.Organization)
                  .WithMany()
                  .HasForeignKey(psr => psr.OrganizationId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(psr => psr.Project)
                  .WithMany()
                  .HasForeignKey(psr => psr.ProjectId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(psr => psr.SubmittedByUser)
                  .WithMany()
                  .HasForeignKey(psr => psr.SubmittedByUserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(psr => psr.GeneratedLead)
                  .WithMany()
                  .HasForeignKey(psr => psr.GeneratedLeadId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(psr => psr.OrganizationId);
            entity.HasIndex(psr => psr.ProjectId);
            entity.HasIndex(psr => psr.SubmittedByUserId);
            entity.HasIndex(psr => psr.Status);
        });

        // Soft delete: deactivated records stay in the database for audit but are
        // excluded from normal queries.
        builder.Entity<ApplicationUser>().HasQueryFilter(user => user.IsActive);
        builder.Entity<Organization>().HasQueryFilter(organization => organization.IsActive);
        builder.Entity<Project>().HasQueryFilter(project => project.IsActive);
        builder.Entity<OrganizationContract>().HasQueryFilter(contract => contract.IsActive);
        builder.Entity<ProjectModule>().HasQueryFilter(module => module.IsActive);
        builder.Entity<ContactPerson>().HasQueryFilter(contact => contact.IsActive);
        builder.Entity<SupportAssignment>().HasQueryFilter(assignment => assignment.IsActive);
        builder.Entity<Campaign>().HasQueryFilter(campaign => campaign.IsActive);
        builder.Entity<WeeklySchedule>().HasQueryFilter(schedule => schedule.IsActive);
        builder.Entity<ScheduleItem>().HasQueryFilter(item => item.IsActive);
    }
}
