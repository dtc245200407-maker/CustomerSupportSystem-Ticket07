using System.Text.Json.Serialization;
using Support.Contracts;

var builder = WebApplication.CreateBuilder(args);

// Cấu hình JSON để Enum hiển thị dạng chữ (New, Assigned, High...) cho dễ đọc trên Postman
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

var app = builder.Build();

// Dữ liệu lưu tạm trong bộ nhớ (Tuần 1)
var tickets = new List<TicketDto>();

// Kiểm tra API hoạt động
app.MapGet("/", () => Results.Ok(new { Service = "Support.Api", Status = "Running" }));

// 1. POST /tickets - Tạo yêu cầu hỗ trợ mới
app.MapPost("/tickets", (CreateTicketRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.UserId) || string.IsNullOrWhiteSpace(request.Content))
    {
        return Results.BadRequest(new ApiError(
            "INVALID_TICKET",
            "UserId va Content khong duoc de trong."
        ));
    }

    var now = DateTime.UtcNow;
    var ticketId = Guid.NewGuid();
    var initialHistory = new List<TicketHistoryDto>
    {
        new(Guid.NewGuid(), TicketStatus.New, TicketStatus.New, null, "Tao yeu cau ho tro moi", now)
    };

    var ticket = new TicketDto(
        Id: ticketId,
        UserId: request.UserId.Trim(),
        Content: request.Content.Trim(),
        Priority: request.Priority,
        AssignedTo: null,
        Status: TicketStatus.New,
        CreatedAt: now,
        UpdatedAt: now,
        History: initialHistory
    );

    tickets.Add(ticket);
    return Results.Created($"/tickets/{ticket.Id}", ticket);
});

// 2. GET /tickets - Tra cứu danh sách yêu cầu
app.MapGet("/tickets", () => Results.Ok(tickets.OrderByDescending(t => t.CreatedAt)));

// 3. GET /tickets/{id} - Xem chi tiết yêu cầu
app.MapGet("/tickets/{id:guid}", (Guid id) =>
{
    var ticket = tickets.FirstOrDefault(t => t.Id == id);
    if (ticket is null)
    {
        return Results.NotFound(new ApiError("TICKET_NOT_FOUND", $"Khong tim thay ticket voi id: {id}"));
    }
    return Results.Ok(ticket);
});

// 4. PATCH /tickets/{id}/status - Cập nhật trạng thái / người xử lý và lưu lịch sử
app.MapPatch("/tickets/{id:guid}/status", (Guid id, UpdateTicketStatusRequest request) =>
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
    return Results.Ok(updatedTicket);
});

// 5. GET /users/{userId}/tickets - Tra cứu danh sách ticket của một người dùng
app.MapGet("/users/{userId}/tickets", (string userId) =>
{
    var userTickets = tickets
        .Where(t => string.Equals(t.UserId, userId, StringComparison.OrdinalIgnoreCase))
        .OrderByDescending(t => t.CreatedAt)
        .ToList();

    return Results.Ok(userTickets);
});

app.Run();