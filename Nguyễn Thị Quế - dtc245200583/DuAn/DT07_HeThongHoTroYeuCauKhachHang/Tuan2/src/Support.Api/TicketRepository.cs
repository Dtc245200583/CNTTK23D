using Microsoft.EntityFrameworkCore;

public sealed class TicketRepository(TicketDbContext db)
{
    public async Task<TicketDto> CreateAsync(CreateTicketRequest request, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var ticket = new TicketEntity
        {
            Id = Guid.NewGuid(),
            RequesterId = request.RequesterId,
            RequesterName = request.RequesterName!.Trim(),
            Subject = request.Subject!.Trim(),
            Description = request.Description!.Trim(),
            Priority = (int)(request.Priority ?? TicketPriority.Normal),
            Status = (int)TicketStatus.New,
            CreatedAt = now,
            UpdatedAt = now,
            Version = 1,
            History =
            [
                new TicketChangeEntity
                {
                    Id = Guid.NewGuid(),
                    ActorId = request.RequesterId,
                    Action = "TicketCreated",
                    FieldName = "Status",
                    NewValue = TicketStatus.New.ToString(),
                    OccurredAt = now
                }
            ]
        };

        db.Tickets.Add(ticket);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(ticket);
    }

    public async Task<TicketPage<TicketSummaryDto>> ListAsync(
        Guid? requesterId = null,
        TicketStatus? status = null,
        TicketPriority? priority = null,
        string? query = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        IQueryable<TicketEntity> tickets = db.Tickets.AsNoTracking();
        if (requesterId.HasValue) tickets = tickets.Where(ticket => ticket.RequesterId == requesterId.Value);
        if (status.HasValue) tickets = tickets.Where(ticket => ticket.Status == (int)status.Value);
        if (priority.HasValue) tickets = tickets.Where(ticket => ticket.Priority == (int)priority.Value);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var search = query.Trim().ToLower();
            tickets = tickets.Where(ticket => ticket.Subject.ToLower().Contains(search));
        }

        var totalCount = await tickets.CountAsync(cancellationToken);
        var items = await tickets
            .OrderByDescending(ticket => ticket.CreatedAt)
            .ThenByDescending(ticket => ticket.TicketNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(ticket => new TicketSummaryDto(
                ticket.Id,
                ticket.TicketNumber,
                ticket.RequesterId,
                ticket.RequesterName,
                ticket.Subject,
                (TicketPriority)ticket.Priority,
                (TicketStatus)ticket.Status,
                ticket.Team,
                ticket.Assignee,
                ticket.CreatedAt,
                ticket.UpdatedAt,
                ticket.Version))
            .ToListAsync(cancellationToken);

        return new TicketPage<TicketSummaryDto>(items, page, pageSize, totalCount);
    }

    public async Task<TicketDto?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var ticket = await db.Tickets
            .AsNoTracking()
            .Include(ticket => ticket.History)
            .SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);
        return ticket is null ? null : ToDto(ticket);
    }

    public async Task<List<TicketChange>?> GetHistoryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var ticketNumber = await db.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.Id == id)
            .Select(ticket => (long?)ticket.TicketNumber)
            .SingleOrDefaultAsync(cancellationToken);
        if (ticketNumber is null) return null;

        return await db.TicketChanges
            .AsNoTracking()
            .Where(change => change.TicketNumber == ticketNumber.Value)
            .OrderBy(change => change.OccurredAt)
            .Select(change => new TicketChange(
                change.Id,
                change.ActorId,
                change.Action,
                change.FieldName,
                change.OldValue,
                change.NewValue,
                change.Reason,
                change.OccurredAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<(TicketDto? Ticket, string? ErrorCode, string? ErrorMessage)> ChangeStatusAsync(
        Guid id,
        ChangeStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var ticket = await db.Tickets
            .Include(ticket => ticket.History)
            .SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);
        if (ticket is null) return (null, "TICKET_NOT_FOUND", "Không tìm thấy yêu cầu hỗ trợ.");
        if (ticket.Version != request.ExpectedVersion)
            return (null, "VERSION_CONFLICT", "Ticket đã thay đổi; hãy tải lại trước khi thử lại.");

        var oldStatus = (TicketStatus)ticket.Status;
        if (!CanTransition(oldStatus, request.Status))
            return (null, "INVALID_STATUS_TRANSITION", $"Không thể chuyển từ {oldStatus} sang {request.Status}.");

        var now = DateTimeOffset.UtcNow;
        ticket.Status = (int)request.Status;
        ticket.UpdatedAt = now;
        ticket.Version++;
        ticket.History.Add(new TicketChangeEntity
        {
            Id = Guid.NewGuid(),
            TicketNumber = ticket.TicketNumber,
            Action = "StatusChanged",
            FieldName = "Status",
            OldValue = oldStatus.ToString(),
            NewValue = request.Status.ToString(),
            Reason = request.Reason,
            OccurredAt = now
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return (ToDto(ticket), null, null);
        }
        catch (DbUpdateConcurrencyException)
        {
            return (null, "VERSION_CONFLICT", "Ticket đã được cập nhật bởi yêu cầu khác; hãy tải lại trước khi thử lại.");
        }
    }

    private static bool CanTransition(TicketStatus current, TicketStatus next) =>
        (current, next) is (TicketStatus.New, TicketStatus.Assigned)
            or (TicketStatus.Assigned, TicketStatus.InProgress)
            or (TicketStatus.InProgress, TicketStatus.Resolved);

    private static TicketDto ToDto(TicketEntity ticket) => new(
        ticket.Id,
        ticket.TicketNumber,
        ticket.RequesterId,
        ticket.RequesterName,
        ticket.Subject,
        ticket.Description,
        (TicketPriority)ticket.Priority,
        (TicketStatus)ticket.Status,
        ticket.Team,
        ticket.Assignee,
        ticket.CreatedAt,
        ticket.UpdatedAt,
        ticket.Version,
        ticket.History
            .OrderBy(change => change.OccurredAt)
            .Select(change => new TicketChange(
                change.Id,
                change.ActorId,
                change.Action,
                change.FieldName,
                change.OldValue,
                change.NewValue,
                change.Reason,
                change.OccurredAt))
            .ToList());
}
