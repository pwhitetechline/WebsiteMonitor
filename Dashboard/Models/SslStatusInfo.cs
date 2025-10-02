public class SslStatusInfo{
        public string WebsiteName { get; set; } = string.Empty;
        public string WebsiteUrl { get; set; } = string.Empty;
    public bool SslValid { get; set; }
    public DateTime ExpiresAt { get; set; }
    public int DaysUntilExpiry { get; set; }
    public DateTime LastCheck { get; set; }
}