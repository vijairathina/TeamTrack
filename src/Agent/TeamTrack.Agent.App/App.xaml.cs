using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Win32;
using TeamTrack.Agent.Core.Models;
using TeamTrack.Agent.Core.Services;
using Forms = System.Windows.Forms;

namespace TeamTrack.Agent.App;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private IHost? _host;
    private Forms.NotifyIcon? _trayIcon;
    private MainWindow? _mainWindow;
    private AgentSyncWorker? _worker;

    private static string InstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TeamTrackApp");

    private static string InstalledExePath => Path.Combine(InstallDir, "TeamTrack.exe");

    protected override async void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Any(a => string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(a, "--notify-uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            await HandleUninstallAsync(e.Args.Contains("--notify-uninstall", StringComparer.OrdinalIgnoreCase));
            Shutdown();
            return;
        }

        // If launched as standalone TeamTrack.exe from outside InstallDir (e.g. Installer/TeamTrack/TeamTrack.exe),
        // install to LocalAppData\TeamTrackApp, register Auto-Start + Add/Remove Programs, and launch in tray.
        var currentExe = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(currentExe) &&
            currentExe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(Path.GetFileName(currentExe), "dotnet.exe", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(Path.GetFullPath(currentExe), Path.GetFullPath(InstalledExePath), StringComparison.OrdinalIgnoreCase))
        {
            InstallAndLaunch(currentExe);
            Shutdown();
            return;
        }

        _singleInstanceMutex = new Mutex(true, @"Global\TeamTrack.Agent.SingleInstance", out var createdNew);
        if (!createdNew)
        {
            System.Windows.MessageBox.Show(
                "TeamTrack Monitoring Agent is already running in the system tray.",
                "TeamTrack",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);

        _host = Host.CreateDefaultBuilder(e.Args)
            .ConfigureServices(services =>
            {
                services.AddHttpClient<AgentApiClient>();
                services.AddSingleton<ISystemActivityProbe, Win32ActivityProbe>();
                services.AddSingleton<EncryptedStorageService>();
                services.AddSingleton<AgentSyncWorker>();
                services.AddHostedService(sp => sp.GetRequiredService<AgentSyncWorker>());
            })
            .Build();

        _worker = _host.Services.GetRequiredService<AgentSyncWorker>();
        _worker.StatusUpdated += OnWorkerStatusUpdated;

        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionEnding += OnSessionEnding;

        EnsureAutoStartEnabled();
        InitializeTrayIcon();
        await _host.StartAsync();
        // Always remain in system tray on startup (no desktop shortcut, no forced popup)
    }

    private static void InstallAndLaunch(string sourceExe)
    {
        try
        {
            // Stop any existing installed instance before replacing binary
            foreach (var proc in Process.GetProcessesByName("TeamTrack"))
            {
                if (proc.Id != Environment.ProcessId)
                {
                    try { proc.Kill(); proc.WaitForExit(3000); } catch { }
                }
            }

            Directory.CreateDirectory(InstallDir);
            File.Copy(sourceExe, InstalledExePath, overwrite: true);

            using (var runKey = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", writable: true))
            {
                runKey?.SetValue("TeamTrackAgent", $"\"{InstalledExePath}\"");
            }

            using (var uninstKey = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\TeamTrack", writable: true))
            {
                if (uninstKey is not null)
                {
                    uninstKey.SetValue("DisplayName", "TeamTrack Monitoring Agent");
                    uninstKey.SetValue("Publisher", "TeamTrack Enterprise");
                    uninstKey.SetValue("DisplayVersion", "1.0.0");
                    uninstKey.SetValue("DisplayIcon", InstalledExePath);
                    uninstKey.SetValue("InstallLocation", InstallDir);
                    uninstKey.SetValue("UninstallString", $"\"{InstalledExePath}\" --uninstall");
                    uninstKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    uninstKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = InstalledExePath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Installation failed: {ex.Message}", "TeamTrack Installer", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static async Task HandleUninstallAsync(bool notifyOnly)
    {
        try
        {
            var storage = new EncryptedStorageService();
            var cfg = storage.LoadConfig();
            if (!string.IsNullOrWhiteSpace(cfg.BackendUrl) && !string.IsNullOrWhiteSpace(cfg.MachineId))
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                var client = new AgentApiClient(http);
                await client.NotifyUninstallAsync(cfg.BackendUrl, cfg.MachineId, cfg.DeviceApiKey, DeviceEnvironmentProbe.GetWindowsUsername());
            }
        }
        catch
        {
            // Continue uninstall even if offline
        }

        if (notifyOnly)
        {
            return;
        }

        try
        {
            foreach (var proc in Process.GetProcessesByName("TeamTrack"))
            {
                if (proc.Id != Environment.ProcessId)
                {
                    try { proc.Kill(); proc.WaitForExit(3000); } catch { }
                }
            }

            using (var runKey = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", writable: true))
            {
                runKey?.DeleteValue("TeamTrackAgent", throwOnMissingValue: false);
            }

            Registry.CurrentUser.DeleteSubKeyTree(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\TeamTrack", throwOnMissingSubKey: false);

            // Schedule folder removal after this process exits
            if (Directory.Exists(InstallDir))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c timeout /t 2 /nobreak >nul & rmdir /s /q \"{InstallDir}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }

            System.Windows.MessageBox.Show("TeamTrack Monitoring Agent has been uninstalled.", "TeamTrack", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch
        {
            // Best effort cleanup
        }
    }

    private void InitializeTrayIcon()
    {
        Icon trayIcon = SystemIcons.Shield;
        try
        {
            var streamInfo = GetResourceStream(new Uri("pack://application:,,,/Assets/teamtrack.ico"));
            if (streamInfo?.Stream is not null)
            {
                trayIcon = new Icon(streamInfo.Stream);
            }
        }
        catch
        {
            // Fallback to SystemIcons.Shield
        }

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = trayIcon,
            Visible = true,
            Text = "TeamTrack Agent – Starting..."
        };

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open TeamTrack Status", null, (_, _) => Dispatcher.Invoke(ShowStatusWindow));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit Agent", null, async (_, _) => await ShutdownAgentAsync());

        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(ShowStatusWindow);
    }

    private void ShowStatusWindow()
    {
        if (_worker is null)
        {
            return;
        }

        if (_mainWindow is null || !_mainWindow.IsLoaded)
        {
            _mainWindow = new MainWindow(_worker);
        }

        _mainWindow.Show();
        _mainWindow.Activate();
    }

    private void OnWorkerStatusUpdated(AgentStatusSnapshot snapshot)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_trayIcon is not null)
            {
                var text = $"TeamTrack: {snapshot.LiveStatus} | {(snapshot.IsConnected ? "Connected" : "Offline")}";
                _trayIcon.Text = text.Length > 63 ? text[..63] : text;
            }
            _mainWindow?.UpdateSnapshot(snapshot);
        });
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (_worker is null) return;
        switch (e.Reason)
        {
            case SessionSwitchReason.SessionLock:
                _worker.NotifySystemSessionEvent(AgentLoginEventType.Lock);
                break;
            case SessionSwitchReason.SessionUnlock:
                _worker.NotifySystemSessionEvent(AgentLoginEventType.Unlock);
                break;
            case SessionSwitchReason.SessionLogon:
                _worker.NotifySystemSessionEvent(AgentLoginEventType.Login);
                break;
            case SessionSwitchReason.SessionLogoff:
                _worker.NotifySystemSessionEvent(AgentLoginEventType.Logout);
                break;
        }
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (_worker is null) return;
        if (e.Mode == PowerModes.Suspend)
        {
            _worker.NotifySystemSessionEvent(AgentLoginEventType.Sleep);
        }
        else if (e.Mode == PowerModes.Resume)
        {
            _worker.NotifySystemSessionEvent(AgentLoginEventType.Resume);
        }
    }

    private void OnSessionEnding(object sender, SessionEndingEventArgs e)
    {
        _worker?.NotifySystemSessionEvent(AgentLoginEventType.Logout);
    }

    private static void EnsureAutoStartEnabled()
    {
        try
        {
            var exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath) || !exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // Skip registering dotnet.exe host during `dotnet run`
            if (string.Equals(Path.GetFileName(exePath), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", writable: true);
            key?.SetValue("TeamTrackAgent", $"\"{exePath}\"");
        }
        catch
        {
            // Non-fatal if policy restricts HKCU Run
        }
    }

    private async Task ShutdownAgentAsync()
    {
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.SessionEnding -= OnSessionEnding;

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }

        if (_host is not null)
        {
            await _host.StopAsync(TimeSpan.FromSeconds(5));
            _host.Dispose();
        }

        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();

        Shutdown();
    }
}
