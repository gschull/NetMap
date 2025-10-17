using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using NetMapCli.Models;

namespace NetMapCli.Services
{
    public class NetworkDiscoveryService
    {
        public async Task<List<NetMapCli.Models.NetworkInterface>> GetNetworkInterfacesAsync()
        {
            Logger.Log("GetNetworkInterfacesAsync: start");
            var interfaces = new List<NetMapCli.Models.NetworkInterface>();

            await Task.Run(() =>
            {
                var netInterfaces = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces();
                foreach (var netInterface in netInterfaces)
                {
                    if (netInterface.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                        continue;

                    var properties = netInterface.GetIPProperties();
                    var ipAddress = properties.UnicastAddresses
                        .FirstOrDefault(ip => ip.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)?.Address?.ToString();

                    if (!string.IsNullOrEmpty(ipAddress))
                    {
                        interfaces.Add(new NetMapCli.Models.NetworkInterface
                        {
                            Name = netInterface.Name,
                            Description = netInterface.Description,
                            IPAddress = ipAddress,
                            Gateway = properties.GatewayAddresses.FirstOrDefault()?.Address?.ToString(),
                            MacAddress = netInterface.GetPhysicalAddress().ToString(),
                            IsUp = netInterface.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up,
                            Type = netInterface.NetworkInterfaceType,
                            Speed = netInterface.Speed
                        });
                    }
                }
            });

            Logger.Log($"GetNetworkInterfacesAsync: found {interfaces.Count} interfaces");
            return interfaces;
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
                    try
                    {
                        var hostEntry = await Dns.GetHostEntryAsync(ipAddress);
                        device.HostName = hostEntry.HostName;
                    }
                    catch { device.HostName = "Unknown"; }

                    device.MacAddress = GetMacFromArpTable(ipAddress);
                }
            }
            catch (Exception ex) { device.IsReachable = false; Logger.Log($"PingDeviceAsync: error pinging {ipAddress}: {ex.Message}"); }

            Logger.Log($"PingDeviceAsync: {ipAddress} reachable={device.IsReachable} rtt={device.ResponseTime}");
            return device;
        }

        public async Task<NetworkTrace> TraceRouteAsync(string destination, int maxHops = 30, int timeout = 5000)
        {
            var trace = new NetworkTrace { Destination = destination, Timestamp = DateTime.Now };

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

        private List<Models.TraceHop> ParseTracerouteOutput(string output)
        {
            var hops = new List<Models.TraceHop>();
            var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);

            foreach (var line in lines.Skip(4))
            {
                var match = Regex.Match(line.Trim(), @"^\s*(\d+)\s+(.+)$");
                if (!match.Success) continue;

                var hopNumber = int.Parse(match.Groups[1].Value);
                var hopData = match.Groups[2].Value;

                var hop = new Models.TraceHop { HopNumber = hopNumber };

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
            catch { return null; }
        }

        // Simple subnet scanner for CLI (./scan uses this)
        public async Task<List<NetworkDevice>> ScanSubnetAsync(string subnet, int timeout = 500)
        {
            Logger.Log($"ScanSubnetAsync: start subnet={subnet}");
            var devices = new List<NetworkDevice>();

            var parts = subnet.Split('/');
            if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var baseIp) || !int.TryParse(parts[1], out var prefix))
                return devices;

            var bytes = baseIp.GetAddressBytes();
            for (int i = 1; i < 255; i++)
            {
                var ip = new IPAddress(new byte[] { bytes[0], bytes[1], bytes[2], (byte)i }).ToString();
                var d = await PingDeviceAsync(ip, timeout);
                if (d.IsReachable) devices.Add(d);
            }

            Logger.Log($"ScanSubnetAsync: found {devices.Count} devices");
            return devices;
        }
    }
}
