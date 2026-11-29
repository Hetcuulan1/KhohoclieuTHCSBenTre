using Kho_Học_Liệu.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Kho_Học_Liệu.Services;

public sealed class ApiException : Exception
{
    public HttpStatusCode? StatusCode { get; }
    public LimitErrorDetail? LimitDetail { get; }
    public string? RawResponse { get; }
    public bool IsNetworkError { get; }

    public ApiException(
        string message,
        HttpStatusCode? statusCode = null,
        LimitErrorDetail? limitDetail = null,
        string? rawResponse = null,
        bool isNetworkError = false,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        LimitDetail = limitDetail;
        RawResponse = rawResponse;
        IsNetworkError = isNetworkError;
    }
}

public sealed class ApiService : IDisposable
{
    private const string DefaultBaseUrl = "http://127.0.0.1:2342";
    private readonly LocalStorageService _storage;
    private readonly HttpClient _http;
    private readonly JsonSerializerOptions _jsonWriteOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private readonly JsonSerializerOptions _jsonReadOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly Regex VnPhoneRegex = new(@"^0(3|5|7|8|9)\d{8}$", RegexOptions.Compiled);

    public ApiService(LocalStorageService storage)
    {
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(45)
        };
    }

    public string BaseUrl => DefaultBaseUrl;

    public string BuildUrl(string relativePath)
    {
        var path = relativePath.StartsWith('/') ? relativePath : "/" + relativePath;
        return BaseUrl + path;
    }

    public string ResolveServerAssetUrl(string? relativeOrAbsoluteUrl)
    {
        if (string.IsNullOrWhiteSpace(relativeOrAbsoluteUrl))
        {
            return string.Empty;
        }

        if (Uri.TryCreate(relativeOrAbsoluteUrl, UriKind.Absolute, out _))
        {
            return relativeOrAbsoluteUrl;
        }

        return BuildUrl(relativeOrAbsoluteUrl);
    }

    public static string NormalizeVnPhone(string? raw)
    {
        var cleaned = Regex.Replace((raw ?? string.Empty).Trim(), @"[\s.\-()]+", string.Empty);
        if (cleaned.StartsWith("+84", StringComparison.Ordinal) && cleaned.Length >= 12)
        {
            cleaned = "0" + cleaned[3..];
        }
        else if (cleaned.StartsWith("84", StringComparison.Ordinal) &&
                 cleaned.Length >= 11 &&
                 "35789".Contains(cleaned[2]))
        {
            cleaned = "0" + cleaned[2..];
        }

        return cleaned;
    }

    public static bool IsValidVnPhone(string? raw)
    {
        var normalized = NormalizeVnPhone(raw);
        return VnPhoneRegex.IsMatch(normalized);
    }

    public static string RemoveVietnameseDiacritics(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var formD = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (var ch in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (ch == 'đ' || ch == 'Đ')
            {
                sb.Append('d');
            }
            else
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
        }

        return sb.ToString();
    }

    public static string ComputeAutoUsername(string? fullname, int grade, int classNo)
    {
        var stripped = RemoveVietnameseDiacritics(fullname);
        var safeUser = Regex.Replace(stripped, @"[^a-z0-9]", string.Empty);
        if (safeUser.Length > 18)
        {
            safeUser = safeUser[..18];
        }
        if (safeUser.Length < 3)
        {
            safeUser = "hs_" + safeUser;
        }

        return $"{safeUser}_{grade}a{classNo}";
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativeUrl)
    {
        var request = new HttpRequestMessage(method, BuildUrl(relativeUrl));
        request.Headers.TryAddWithoutValidation("ngrok-skip-browser-warning", "true");

        var token = _storage.GetCurrentUser()?.Token;
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.TryAddWithoutValidation("X-Auth-Token", token);
        }

        var adminCode = _storage.GetAdminCode();
        if (!string.IsNullOrWhiteSpace(adminCode))
        {
            request.Headers.TryAddWithoutValidation("X-Admin-Code", adminCode);
        }

        return request;
    }

    public async Task<T> GetAsync<T>(string relativeUrl, CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Get, relativeUrl);
        return await SendJsonAsync<T>(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TRes> PostJsonAsync<TReq, TRes>(
        string relativeUrl,
        TReq body,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Post, relativeUrl);
        var json = JsonSerializer.Serialize(body, _jsonWriteOptions);
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        return await SendJsonAsync<TRes>(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TRes> PostEmptyAsync<TRes>(
        string relativeUrl,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Post, relativeUrl);
        return await SendJsonAsync<TRes>(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TRes> PutJsonAsync<TReq, TRes>(
        string relativeUrl,
        TReq body,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Put, relativeUrl);
        var json = JsonSerializer.Serialize(body, _jsonWriteOptions);
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        return await SendJsonAsync<TRes>(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TRes> DeleteAsync<TRes>(
        string relativeUrl,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Delete, relativeUrl);
        return await SendJsonAsync<TRes>(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TRes> PostMultipartAsync<TRes>(
        string relativeUrl,
        MultipartFormDataContent content,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Post, relativeUrl);
        request.Content = content;
        return await SendJsonAsync<TRes>(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TRes> PutMultipartAsync<TRes>(
        string relativeUrl,
        MultipartFormDataContent content,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Put, relativeUrl);
        request.Content = content;
        return await SendJsonAsync<TRes>(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<byte[]> GetBytesAsync(string relativeUrl, CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Get, relativeUrl);
        try
        {
            using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                throw ParseApiException(response.StatusCode, errorBody);
            }

            return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ApiException)
        {
            throw;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiException(
                "Hết thời gian kết nối tới máy chủ Backend.",
                isNetworkError: true,
                innerException: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiException(
                $"Không thể kết nối tới máy chủ Backend ({BaseUrl}). Vui lòng kiểm tra server đã chạy chưa.",
                isNetworkError: true,
                innerException: ex);
        }
    }

    public async Task<byte[]> PostJsonForBytesAsync<TReq>(
        string relativeUrl,
        TReq body,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Post, relativeUrl);
        var json = JsonSerializer.Serialize(body, _jsonWriteOptions);
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        try
        {
            using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                throw ParseApiException(response.StatusCode, errorBody);
            }

            return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ApiException)
        {
            throw;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiException(
                "Hết thời gian kết nối tới máy chủ Backend.",
                isNetworkError: true,
                innerException: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiException(
                $"Không thể kết nối tới máy chủ Backend ({BaseUrl}).",
                isNetworkError: true,
                innerException: ex);
        }
    }

    private async Task<T> SendJsonAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var rawBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                throw ParseApiException(response.StatusCode, rawBody);
            }

            if (string.IsNullOrWhiteSpace(rawBody))
            {
                throw new ApiException(
                    "Máy chủ trả về phản hồi rỗng.",
                    response.StatusCode,
                    rawResponse: rawBody);
            }

            var result = JsonSerializer.Deserialize<T>(rawBody, _jsonReadOptions);
            if (result is null)
            {
                throw new ApiException(
                    "Không thể giải mã dữ liệu từ máy chủ.",
                    response.StatusCode,
                    rawResponse: rawBody);
            }

            return result;
        }
        catch (ApiException)
        {
            throw;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiException(
                "Yêu cầu quá thời gian chờ phản hồi từ Backend.",
                isNetworkError: true,
                innerException: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiException(
                $"Không thể kết nối tới máy chủ Backend ({BaseUrl}). Hãy chắc chắn server Python đang chạy.",
                isNetworkError: true,
                innerException: ex);
        }
        catch (JsonException ex)
        {
            throw new ApiException(
                "Dữ liệu JSON từ máy chủ không đúng định dạng.",
                innerException: ex);
        }
    }

    private ApiException ParseApiException(HttpStatusCode statusCode, string rawBody)
    {
        LimitErrorDetail? limitDetail = null;
        var message = $"Lỗi máy chủ (HTTP {(int)statusCode}).";

        if (!string.IsNullOrWhiteSpace(rawBody))
        {
            try
            {
                using var doc = JsonDocument.Parse(rawBody);
                if (doc.RootElement.TryGetProperty("detail", out var detailProp))
                {
                    if (detailProp.ValueKind == JsonValueKind.String)
                    {
                        var text = detailProp.GetString();
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            message = text;
                        }
                    }
                    else if (detailProp.ValueKind == JsonValueKind.Object)
                    {
                        limitDetail = JsonSerializer.Deserialize<LimitErrorDetail>(detailProp.GetRawText(), _jsonReadOptions);
                        if (!string.IsNullOrWhiteSpace(limitDetail?.Message))
                        {
                            message = limitDetail.Message;
                        }
                    }
                    else if (detailProp.ValueKind == JsonValueKind.Array && detailProp.GetArrayLength() > 0)
                    {
                        var errors = new List<string>();
                        foreach (var item in detailProp.EnumerateArray())
                        {
                            if (item.TryGetProperty("msg", out var msgProp))
                            {
                                var msg = msgProp.GetString();
                                if (!string.IsNullOrWhiteSpace(msg))
                                {
                                    errors.Add(msg);
                                }
                            }
                        }

                        if (errors.Count > 0)
                        {
                            message = string.Join(" ", errors);
                        }
                    }
                }
            }
            catch
            {
                // Fall back to default message when server body is HTML or plain text.
            }
        }

        if (statusCode == HttpStatusCode.Unauthorized && message.StartsWith("Lỗi máy chủ", StringComparison.Ordinal))
        {
            message = "Phiên đăng nhập đã hết hạn hoặc chưa đăng nhập.";
        }

        return new ApiException(message, statusCode, limitDetail, rawBody, isNetworkError: false);
    }

    // ==================== NHÓM 3.1: XÁC THỰC, OTP & TÀI KHOẢN ====================

    public Task<ApiOkResponse> VerifySecretCodeAsync(
        string scope,
        string code,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<VerifyCodeRequest, ApiOkResponse>(
            "/api/verify",
            new VerifyCodeRequest { Scope = scope, Code = code },
            cancellationToken);

    public Task<OtpGenerateResponse> GenerateOtpAsync(
        string phone,
        string email = "",
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<OtpGenerateRequest, OtpGenerateResponse>(
            "/api/otp/generate",
            new OtpGenerateRequest { Phone = NormalizeVnPhone(phone), Email = email },
            cancellationToken);

    public Task<OtpVerifyResponse> VerifyOtpAsync(
        string phone,
        string code,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<OtpVerifyRequest, OtpVerifyResponse>(
            "/api/otp/verify",
            new OtpVerifyRequest { Phone = NormalizeVnPhone(phone), Code = code.Trim() },
            cancellationToken);

    public async Task<User> RegisterAsync(
        RegisterRequest req,
        CancellationToken cancellationToken = default)
    {
        req.Phone = string.IsNullOrWhiteSpace(req.Phone)
            ? string.Empty
            : NormalizeVnPhone(req.Phone);
        var user = await PostJsonAsync<RegisterRequest, User>("/api/register", req, cancellationToken).ConfigureAwait(false);
        _storage.SetCurrentUser(user);
        return user;
    }

    public async Task<User> LoginAsync(
        string identity,
        string secret,
        CancellationToken cancellationToken = default)
    {
        var user = await PostJsonAsync<LoginRequest, User>(
            "/api/login",
            new LoginRequest { Identity = identity.Trim(), Secret = secret },
            cancellationToken).ConfigureAwait(false);
        _storage.SetCurrentUser(user);
        return user;
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (_storage.IsUserLoggedIn())
            {
                await PostEmptyAsync<ApiOkResponse>("/api/logout", cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            // Clear local session regardless of network failure on logout.
        }
        finally
        {
            _storage.SetCurrentUser(null);
        }
    }

    public async Task<User> GetMeAsync(CancellationToken cancellationToken = default)
    {
        var me = await GetAsync<User>("/api/me", cancellationToken).ConfigureAwait(false);
        _storage.MergeUserProfile(me);
        return me;
    }

    public async Task<User> UpdateProfileAsync(
        ProfileUpdateRequest req,
        CancellationToken cancellationToken = default)
    {
        var updated = await PostJsonAsync<ProfileUpdateRequest, User>("/api/me/profile", req, cancellationToken).ConfigureAwait(false);
        _storage.MergeUserProfile(updated);
        return updated;
    }

    public Task<NavStateResponse> SaveNavStateAsync(
        bool isPaneOpen,
        CancellationToken cancellationToken = default)
    {
        var state = isPaneOpen ? "expand" : "collapse";
        return PostJsonAsync<NavStateRequest, NavStateResponse>(
            "/api/me/nav-state",
            new NavStateRequest { State = state },
            cancellationToken);
    }

    public async Task<ApiOkResponse> DeleteMeAsync(CancellationToken cancellationToken = default)
    {
        var res = await DeleteAsync<ApiOkResponse>("/api/me", cancellationToken).ConfigureAwait(false);
        _storage.SetCurrentUser(null);
        return res;
    }

    public Task<ApiOkResponse> ChangePasswordAsync(
        string newPassword,
        string passcode = "",
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<ChangePasswordRequest, ApiOkResponse>(
            "/api/me/password",
            new ChangePasswordRequest { Password = newPassword, Passcode = passcode ?? string.Empty },
            cancellationToken);

    // ==================== NHÓM 3.2: AVATAR & WORKSPACE ====================

    public async Task<AvatarUploadResponse> UploadAvatarAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent();
        var bytes = await File.ReadAllBytesAsync(filePath, cancellationToken).ConfigureAwait(false);
        var fileContent = new ByteArrayContent(bytes);
        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        var mime = ext switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            _ => "application/octet-stream"
        };
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(mime);
        form.Add(fileContent, "file", Path.GetFileName(filePath));

        var res = await PostMultipartAsync<AvatarUploadResponse>("/api/me/avatar", form, cancellationToken).ConfigureAwait(false);
        if (res.User is not null)
        {
            _storage.MergeUserProfile(res.User);
        }
        return res;
    }

    public async Task<AvatarUploadResponse> DeleteAvatarAsync(CancellationToken cancellationToken = default)
    {
        var res = await DeleteAsync<AvatarUploadResponse>("/api/me/avatar", cancellationToken).ConfigureAwait(false);
        if (res.User is not null)
        {
            _storage.MergeUserProfile(res.User);
        }
        return res;
    }

    public Task<byte[]> GetAvatarBytesAsync(string accountId, CancellationToken cancellationToken = default) =>
        GetBytesAsync($"/user/{Uri.EscapeDataString(accountId)}/avatar", cancellationToken);

    public Task<User> GetUserDataJsonAsync(string accountId, CancellationToken cancellationToken = default) =>
        GetAsync<User>($"/user/{Uri.EscapeDataString(accountId)}/user_data.json", cancellationToken);

    // ==================== NHÓM 3.3: BẢNG GIÁ, KHO HỌC LIỆU & GÓP Ý ====================

    public Task<PricesResponse> GetPricesAsync(CancellationToken cancellationToken = default) =>
        GetAsync<PricesResponse>("/api/prices", cancellationToken);

    public async Task<bool> PingServerAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await GetPricesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public Task<FileListResponse> GetFilesAsync(string path = "", CancellationToken cancellationToken = default)
    {
        var url = string.IsNullOrEmpty(path)
            ? "/api/files"
            : $"/api/files?path={Uri.EscapeDataString(path)}";
        return GetAsync<FileListResponse>(url, cancellationToken);
    }

    public Task<HighlightsResponse> GetHighlightsAsync(int limit = 4, CancellationToken cancellationToken = default) =>
        GetAsync<HighlightsResponse>($"/api/highlights?limit={Math.Clamp(limit, 1, 12)}", cancellationToken);

    public Task<byte[]> DownloadFileAsync(string path, bool inline = false, CancellationToken cancellationToken = default) =>
        GetBytesAsync($"/api/download?path={Uri.EscapeDataString(path)}&inline={(inline ? 1 : 0)}", cancellationToken);

    public Task<byte[]> PreviewFileBytesAsync(string path, CancellationToken cancellationToken = default) =>
        GetBytesAsync($"/api/preview?path={Uri.EscapeDataString(path)}", cancellationToken);

    public Task<DocxPreviewResponse> PreviewDocxAsync(string path, CancellationToken cancellationToken = default) =>
        GetAsync<DocxPreviewResponse>($"/api/preview-doc?path={Uri.EscapeDataString(path)}", cancellationToken);

    public Task<ApiOkResponse> LogDownloadAsync(string name, string path = "", CancellationToken cancellationToken = default) =>
        PostJsonAsync<DownloadLogRequest, ApiOkResponse>(
            "/api/log-download",
            new DownloadLogRequest { Name = name, Path = path },
            cancellationToken);

    public Task<ApiOkResponse> SubmitFeedbackAsync(
        string message,
        string contact = "",
        string page = "",
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<FeedbackRequest, ApiOkResponse>(
            "/api/feedback",
            new FeedbackRequest { Message = message, Contact = contact, Page = page },
            cancellationToken);

    // ==================== NHÓM 3.4: ĐƠN ĐẶT IN (USER ORDERS) ====================

    public async Task<OrdersListResponse> GetMyOrdersAsync(CancellationToken cancellationToken = default)
    {
        var res = await GetAsync<OrdersListResponse>("/api/me/orders", cancellationToken).ConfigureAwait(false);
        _storage.SetMyOrdersCache(res.Orders);
        return res;
    }

    public Task<OrdersStatusResponse> GetOrdersStatusAsync(
        List<string> codes,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<OrdersStatusRequest, OrdersStatusResponse>(
            "/api/orders/status",
            new OrdersStatusRequest { Codes = codes },
            cancellationToken);

    public Task<OrderResponse> CreateOrderAsync(
        CreateOrderRequest req,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<CreateOrderRequest, OrderResponse>("/api/orders", req, cancellationToken);

    public async Task<OrderResponse> CreateCustomOrderAsync(
        string name,
        string cls,
        string phone,
        int qty,
        string note,
        bool phao,
        string pickupTime,
        IEnumerable<string> localFilePaths,
        CancellationToken cancellationToken = default)
    {
        using var form = BuildCustomOrderMultipart(name, cls, phone, qty, note, phao, pickupTime, null, localFilePaths);
        return await PostMultipartAsync<OrderResponse>("/api/orders/custom", form, cancellationToken).ConfigureAwait(false);
    }

    public Task<OrderResponse> UpdateMyOrderAsync(
        string orderCode,
        CreateOrderRequest req,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = orderCode.TrimStart('#');
        return PutJsonAsync<CreateOrderRequest, OrderResponse>(
            $"/api/me/orders/{Uri.EscapeDataString(cleanCode)}",
            req,
            cancellationToken);
    }

    public async Task<OrderResponse> UpdateMyCustomOrderAsync(
        string orderCode,
        string name,
        string cls,
        int qty,
        string note,
        bool phao,
        List<int> keepIndices,
        IEnumerable<string> newFilePaths,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = orderCode.TrimStart('#');
        using var form = BuildCustomOrderMultipart(name, cls, null, qty, note, phao, null, keepIndices, newFilePaths);
        return await PutMultipartAsync<OrderResponse>(
            $"/api/me/orders/{Uri.EscapeDataString(cleanCode)}/custom",
            form,
            cancellationToken).ConfigureAwait(false);
    }

    public Task<DeleteOrderResponse> DeleteMyOrderAsync(
        string orderCode,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = orderCode.TrimStart('#');
        return DeleteAsync<DeleteOrderResponse>($"/api/me/orders/{Uri.EscapeDataString(cleanCode)}", cancellationToken);
    }

    public Task<byte[]> DownloadMyOrderFileAsync(
        string orderCode,
        int index,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = orderCode.TrimStart('#');
        return GetBytesAsync($"/api/me/files/{Uri.EscapeDataString(cleanCode)}/{index}", cancellationToken);
    }

    // ==================== NHÓM 3.5: QUẢN TRỊ VIÊN (ADMIN) ====================

    public Task<AdminCheckAccessResponse> CheckAdminAccessAsync(CancellationToken cancellationToken = default) =>
        GetAsync<AdminCheckAccessResponse>("/api/admin/check-access", cancellationToken);

    public Task<AdminDataResponse> GetAdminDataAsync(CancellationToken cancellationToken = default) =>
        GetAsync<AdminDataResponse>("/api/admin/data", cancellationToken);

    public Task<AdminUserDetailResponse> GetAdminUserDetailAsync(
        string usernameOrUid,
        CancellationToken cancellationToken = default) =>
        GetAsync<AdminUserDetailResponse>($"/api/admin/users/{Uri.EscapeDataString(usernameOrUid)}", cancellationToken);

    public Task<RoleUpdateResponse> UpdateUserRoleAsync(
        string usernameOrUid,
        RoleUpdateRequest req,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<RoleUpdateRequest, RoleUpdateResponse>(
            $"/api/admin/users/{Uri.EscapeDataString(usernameOrUid)}/role",
            req,
            cancellationToken);

    public Task<VoucherResponse> AddUserVoucherAsync(
        string usernameOrUid,
        int amount,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<VoucherAddRequest, VoucherResponse>(
            $"/api/admin/users/{Uri.EscapeDataString(usernameOrUid)}/voucher",
            new VoucherAddRequest { Amount = amount },
            cancellationToken);

    public Task<ApiOkResponse> ResetUserPasswordAsync(
        string usernameOrUid,
        CancellationToken cancellationToken = default) =>
        PostEmptyAsync<ApiOkResponse>(
            $"/api/admin/users/{Uri.EscapeDataString(usernameOrUid)}/reset-password",
            cancellationToken);

    public Task<ApiOkResponse> ResetUserAccountAsync(
        string usernameOrUid,
        CancellationToken cancellationToken = default) =>
        PostEmptyAsync<ApiOkResponse>(
            $"/api/admin/users/{Uri.EscapeDataString(usernameOrUid)}/reset-account",
            cancellationToken);

    public Task<ApiOkResponse> DeleteUserByAdminAsync(
        string usernameOrUid,
        CancellationToken cancellationToken = default) =>
        DeleteAsync<ApiOkResponse>(
            $"/api/admin/users/{Uri.EscapeDataString(usernameOrUid)}",
            cancellationToken);

    public Task<OrderResponse> MarkOrderDoneAsync(
        string orderCode,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = orderCode.TrimStart('#');
        return PostEmptyAsync<OrderResponse>(
            $"/api/admin/orders/{Uri.EscapeDataString(cleanCode)}/done",
            cancellationToken);
    }

    public Task<OrderResponse> UpdateOrderByAdminAsync(
        string orderCode,
        CreateOrderRequest req,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = orderCode.TrimStart('#');
        return PutJsonAsync<CreateOrderRequest, OrderResponse>(
            $"/api/admin/orders/{Uri.EscapeDataString(cleanCode)}",
            req,
            cancellationToken);
    }

    public async Task<OrderResponse> UpdateCustomOrderByAdminAsync(
        string orderCode,
        string name,
        string cls,
        int qty,
        string note,
        bool phao,
        List<int> keepIndices,
        IEnumerable<string> newFilePaths,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = orderCode.TrimStart('#');
        using var form = BuildCustomOrderMultipart(name, cls, null, qty, note, phao, null, keepIndices, newFilePaths);
        return await PutMultipartAsync<OrderResponse>(
            $"/api/admin/orders/{Uri.EscapeDataString(cleanCode)}/custom",
            form,
            cancellationToken).ConfigureAwait(false);
    }

    public Task<ApiOkResponse> DeleteOrderByAdminAsync(
        string orderCode,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = orderCode.TrimStart('#');
        return DeleteAsync<ApiOkResponse>(
            $"/api/admin/orders/{Uri.EscapeDataString(cleanCode)}",
            cancellationToken);
    }

    public Task<byte[]> DownloadAdminOrderFileAsync(
        string orderCode,
        int index,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = orderCode.TrimStart('#');
        return GetBytesAsync($"/api/admin/files/{Uri.EscapeDataString(cleanCode)}/{index}", cancellationToken);
    }

    public Task<byte[]> BatchDownloadZipAsync(
        List<string> codes,
        CancellationToken cancellationToken = default) =>
        PostJsonForBytesAsync(
            "/api/admin/batch-download",
            new BatchDownloadRequest { Codes = codes },
            cancellationToken);

    public Task<BackupResponse> TriggerBackupAsync(CancellationToken cancellationToken = default) =>
        PostEmptyAsync<BackupResponse>("/api/admin/backup", cancellationToken);

    private static MultipartFormDataContent BuildCustomOrderMultipart(
        string name,
        string cls,
        string? phone,
        int qty,
        string note,
        bool phao,
        string? pickupTime,
        List<int>? keepIndices,
        IEnumerable<string> filePaths)
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(name ?? string.Empty), "name");
        form.Add(new StringContent(cls ?? string.Empty), "cls");
        if (phone is not null)
        {
            form.Add(new StringContent(phone), "phone");
        }
        form.Add(new StringContent(qty.ToString(CultureInfo.InvariantCulture)), "qty");
        form.Add(new StringContent(note ?? string.Empty), "note");
        form.Add(new StringContent(phao ? "true" : "false"), "phao");
        if (pickupTime is not null)
        {
            form.Add(new StringContent(pickupTime), "pickup_time");
        }
        if (keepIndices is not null)
        {
            form.Add(new StringContent(JsonSerializer.Serialize(keepIndices)), "keep_indices");
        }

        foreach (var path in filePaths)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                continue;
            }

            var bytes = File.ReadAllBytes(path);
            var fileContent = new ByteArrayContent(bytes);
            var ext = Path.GetExtension(path).ToLowerInvariant();
            var mime = ext == ".pdf"
                ? "application/pdf"
                : "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(mime);
            form.Add(fileContent, "files", Path.GetFileName(path));
        }

        return form;
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}

public sealed class DeleteOrderResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("voucher")]
    public int Voucher { get; set; }
}
