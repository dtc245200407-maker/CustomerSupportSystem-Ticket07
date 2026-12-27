namespace Support.Contracts;

public enum TicketStatus
{
    New,
    Assigned,
    InProgress,
    Resolved
}

public enum TicketPriority
{
    Low,
    Medium,
    High
}

public record TicketHistoryDto(
    Guid Id,
    TicketStatus FromStatus,
    TicketStatus ToStatus,
    string? AssignedTo,
    string Note,
    DateTime ChangedAt
);

public record TicketDto(
    Guid Id,
    string UserId,
    string Content,
    TicketPriority Priority,
    string? AssignedTo,
    TicketStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    List<TicketHistoryDto> History
);

public record CreateTicketRequest(
    string UserId,
    string Content,
    TicketPriority Priority = TicketPriority.Medium
);

public record UpdateTicketStatusRequest(
    TicketStatus Status,
    string? AssignedTo = null,
    string? Note = null
);

public record ApiError(string Code, string Message);
public record TicketStatusChangedNotification(
    Guid TicketId,
    TicketStatus FromStatus,
    TicketStatus ToStatus,
    string? AssignedTo,
    string Note,
    DateTime ChangedAt
);