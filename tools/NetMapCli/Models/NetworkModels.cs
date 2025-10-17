using System.Net.NetworkInformation;

namespace NetMapCli.Models
{
    public class NetworkDevice
    {
        public string? IPAddress { get; set; }
        public string? MacAddress { get; set; }
        public string? HostName { get; set; }
        public string? DeviceType { get; set; }
        public long ResponseTime { get; set; }
        public bool IsReachable { get; set; }
        public DateTime LastSeen { get; set; }
        public string? Status => IsReachable ? "Online" : "Offline";
    }

    public class NetworkInterface
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? IPAddress { get; set; }
        public string? Gateway { get; set; }
        public string? MacAddress { get; set; }
        public bool IsUp { get; set; }
        public NetworkInterfaceType Type { get; set; }
        public long Speed { get; set; }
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

    public class NetworkTrace
    {
        public string? Destination { get; set; }
        public List<TraceHop> Hops { get; set; } = new();
        public DateTime Timestamp { get; set; }
        public bool IsComplete { get; set; }
    }
}
