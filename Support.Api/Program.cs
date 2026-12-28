using System.Text.Json.Serialization;
using Grpc.Net.Client;
using Microsoft.AspNetCore.SignalR;
using Support.Api;
using Support.Contracts;
using Triage.GrpcService;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Đăng ký SignalR
builder.Services.AddSignalR();

var app = builder.Build();

var tickets = new List<TicketDto>();

app.MapGet("/", () => Results.Ok(new { Service = "Support.Api", Status = "Running", Hub = "/hubs/tickets" }));

// Ánh xạ SignalR Hub
app.MapHub<TicketHub>("/hubs/tickets");

// 1. POST /tickets
app.MapPost("/tickets", async (CreateTicketRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.UserId) || string.IsNullOrWhiteSpace(request.Content))
    {
        return Results.BadRequest(new ApiError(
            "INVALID_TICKET",
            "UserId va Content khong duoc de trong."
        ));
    }

    using var channel = GrpcChannel.ForAddress("https://localhost:7163");
    var triageClient = new TicketTriage.TicketTriageClient(channel);
    var triageResult = await triageClient.AnalyzeTicketAsync(new TriageRequest
    {
        Content = request.Content.Trim()
    });

    var autoAssignedTeam = triageResult.AssignedTeam;
    var finalPriority = triageResult.SuggestedPriority.ToLowerInvariant() switch
    {
        "urgent" or "high" => TicketPriority.High,
        "medium" => TicketPriority.Medium,
        "low" => TicketPriority.Low,
        _ => request.Priority
    };
    var triageNote = triageResult.Reason;

    var now = DateTime.UtcNow;
    var ticketId = Guid.NewGuid();
    var initialHistory = new List<TicketHistoryDto>
    {
        new(Guid.NewGuid(), TicketStatus.New, TicketStatus.New, autoAssignedTeam, triageNote, now)
    };

    var ticket = new TicketDto(
        Id: ticketId,
        UserId: request.UserId.Trim(),
        Content: request.Content.Trim(),
        Priority: finalPriority,
        AssignedTo: autoAssignedTeam,
        Status: TicketStatus.New,
        CreatedAt: now,
        UpdatedAt: now,
        History: initialHistory
    );

    tickets.Add(ticket);
    return Results.Created($"/tickets/{ticket.Id}", ticket);
});

// 2. GET /tickets
app.MapGet("/tickets", () => Results.Ok(tickets.OrderByDescending(t => t.CreatedAt)));

// 3. GET /tickets/{id}
app.MapGet("/tickets/{id:guid}", (Guid id) =>
{
    var ticket = tickets.FirstOrDefault(t => t.Id == id);
    if (ticket is null)
    {
        return Results.NotFound(new ApiError("TICKET_NOT_FOUND", $"Khong tim thay ticket voi id: {id}"));
    }
    return Results.Ok(ticket);
});

// 4. PATCH /tickets/{id}/status - Cập nhật trạng thái và đẩy thông báo SignalR realtime
app.MapPatch("/tickets/{id:guid}/status", async (
    Guid id,
    UpdateTicketStatusRequest request,
    IHubContext<TicketHub> hubContext) =>
{
    var index = tickets.FindIndex(t => t.Id == id);
    if (index == -1)
    {
        return Results.NotFound(new ApiError("TICKET_NOT_FOUND", $"Khong tim thay ticket voi id: {id}"));
    }

    var oldTicket = tickets[index];
    var now = DateTime.UtcNow;
    var newAssignedTo = request.AssignedTo ?? oldTicket.AssignedTo;
    var note = string.IsNullOrWhiteSpace(request.Note)
        ? $"Cap nhat trang thai tu {oldTicket.Status} sang {request.Status}"
        : request.Note.Trim();

    var history = new List<TicketHistoryDto>(oldTicket.History)
    {
        new(Guid.NewGuid(), oldTicket.Status, request.Status, newAssignedTo, note, now)
    };

    var updatedTicket = oldTicket with
    {
        Status = request.Status,
        AssignedTo = newAssignedTo,
        UpdatedAt = now,
        History = history
    };

    tickets[index] = updatedTicket;

    // Đẩy thông báo realtime tới đúng group của ticket
    var notification = new TicketStatusChangedNotification(
        TicketId: id,
        FromStatus: oldTicket.Status,
        ToStatus: request.Status,
        AssignedTo: newAssignedTo,
        Note: note,
        ChangedAt: now
    );

    await hubContext.Clients
        .Group(TicketHub.GetGroupName(id.ToString()))
        .SendAsync("TicketStatusChanged", notification);

    return Results.Ok(updatedTicket);
});

// 5. GET /users/{userId}/tickets
app.MapGet("/users/{userId}/tickets", (string userId) =>
{
    var userTickets = tickets
        .Where(t => string.Equals(t.UserId, userId, StringComparison.OrdinalIgnoreCase))
        .OrderByDescending(t => t.CreatedAt)
        .ToList();

    return Results.Ok(userTickets);
});
// 6. POST /graphql - Truy van linh hoat ticket theo dung truong can lay (Tuan 3 - Chuong 4)
var graphqlExecutor = new SimpleGraphqlExecutor();

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var (success, payload) = graphqlExecutor.Execute(request.Query, tickets);
    return success ? Results.Ok(payload) : Results.BadRequest(payload);
});
app.Run();