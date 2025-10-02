using System.ComponentModel.DataAnnotations;

namespace WebsiteMonitor.Models
{
    public class Website
    {
        public int Id { get; set; }
        public string Url { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public bool Active { get; set; }
    }

    public class MonitorResult
    {
        public int Id { get; set; }
        public int WebsiteId { get; set; }
        public DateTime CheckTime { get; set; }
        public int StatusCode { get; set; }
        public int ResponseTimeMs { get; set; }
        public bool IsUp { get; set; }
        public bool SslValid { get; set; }
        public DateTime? SslExpiresAt { get; set; }
        public int DnsTimeMs { get; set; }
        public int ContentLength { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public class CurrentStatus
    {
        public int WebsiteId { get; set; }
        public DateTime LastCheck { get; set; }
        public int StatusCode { get; set; }
        public int ResponseTimeMs { get; set; }
        public bool IsUp { get; set; }
        public bool SslValid { get; set; }
        public DateTime? SslExpiresAt { get; set; }
        public int DnsTimeMs { get; set; } = 0;             
        public int AvgDnsTime24h { get; set; }          
        public bool ContentValid { get; set; }          
        public double ContentValid24h { get; set; }   
        public double Uptime24h { get; set; }
        public int AvgResponseTime24h { get; set; }
        public string? LastError { get; set; }
        public double ErrorRate24h { get; set; } = 0.0;
        
        // Navigation property
        public Website Website { get; set; } = new();
    }

    public class DashboardViewModel
    {
        public List<CurrentStatus> WebsiteStatuses { get; set; } = new();
        public DashboardStats Stats { get; set; } = new();
        public List<AlertItem> Alerts { get; set; } = new();
    }

    public class DashboardStats
    {
        public int TotalWebsites { get; set; }
        public int UpWebsites { get; set; }
        public int DownWebsites { get; set; }
        public double OverallUptime { get; set; }
        public int AvgResponseTime { get; set; }
        public int SslExpiringCount { get; set; }
        public int AvgDnsTime { get; set; }
        public double AvgContentValid { get; set; }
        public double AvgErrorRate { get; set; }  
        public int SslExpiring30Days { get; set; }
        public int SslExpiring30To90Days { get; set; }
    }

    
    public class AlertItem
    {
        public string Type { get; set; } = string.Empty; // "down", "slow", "ssl"
        public string Website { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Severity { get; set; } = "warning"; // "critical", "warning", "info"
    }
}