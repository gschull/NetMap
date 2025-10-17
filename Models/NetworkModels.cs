using System.Net;
using System.Net.NetworkInformation;

namespace NetMap.Models
{
    public class NetworkDevice
    {
        public string? IPAddress { get; set; }
        public string? MacAddress { get; set; }
        public string? HostName { get; set; }
        public string? DeviceType { get; set; }
        public string? Vendor { get; set; }
        public long ResponseTime { get; set; }
        public bool IsReachable { get; set; }
        public int HopCount { get; set; }
        public string? Gateway { get; set; }
        public string? SubnetMask { get; set; }
        public DateTime LastSeen { get; set; }
        public string? Status => IsReachable ? "Online" : "Offline";
        public string? ResponseTimeDisplay => $"{ResponseTime}ms";
    }

    public class NetworkInterface
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? IPAddress { get; set; }
        public string? SubnetMask { get; set; }
        public string? Gateway { get; set; }
        public string? MacAddress { get; set; }
        public bool IsUp { get; set; }
        public NetworkInterfaceType Type { get; set; }
        public long Speed { get; set; }
    }

    public class RouteEntry
    {
        public string? Destination { get; set; }
        public string? Gateway { get; set; }
        public string? Mask { get; set; }
        public string? Interface { get; set; }
        public int Metric { get; set; }
    }

    public class ScanProgress
    {
        public NetworkDevice? Device { get; set; }
        public int HostsScanned { get; set; }
        public int TotalHosts { get; set; }
        public double Percentage => TotalHosts > 0 ? (double)HostsScanned / TotalHosts * 100 : 0;
    }

    public class NetworkTrace
    {
        public string? Destination { get; set; }
        public List<TraceHop> Hops { get; set; } = new();
        public DateTime Timestamp { get; set; }
        public bool IsComplete { get; set; }
    }

    public class TraceHop
    {
        public int HopNumber { get; set; }
        public string? IPAddress { get; set; }
        public string? HostName { get; set; }
        public long ResponseTime1 { get; set; }
        public long ResponseTime2 { get; set; }
        public long ResponseTime3 { get; set; }
        public bool TimedOut { get; set; }
        public string? ResponseTimeDisplay => TimedOut ? "* * *" : $"{ResponseTime1}ms {ResponseTime2}ms {ResponseTime3}ms";
    }
}