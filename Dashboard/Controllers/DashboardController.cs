using Microsoft.AspNetCore.Mvc;
using WebsiteMonitor.Models;
using WebsiteMonitor.Services;

namespace WebsiteMonitor.Controllers
{
    public class DashboardController : Controller
    {
        private readonly DatabaseService _databaseService;

        public DashboardController(DatabaseService databaseService)
        {
            _databaseService = databaseService;
        }

        public async Task<IActionResult> Index()
        {
            var statuses = await _databaseService.GetCurrentStatusesAsync();
            var stats = await _databaseService.GetDashboardStatsAsync();
            var alerts = GenerateAlerts(statuses);

            var viewModel = new DashboardViewModel
            {
                WebsiteStatuses = statuses,
                Stats = stats,
                Alerts = alerts
            };

            return View(viewModel);
        }

        [HttpGet]
        public async Task<IActionResult> GetStatusData()
        {
            var statuses = await _databaseService.GetCurrentStatusesAsync();
            var stats = await _databaseService.GetDashboardStatsAsync();

            return Json(new { 
                statuses = statuses.Select(s => new {
                    websiteId = s.WebsiteId,
                    name = s.Website.Name,
                    url = s.Website.Url,
                    isUp = s.IsUp,
                    statusCode = s.StatusCode,
                    responseTime = s.ResponseTimeMs,
                    dnsTime = s.DnsTimeMs,
                    errorRate24h = s.ErrorRate24h,
                    uptime24h = Math.Round(s.Uptime24h, 2),
                    sslValid = s.SslValid,
                    sslExpiresAt = s.SslExpiresAt?.ToString("yyyy-MM-dd"),
                    lastCheck = s.LastCheck.ToLocalTime().ToString("h:mm tt"),
                    lastError = s.LastError
                }),
                stats = new
                {
                    totalWebsites = stats.TotalWebsites,
                    upWebsites = stats.UpWebsites,
                    downWebsites = stats.DownWebsites,
                    overallUptime = stats.OverallUptime,
                    avgResponseTime = stats.AvgResponseTime,
                    avgDnsTime = stats.AvgDnsTime,
                    sslExpiringCount = stats.SslExpiringCount,
                    sslExpiring30Days = stats.SslExpiring30Days,
                    sslExpiring30To90Days = stats.SslExpiring30To90Days,
                    avgErrorRate = stats.AvgErrorRate
                }
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetWebsiteHistory(int id, int hours = 24)
        {
            var results = await _databaseService.GetRecentResultsAsync(id, hours);
            
            return Json(results.Select(r => new {
                checkTime = r.CheckTime.ToString("yyyy-MM-dd HH:mm:ss"),
                isUp = r.IsUp,
                statusCode = r.StatusCode,
                responseTime = r.ResponseTimeMs,
                errorMessage = r.ErrorMessage
            }));
        }

        [HttpGet]
        public async Task<IActionResult> SslStatus(string filter = "all")
        {
            var sslStatuses = await _databaseService.GetSslStatusAsync(filter);
            ViewBag.CurrentFilter = filter;
            return View(sslStatuses);
        }

        private List<AlertItem> GenerateAlerts(List<CurrentStatus> statuses)
        {
            var alerts = new List<AlertItem>();

            foreach (var status in statuses)
            {
                // Down websites
                if (!status.IsUp)
                {
                    alerts.Add(new AlertItem
                    {
                        Type = "down",
                        Website = status.Website.Name,
                        Message = $"{status.Website.Name} is down (Status: {status.StatusCode})",
                        Severity = "critical"
                    });
                }

                // Slow websites (>5 seconds)
                if (status.IsUp && status.ResponseTimeMs > 5000)
                {
                    alerts.Add(new AlertItem
                    {
                        Type = "slow",
                        Website = status.Website.Name,
                        Message = $"{status.Website.Name} is slow ({status.ResponseTimeMs}ms response time)",
                        Severity = "warning"
                    });
                }

                // SSL expiring soon (30 days)
                if (status.SslExpiresAt.HasValue)
                {
                    var daysUntilExpiry = (status.SslExpiresAt.Value - DateTime.Now).TotalDays;
                    if (daysUntilExpiry <= 30 && daysUntilExpiry > 0)
                    {
                        alerts.Add(new AlertItem
                        {
                            Type = "ssl",
                            Website = status.Website.Name,
                            Message = $"{status.Website.Name} SSL certificate expires in {Math.Ceiling(daysUntilExpiry)} days",
                            Severity = daysUntilExpiry <= 7 ? "critical" : "warning"
                        });
                    }
                }

                // Invalid SSL
                if (!status.SslValid && status.Website.Url.StartsWith("https://"))
                {
                    alerts.Add(new AlertItem
                    {
                        Type = "ssl",
                        Website = status.Website.Name,
                        Message = $"{status.Website.Name} has invalid SSL certificate",
                        Severity = "critical"
                    });
                }
            }

            return alerts.OrderByDescending(a => a.Severity == "critical" ? 1 : 0).ToList();
        }
    }
}