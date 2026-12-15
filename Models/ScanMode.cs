namespace NetSentinel.Models;

public enum ScanMode
{
    Auto,
    Icmp,
    Tcp,
    Arp
}

public static class ScanModeExtensions
{
    public static string ToDisplayName(this ScanMode mode) => mode switch
    {
        ScanMode.Auto => "综合探测（ICMP + TCP）",
        ScanMode.Icmp => "ICMP Echo",
        ScanMode.Tcp => "TCP Connect",
        ScanMode.Arp => "ARP（仅局域网）",
        _ => "综合探测"
    };

    public static string ToShortName(this ScanMode mode) => mode switch
    {
        ScanMode.Auto => "综合探测",
        ScanMode.Icmp => "ICMP",
        ScanMode.Tcp => "TCP",
        ScanMode.Arp => "ARP",
        _ => "未知"
    };
}
