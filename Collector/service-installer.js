const Service = require('node-windows').Service;
const path = require('path');

// Create a new service object
const svc = new Service({
  name: 'WebsiteMonitorCollector',
  description: 'Website monitoring collector service - monitors uptime and performance for websites',
  script: path.join(__dirname, 'monitor.js'),
  wait: 2,
  grow: 0.5,
  maxRestarts: 3,
  nodeOptions: ['--max-old-space-size=256']
});

// Listen for the "install" event
svc.on('install', function() {
  console.log('✅ Website Monitor Collector service installed successfully!');
  console.log('🚀 Starting service...');
  svc.start();
});

// Listen for the "start" event
svc.on('start', function() {
  console.log('✅ Website Monitor Collector service started successfully!');
  console.log('📊 Service is now monitoring websites every 5 minutes.');
  console.log('💾 Data will be stored in: website_monitor.db');
  console.log('');
  console.log('To manage the service:');
  console.log('  Start:  net start WebsiteMonitorCollector');
  console.log('  Stop:   net stop WebsiteMonitorCollector');
  console.log('  Status: sc query WebsiteMonitorCollector');
  console.log('');
  console.log('Service installation complete! 🎉');
});

// Listen for errors
svc.on('error', function(err) {
  console.error('❌ Service error:', err);
});

// Install the service
console.log('Installing Website Monitor Collector as Windows Service...');
console.log('Service Name: WebsiteMonitorCollector');
console.log('Script Path:', path.join(__dirname, 'monitor.js'));
console.log('');

try {
  svc.install();
} catch (error) {
  console.error('❌ Failed to install service:', error.message);
  console.log('');
  console.log('Make sure you are running this as Administrator!');
  console.log('Right-click Command Prompt and select "Run as administrator"');
  process.exit(1);
}