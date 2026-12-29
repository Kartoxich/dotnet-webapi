using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RegistrationChallenge> RegistrationChallenges => Set<RegistrationChallenge>();
    public DbSet<LoginChallenge> LoginChallenges => Set<LoginChallenge>();

    public async Task<T> InTransactionAsync<T>(
        Func<CancellationToken, Task<T>> work,
        CancellationToken ct
    )
    {
        await using IDbContextTransaction tx = await Database.BeginTransactionAsync(ct);

        T result = await work(ct);

        await tx.CommitAsync(ct);
        return result;
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.ToTable("users");
            e.Property(user => user.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(user => user.Email).HasColumnName("email");
            e.Property(user => user.PasswordHash).HasColumnName("password_hash");
            e.Property(user => user.Status)
                .HasConversion(
                    status => status.ToColumn(),
                    s => UserStatusExtensions.FromColumn(s))
                .HasColumnName("status").HasDefaultValueSql($"'{UserStatus.Pending.ToColumn()}'");
            e.Property(user => user.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
            e.Property(user => user.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
            e.HasIndex(user => user.Email).IsUnique().HasDatabaseName("ix_users_email");
            e.ToTable("users", t => t.HasCheckConstraint(
                "ck_users_status", "status IN ('pending', 'active', 'blocked', 'deleting', 'deleted')")
            );
        });

        b.Entity<RegistrationChallenge>(e =>
        {
            e.ToTable("registration_challenges");
            e.Property(registrationChallenge => registrationChallenge.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(registrationChallenge => registrationChallenge.UserId).HasColumnName("user_id");
            e.Property(registrationChallenge => registrationChallenge.SecretHash).HasColumnName("secret_hash");
            e.Property(registrationChallenge => registrationChallenge.Method)
                .HasConversion(
                    method => method.ToColumn(),
                    s => ChallengeMethodExtensions.FromColumn(s))
                .HasColumnName("method").HasDefaultValueSql($"'{ChallengeMethod.Otp.ToColumn()}'");
            e.Property(registrationChallenge => registrationChallenge.Attempts).HasColumnName("attempts").HasDefaultValue(0);
            e.Property(registrationChallenge => registrationChallenge.ExpiresAt).HasColumnName("expires_at");
            e.Property(registrationChallenge => registrationChallenge.LastSentAt).HasColumnName("last_sent_at").HasDefaultValueSql("now()");
            e.Property(registrationChallenge => registrationChallenge.ConsumedAt).HasColumnName("consumed_at");

            e.HasOne<User>()
                .WithMany()
                .HasForeignKey(registrationChallenge => registrationChallenge.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(rc => rc.UserId)
                .IsUnique()
                .HasFilter("consumed_at IS NULL");
            e.ToTable("registration_challenges", rc => rc.HasCheckConstraint(
                "ck_challenges_method", "method IN ('otp', 'magic_link')"));
        });

        b.Entity<LoginChallenge>(e =>
        {
            e.Property(lc => lc.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(lc => lc.UserId).HasColumnName("user_id");
            e.Property(lc => lc.SecretHash).HasColumnName("secret_hash");
            e.Property(lc => lc.Method)
                .HasConversion(
                    method => method.ToColumn(),
                    s => ChallengeMethodExtensions.FromColumn(s))
                .HasColumnName("method").HasDefaultValueSql($"'{ChallengeMethod.Otp.ToColumn()}'");
            e.Property(lc => lc.Attempts).HasColumnName("attempts").HasDefaultValue(0);
            e.Property(lc => lc.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
            e.Property(lc => lc.LastSentAt).HasColumnName("last_sent_at").HasDefaultValueSql("now()");
            e.Property(lc => lc.ConsumedAt).HasColumnName("consumed_at");
            e.Property(lc => lc.ConsumedReason)
                .HasConversion(
                    reason => reason!.Value.ToColumn(),
                    s => LoginChallengeConsumedReasonExtensions.FromColumn(s))
                .HasColumnName("consumed_reason");
            e.Property(lc => lc.Version)
                .HasColumnName("xmin")
                .HasColumnType("xid")
                .ValueGeneratedOnAddOrUpdate()
                .IsConcurrencyToken();

            e.HasOne<User>()
                .WithMany()
                .HasForeignKey(lc => lc.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(lc => lc.UserId)
                .IsUnique()
                .HasFilter("consumed_at IS NULL")
                .HasDatabaseName("ux_login_challenges_user_live");

            e.ToTable("login_challenges", t =>
            {
                t.HasCheckConstraint("ck_login_challenges_method", "method IN ('otp', 'magic_link')");
                t.HasCheckConstraint("ck_login_challenges_consumed_reason",
                    "consumed_reason IN ('confirmed', 'replaced', 'attempts_exhausted', 'user_inactive')");
                t.HasCheckConstraint("ck_login_challenges_consumed_pair",
                    "(consumed_at IS NULL) = (consumed_reason IS NULL)");
            });
        });
    }
}
