using Kho_Học_Liệu.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;

namespace Kho_Học_Liệu.Services;

public sealed class PersistedAppState
{
    [JsonPropertyName("currentUser")]
    public User? CurrentUser { get; set; }

    [JsonPropertyName("navStates")]
    public Dictionary<string, string> NavStates { get; set; } = new();

    [JsonPropertyName("siteTheme")]
    public string SiteTheme { get; set; } = "dark";

    [JsonPropertyName("perfMode")]
    public bool? PerfMode { get; set; }

    [JsonPropertyName("devMode")]
    public bool DevMode { get; set; }

    [JsonPropertyName("adminCode")]
    public string? AdminCode { get; set; }

    [JsonPropertyName("dashOrderAlert")]
    public bool DashOrderAlert { get; set; } = true;

    [JsonPropertyName("dashCardColor")]
    public int DashCardColor { get; set; }

    [JsonPropertyName("savedDocs")]
    public List<SavedDocument> SavedDocs { get; set; } = new();

    [JsonPropertyName("printRequestFiles")]
    public List<PrintCartFileItem> PrintRequestFiles { get; set; } = new();

    [JsonPropertyName("printDraft")]
    public PrintDraft? PrintDraft { get; set; }

    [JsonPropertyName("myOrders")]
    public List<PrintOrder> MyOrders { get; set; } = new();

    [JsonPropertyName("customHotDocs")]
    public List<string> CustomHotDocs { get; set; } = new();
}

public sealed class LocalStorageService
{
    private const string StateFileName = "kho_hoc_lieu_state.json";
    private readonly SemaphoreSlim _ioLock = new(1, 1);
    private readonly object _stateLock = new();
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private PersistedAppState _state = new();
    private string _storageFolderPath = string.Empty;
    private bool _initialized;

    public event Action? StateChanged;

    public string StorageFolderPath
    {
        get
        {
            EnsureInitialized();
            return _storageFolderPath;
        }
    }

    public string StateFilePath => Path.Combine(StorageFolderPath, StateFileName);

    public void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        lock (_stateLock)
        {
            if (_initialized)
            {
                return;
            }

            _storageFolderPath = ResolveLocalFolderPath();
            Directory.CreateDirectory(_storageFolderPath);
            LoadFromDiskUnsafe();
            _initialized = true;
        }
    }

    private static string ResolveLocalFolderPath()
    {
        try
        {
            var localFolder = ApplicationData.Current.LocalFolder;
            if (!string.IsNullOrWhiteSpace(localFolder?.Path))
            {
                return localFolder.Path;
            }
        }
        catch
        {
            // Fallback when running as an unpackaged WinUI 3 executable.
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KhoHocLieu");
    }

    private void LoadFromDiskUnsafe()
    {
        var path = Path.Combine(_storageFolderPath, StateFileName);
        if (!File.Exists(path))
        {
            _state = new PersistedAppState();
            return;
        }

        try
        {
            var json = File.ReadAllText(path);
            var parsed = JsonSerializer.Deserialize<PersistedAppState>(json, _jsonOptions);
            _state = parsed ?? new PersistedAppState();
            if (_state.CurrentUser is not null && string.IsNullOrWhiteSpace(_state.CurrentUser.Token))
            {
                // Matches app.js invariant: invalid session without token must be cleared immediately.
                _state.CurrentUser = null;
                SaveSyncUnsafe();
            }
        }
        catch
        {
            _state = new PersistedAppState();
        }
    }

    private void SaveSyncUnsafe()
    {
        Directory.CreateDirectory(_storageFolderPath);
        var path = Path.Combine(_storageFolderPath, StateFileName);
        var tempPath = path + ".tmp";
        var json = JsonSerializer.Serialize(_state, _jsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, path, overwrite: true);
    }

    public async Task SaveAsync()
    {
        EnsureInitialized();
        string json;
        lock (_stateLock)
        {
            json = JsonSerializer.Serialize(_state, _jsonOptions);
        }

        await _ioLock.WaitAsync().ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(_storageFolderPath);
            var path = Path.Combine(_storageFolderPath, StateFileName);
            var tempPath = path + ".tmp";
            await File.WriteAllTextAsync(tempPath, json).ConfigureAwait(false);
            File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    private void CommitSync()
    {
        lock (_stateLock)
        {
            SaveSyncUnsafe();
        }
        StateChanged?.Invoke();
    }

    public User? GetCurrentUser()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return _state.CurrentUser;
        }
    }

    public void SetCurrentUser(User? user)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            if (user is not null && string.IsNullOrWhiteSpace(user.Token))
            {
                _state.CurrentUser = null;
            }
            else
            {
                _state.CurrentUser = user;
                if (user?.Config?.NavState is "expand" or "collapse")
                {
                    var key = BuildNavKey(user.EffectiveUid);
                    _state.NavStates[key] = user.Config.NavState;
                }
            }
            SaveSyncUnsafe();
        }
        StateChanged?.Invoke();
    }

    public void MergeUserProfile(User latest)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            var existingToken = _state.CurrentUser?.Token;
            if (string.IsNullOrWhiteSpace(latest.Token))
            {
                latest.Token = existingToken;
            }

            if (string.IsNullOrWhiteSpace(latest.Token))
            {
                _state.CurrentUser = null;
            }
            else
            {
                _state.CurrentUser = latest;
                if (latest.Config?.NavState is "expand" or "collapse")
                {
                    var key = BuildNavKey(latest.EffectiveUid);
                    _state.NavStates[key] = latest.Config.NavState;
                }
            }
            SaveSyncUnsafe();
        }
        StateChanged?.Invoke();
    }

    public bool IsUserLoggedIn()
    {
        var user = GetCurrentUser();
        return user is not null && !string.IsNullOrWhiteSpace(user.Token);
    }

    private static string BuildNavKey(string? uid) =>
        string.IsNullOrWhiteSpace(uid) ? "fnavState:guest" : $"fnavState:{uid.Trim()}";

    public bool GetIsPaneOpen(string? uid = null)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            var targetUid = uid ?? _state.CurrentUser?.EffectiveUid;
            if (!string.IsNullOrWhiteSpace(targetUid) &&
                _state.CurrentUser is not null &&
                string.Equals(_state.CurrentUser.EffectiveUid, targetUid, StringComparison.OrdinalIgnoreCase) &&
                _state.CurrentUser.Config?.NavState is "expand" or "collapse")
            {
                return _state.CurrentUser.Config.NavState == "expand";
            }

            var key = BuildNavKey(targetUid);
            if (_state.NavStates.TryGetValue(key, out var val))
            {
                return string.Equals(val, "expand", StringComparison.OrdinalIgnoreCase);
            }

            return true;
        }
    }

    public void SetIsPaneOpen(bool isOpen, string? uid = null)
    {
        EnsureInitialized();
        var stateStr = isOpen ? "expand" : "collapse";
        lock (_stateLock)
        {
            var targetUid = uid ?? _state.CurrentUser?.EffectiveUid;
            _state.NavStates[BuildNavKey(targetUid)] = stateStr;
            if (_state.CurrentUser is not null &&
                (string.IsNullOrWhiteSpace(targetUid) ||
                 string.Equals(_state.CurrentUser.EffectiveUid, targetUid, StringComparison.OrdinalIgnoreCase)))
            {
                _state.CurrentUser.Config ??= new UserConfig();
                _state.CurrentUser.Config.NavState = stateStr;
            }
            SaveSyncUnsafe();
        }
    }

    public string GetSiteTheme()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return string.Equals(_state.SiteTheme, "light", StringComparison.OrdinalIgnoreCase)
                ? "light"
                : "dark";
        }
    }

    public void SetSiteTheme(string theme)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            _state.SiteTheme = string.Equals(theme, "light", StringComparison.OrdinalIgnoreCase)
                ? "light"
                : "dark";
        }
        CommitSync();
    }

    public bool? GetPerfMode()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return _state.PerfMode;
        }
    }

    public void SetPerfMode(bool? perfMode)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            _state.PerfMode = perfMode;
        }
        CommitSync();
    }

    public bool GetDevMode()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return _state.DevMode;
        }
    }

    public void SetDevMode(bool enabled)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            _state.DevMode = enabled;
        }
        CommitSync();
    }

    public string? GetAdminCode()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return _state.AdminCode;
        }
    }

    public void SetAdminCode(string? adminCode)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            _state.AdminCode = string.IsNullOrWhiteSpace(adminCode) ? null : adminCode.Trim();
        }
        CommitSync();
    }

    public bool HasAdminAccess()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return !string.IsNullOrWhiteSpace(_state.AdminCode) ||
                   (_state.CurrentUser?.IsAdminRole == true);
        }
    }

    public int GetDashCardColor()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return Math.Clamp(_state.DashCardColor, 0, 3);
        }
    }

    public void SetDashCardColor(int index)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            _state.DashCardColor = Math.Clamp(index, 0, 3);
        }
        CommitSync();
    }

    public bool GetDashOrderAlert()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return _state.DashOrderAlert;
        }
    }

    public void SetDashOrderAlert(bool enabled)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            _state.DashOrderAlert = enabled;
        }
        CommitSync();
    }

    public List<SavedDocument> GetSavedDocs()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return new List<SavedDocument>(_state.SavedDocs);
        }
    }

    public void SetSavedDocs(List<SavedDocument> docs)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            _state.SavedDocs = docs ?? new List<SavedDocument>();
        }
        CommitSync();
    }

    public List<PrintCartFileItem> GetPrintRequestFiles()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return new List<PrintCartFileItem>(_state.PrintRequestFiles);
        }
    }

    public void SetPrintRequestFiles(List<PrintCartFileItem> items)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            _state.PrintRequestFiles = items ?? new List<PrintCartFileItem>();
        }
        CommitSync();
    }

    public PrintDraft? GetPrintDraft()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return _state.PrintDraft;
        }
    }

    public void SetPrintDraft(PrintDraft? draft)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            _state.PrintDraft = draft;
        }
        CommitSync();
    }

    public List<PrintOrder> GetMyOrdersCache()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return new List<PrintOrder>(_state.MyOrders);
        }
    }

    public void SetMyOrdersCache(List<PrintOrder> orders)
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            _state.MyOrders = orders is null
                ? new List<PrintOrder>()
                : (orders.Count > 50 ? orders.GetRange(0, 50) : new List<PrintOrder>(orders));
        }
        CommitSync();
    }

    public bool IsDocSaved(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        EnsureInitialized();
        lock (_stateLock)
        {
            return _state.SavedDocs.Exists(d => string.Equals(d.Path, path, StringComparison.OrdinalIgnoreCase));
        }
    }

    public bool ToggleSavedDoc(string name, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        bool isNowSaved;
        EnsureInitialized();
        lock (_stateLock)
        {
            var existingIdx = _state.SavedDocs.FindIndex(
                d => string.Equals(d.Path, path, StringComparison.OrdinalIgnoreCase));
            if (existingIdx >= 0)
            {
                _state.SavedDocs.RemoveAt(existingIdx);
                isNowSaved = false;
            }
            else
            {
                _state.SavedDocs.Insert(0, new SavedDocument
                {
                    Name = name,
                    Path = path,
                    SavedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                });
                isNowSaved = true;
            }
            SaveSyncUnsafe();
        }
        StateChanged?.Invoke();
        return isNowSaved;
    }

    public bool IsDocInPrintCart(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        EnsureInitialized();
        lock (_stateLock)
        {
            return _state.PrintRequestFiles.Exists(
                d => string.Equals(d.Path, path, StringComparison.OrdinalIgnoreCase));
        }
    }

    public bool AddDocToPrintCart(string name, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        EnsureInitialized();
        lock (_stateLock)
        {
            if (_state.PrintRequestFiles.Exists(
                    d => string.Equals(d.Path, path, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            var isModified = (name ?? string.Empty).Contains("CS", StringComparison.OrdinalIgnoreCase) ||
                             path.Contains("CS", StringComparison.OrdinalIgnoreCase);

            _state.PrintRequestFiles.Add(new PrintCartFileItem
            {
                Name = name ?? string.Empty,
                Path = path,
                Qty = 1,
                Sides = "2",
                Finish = "Bấm ghim",
                Type = isModified ? "CS" : "NB"
            });
            SaveSyncUnsafe();
        }
        StateChanged?.Invoke();
        return true;
    }

    public int GetPrintCartCount()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return _state.PrintRequestFiles.Count;
        }
    }

    public List<string> GetCustomHotDocs()
    {
        EnsureInitialized();
        lock (_stateLock)
        {
            return new List<string>(_state.CustomHotDocs);
        }
    }
}
