import { db } from '$lib/server/db';

export type User = {
	id: number;
	entraId: string;
	email: string | null;
	displayName: string | null;
};

export function createUser(
	entraId: string,
	email: string | null,
	displayName: string | null
): User {
	const result = db
		.prepare('INSERT INTO user (entra_id, email, display_name) VALUES (?, ?, ?)')
		.run(entraId, email, displayName);

	return {
		id: Number(result.lastInsertRowid),
		entraId,
		email,
		displayName
	};
}

export function getUserByEntraId(entraId: string): User | null {
	const row = db
		.prepare('SELECT id, entra_id, email, display_name FROM user WHERE entra_id = ?')
		.get(entraId) as
		| { id: number; entra_id: string; email: string | null; display_name: string | null }
		| undefined;

	if (!row) return null;

	return {
		id: row.id,
		entraId: row.entra_id,
		email: row.email,
		displayName: row.display_name
	};
}

export function getUserById(id: number): User | null {
	const row = db
		.prepare('SELECT id, entra_id, email, display_name FROM user WHERE id = ?')
		.get(id) as
		| { id: number; entra_id: string; email: string | null; display_name: string | null }
		| undefined;

	if (!row) return null;

	return {
		id: row.id,
		entraId: row.entra_id,
		email: row.email,
		displayName: row.display_name
	};
}
