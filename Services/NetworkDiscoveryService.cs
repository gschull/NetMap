using System.Net;
using System.Net.NetworkInformation;
using System.Management;
using NetMap.Models;
using System.Text.RegularExpressions;
using System.Diagnostics;

namespace NetMap.Services
{
    public class NetworkDiscoveryService
    {
        public async Task<List<Models.NetworkInterface>> GetNetworkInterfacesAsync()
        {
            Logger.Log("GetNetworkInterfacesAsync: start");
            var interfaces = new List<Models.NetworkInterface>();
            
            await Task.Run(() =>
            {
                var networkInterfaces = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces();
                
                foreach (var netInterface in networkInterfaces)
                {
                    if (netInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;

                    var properties = netInterface.GetIPProperties();
                    var ipAddress = properties.UnicastAddresses
                        .FirstOrDefault(ip => ip.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)?.Address?.ToString();

                    if (!string.IsNullOrEmpty(ipAddress))
                    {
                        interfaces.Add(new Models.NetworkInterface
                        {
                            Name = netInterface.Name,
                            Description = netInterface.Description,
                            IPAddress = ipAddress,
                            Gateway = properties.GatewayAddresses.FirstOrDefault()?.Address?.ToString(),
                            MacAddress = netInterface.GetPhysicalAddress().ToString(),
                            IsUp = netInterface.OperationalStatus == OperationalStatus.Up,
                            Type = netInterface.NetworkInterfaceType,
                            Speed = netInterface.Speed
                        });
                    }
                }
            });

            Logger.Log($"GetNetworkInterfacesAsync: found {interfaces.Count} interfaces");
            return interfaces;
        }

        public async Task<List<NetworkDevice>> ScanSubnetAsync(string subnet, int timeout = 1000)
        {
            // Back-compat wrapper: call the cancellable implementation without cancellation or progress
            return await ScanSubnetAsync(subnet, timeout, CancellationToken.None, (IProgress<ScanProgress>?)null);
        }

        // Overload with cancellation and ScanProgress reporting
        public async Task<List<NetworkDevice>> ScanSubnetAsync(string subnet, int timeout, CancellationToken cancellationToken, IProgress<ScanProgress>? progress)
        {
            Logger.Log($"ScanSubnetAsync (ScanProgress): start subnet={subnet} timeout={timeout}");
            var devices = new List<NetworkDevice>();

            // Parse subnet (e.g., "192.168.1.0/24")
            var parts = subnet.Split('/');
            if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var baseIp) || !int.TryParse(parts[1], out var prefixLength))
                return devices;

            var ipBytes = baseIp.GetAddressBytes();
            var hostBits = 32 - prefixLength;
            var hostCount = (int)Math.Pow(2, hostBits) - 2; // Exclude network and broadcast

            var semaphore = new SemaphoreSlim(50); // Limit concurrent pings
            var tasks = new List<Task>();
            var scannedCount = 0;

            for (int i = 1; i <= hostCount; i++)
            {
                if (cancellationToken.IsCancellationRequested) break;

                await semaphore.WaitAsync(cancellationToken);

                var idx = i; // capture
                tasks.Add(Task.Run(async () =>
                {
                    try
                    {
                        var testIp = new IPAddress(new byte[] { ipBytes[0], ipBytes[1], ipBytes[2], (byte)(ipBytes[3] + idx) });
                        var device = await PingDeviceAsync(testIp.ToString(), timeout);
                        
                        NetworkDevice? foundDevice = null;
                        if (device.IsReachable)
                        {
                            lock (devices)
                            {
                                devices.Add(device);
                            }
                            foundDevice = device;
                        }

                        // Report progress for every host scanned
                        var count = Interlocked.Increment(ref scannedCount);
                        progress?.Report(new ScanProgress 
                        { 
                            Device = foundDevice, 
                            HostsScanned = count, 
                            TotalHosts = hostCount 
                        });
                    }
                    catch (OperationCanceledException) { /*ignore*/ }
                    catch (Exception ex)
                    {
                        Logger.Log($"ScanSubnetAsync: error scanning host idx={idx}: {ex.Message}");
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                }, cancellationToken));
            }

            try
            {
                await Task.WhenAll(tasks);
            }
            catch (OperationCanceledException)
            {
                Logger.Log("ScanSubnetAsync: cancelled");
            }

            var result = devices.OrderBy(d => IPAddress.Parse(d.IPAddress!)).ToList();
            Logger.Log($"ScanSubnetAsync: found {result.Count} reachable devices (final)");
            return result;
        }

        // New overload with cancellation and progress reporting
        public async Task<List<NetworkDevice>> ScanSubnetAsync(string subnet, int timeout, CancellationToken cancellationToken, IProgress<NetworkDevice>? progress)
        {
            Logger.Log($"ScanSubnetAsync (cancellable): start subnet={subnet} timeout={timeout}");
            var devices = new List<NetworkDevice>();

            // Parse subnet (e.g., "192.168.1.0/24")
            var parts = subnet.Split('/');
            if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var baseIp) || !int.TryParse(parts[1], out var prefixLength))
                return devices;

            var ipBytes = baseIp.GetAddressBytes();
            var hostBits = 32 - prefixLength;
            var hostCount = (int)Math.Pow(2, hostBits) - 2; // Exclude network and broadcast

            var semaphore = new SemaphoreSlim(50); // Limit concurrent pings
            var tasks = new List<Task>();

            for (int i = 1; i <= hostCount; i++)
            {
                if (cancellationToken.IsCancellationRequested) break;

                await semaphore.WaitAsync(cancellationToken);

                var idx = i; // capture
                tasks.Add(Task.Run(async () =>
                {
                    try
                    {
                        var testIp = new IPAddress(new byte[] { ipBytes[0], ipBytes[1], ipBytes[2], (byte)(ipBytes[3] + idx) });
                        var device = await PingDeviceAsync(testIp.ToString(), timeout);
                        if (device.IsReachable)
                        {
                            lock (devices)
                            {
                                devices.Add(device);
                            }
                            progress?.Report(device);
                        }
                    }
                    catch (OperationCanceledException) { /*ignore*/ }
                    catch (Exception ex)
                    {
                        Logger.Log($"ScanSubnetAsync: error scanning host idx={idx}: {ex.Message}");
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                }, cancellationToken));
            }

            try
            {
                await Task.WhenAll(tasks);
            }
            catch (OperationCanceledException)
            {
                Logger.Log("ScanSubnetAsync: cancelled");
            }

            var result = devices.OrderBy(d => IPAddress.Parse(d.IPAddress!)).ToList();
            Logger.Log($"ScanSubnetAsync: found {result.Count} reachable devices (final)");
            return result;
        }

        public async Task<NetworkDevice> PingDeviceAsync(string ipAddress, int timeout = 1000)
        {
            var device = new NetworkDevice
            {
                IPAddress = ipAddress,
                LastSeen = DateTime.Now
            };

            try
            {
                Logger.Log($"PingDeviceAsync: ping {ipAddress} timeout={timeout}");
                using var ping = new Ping();
                var reply = await ping.SendPingAsync(ipAddress, timeout);
                
                device.IsReachable = reply.Status == IPStatus.Success;
                device.ResponseTime = reply.RoundtripTime;

                if (device.IsReachable)
                {
                    // Try to resolve hostname
                    try
                    {
                        var hostEntry = await Dns.GetHostEntryAsync(ipAddress);
                        device.HostName = hostEntry.HostName;
                    }
                    catch
                    {
                        device.HostName = "Unknown";
                    }

                    // Try to get MAC address from ARP table
                    device.MacAddress = GetMacFromArpTable(ipAddress);
                    
                    // Try to determine device type
                    device.DeviceType = await DetermineDeviceTypeAsync(ipAddress);
                }
            }
            catch (Exception ex)
            {
                device.IsReachable = false;
                Logger.Log($"PingDeviceAsync: error pinging {ipAddress}: {ex.Message}");
            }

            Logger.Log($"PingDeviceAsync: {ipAddress} reachable={device.IsReachable} rtt={device.ResponseTime}");
            return device;
        }

        public async Task<NetworkTrace> TraceRouteAsync(string destination, int maxHops = 30, int timeout = 5000)
        {
            var trace = new NetworkTrace
            {
                Destination = destination,
                Timestamp = DateTime.Now
            };

            Logger.Log($"TraceRouteAsync: start destination={destination} maxHops={maxHops}");
            await Task.Run(() =>
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "tracert",
                        Arguments = $"-h {maxHops} -w {timeout} {destination}",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();

                trace.Hops = ParseTracerouteOutput(output);
                trace.IsComplete = true;
                Logger.Log($"TraceRouteAsync: hops={trace.Hops.Count}");
            });

            return trace;
        }

        private List<TraceHop> ParseTracerouteOutput(string output)
        {
            var hops = new List<TraceHop>();
            var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);

            foreach (var line in lines.Skip(4)) // Skip header lines
            {
                var match = Regex.Match(line.Trim(), @"^\s*(\d+)\s+(.+)$");
                if (!match.Success) continue;

                var hopNumber = int.Parse(match.Groups[1].Value);
                var hopData = match.Groups[2].Value;

                var hop = new TraceHop { HopNumber = hopNumber };

                if (hopData.Contains("*"))
                {
                    hop.TimedOut = true;
                }
                else
                {
                    var timeMatches = Regex.Matches(hopData, @"(\d+)\s*ms");
                    var ipMatch = Regex.Match(hopData, @"\[?(\d+\.\d+\.\d+\.\d+)\]?");

                    if (timeMatches.Count >= 3)
                    {
                        hop.ResponseTime1 = long.Parse(timeMatches[0].Groups[1].Value);
                        hop.ResponseTime2 = long.Parse(timeMatches[1].Groups[1].Value);
                        hop.ResponseTime3 = long.Parse(timeMatches[2].Groups[1].Value);
                    }

                    if (ipMatch.Success)
                    {
                        hop.IPAddress = ipMatch.Groups[1].Value;
                        hop.HostName = hopData.Split(' ')[0];
                    }
                }

                hops.Add(hop);
            }

            return hops;
        }

        private string? GetMacFromArpTable(string ipAddress)
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "arp",
                        Arguments = $"-a {ipAddress}",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();

                var match = Regex.Match(output, @"([0-9a-fA-F]{2}[:-]){5}[0-9a-fA-F]{2}");
                return match.Success ? match.Value : null;
            }
            catch
            {
                return null;
            }
        }

        private async Task<string> DetermineDeviceTypeAsync(string ipAddress)
        {
            // Simple device type detection based on common ports
            var commonPorts = new Dictionary<int, string>
            {
                { 80, "Web Server" },
                { 443, "Web Server (HTTPS)" },
                { 22, "SSH Server" },
                { 23, "Telnet Device" },
                { 161, "SNMP Device" },
                { 135, "Windows Computer" },
                { 445, "Windows Computer" },
                { 548, "macOS Computer" },
                { 631, "Printer" }
            };

            foreach (var port in commonPorts.Keys)
            {
                if (await IsPortOpenAsync(ipAddress, port, 1000))
                {
                    return commonPorts[port];
                }
            }

            return "Unknown Device";
        }

        private async Task<bool> IsPortOpenAsync(string host, int port, int timeout)
        {
            try
            {
                using var client = new System.Net.Sockets.TcpClient();
                var connectTask = client.ConnectAsync(host, port);
                var timeoutTask = Task.Delay(timeout);

                var completedTask = await Task.WhenAny(connectTask, timeoutTask);
                return completedTask == connectTask && client.Connected;
            }
            catch
            {
                return false;
            }
        }
    }
}