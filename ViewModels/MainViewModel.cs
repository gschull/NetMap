using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetMap.Models;
using System.Threading;
using NetMap.Services;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace NetMap.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {
        private readonly NetworkDiscoveryService _networkService;
        private CancellationTokenSource? _scanCts;
        private IProgress<ScanProgress>? _scanProgressReporter;

        [ObservableProperty]
        private string _statusMessage = "Ready";

    [ObservableProperty]
    private double _scanProgress = 0;

        [ObservableProperty]
        private bool _isScanning = false;

        [ObservableProperty]
        private string _targetSubnet = "192.168.1.0/24";

        [ObservableProperty]
        private string _traceTarget = "8.8.8.8";

        [ObservableProperty]
        private NetworkInterface? _selectedInterface;

        public ObservableCollection<NetworkDevice> Devices { get; } = new();
        public ObservableCollection<NetworkInterface> NetworkInterfaces { get; } = new();
        public ObservableCollection<TraceHop> TraceHops { get; } = new();
    public ObservableCollection<string> LogLines { get; } = new();

    public ICommand ScanNetworkCommand { get; }
    public ICommand CancelScanCommand { get; }
        public ICommand TraceRouteCommand { get; }
        public ICommand RefreshInterfacesCommand { get; }
        public ICommand PingDeviceCommand { get; }

        public MainViewModel()
        {
            _networkService = new NetworkDiscoveryService();

            ScanNetworkCommand = new AsyncRelayCommand(ScanNetworkAsync);
            CancelScanCommand = new RelayCommand(CancelScan, () => IsScanning);
            TraceRouteCommand = new AsyncRelayCommand(TraceRouteAsync);
            RefreshInterfacesCommand = new AsyncRelayCommand(RefreshInterfacesAsync);
            PingDeviceCommand = new AsyncRelayCommand<NetworkDevice>(PingDeviceAsync);
            RefreshLogsCommand = new RelayCommand(RefreshLogs);
            ClearLogsCommand = new RelayCommand(ClearLogs);
            ExportDevicesCommand = new RelayCommand(ExportDevicesToCsv, () => Devices.Count > 0);

            _ = Task.Run(RefreshInterfacesAsync);
            
            // Load logs on startup
            RefreshLogs();
        }

        public ICommand RefreshLogsCommand { get; }
        public ICommand ClearLogsCommand { get; }
        public ICommand ExportDevicesCommand { get; }

        private void ExportDevicesToCsv()
        {
            try
            {
                var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                var filename = $"network_devices_{timestamp}.csv";
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                var exportPath = System.IO.Path.Combine(baseDir, "exports", filename);
                
                // Create exports directory if it doesn't exist
                var exportsDir = System.IO.Path.Combine(baseDir, "exports");
                if (!System.IO.Directory.Exists(exportsDir))
                {
                    System.IO.Directory.CreateDirectory(exportsDir);
                }

                using (var writer = new System.IO.StreamWriter(exportPath))
                {
                    // Write CSV header
                    writer.WriteLine("IPAddress,MacAddress,HostName,DeviceType,Vendor,ResponseTime,Status,LastSeen");
                    
                    // Write device data
                    foreach (var device in Devices)
                    {
                        var line = $"\"{device.IPAddress}\",\"{device.MacAddress}\",\"{device.HostName}\",\"{device.DeviceType}\",\"{device.Vendor}\",{device.ResponseTime},\"{device.Status}\",\"{device.LastSeen:yyyy-MM-dd HH:mm:ss}\"";
                        writer.WriteLine(line);
                    }
                }

                StatusMessage = $"Exported {Devices.Count} devices to {filename}";
                Logger.Log($"Exported {Devices.Count} devices to {exportPath}");
            }
            catch (Exception ex)
            {
                StatusMessage = $"Export failed: {ex.Message}";
                Logger.Log($"Export failed: {ex.Message}");
            }
        }

        private void RefreshLogs()
        {
            try
            {
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                var logPath = System.IO.Path.Combine(baseDir, "logs", "netmap.log");
                LogLines.Clear();
                if (System.IO.File.Exists(logPath))
                {
                    var lines = System.IO.File.ReadAllLines(logPath).TakeLast(500).Reverse();
                    foreach (var line in lines) LogLines.Add(line);
                    StatusMessage = $"Loaded {LogLines.Count} log entries";
                }
                else
                {
                    LogLines.Add("No log file found.");
                }
            }
            catch (Exception ex)
            {
                LogLines.Add($"Failed to read logs: {ex.Message}");
            }
        }

        private void ClearLogs()
        {
            try
            {
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                var logPath = System.IO.Path.Combine(baseDir, "logs", "netmap.log");
                if (System.IO.File.Exists(logPath))
                {
                    System.IO.File.WriteAllText(logPath, string.Empty);
                    LogLines.Clear();
                    LogLines.Add("Log file cleared.");
                    StatusMessage = "Log file cleared";
                    Logger.Log("Log file cleared by user");
                }
            }
            catch (Exception ex)
            {
                LogLines.Add($"Failed to clear logs: {ex.Message}");
            }
        }

        private async Task ScanNetworkAsync()
        {
            IsScanning = true;
            StatusMessage = "Scanning network...";
            Devices.Clear();
            ScanProgress = 0;

            _scanCts = new CancellationTokenSource();

            // Progress reporter that updates device list and scan percentage
            _scanProgressReporter = new Progress<ScanProgress>(sp =>
            {
                // Update percentage
                ScanProgress = sp.Percentage;
                
                // Add device if found
                if (sp.Device != null)
                {
                    Devices.Add(sp.Device);
                }
                
                StatusMessage = $"Scanning... {sp.HostsScanned}/{sp.TotalHosts} hosts ({sp.Percentage:F1}%) - Found {Devices.Count} devices";
            });

            ((RelayCommand)CancelScanCommand).NotifyCanExecuteChanged();

            try
            {
                var devices = await _networkService.ScanSubnetAsync(TargetSubnet, 1000, _scanCts.Token, _scanProgressReporter);

                // Ensure final list reflects results
                Devices.Clear();
                foreach (var device in devices)
                {
                    Devices.Add(device);
                }

                ScanProgress = 100;
                StatusMessage = $"Scan complete. Found {devices.Count} devices.";
                ((RelayCommand)ExportDevicesCommand).NotifyCanExecuteChanged();
            }
            catch (OperationCanceledException)
            {
                StatusMessage = "Scan cancelled.";
                ScanProgress = 0;
            }
            catch (Exception ex)
            {
                StatusMessage = $"Scan failed: {ex.Message}";
                ScanProgress = 0;
            }
            finally
            {
                IsScanning = false;
                _scanCts = null;
                ((RelayCommand)CancelScanCommand).NotifyCanExecuteChanged();
            }
        }

        private void CancelScan()
        {
            if (_scanCts != null && !_scanCts.IsCancellationRequested)
            {
                _scanCts.Cancel();
                StatusMessage = "Cancelling scan...";
            }
        }

        private async Task TraceRouteAsync()
        {
            StatusMessage = "Tracing route...";
            TraceHops.Clear();

            try
            {
                var trace = await _networkService.TraceRouteAsync(TraceTarget);
                
                foreach (var hop in trace.Hops)
                {
                    TraceHops.Add(hop);
                }

                StatusMessage = $"Trace complete to {TraceTarget}";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Trace failed: {ex.Message}";
            }
        }

        private async Task RefreshInterfacesAsync()
        {
            try
            {
                var interfaces = await _networkService.GetNetworkInterfacesAsync();
                
                NetworkInterfaces.Clear();
                foreach (var netInterface in interfaces)
                {
                    NetworkInterfaces.Add(netInterface);
                }

                if (NetworkInterfaces.Any() && SelectedInterface == null)
                {
                    SelectedInterface = NetworkInterfaces.First();
                    
                    // Auto-detect subnet from selected interface
                    if (!string.IsNullOrEmpty(SelectedInterface.IPAddress))
                    {
                        var ip = System.Net.IPAddress.Parse(SelectedInterface.IPAddress);
                        var bytes = ip.GetAddressBytes();
                        TargetSubnet = $"{bytes[0]}.{bytes[1]}.{bytes[2]}.0/24";
                    }
                }

                StatusMessage = $"Found {interfaces.Count} network interfaces";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Failed to refresh interfaces: {ex.Message}";
            }
        }

        private async Task PingDeviceAsync(NetworkDevice? device)
        {
            if (device == null) return;

            StatusMessage = $"Pinging {device.IPAddress}...";

            try
            {
                var updatedDevice = await _networkService.PingDeviceAsync(device.IPAddress!, 3000);
                
                device.IsReachable = updatedDevice.IsReachable;
                device.ResponseTime = updatedDevice.ResponseTime;
                device.LastSeen = updatedDevice.LastSeen;

                StatusMessage = $"Ping to {device.IPAddress}: {(device.IsReachable ? $"{device.ResponseTime}ms" : "Failed")}";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Ping failed: {ex.Message}";
            }
        }

        partial void OnSelectedInterfaceChanged(NetworkInterface? value)
        {
            if (value?.IPAddress != null)
            {
                var ip = System.Net.IPAddress.Parse(value.IPAddress);
                var bytes = ip.GetAddressBytes();
                TargetSubnet = $"{bytes[0]}.{bytes[1]}.{bytes[2]}.0/24";
            }
        }
    }
}