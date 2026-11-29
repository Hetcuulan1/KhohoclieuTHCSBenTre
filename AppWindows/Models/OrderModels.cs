using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Kho_Học_Liệu.Models;

public sealed class OrderItem
{
    [JsonPropertyName("subject")]
    public string Subject { get; set; } = string.Empty;

    [JsonPropertyName("qty")]
    public int Qty { get; set; } = 1;

    [JsonPropertyName("type")]
    public string Type { get; set; } = "NB";

    [JsonPropertyName("price")]
    public long Price { get; set; }
}

public sealed class OrderFileMeta
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("stored")]
    public string Stored { get; set; } = string.Empty;

    [JsonPropertyName("size")]
    public long Size { get; set; }
}

public sealed class OrderQueueInfo
{
    [JsonPropertyName("ahead")]
    public int Ahead { get; set; }

    [JsonPropertyName("etaAt")]
    public string? EtaAt { get; set; }
}

public sealed class PrintOrder
{
    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "general";

    [JsonPropertyName("createdAt")]
    public string CreatedAt { get; set; } = string.Empty;

    [JsonPropertyName("updatedAt")]
    public string? UpdatedAt { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = "pending";

    [JsonPropertyName("doneAt")]
    public string? DoneAt { get; set; }

    [JsonPropertyName("printDay")]
    public string? PrintDay { get; set; }

    [JsonPropertyName("forTomorrow")]
    public bool ForTomorrow { get; set; }

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("userId")]
    public string UserId { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("cls")]
    public string Cls { get; set; } = string.Empty;

    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("note")]
    public string Note { get; set; } = string.Empty;

    [JsonPropertyName("phao")]
    public bool Phao { get; set; }

    [JsonPropertyName("items")]
    public List<OrderItem>? Items { get; set; }

    [JsonPropertyName("libFiles")]
    public List<string>? LibFiles { get; set; }

    [JsonPropertyName("libPaths")]
    public List<string>? LibPaths { get; set; }

    [JsonPropertyName("pickupTime")]
    public string? PickupTime { get; set; }

    [JsonPropertyName("subtotal")]
    public long? Subtotal { get; set; }

    [JsonPropertyName("discount")]
    public long Discount { get; set; }

    [JsonPropertyName("total")]
    public long? Total { get; set; }

    [JsonPropertyName("qty")]
    public int? Qty { get; set; }

    [JsonPropertyName("files")]
    public List<OrderFileMeta>? Files { get; set; }

    [JsonPropertyName("queue")]
    public OrderQueueInfo? Queue { get; set; }

    [JsonIgnore]
    public string NormalizedCode => Code.TrimStart('#');

    [JsonIgnore]
    public bool IsPending => string.Equals(Status, "pending", System.StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public bool IsDone => string.Equals(Status, "done", System.StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public bool IsCustom => string.Equals(Kind, "custom", System.StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public string DisplayTotal => Total.HasValue ? $"{Total.Value:N0} đ" : "Chờ báo giá";

    [JsonIgnore]
    public string DisplayStatus => IsDone ? "Đã hoàn thành" : "Đang xử lý";
}

public sealed class CreateOrderRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("cls")]
    public string Cls { get; set; } = string.Empty;

    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("note")]
    public string Note { get; set; } = string.Empty;

    [JsonPropertyName("phao")]
    public bool Phao { get; set; }

    [JsonPropertyName("items")]
    public List<OrderItem> Items { get; set; } = new();

    [JsonPropertyName("libFiles")]
    public List<string> LibFiles { get; set; } = new();

    [JsonPropertyName("libPaths")]
    public List<string> LibPaths { get; set; } = new();

    [JsonPropertyName("pickupTime")]
    public string PickupTime { get; set; } = string.Empty;
}

public sealed class OrderResponse
{
    [JsonPropertyName("order")]
    public PrintOrder? Order { get; set; }

    [JsonPropertyName("voucher")]
    public int? Voucher { get; set; }
}

public sealed class OrdersListResponse
{
    [JsonPropertyName("orders")]
    public List<PrintOrder> Orders { get; set; } = new();
}

public sealed class OrdersStatusRequest
{
    [JsonPropertyName("codes")]
    public List<string> Codes { get; set; } = new();
}

public sealed class OrdersStatusResponse
{
    [JsonPropertyName("statuses")]
    public Dictionary<string, string> Statuses { get; set; } = new();

    [JsonPropertyName("queues")]
    public Dictionary<string, OrderQueueInfo?> Queues { get; set; } = new();
}

public sealed class SubjectDraftItem
{
    [JsonPropertyName("on")]
    public bool On { get; set; }

    [JsonPropertyName("qty")]
    public string Qty { get; set; } = "1";

    [JsonPropertyName("type")]
    public string Type { get; set; } = "NB";
}

public sealed class GeneralOrderDraft
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("cls")]
    public string Cls { get; set; } = string.Empty;

    [JsonPropertyName("note")]
    public string Note { get; set; } = string.Empty;

    [JsonPropertyName("phao")]
    public bool Phao { get; set; }
}

public sealed class CustomOrderDraft
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("cls")]
    public string Cls { get; set; } = string.Empty;

    [JsonPropertyName("qty")]
    public string Qty { get; set; } = "1";

    [JsonPropertyName("note")]
    public string Note { get; set; } = string.Empty;

    [JsonPropertyName("phao")]
    public bool Phao { get; set; }
}

public sealed class PrintDraft
{
    [JsonPropertyName("subjects")]
    public Dictionary<string, SubjectDraftItem> Subjects { get; set; } = new();

    [JsonPropertyName("g")]
    public GeneralOrderDraft G { get; set; } = new();

    [JsonPropertyName("c")]
    public CustomOrderDraft C { get; set; } = new();

    [JsonPropertyName("at")]
    public long At { get; set; }
}

public sealed class LimitErrorDetail
{
    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = string.Empty;

    [JsonPropertyName("orderCode")]
    public string OrderCode { get; set; } = string.Empty;

    [JsonPropertyName("pendingCodes")]
    public List<string> PendingCodes { get; set; } = new();

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}

public sealed class PricesResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("prices")]
    public Dictionary<string, int> Prices { get; set; } = new();

    [JsonPropertyName("formatted")]
    public Dictionary<string, string> Formatted { get; set; } = new();
}
