import { Database } from 'bun:sqlite';
import { mkdirSync } from 'node:fs';
import path from 'node:path';

const dbPath = process.env.AUTH_DATABASE_PATH ?? path.join(process.cwd(), 'data', 'auth.db');

mkdirSync(path.dirname(dbPath), { recursive: true });

export const db = new Database(dbPath, { create: true });

db.run('PRAGMA journal_mode = WAL');

db.run(`
	CREATE TABLE IF NOT EXISTS user (
		id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
		entra_id TEXT NOT NULL UNIQUE,
		email TEXT,
		display_name TEXT
	) STRICT
`);

db.run(`
	CREATE TABLE IF NOT EXISTS session (
		id TEXT NOT NULL PRIMARY KEY,
		user_id INTEGER NOT NULL,
		expires_at INTEGER NOT NULL,
		FOREIGN KEY (user_id) REFERENCES user(id) ON DELETE CASCADE
	) STRICT
`);
