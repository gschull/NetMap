using System;
using System.Linq;
using NetMapCli.Services;
using NetMapCli.Models;

namespace NetMapCli
{
    class Program
    {
        static async System.Threading.Tasks.Task<int> Main(string[] args)
        {
            Console.WriteLine("NetMap CLI - quick network check\n");

            var service = new NetworkDiscoveryService();

            // If 'scan' argument is provided, run a subnet scan using the first active interface
            if (args.Length > 0 && args[0].ToLowerInvariant() == "scan")
            {
                Console.WriteLine("Enumerating network interfaces...");
                var ifaces = await service.GetNetworkInterfacesAsync();
                var active = ifaces.FirstOrDefault(i => i.IsUp && !string.IsNullOrEmpty(i.IPAddress));
                if (active == null)
                {
                    Console.WriteLine("No active interface found to scan from.");
                    return 1;
                }

                // derive /24 subnet from IP
                var parts = active.IPAddress!.Split('.');
                var subnet = $"{parts[0]}.{parts[1]}.{parts[2]}.0/24";
                Console.WriteLine($"Scanning subnet {subnet} from interface {active.Name} ({active.IPAddress})...");

                var devices = await service.ScanSubnetAsync(subnet, 500);
                Console.WriteLine($"Found {devices.Count} devices:");
                foreach (var d in devices)
                {
                    Console.WriteLine($"- {d.IPAddress} {d.HostName} {d.MacAddress} {d.DeviceType} {d.ResponseTime}ms");
                }

                Console.WriteLine("\nScan complete.");
                return 0;
            }

            // default behavior: basic checks
            Console.WriteLine("Enumerating network interfaces...");
            var interfaces = await service.GetNetworkInterfacesAsync();
            foreach (var ni in interfaces)
            {
                Console.WriteLine($"- {ni.Name}: {ni.IPAddress} (Gateway: {ni.Gateway}) MAC: {ni.MacAddress} Up: {ni.IsUp}");
            }

            var target = "8.8.8.8";
            Console.WriteLine($"\nPinging {target}...");
            var pingResult = await service.PingDeviceAsync(target, 2000);
            Console.WriteLine($"Reachable: {pingResult.IsReachable}, RTT: {pingResult.ResponseTime}ms, Hostname: {pingResult.HostName}");

            Console.WriteLine($"\nTracing route to {target}...");
            var trace = await service.TraceRouteAsync(target);
            foreach (var hop in trace.Hops.OrderBy(h => h.HopNumber))
            {
                Console.WriteLine($"{hop.HopNumber}: {hop.IPAddress} {hop.HostName} {hop.ResponseTimeDisplay}");
            }

            Console.WriteLine("\nDone.");
            return 0;
        }
    }
}