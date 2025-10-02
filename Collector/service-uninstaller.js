const Service = require('node-windows').Service;
const path = require('path');


const svc = new Service({
  name: 'WebsiteMonitorCollector',
  script: path.join(__dirname, 'monitor.js')
});

// Listen for the "uninstall" event
svc.on('uninstall', function() {
  console.log('✅ Website Monitor Collector service uninstalled successfully!');
  console.log('💾 Database file (website_monitor.db) has been preserved.');
  console.log('');
  console.log('Service removal complete! 🎉');
});

// Listen for errors
svc.on('error', function(err) {
  console.error('❌ Service error:', err);
});

// Uninstall the service
console.log('Uninstalling Website Monitor Collector Windows Service...');
console.log('');

try {
  svc.uninstall();
} catch (error) {
  console.error('❌ Failed to uninstall service:', error.message);
  console.log('');
  console.log('Make sure you are running this as Administrator!');
  process.exit(1);
}