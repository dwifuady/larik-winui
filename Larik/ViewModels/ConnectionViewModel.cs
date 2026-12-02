using CommunityToolkit.Mvvm.ComponentModel;
using Larik.Data;
using Larik.Services;
using Microsoft.UI.Xaml.Media;

namespace Larik.ViewModels;

/// <summary>
/// The single connection a space owns. Everything provider-specific lives behind
/// <see cref="IDatabaseConnection"/>, so adding a database means adding a provider assembly.
/// </summary>
public sealed partial class ConnectionViewModel : ObservableObject, IAsyncDisposable
{
    private IDatabaseConnection? _session;

    public ConnectionViewModel(string providerId, ConnectionProfile profile)
    {
        ProviderId = providerId;
        Profile = profile;
        Provider = DatabaseProviderCatalog.Find(providerId);
        SecretKeys = CaptureSecretKeys(Provider);
    }

    public string ProviderId { get; private set; }

    public ConnectionProfile Profile { get; private set; }

    public IDatabaseProvider? Provider { get; private set; }

    /// <summary>Password field keys captured while the provider is loaded; never persisted.</summary>
    public IReadOnlySet<string> SecretKeys { get; private set; }

    public string ProviderName => Provider?.DisplayName ?? ProviderId;

    /// <summary>Dialect id for snippet/feature scoping ("mssql", "postgres", "mongodb").</summary>
    public string Dialect => Provider?.Dialect ?? ProviderId;

    /// <summary>The provider's editor language, or generic SQL when it exposes none.</summary>
    public IEditorLanguage EditorLanguage => EditorLanguageHelpers.Resolve(Provider);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConnected))]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(StatusBrush))]
    [NotifyPropertyChangedFor(nameof(StatusLine))]
    [NotifyPropertyChangedFor(nameof(NeedsPasswordChange))]
    [NotifyPropertyChangedFor(nameof(ConnectionActionLabel))]
    public partial ConnectionState State { get; set; } = ConnectionState.Disconnected;

    [ObservableProperty]
    public partial string? ServerVersion { get; set; }

    [ObservableProperty]
    public partial string? LastError { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(StatusLine))]
    [NotifyPropertyChangedFor(nameof(NeedsPasswordChange))]
    [NotifyPropertyChangedFor(nameof(ConnectionActionLabel))]
    public partial ConnectionFailureKind LastFailureKind { get; set; } = ConnectionFailureKind.Unknown;

    public bool IsConnected => State == ConnectionState.Connected;

    /// <summary>
    /// True when the last connection failed specifically because the login's password expired or
    /// must be changed, and the active provider can replace it without an open session.
    /// </summary>
    public bool NeedsPasswordChange =>
        State == ConnectionState.Faulted
        && LastFailureKind is ConnectionFailureKind.PasswordExpired or ConnectionFailureKind.PasswordMustChange
        && Provider?.CanChangePassword(Profile) == true;

    public string ConnectionActionLabel => Provider is null
        ? (AddonPolicy.AddonsEnabled ? "Install driver" : "Unavailable")
        : IsConnected
            ? "Disconnect"
            : NeedsPasswordChange
                ? "Change password"
                : "Connect";

    public string StatusText => Provider is null
        ? (AddonPolicy.AddonsEnabled ? "Driver not installed" : "Not included in this edition")
        : State switch
        {
            ConnectionState.Connected => "Connected",
            ConnectionState.Connecting => "Connecting…",
            ConnectionState.Faulted => LastFailureKind switch
            {
                ConnectionFailureKind.PasswordExpired => "Password expired",
                ConnectionFailureKind.PasswordMustChange => "Password must be changed",
                ConnectionFailureKind.AccountLocked => "Account locked",
                _ => "Connection failed",
            },
            _ => "Disconnected",
        };

    public SolidColorBrush StatusBrush => State switch
    {
        ConnectionState.Connected => (SolidColorBrush)ThemeService.GetBrush("StudioSuccessBrush", StudioColors.Success),
        ConnectionState.Faulted => (SolidColorBrush)ThemeService.GetBrush("StudioDangerBrush", StudioColors.Danger),
        _ => (SolidColorBrush)ThemeService.GetBrush("StudioWarningBrush", StudioColors.Warning),
    };

    public string Endpoint => Provider?.DescribeEndpoint(Profile) ?? ProviderName;

    /// <summary>The identity the saved profile connects as, or null when the provider has none to name.</summary>
    public string? Identity => Provider?.DescribeIdentity(Profile);

    /// <summary>A provider-owned warning when the saved profile weakens transport security.</summary>
    public string? SecurityWarning => Provider?.DescribeSecurityWarning(Profile);

    /// <summary>Status is colour AND text — never colour alone.</summary>
    public string StatusLine => Provider is null
        ? StatusText
        : $"{Endpoint} · {StatusText}";

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (Provider is null)
        {
            throw new InvalidOperationException(
                $"The '{ProviderId}' driver isn't installed. Install it in Settings > Drivers.");
        }

        State = ConnectionState.Connecting;
        LastError = null;
        LastFailureKind = ConnectionFailureKind.Unknown;

        try
        {
            _session ??= Provider.CreateConnection(Profile);
            await _session.OpenAsync(cancellationToken);
            ServerVersion = _session.ServerVersion;
            State = ConnectionState.Connected;
        }
        catch (Exception ex)
        {
            AppLog.Error("connection", $"connect failed: {ProviderName} ({ProviderId})", ex);
            LastError = ex.Message;
            LastFailureKind = Provider.ClassifyConnectionFailure(ex);
            State = ConnectionState.Faulted;

            // Drop the failed session so a subsequent connect (for example after changing an
            // expired password) builds a fresh connection from the current profile.
            if (_session is not null)
            {
                await _session.DisposeAsync();
                _session = null;
            }

            throw;
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        if (_session is not null)
        {
            await _session.CloseAsync(cancellationToken);
        }

        ServerVersion = null;
        LastError = null;
        LastFailureKind = ConnectionFailureKind.Unknown;
        State = ConnectionState.Disconnected;
    }

    /// <summary>
    /// Replaces the login's password on the server and updates the in-memory profile under the key
    /// the provider reports. Caller persists the updated secret to Credential Manager.
    /// </summary>
    public async Task ChangePasswordAsync(string newPassword, CancellationToken cancellationToken = default)
    {
        if (Provider is null)
        {
            throw new InvalidOperationException(
                $"The '{ProviderId}' driver isn't installed. Install it in Settings > Drivers.");
        }

        try
        {
            var secretKey = await Provider.ChangePasswordAsync(Profile, newPassword, cancellationToken);
            await ApplyUpdatedSecretAsync(secretKey, newPassword);
            AppLog.Info("connection", $"password changed: {ProviderName} ({ProviderId})");
        }
        catch (Exception ex)
        {
            AppLog.Error("connection", $"password change failed: {ProviderName} ({ProviderId})", ex);
            throw;
        }
    }

    /// <summary>
    /// Updates one secret in the profile after an out-of-band change (such as resetting an expired
    /// password from the Test button in Workspace settings) and clears any stale expired-password state.
    /// </summary>
    public async Task ApplyUpdatedSecretAsync(string secretKey, string newSecret)
    {
        if (!string.IsNullOrWhiteSpace(secretKey))
        {
            Profile.Values[secretKey] = newSecret;
        }

        if (_session is not null && !IsConnected)
        {
            await _session.DisposeAsync();
            _session = null;
        }

        if (!IsConnected)
        {
            LastError = null;
            LastFailureKind = ConnectionFailureKind.Unknown;
            State = ConnectionState.Disconnected;
        }
    }

    public Task<IReadOnlyList<DatabaseInfo>> GetDatabaseDetailsAsync(CancellationToken cancellationToken = default) =>
        RequireSession().GetDatabaseDetailsAsync(cancellationToken);

    /// <summary>
    /// Creates an unopened session for a query tab. Each tab owns its session, so transactions,
    /// temp tables and <c>SET</c> options stay local to that tab. The workspace keeps only the
    /// control session used for connection state and the database list.
    /// </summary>
    public IDatabaseConnection CreateSession()
    {
        if (Provider is null)
        {
            throw new InvalidOperationException(
                $"The '{ProviderId}' driver isn't installed. Install it in Settings > Drivers.");
        }

        return Provider.CreateConnection(Profile);
    }

    /// <summary>Swaps the provider/profile (from the connection dialog). Closes any live session.</summary>
    public async Task ReconfigureAsync(string providerId, ConnectionProfile profile)
    {
        await DisconnectAsync();

        if (_session is not null)
        {
            await _session.DisposeAsync();
            _session = null;
        }

        ProviderId = providerId;
        Profile = profile;
        Provider = DatabaseProviderCatalog.Find(providerId);
        SecretKeys = CaptureSecretKeys(Provider);

        OnPropertyChanged(nameof(ProviderId));
        OnPropertyChanged(nameof(Profile));
        OnPropertyChanged(nameof(Provider));
        OnPropertyChanged(nameof(ProviderName));
        OnPropertyChanged(nameof(Dialect));
        OnPropertyChanged(nameof(EditorLanguage));
        OnPropertyChanged(nameof(Endpoint));
        OnPropertyChanged(nameof(Identity));
        OnPropertyChanged(nameof(SecurityWarning));
        OnPropertyChanged(nameof(StatusLine));
        OnPropertyChanged(nameof(NeedsPasswordChange));
        OnPropertyChanged(nameof(ConnectionActionLabel));
    }

    /// <summary>
    /// Re-resolves the provider after a driver is installed while the app is running. Safe to call
    /// repeatedly; does nothing when the provider was already there.
    /// </summary>
    public bool RefreshProvider()
    {
        var provider = DatabaseProviderCatalog.Find(ProviderId);
        if (provider is null)
        {
            return false;
        }

        if (ReferenceEquals(provider, Provider))
        {
            return true;
        }

        Provider = provider;
        SecretKeys = CaptureSecretKeys(provider);
        OnPropertyChanged(nameof(Provider));
        OnPropertyChanged(nameof(ProviderName));
        OnPropertyChanged(nameof(Dialect));
        OnPropertyChanged(nameof(EditorLanguage));
        OnPropertyChanged(nameof(Endpoint));
        OnPropertyChanged(nameof(Identity));
        OnPropertyChanged(nameof(SecurityWarning));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusLine));
        OnPropertyChanged(nameof(ConnectionActionLabel));
        return true;
    }

    public async ValueTask DisposeAsync()
    {
        if (_session is not null)
        {
            await _session.DisposeAsync();
            _session = null;
        }
    }

    private static IReadOnlySet<string> CaptureSecretKeys(IDatabaseProvider? provider) =>
        provider?.Settings
            .Where(setting => setting.Kind == ProviderSettingKind.Password)
            .Select(setting => setting.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase)
        ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private IDatabaseConnection RequireSession() =>
        _session ?? throw new InvalidOperationException("Not connected — connect the workspace first.");
}
