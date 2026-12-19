using LibraryMS.Infrastructure.Identity.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LibraryMS.Infrastructure.Identity.Contexts
{
    public class IdentityContext : IdentityDbContext<User>
    {
        public IdentityContext(DbContextOptions<IdentityContext> options) : base(options) { }

        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<StaffInvitation> StaffInvitations { get; set; }
        public DbSet<SecurityAuditEvent> SecurityAuditEvents { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.Entity<User>().ToTable("Users");
            builder.Entity<IdentityRole>().ToTable("Roles");
            builder.Entity<IdentityUserRole<string>>().ToTable("UserRoles");
            builder.Entity<IdentityUserLogin<string>>().ToTable("UserLogins");

            builder.Entity<RefreshToken>(entity =>
            {
                entity.ToTable("RefreshTokens");

                entity.HasKey(rt => rt.Id);

                entity.Property(rt => rt.Token)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.HasIndex(rt => rt.Token)
                    .IsUnique();

                entity.HasOne(rt => rt.User)
                    .WithMany()
                    .HasForeignKey(rt => rt.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<StaffInvitation>(entity =>
            {
                entity.ToTable("StaffInvitations");
                entity.HasKey(invitation => invitation.Id);
                entity.Property(invitation => invitation.TokenHash)
                    .HasMaxLength(64)
                    .IsRequired();
                entity.Property(invitation => invitation.UserId)
                    .IsRequired();
                entity.Property(invitation => invitation.InvitedByUserId)
                    .IsRequired();
                entity.HasIndex(invitation => invitation.UserId)
                    .IsUnique();
                entity.HasIndex(invitation => invitation.TokenHash)
                    .IsUnique();
                entity.HasOne(invitation => invitation.User)
                    .WithMany()
                    .HasForeignKey(invitation => invitation.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<SecurityAuditEvent>(entity =>
            {
                entity.ToTable("SecurityAuditEvents");
                entity.HasKey(auditEvent => auditEvent.Id);
                entity.Property(auditEvent => auditEvent.Action)
                    .HasMaxLength(80)
                    .IsRequired();
                entity.Property(auditEvent => auditEvent.Outcome)
                    .HasMaxLength(30)
                    .IsRequired();
                entity.Property(auditEvent => auditEvent.ActorUserId)
                    .IsRequired();
                entity.Property(auditEvent => auditEvent.TargetUserId)
                    .IsRequired();
                entity.HasIndex(auditEvent => auditEvent.OccurredAtUtc);
                entity.HasIndex(auditEvent => auditEvent.TargetUserId);
            });

        }
    }
}
