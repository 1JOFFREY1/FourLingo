// Local demo helper: confirms the account and grants the Admin role.
// Usage: node scripts/demo-promote-admin.js admin@fourlingo.local
const fs = require('fs');
const path = require('path');
const { DatabaseSync } = require('node:sqlite');

const email = process.argv[2];
if (!email) {
  console.error('Usage: node scripts/demo-promote-admin.js <email> [db-path]');
  process.exit(1);
}

const dbPath = process.argv[3] || path.resolve(__dirname, '../backend/src/FourLingo.Api/fourlingo.db');
if (!fs.existsSync(dbPath)) {
  console.error(`Database not found: ${dbPath}. Start the API once so it creates the database.`);
  process.exit(1);
}

const db = new DatabaseSync(dbPath);
const user = db.prepare('select Id, EmailConfirmed from AspNetUsers where lower(Email) = lower(?)').get(email);
if (!user) {
  console.error(`User not found: ${email}. Register the account first.`);
  process.exit(1);
}

const admin = db.prepare("select Id from AspNetRoles where Name = 'Admin'").get();
if (!admin) {
  console.error('Admin role is missing. Start the API so RoleSeeder creates roles.');
  process.exit(1);
}

db.prepare('update AspNetUsers set EmailConfirmed = 1 where Id = ?').run(user.Id);
db.prepare('insert or ignore into AspNetUserRoles (UserId, RoleId) values (?, ?)').run(user.Id, admin.Id);
db.close();

console.log(`Promoted ${email} to Admin and confirmed the email. Log in again to refresh the token.`);
