using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Kho_Học_Liệu.Models;

public sealed class AdminCheckAccessResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("isAdmin")]
    public bool IsAdmin { get; set; }
}

public sealed class AdminUserSummary
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("uid")]
    public string Uid { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("account_id")]
    public string AccountId { get; set; } = string.Empty;

    [JsonPropertyName("fullname")]
    public string Fullname { get; set; } = string.Empty;

    [JsonPropertyName("class")]
    public string ClassName { get; set; } = string.Empty;

    [JsonPropertyName("avatar")]
    public int Avatar { get; set; }

    [JsonPropertyName("avatarUrl")]
    public string AvatarUrl { get; set; } = string.Empty;

    [JsonPropertyName("role")]
    public string Role { get; set; } = "Học sinh";

    [JsonPropertyName("isAdmin")]
    public bool IsAdmin { get; set; }

    [JsonPropertyName("spent")]
    public long Spent { get; set; }
}

public sealed class AdminDataResponse
{
    [JsonPropertyName("users")]
    public List<AdminUserSummary> Users { get; set; } = new();

    [JsonPropertyName("orders")]
    public List<PrintOrder> Orders { get; set; } = new();
}

public sealed class AdminUserDetailProfile
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("uid")]
    public string Uid { get; set; } = string.Empty;

    [JsonPropertyName("account_id")]
    public string AccountId { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("fullname")]
    public string Fullname { get; set; } = string.Empty;

    [JsonPropertyName("class")]
    public string ClassName { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("avatar")]
    public int Avatar { get; set; }

    [JsonPropertyName("avatarUrl")]
    public string AvatarUrl { get; set; } = string.Empty;

    [JsonPropertyName("createdAt")]
    public string CreatedAt { get; set; } = string.Empty;

    [JsonPropertyName("voucher")]
    public int Voucher { get; set; }

    [JsonPropertyName("mustChangePassword")]
    public bool MustChangePassword { get; set; }

    [JsonPropertyName("spent")]
    public long Spent { get; set; }
}

public sealed class AdminUserDetailResponse
{
    [JsonPropertyName("profile")]
    public AdminUserDetailProfile? Profile { get; set; }

    [JsonPropertyName("loginHistory")]
    public List<string> LoginHistory { get; set; } = new();

    [JsonPropertyName("downloadHistory")]
    public List<DownloadHistoryItem> DownloadHistory { get; set; } = new();

    [JsonPropertyName("orders")]
    public List<PrintOrder> Orders { get; set; } = new();
}

public sealed class RoleUpdateRequest
{
    [JsonPropertyName("role")]
    public string Role { get; set; } = "admin";

    [JsonPropertyName("isAdmin")]
    public bool? IsAdmin { get; set; }
}

public sealed class RoleUpdateResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;

    [JsonPropertyName("isAdmin")]
    public bool IsAdmin { get; set; }
}

public sealed class VoucherAddRequest
{
    [JsonPropertyName("amount")]
    public int Amount { get; set; }
}

public sealed class VoucherResponse
{
    [JsonPropertyName("voucher")]
    public int Voucher { get; set; }
}

public sealed class BatchDownloadRequest
{
    [JsonPropertyName("codes")]
    public List<string> Codes { get; set; } = new();
}

public sealed class BackupResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("file")]
    public string File { get; set; } = string.Empty;

    [JsonPropertyName("dir")]
    public string Dir { get; set; } = string.Empty;
}
