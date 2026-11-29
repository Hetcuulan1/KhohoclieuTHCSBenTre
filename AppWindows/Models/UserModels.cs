using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Kho_Học_Liệu.Models;

public sealed class UserConfig
{
    [JsonPropertyName("theme")]
    public string? Theme { get; set; }

    [JsonPropertyName("nav_state")]
    public string? NavState { get; set; }

    [JsonPropertyName("perf_mode")]
    public bool? PerfMode { get; set; }
}

public sealed class DownloadHistoryItem
{
    [JsonPropertyName("at")]
    public string At { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;
}

public sealed class User
{
    [JsonPropertyName("account_id")]
    public string AccountId { get; set; } = string.Empty;

    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("uid")]
    public string Uid { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("fullname")]
    public string Fullname { get; set; } = string.Empty;

    [JsonPropertyName("role")]
    public string Role { get; set; } = "Học sinh";

    [JsonPropertyName("isAdmin")]
    public bool? IsAdmin { get; set; }

    [JsonPropertyName("class")]
    public string ClassName { get; set; } = string.Empty;

    [JsonPropertyName("grade")]
    public int? Grade { get; set; }

    [JsonPropertyName("class_no")]
    public int? ClassNo { get; set; }

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("phoneVerified")]
    public bool PhoneVerified { get; set; }

    [JsonPropertyName("verifiedAt")]
    public string? VerifiedAt { get; set; }

    [JsonPropertyName("avatar")]
    public int Avatar { get; set; }

    [JsonPropertyName("avatar_path")]
    public string AvatarPath { get; set; } = "./avatar.png";

    [JsonPropertyName("avatarUrl")]
    public string AvatarUrl { get; set; } = string.Empty;

    [JsonPropertyName("dashboardUrl")]
    public string DashboardUrl { get; set; } = string.Empty;

    [JsonPropertyName("voucher")]
    public int Voucher { get; set; }

    [JsonPropertyName("spent")]
    public long Spent { get; set; }

    [JsonPropertyName("totalDonated")]
    public long TotalDonated { get; set; }

    [JsonPropertyName("createdAt")]
    public string CreatedAt { get; set; } = string.Empty;

    [JsonPropertyName("mustChangePassword")]
    public bool MustChangePassword { get; set; }

    [JsonPropertyName("ordersDone")]
    public int OrdersDone { get; set; }

    [JsonPropertyName("ordersPending")]
    public int OrdersPending { get; set; }

    [JsonPropertyName("config")]
    public UserConfig? Config { get; set; }

    [JsonPropertyName("token")]
    public string? Token { get; set; }

    [JsonPropertyName("loginHistory")]
    public List<string>? LoginHistory { get; set; }

    [JsonPropertyName("downloadHistory")]
    public List<DownloadHistoryItem>? DownloadHistory { get; set; }

    [JsonIgnore]
    public string EffectiveUid =>
        !string.IsNullOrWhiteSpace(Uid) ? Uid :
        !string.IsNullOrWhiteSpace(AccountId) ? AccountId : Id;

    [JsonIgnore]
    public bool IsAdminRole =>
        (IsAdmin == true) || string.Equals(Role, "admin", StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public long EffectiveTotalDonated => TotalDonated > 0 ? TotalDonated : Spent;

    [JsonIgnore]
    public string DisplayName => !string.IsNullOrWhiteSpace(Fullname) ? Fullname : Username;

    [JsonIgnore]
    public string Initials
    {
        get
        {
            var source = DisplayName.Trim();
            if (string.IsNullOrEmpty(source))
            {
                return "?";
            }

            var parts = source.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1)
            {
                return parts[0][..1].ToUpperInvariant();
            }

            return string.Concat(
                char.ToUpperInvariant(parts[0][0]),
                char.ToUpperInvariant(parts[^1][0]));
        }
    }
}

public sealed class LoginRequest
{
    [JsonPropertyName("identity")]
    public string Identity { get; set; } = string.Empty;

    [JsonPropertyName("secret")]
    public string Secret { get; set; } = string.Empty;
}

public sealed class RegisterRequest
{
    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("fullname")]
    public string Fullname { get; set; } = string.Empty;

    [JsonPropertyName("grade")]
    public int Grade { get; set; } = 9;

    [JsonPropertyName("class_no")]
    public int ClassNo { get; set; } = 1;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;

    [JsonPropertyName("passcode")]
    public string Passcode { get; set; } = string.Empty;

    [JsonPropertyName("otp_code")]
    public string OtpCode { get; set; } = string.Empty;

    [JsonPropertyName("verification_token")]
    public string VerificationToken { get; set; } = string.Empty;
}

public sealed class OtpGenerateRequest
{
    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;
}

public sealed class OtpGenerateResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("expiresIn")]
    public int ExpiresIn { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}

public sealed class OtpVerifyRequest
{
    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;
}

public sealed class OtpVerifyResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("verified")]
    public bool Verified { get; set; }

    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("verificationToken")]
    public string VerificationToken { get; set; } = string.Empty;

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}

public sealed class ChangePasswordRequest
{
    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;

    [JsonPropertyName("passcode")]
    public string Passcode { get; set; } = string.Empty;
}

public sealed class ProfileUpdateRequest
{
    [JsonPropertyName("username")]
    public string? Username { get; set; }

    [JsonPropertyName("fullname")]
    public string? Fullname { get; set; }

    [JsonPropertyName("cls")]
    public string? Cls { get; set; }

    [JsonPropertyName("grade")]
    public int? Grade { get; set; }

    [JsonPropertyName("class_no")]
    public int? ClassNo { get; set; }

    [JsonPropertyName("email")]
    public string? Email { get; set; }

    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    [JsonPropertyName("avatar")]
    public int? Avatar { get; set; }

    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;

    [JsonPropertyName("passcode")]
    public string Passcode { get; set; } = string.Empty;
}

public sealed class NavStateRequest
{
    [JsonPropertyName("state")]
    public string State { get; set; } = "collapse";
}

public sealed class NavStateResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("nav_state")]
    public string NavState { get; set; } = "collapse";

    [JsonPropertyName("config")]
    public UserConfig? Config { get; set; }
}

public sealed class VerifyCodeRequest
{
    [JsonPropertyName("scope")]
    public string Scope { get; set; } = "admin";

    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;
}

public sealed class ApiOkResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }
}

public sealed class AvatarUploadResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("avatarUrl")]
    public string AvatarUrl { get; set; } = string.Empty;

    [JsonPropertyName("avatarFile")]
    public string AvatarFile { get; set; } = string.Empty;

    [JsonPropertyName("avatar_path")]
    public string AvatarPath { get; set; } = string.Empty;

    [JsonPropertyName("user")]
    public User? User { get; set; }
}
