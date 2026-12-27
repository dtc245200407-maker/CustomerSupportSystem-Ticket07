using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR.Client;
using Support.Contracts;

var baseUrl = "https://localhost:7009";

// Bỏ qua kiểm tra chứng chỉ SSL dev nếu cần khi gọi từ Console
using var httpHandler = new HttpClientHandler
{
    ServerCertificateCustomValidationCallback = (_, _, _, _) => true
};
using var httpClient = new HttpClient(httpHandler) { BaseAddress = new Uri(baseUrl) };

var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
jsonOptions.Converters.Add(new JsonStringEnumConverter());

// 1. Tạo kết nối SignalR tới /hubs/tickets
var connection = new HubConnectionBuilder()
    .WithUrl($"{baseUrl}/hubs/tickets", options =>
    {
        options.HttpMessageHandlerFactory = _ => new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true
        };
    })
    .WithAutomaticReconnect()
    .Build();

// 2. Đăng ký handler nhận thông báo trước khi StartAsync
connection.On<TicketStatusChangedNotification>("TicketStatusChanged", msg =>
{
    Console.WriteLine();
    Console.WriteLine("[SignalR] Nhan cap nhat realtime:");
    Console.WriteLine($"  - TicketId : {msg.TicketId}");
    Console.WriteLine($"  - Trang thai: {msg.FromStatus} -> {msg.ToStatus}");
    Console.WriteLine($"  - Nguoi xu ly: {msg.AssignedTo ?? "(chua gan)"}");
    Console.WriteLine($"  - Ghi chu  : {msg.Note}");
});

connection.Reconnecting += error =>
{
    Console.WriteLine("[SignalR] Dang thu ket noi lai...");
    return Task.CompletedTask;
};

await connection.StartAsync();
Console.WriteLine("Da ket noi SignalR toi " + baseUrl + "/hubs/tickets");

// 3. Tạo 1 ticket mới qua REST API
var createRequest = new CreateTicketRequest(
    UserId: "dtc245200407",
    Content: "Test thong bao realtime SignalR Tuan 2",
    Priority: TicketPriority.High
);

var response = await httpClient.PostAsJsonAsync("/tickets", createRequest);
response.EnsureSuccessStatusCode();

var createdTicket = await response.Content.ReadFromJsonAsync<TicketDto>(jsonOptions);
if (createdTicket is null)
{
    Console.WriteLine("Khong doc duoc ticket vua tao.");
    return;
}

Console.WriteLine($"Da tao ticket moi: {createdTicket.Id}");
Console.WriteLine($"Trang thai ban dau (REST): {createdTicket.Status}");

// 4. Tham gia group theo ticketId để nghe thông báo riêng cho ticket này
await connection.InvokeAsync("WatchTicket", createdTicket.Id.ToString());
Console.WriteLine($"Dang theo doi group ticket:{createdTicket.Id}");
Console.WriteLine("Hay dung Postman goi PATCH /tickets/" + createdTicket.Id + "/status de xem thong bao!");
Console.WriteLine("Nhan Enter de thoat...");
Console.ReadLine();