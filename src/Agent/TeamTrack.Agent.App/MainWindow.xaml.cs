using System.ComponentModel;
using System.Windows;
using TeamTrack.Agent.Core.Models;
using TeamTrack.Agent.Core.Services;

namespace TeamTrack.Agent.App;

public partial class MainWindow : Window
{
    private readonly AgentSyncWorker _worker;

    public MainWindow(AgentSyncWorker worker)
    {
        InitializeComponent();
        _worker = worker;

        var cfg = _worker.GetConfig();
        TxtBackendUrl.Text = cfg.BackendUrl;
        TxtEmployeeEmail.Text = string.Equals(cfg.EmployeeEmail, "AUTO", StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : cfg.EmployeeEmail;

        var snapshot = _worker.GetStatusSnapshot();
        SettingsPanel.Visibility = snapshot.IsAuthorized ? Visibility.Collapsed : Visibility.Visible;
        UpdateSnapshot(snapshot);
    }

    public void UpdateSnapshot(AgentStatusSnapshot snapshot)
    {
        StatusBanner.Text = $"Status: {snapshot.StatusMessage}";
        TxtLiveState.Text = $"{snapshot.LiveStatus} ({(snapshot.IsConnected ? "Connected" : "Offline")})";
        TxtWindowsUser.Text = snapshot.WindowsUsername;
        TxtMacAddress.Text = snapshot.MacAddress;
        TxtQueueCount.Text = $"{snapshot.PendingQueueCount} events";
        TxtLastSync.Text = snapshot.LastSyncUtc?.ToString("yyyy-MM-dd HH:mm:ss") ?? "Never";

        var canEdit = !snapshot.IsRegistrationLocked;
        TxtBackendUrl.IsEnabled = canEdit;
        TxtEmployeeEmail.IsEnabled = canEdit;

        // Only sync text from config when locked or not actively being edited
        if (!canEdit)
        {
            var cfg = _worker.GetConfig();
            if (!string.IsNullOrWhiteSpace(cfg.BackendUrl))
            {
                TxtBackendUrl.Text = cfg.BackendUrl;
            }
            if (!string.IsNullOrWhiteSpace(cfg.EmployeeEmail) && !string.Equals(cfg.EmployeeEmail, "AUTO", StringComparison.OrdinalIgnoreCase))
            {
                TxtEmployeeEmail.Text = cfg.EmployeeEmail;
            }
        }
    }

    private void BtnSettings_Click(object sender, RoutedEventArgs e)
    {
        SettingsPanel.Visibility = SettingsPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private async void BtnRegister_Click(object sender, RoutedEventArgs e)
    {
        BtnRegister.IsEnabled = false;
        try
        {
            var result = await _worker.RequestRegistrationAsync(TxtBackendUrl.Text, TxtEmployeeEmail.Text);
            StatusBanner.Text = $"Status: {result}";
            UpdateSnapshot(_worker.GetStatusSnapshot());
        }
        finally
        {
            BtnRegister.IsEnabled = true;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Minimize to system tray instead of terminating background monitoring
        e.Cancel = true;
        Hide();
    }
}
