using System.Text.RegularExpressions;
using Support.Contracts;

namespace Support.Api;

public record GraphqlRequest(string Query);

public class SimpleGraphqlExecutor
{
    private static readonly HashSet<string> SupportedFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "id",
        "userId",
        "content",
        "priority",
        "assignedTo",
        "status",
        "createdAt",
        "updatedAt"
    };

    public (bool Success, object Payload) Execute(string? query, IEnumerable<TicketDto> tickets)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return (false, new
            {
                errors = new[] { new { message = "Query khong duoc de trong." } }
            });
        }

        // Bắt nội dung bên trong: tickets { ... }
        var match = Regex.Match(query, @"tickets\s*\{([^}]+)\}", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return (false, new
            {
                errors = new[] { new { message = "Cu phap khong hop le. Vi du dung: { tickets { id content status } }" } }
            });
        }

        var fieldsRaw = match.Groups[1].Value;
        var requestedFields = fieldsRaw
            .Split([' ', '\r', '\n', '\t', ','], StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (requestedFields.Count == 0)
        {
            return (false, new
            {
                errors = new[] { new { message = "Phai chon it nhat mot truong du lieu." } }
            });
        }

        var invalidFields = requestedFields.Where(f => !SupportedFields.Contains(f)).ToList();
        if (invalidFields.Count > 0)
        {
            return (false, new
            {
                errors = new[]
                {
                    new
                    {
                        message = $"Truong khong duoc ho tro: {string.Join(", ", invalidFields)}. " +
                                  $"Cac truong hop le: {string.Join(", ", SupportedFields)}"
                    }
                }
            });
        }

        var resultList = tickets
            .OrderByDescending(t => t.CreatedAt)
            .Select(ticket => ShapeTicket(ticket, requestedFields))
            .ToList();

        return (true, new
        {
            data = new { tickets = resultList }
        });
    }

    private static Dictionary<string, object?> ShapeTicket(TicketDto ticket, List<string> fields)
    {
        var shaped = new Dictionary<string, object?>();
        foreach (var field in fields)
        {
            switch (field.ToLowerInvariant())
            {
                case "id":
                    shaped["id"] = ticket.Id;
                    break;
                case "userid":
                    shaped["userId"] = ticket.UserId;
                    break;
                case "content":
                    shaped["content"] = ticket.Content;
                    break;
                case "priority":
                    shaped["priority"] = ticket.Priority.ToString();
                    break;
                case "assignedto":
                    shaped["assignedTo"] = ticket.AssignedTo;
                    break;
                case "status":
                    shaped["status"] = ticket.Status.ToString();
                    break;
                case "createdat":
                    shaped["createdAt"] = ticket.CreatedAt;
                    break;
                case "updatedat":
                    shaped["updatedAt"] = ticket.UpdatedAt;
                    break;
            }
        }
        return shaped;
    }
}