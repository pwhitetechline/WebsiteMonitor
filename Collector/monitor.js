const axios = require('axios');
const sqlite3 = require('sqlite3').verbose();
const https = require('https');
const tls = require('tls');
const { URL } = require('url');
const fs = require('fs');

// Website list
const WEBSITES = [
    "https://abovegroundpoolsafety.com",
    "https://aquarichusa.com",
    "https://artisticgateconcepts.com",
    "https://autoharpstore.com",
    "https://biggamegrinders.com",
    "https://buonamattina.com",
    "https://carriagedooropeners.com",
    "https://checkout.webdirectbrands.com",
    "https://chicagofoodmachinery.com",
    "https://coffeenuts.com",
    "https://colormatchroofrepair.com",
    "https://completesurgeprotectors.com",
    "https://customdunnageracks.com",
    "https://diybasementtoilets.com",
    "https://diybillboardlights.com",
    "https://diygateopeners.com",
    "https://diyhurricanesupply.com",
    "https://diypatiodeck.com",
    "https://diypoolfence.com",
    "https://diyreverseosmosis.com",
    "https://DynamicFAQBuilder.com",
    "https://eaglepinlocks.com",
    "https://earthtectoilets.com",
    "https://estateswing.com",
    "https://f5paintshaker.com",
    "https://fabioleonardiusa.com",
    "https://gatecrafters.com",
    "https://geekracks.com",
    "https://gulfstreamsolar.com",
    "https://lifefence.com",
    "https://lifetimemowers.com",
    "https://mosquitowarden.com",
    "https://nationalpoolfence.com",
    "https://naturalclassico.com",
    "https://oembracketsdirect.com",
    "https://panicexitpro.com",
    "https://petsinremembrance.com",
    "https://prismauction.com",
    "https://pm2025.webdirectbrands.com",
    "https://pm.webdirectbrands.com",
    "https://racks2you.com",
    "https://readysetsplash.com",
    "https://realbarndooropeners.com",
    "https://rusticbarnhardware.com",
    "https://sentrysafetyhardware.com",
    "https://sentrysafetypoolfence.com",
    "https://sequoiabrands.com",
    "https://serenitylite.com",
    "https://sharedservices.webdirectbrands.com",
    "https://shippingfeeapi.webdirectbrands.com",
    "https://solarsignsolutions.com",
    "https://squeezostrainer.com",
    "https://tomatomilling.com",
    "https://toplatte.com",
    "https://trueinduction.com",
    "https://truerangehoods.com",
    "https://universaltrafficcontrols.com",
    "https://updatehound.com",
    "https://ushake.com",
    "https://watermanind.com",
    "https://watertechsolar.com",
    "https://diypartsandmore.com",
    "https://wdbhealthcare.com",
    "https://WebDirectBrands.com",
    "https://woodufinish.com",
    "https://workhours.webdirectbrands.com",
    "https://youthchairstore.com",
    "https://diycablerailings.com",
    "https://lovingtouchpetcaskets.com",
    "https://mbvgaeto.com"
];

class WebsiteMonitor {
    constructor(dbPath = './website_monitor.db') {
        this.dbPath = dbPath;
        this.db = null;
        this.initDatabase();
    }

    initDatabase() {
        this.db = new sqlite3.Database(this.dbPath);
        
        // Create tables
        this.db.serialize(() => {
            // Websites table
            this.db.run(`
                CREATE TABLE IF NOT EXISTS websites (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    url TEXT UNIQUE NOT NULL,
                    name TEXT,
                    created_at DATETIME DEFAULT CURRENT_TIMESTAMP,
                    active BOOLEAN DEFAULT 1
                )
            `);

            // Monitor results table
            this.db.run(`
                CREATE TABLE IF NOT EXISTS monitor_results (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    website_id INTEGER,
                    check_time DATETIME DEFAULT CURRENT_TIMESTAMP,
                    status_code INTEGER,
                    response_time_ms INTEGER,
                    is_up BOOLEAN,
                    ssl_valid BOOLEAN,
                    ssl_expires_at DATETIME,
                    dns_time_ms INTEGER,
                    content_length INTEGER,
                    error_message TEXT,
                    FOREIGN KEY (website_id) REFERENCES websites (id)
                )
            `);

            // Current status table (for quick dashboard access)
            this.db.run(`
                CREATE TABLE IF NOT EXISTS current_status (
                    website_id INTEGER PRIMARY KEY,
                    last_check DATETIME,
                    status_code INTEGER,
                    response_time_ms INTEGER,
                    is_up BOOLEAN,
                    ssl_valid BOOLEAN,
                    ssl_expires_at DATETIME,
                    uptime_24h REAL,
                    avg_response_time_24h INTEGER,
                    last_error TEXT,
                    FOREIGN KEY (website_id) REFERENCES websites (id)
                )
            `);

            // Insert websites if they don't exist
            const insertWebsite = this.db.prepare(`
                INSERT OR IGNORE INTO websites (url, name) VALUES (?, ?)
            `);

            WEBSITES.forEach(url => {
                const name = new URL(url).hostname;
                insertWebsite.run(url, name);
            });

            insertWebsite.finalize();
        });

        console.log('Database initialized successfully');
    }

    async checkSSL(hostname) {
        return new Promise((resolve) => {
            const options = {
                host: hostname,
                port: 443,
                servername: hostname
            };

            const socket = tls.connect(options, () => {
                const cert = socket.getPeerCertificate();
                const isValid = socket.authorized;
                const expiresAt = new Date(cert.valid_to);
                
                socket.end();
                resolve({
                    valid: isValid,
                    expiresAt: expiresAt,
                    daysUntilExpiry: Math.ceil((expiresAt - new Date()) / (1000 * 60 * 60 * 24))
                });
            });

            socket.on('error', () => {
                resolve({ valid: false, expiresAt: null, daysUntilExpiry: 0 });
            });
        });
    }

    async checkWebsite(url) {
    const startTime = Date.now();
    const hostname = new URL(url).hostname;
    
    try {
        // DNS lookup time - separate measurement FIRST
        // console.log(`Checking DNS for ${hostname}...`);
        const dnsStart = Date.now();
        const dns = require('dns').promises;
        await dns.lookup(hostname);
        const dnsTime = Date.now() - dnsStart;
        // console.log(`DNS for ${hostname}: ${dnsTime}ms`);

        // HTTP request with separate timing AFTER DNS
        // console.log(`Making HTTP request to ${url}...`);
        const httpStart = Date.now();
        const response = await axios.get(url, {
            timeout: 30000,
            headers: {
                'User-Agent': 'Website-Monitor/1.0'
            },
            validateStatus: () => true // Accept any status code
        });
        const responseTime = Date.now() - startTime;
        const httpTime = Date.now() - httpStart;
        // console.log(`HTTP for ${url}: ${httpTime}ms, Status: ${response.status}`);

        // Content validation - check for basic web content indicators
        const content = response.data || '';
        const contentLength = content.length;
        const contentValid = true; // this.validateContent(content, response.status);

        // Debug
        // const isUp = response.status >= 200 && response.status < 400;
        // console.log(`${url} - Status: ${response.status}, IsUp: ${isUp}`);
        // console.log(`Returning result:`, { statusCode: response.status, isUp: isUp });

        // Check SSL
        let sslInfo = { valid: false, expiresAt: null };
        if (url.startsWith('https://')) {
            sslInfo = await this.checkSSL(hostname);
        }

        return {
            statusCode: response.status,
            responseTime: responseTime, // Total time (DNS + HTTP)
            isUp: response.status >= 200 && response.status < 400,
            sslValid: sslInfo.valid,
            sslExpiresAt: sslInfo.expiresAt,
            dnsTime: dnsTime, // Just DNS lookup time
            httpTime: httpTime, // Just HTTP request time
            contentLength: contentLength,
            contentValid: contentValid,
            error: null
        };

    } catch (error) {
        const responseTime = Date.now() - startTime;
        
        // Try to get DNS time even on error
        let dnsTime = 0;
        try {
            const dnsStart = Date.now();
            const dns = require('dns').promises;
            await dns.lookup(hostname);
            dnsTime = Date.now() - dnsStart;
        } catch (dnsError) {
            // DNS failed - set to 0 or responseTime if total failure
            dnsTime = error.code === 'ENOTFOUND' ? responseTime : 0;
        }

        return {
            statusCode: 0,
            responseTime: responseTime,
            isUp: false,
            sslValid: false,
            sslExpiresAt: null,
            dnsTime: dnsTime,
            httpTime: 0,
            contentLength: 0,
            contentValid: true,
            error: error.message
        };
    }
}

    async saveResult(websiteId, result) {
        return new Promise((resolve, reject) => {
            const stmt = this.db.prepare(`
                INSERT INTO monitor_results 
                (website_id, status_code, response_time_ms, is_up, ssl_valid, 
                 ssl_expires_at, dns_time_ms, content_length, error_message)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
            `);

            stmt.run(
                websiteId,
                result.statusCode,
                result.responseTime,
                result.isUp ? 1 : 0,
                result.sslValid ? 1 : 0,
                result.sslExpiresAt,
                result.dnsTime,
                result.contentLength,
                result.error,
                function(err) {
                    if (err) reject(err);
                    else resolve(this.lastID);
                }
            );

            stmt.finalize();
        });
    }

    async updateCurrentStatus(websiteId, result) {
        return new Promise((resolve, reject) => {
            // First check if content_valid column exists, if not use a simpler query
            this.db.get("PRAGMA table_info(monitor_results)", (err, row) => {
                let hasContentValid = true;
                if (!err && row) {
                    // Check if content_valid column exists
                    this.db.all("PRAGMA table_info(monitor_results)", (err, rows) => {
                        if (!err && rows) {
                            hasContentValid = rows.some(col => col.name === 'content_valid');
                        }
                        this.calculateStats(websiteId, result, hasContentValid, resolve, reject);
                    });
                } else {
                    this.calculateStats(websiteId, result, false, resolve, reject);
                }
            });
        });
    }

    calculateStats(websiteId, result, hasContentValid, resolve, reject) {
    const statsQuery = `
        SELECT 
            COUNT(*) as total_checks,
            SUM(CASE WHEN is_up = 1 THEN 1 ELSE 0 END) as up_checks,
            SUM(CASE WHEN is_up = 0 THEN 1 ELSE 0 END) as down_checks,
            AVG(response_time_ms) as avg_response_time,
            AVG(dns_time_ms) as avg_dns_time
        FROM monitor_results 
        WHERE website_id = ? AND check_time >= datetime('now', '-24 hours')
    `;

    this.db.get(statsQuery, [websiteId], (err, row) => {
        if (err) {
            reject(err);
            return;
        }

        const uptime24h = row.total_checks > 0 ? (row.up_checks / row.total_checks) * 100 : 0;
        const errorRate24h = row.total_checks > 0 ? (row.down_checks / row.total_checks) * 100 : 0;
        const avgResponseTime24h = row.avg_response_time || 0;
        const avgDnsTime24h = row.avg_dns_time || 0;

        // Updated insert query with error rate instead of content validation
        const insertQuery = `
            INSERT OR REPLACE INTO current_status 
            (website_id, last_check, status_code, response_time_ms, dns_time_ms, avg_dns_time_24h,
             is_up, ssl_valid, ssl_expires_at, error_rate_24h, 
             uptime_24h, avg_response_time_24h, last_error)
            VALUES (?, datetime('now'), ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
        `;

        const stmt = this.db.prepare(insertQuery);

        stmt.run(
            websiteId,
            result.statusCode,
            result.responseTime,
            result.dnsTime,
            Math.round(avgDnsTime24h),
            result.isUp ? 1 : 0,
            result.sslValid ? 1 : 0,
            result.sslExpiresAt,
            Math.round(errorRate24h * 100) / 100, // Error rate as percentage
            uptime24h,
            Math.round(avgResponseTime24h),
            result.error,
            function(err) {
                if (err) {
                    console.error('Error updating current_status:', err);
                    reject(err);
                } else {
                    console.log(`Updated current_status for website ${websiteId} - Error rate: ${errorRate24h.toFixed(1)}%`);
                    resolve();
                }
            }
        );

        stmt.finalize();
    });
}

    async getWebsites() {
        return new Promise((resolve, reject) => {
            this.db.all("SELECT * FROM websites WHERE active = 1", (err, rows) => {
                if (err) reject(err);
                else resolve(rows);
            });
        });
    }

    async runMonitoringCycle() {
        console.log(`Starting monitoring cycle at ${new Date().toISOString()}`);
        
        try {
            const websites = await this.getWebsites();
            const results = [];

            // Check websites in batches to avoid overwhelming
            const batchSize = 10;
            for (let i = 0; i < websites.length; i += batchSize) {
                const batch = websites.slice(i, i + batchSize);
                const batchPromises = batch.map(async (website) => {
                    console.log(`Checking ${website.url}...`);
                    const result = await this.checkWebsite(website.url);
                    await this.saveResult(website.id, result);
                    await this.updateCurrentStatus(website.id, result);
                    
                    return {
                        website: website.url,
                        status: result.isUp ? 'UP' : 'DOWN',
                        responseTime: result.responseTime,
                        statusCode: result.statusCode
                    };
                });

                const batchResults = await Promise.all(batchPromises);
                results.push(...batchResults);

                // Small delay between batches
                if (i + batchSize < websites.length) {
                    await new Promise(resolve => setTimeout(resolve, 1000));
                }
            }

            const upCount = results.filter(r => r.status === 'UP').length;
            const downCount = results.length - upCount;
            
            console.log(`Monitoring cycle completed: ${upCount} UP, ${downCount} DOWN`);
            return results;

        } catch (error) {
            console.error('Error in monitoring cycle:', error);
            throw error;
        }
    }

    startMonitoring(intervalMinutes = 5) {
        console.log(`Starting website monitoring every ${intervalMinutes} minutes`);
        
        // Run initial check
        this.runMonitoringCycle();
        
        // Set up interval
        const intervalMs = intervalMinutes * 60 * 1000;
        setInterval(() => {
            this.runMonitoringCycle().catch(console.error);
        }, intervalMs);
    }

    close() {
        if (this.db) {
            this.db.close();
        }
    }
}

// Main execution
if (require.main === module) {
    const monitor = new WebsiteMonitor();
    
    // Handle graceful shutdown
    process.on('SIGINT', () => {
        console.log('\nShutting down monitor...');
        monitor.close();
        process.exit(0);
    });

    // Start monitoring (every 5 minutes)
    monitor.startMonitoring(5);
}

module.exports = WebsiteMonitor;