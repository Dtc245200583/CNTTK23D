using Microsoft.EntityFrameworkCore;

public sealed class TicketDbContext(DbContextOptions<TicketDbContext> options) : DbContext(options)
{
    public DbSet<TicketEntity> Tickets => Set<TicketEntity>();
    public DbSet<TicketChangeEntity> TicketChanges => Set<TicketChangeEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var tickets = modelBuilder.Entity<TicketEntity>();
        tickets.ToTable("Tickets");
        tickets.HasKey(ticket => ticket.TicketNumber);
        tickets.Property(ticket => ticket.TicketNumber).ValueGeneratedOnAdd();
        tickets.HasIndex(ticket => ticket.Id).IsUnique();
        tickets.HasIndex(ticket => ticket.RequesterId);
        tickets.HasIndex(ticket => ticket.Status);
        tickets.Property(ticket => ticket.RequesterName).HasMaxLength(120).IsRequired();
        tickets.Property(ticket => ticket.Subject).HasMaxLength(200).IsRequired();
        tickets.Property(ticket => ticket.Description).HasMaxLength(10_000).IsRequired();
        tickets.Property(ticket => ticket.Team).HasMaxLength(120);
        tickets.Property(ticket => ticket.Assignee).HasMaxLength(120);
        tickets.Property(ticket => ticket.Version).IsConcurrencyToken();
        tickets.HasMany(ticket => ticket.History)
            .WithOne()
            .HasForeignKey(change => change.TicketNumber)
            .OnDelete(DeleteBehavior.Cascade);

        var changes = modelBuilder.Entity<TicketChangeEntity>();
        changes.ToTable("TicketChanges");
        changes.HasKey(change => change.Id);
        changes.HasIndex(change => new { change.TicketNumber, change.OccurredAt });
        changes.Property(change => change.Action).HasMaxLength(80).IsRequired();
        changes.Property(change => change.FieldName).HasMaxLength(80);
        changes.Property(change => change.OldValue).HasMaxLength(1_000);
        changes.Property(change => change.NewValue).HasMaxLength(1_000);
        changes.Property(change => change.Reason).HasMaxLength(1_000);
    }
}

public sealed class TicketEntity
{
    public long TicketNumber { get; set; }
    public Guid Id { get; set; }
    public Guid RequesterId { get; set; }
    public string RequesterName { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Description { get; set; } = "";
    public int Priority { get; set; }
    public int Status { get; set; }
    public string? Team { get; set; }
    public string? Assignee { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int Version { get; set; }
    public List<TicketChangeEntity> History { get; set; } = [];
}

public sealed class TicketChangeEntity
{
    public Guid Id { get; set; }
    public long TicketNumber { get; set; }
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = "";
    public string? FieldName { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}

public sealed record TicketPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public bool HasMore => Page * PageSize < TotalCount;
}
