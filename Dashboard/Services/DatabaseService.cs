// Services/DatabaseService.cs
using Microsoft.Data.Sqlite;
using System.Data;
using WebsiteMonitor.Models;

namespace WebsiteMonitor.Services
{
    public class DatabaseService
    {
        private readonly string _connectionString;

        public DatabaseService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? "Data Source=..\\Collector\\website_monitor.db";
        }

        public async Task<List<CurrentStatus>> GetCurrentStatusesAsync()
        {
            var statuses = new List<CurrentStatus>();

            using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();

            var query = @"
                SELECT 
                    cs.*,
                    w.url,
                    w.name
                FROM current_status cs
                INNER JOIN websites w ON cs.website_id = w.id
                WHERE w.active = 1
                ORDER BY w.name";

            using var command = new SqliteCommand(query, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                statuses.Add(new CurrentStatus
                {
                    WebsiteId = reader.GetInt32("website_id"),
                    LastCheck = SafeGetDateTime(reader, "last_check"),
                    StatusCode = reader.GetInt32("status_code"),
                    ResponseTimeMs = reader.GetInt32("response_time_ms"),
                    DnsTimeMs = SafeGetInt32(reader, "dns_time_ms"),
                    ErrorRate24h = SafeGetDouble(reader, "error_rate_24h"),
                    IsUp = reader.GetBoolean("is_up"),
                    SslValid = reader.GetBoolean("ssl_valid"),
                    SslExpiresAt = SafeGetNullableDateTime(reader, "ssl_expires_at"),
                    Uptime24h = reader.GetDouble("uptime_24h"),
                    AvgResponseTime24h = reader.GetInt32("avg_response_time_24h"),
                    LastError = reader.IsDBNull("last_error") ? null : reader.GetString("last_error"),
                    Website = new Website
                    {
                        Id = reader.GetInt32("website_id"),
                        Url = reader.GetString("url"),
                        Name = reader.GetString("name")
                    }
                });
            }

            return statuses;
        }

        public async Task<List<MonitorResult>> GetRecentResultsAsync(int websiteId, int hours = 24)
        {
            var results = new List<MonitorResult>();

            using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();

            var query = @"
                SELECT * FROM monitor_results 
                WHERE website_id = @websiteId 
                AND check_time >= datetime('now', '-' || @hours || ' hours')
                ORDER BY check_time DESC";

            using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@websiteId", websiteId);
            command.Parameters.AddWithValue("@hours", hours);

            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                results.Add(new MonitorResult
                {
                    Id = reader.GetInt32("id"),
                    WebsiteId = reader.GetInt32("website_id"),
                    CheckTime = SafeGetDateTime(reader, "check_time"),
                    StatusCode = reader.GetInt32("status_code"),
                    ResponseTimeMs = reader.GetInt32("response_time_ms"),
                    IsUp = reader.GetBoolean("is_up"),
                    SslValid = reader.GetBoolean("ssl_valid"),
                    SslExpiresAt = SafeGetNullableDateTime(reader, "ssl_expires_at"),
                    DnsTimeMs = reader.GetInt32("dns_time_ms"),
                    ContentLength = reader.GetInt32("content_length"),
                    ErrorMessage = reader.IsDBNull("error_message") ? null : reader.GetString("error_message")
                });
            }

            return results;
        }

        public async Task<DashboardStats> GetDashboardStatsAsync()
{
    using var connection = new SqliteConnection(_connectionString);
    await connection.OpenAsync();

    var statsQuery = @"
    SELECT 
        COUNT(DISTINCT cs.website_id) as total_websites,
        SUM(CASE WHEN cs.is_up = 1 THEN 1 ELSE 0 END) as up_websites,
        AVG(cs.uptime_24h) as overall_uptime,
        AVG(cs.avg_response_time_24h) as avg_response_time,
        AVG(cs.error_rate_24h) as avg_error_rate,  -- Add this line
        (SELECT AVG(dns_time_ms) FROM monitor_results mr 
         INNER JOIN websites w ON mr.website_id = w.id 
         WHERE w.active = 1 AND mr.check_time >= datetime('now', '-24 hours')) as avg_dns_time,
        SUM(CASE WHEN cs.ssl_expires_at IS NOT NULL AND cs.ssl_expires_at <= datetime('now', '+30 days') THEN 1 ELSE 0 END) as ssl_expiring
    FROM current_status cs
    INNER JOIN websites w ON cs.website_id = w.id
    WHERE w.active = 1";

    using var command = new SqliteCommand(statsQuery, connection);
    using var reader = await command.ExecuteReaderAsync();

    if (await reader.ReadAsync())
    {
        var total = reader.GetInt32("total_websites");
        var up = reader.GetInt32("up_websites");
        
        // Calculate SSL expiration counts separately
var ssl30Query = @"
    SELECT COUNT(*) as count
    FROM current_status cs
    INNER JOIN websites w ON cs.website_id = w.id
    WHERE w.active = 1 
    AND cs.ssl_expires_at IS NOT NULL 
    AND datetime(cs.ssl_expires_at/1000, 'unixepoch') <= datetime('now', '+30 days')";

var ssl30to90Query = @"
    SELECT COUNT(*) as count  
    FROM current_status cs
    INNER JOIN websites w ON cs.website_id = w.id
    WHERE w.active = 1 
    AND cs.ssl_expires_at IS NOT NULL 
    AND datetime(cs.ssl_expires_at/1000, 'unixepoch') > datetime('now', '+30 days')
    AND datetime(cs.ssl_expires_at/1000, 'unixepoch') <= datetime('now', '+90 days')";

int sslExpiring30 = 0;
int sslExpiring90 = 0;

using var ssl30Command = new SqliteCommand(ssl30Query, connection);
var ssl30Result = await ssl30Command.ExecuteScalarAsync();
sslExpiring30 = Convert.ToInt32(ssl30Result);

using var ssl90Command = new SqliteCommand(ssl30to90Query, connection);
var ssl90Result = await ssl90Command.ExecuteScalarAsync();
sslExpiring90 = Convert.ToInt32(ssl90Result);

        return new DashboardStats
                {
                    TotalWebsites = total,
                    UpWebsites = up,
                    DownWebsites = total - up,
                    OverallUptime = reader.IsDBNull("overall_uptime") ? 0 : reader.GetDouble("overall_uptime"),
                    AvgResponseTime = reader.IsDBNull("avg_response_time") ? 0 : Convert.ToInt32(reader.GetDouble("avg_response_time")),
                    AvgDnsTime = reader.IsDBNull("avg_dns_time") ? 0 : Convert.ToInt32(reader.GetDouble("avg_dns_time")),
                    AvgErrorRate = reader.IsDBNull("avg_error_rate") ? 0.0 : reader.GetDouble("avg_error_rate"), // Add this line
                    SslExpiringCount = reader.GetInt32("ssl_expiring"),
                    SslExpiring30Days = sslExpiring30,
                    SslExpiring30To90Days = sslExpiring90
                };
    }

    return new DashboardStats();
}


public async Task<List<SslStatusInfo>> GetSslStatusAsync(string filter = "all")
{
    var sslInfo = new List<SslStatusInfo>();

    using var connection = new SqliteConnection(_connectionString);
    await connection.OpenAsync();

    string dateFilter = filter switch
    {
        "30days" => "AND datetime(cs.ssl_expires_at/1000, 'unixepoch') <= datetime('now', '+30 days')",
        "30to90days" => "AND datetime(cs.ssl_expires_at/1000, 'unixepoch') > datetime('now', '+30 days') AND datetime(cs.ssl_expires_at/1000, 'unixepoch') <= datetime('now', '+90 days')",
        _ => "" // "all" or default - no additional filter
    };

    var query = @"
        SELECT 
            w.name,
            w.url,
            cs.ssl_valid,
            cs.ssl_expires_at,
            cs.last_check
        FROM current_status cs
        INNER JOIN websites w ON cs.website_id = w.id
        WHERE w.active = 1 AND cs.ssl_expires_at IS NOT NULL "
        + dateFilter + @"
        ORDER BY cs.ssl_expires_at ASC";

    using var command = new SqliteCommand(query, connection);
    using var reader = await command.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        DateTime expiresAt = DateTime.MinValue;
        DateTime lastCheck = DateTime.MinValue;
        
        try
        {
            // Handle Unix timestamp conversion
            if (!reader.IsDBNull("ssl_expires_at"))
            {
                var timestampValue = reader.GetValue("ssl_expires_at");
                
                if (long.TryParse(timestampValue.ToString(), out long unixTimestamp))
                {
                    // Convert Unix timestamp (milliseconds) to DateTime
                    expiresAt = DateTimeOffset.FromUnixTimeMilliseconds(unixTimestamp).DateTime;
                }
            }
            
            if (!reader.IsDBNull("last_check"))
            {
                var lastCheckString = reader.GetString("last_check");
                if (DateTime.TryParse(lastCheckString, out var parsedLastCheck))
                {
                    lastCheck = parsedLastCheck;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error parsing dates for {reader.GetString("name")}: {ex.Message}");
            continue;
        }

        var daysUntilExpiry = expiresAt != DateTime.MinValue ? (expiresAt - DateTime.Now).Days : 0;

        sslInfo.Add(new SslStatusInfo
        {
            WebsiteName = reader.GetString("name"),
            WebsiteUrl = reader.GetString("url"),
            SslValid = reader.GetBoolean("ssl_valid"),
            ExpiresAt = expiresAt,
            DaysUntilExpiry = daysUntilExpiry,
            LastCheck = lastCheck
        });
    }

    return sslInfo;
}


        // Safe DateTime reading methods to handle SQLite DateTime issues
        private DateTime SafeGetDateTime(SqliteDataReader reader, string columnName)
        {
            try
            {
                if (reader.IsDBNull(columnName))
                    return DateTime.Now;

                var value = reader.GetString(columnName);
                if (DateTime.TryParse(value, out DateTime result))
                {
                    // Ensure milliseconds are within valid range
                    return new DateTime(result.Year, result.Month, result.Day,
                                      result.Hour, result.Minute, result.Second,
                                      Math.Min(result.Millisecond, 999));
                }

                return DateTime.Now;
            }
            catch
            {
                return DateTime.Now;
            }
        }
        
        private int SafeGetInt32(SqliteDataReader reader, string columnName)
{
    try
    {
        return reader.IsDBNull(columnName) ? 0 : reader.GetInt32(columnName);
    }
    catch
    {
        return 0; // Return 0 if column doesn't exist or other error
    }
}

private double SafeGetDouble(SqliteDataReader reader, string columnName)
{
    try
    {
        return reader.IsDBNull(columnName) ? 0.0 : reader.GetDouble(columnName);
    }
    catch
    {
        return 0.0;
    }
}
        private DateTime? SafeGetNullableDateTime(SqliteDataReader reader, string columnName)
        {
            try
            {
                if (reader.IsDBNull(columnName))
                    return null;

                var value = reader.GetString(columnName);
                if (DateTime.TryParse(value, out DateTime result))
                {
                    // Ensure milliseconds are within valid range
                    return new DateTime(result.Year, result.Month, result.Day,
                                      result.Hour, result.Minute, result.Second,
                                      Math.Min(result.Millisecond, 999));
                }

                return null;
            }
            catch
            {
                return null;
            }
        }
    }
}