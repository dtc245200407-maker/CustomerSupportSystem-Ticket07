using Grpc.Core;

namespace Triage.GrpcService.Services;

public class TriageService : TicketTriage.TicketTriageBase
{
    public override Task<TriageReply> AnalyzeTicket(TriageRequest request, ServerCallContext context)
    {
        var text = (request.Content ?? string.Empty).ToLowerInvariant();

        string priority;
        string team;
        string reason;

        if (text.Contains("sập") || text.Contains("mất mạng") || text.Contains("khẩn") || text.Contains("urgent"))
        {
            priority = "Urgent";
            team = "Nhom Ky Thuat Cap Cuu";
            reason = "Phat hien tu khoa su co nghiem trong.";
        }
        else if (text.Contains("lỗi") || text.Contains("error") || text.Contains("không đăng nhập") || text.Contains("hỏng"))
        {
            priority = "High";
            team = "Nhom Ky Thuat 1";
            reason = "Yeu cau lien quan den loi he thong/chuc nang.";
        }
        else if (text.Contains("thanh toán") || text.Contains("hóa đơn") || text.Contains("tiền"))
        {
            priority = "Medium";
            team = "Nhom Ke Toan & Thanh Toan";
            reason = "Yeu cau lien quan den thanh toan/hoa don.";
        }
        else
        {
            priority = "Low";
            team = "Nhom Cham Soc Khach Hang";
            reason = "Yeu cau ho tro thong thuong.";
        }

        return Task.FromResult(new TriageReply
        {
            SuggestedPriority = priority,
            AssignedTeam = team,
            Reason = reason
        });
    }
}