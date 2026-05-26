import { encodeBase32, encodeHexLowerCase } from '@oslojs/encoding';
import { sha256 } from '@oslojs/crypto/sha2';
import { db } from '$lib/server/db';
import type { User } from '$lib/server/user';

import type { RequestEvent } from '@sveltejs/kit';

const SESSION_COOKIE = 'session';
const SESSION_LIFETIME_MS = 1000 * 60 * 60 * 24 * 30; // 30 days
const SESSION_RENEW_WINDOW_MS = 1000 * 60 * 60 * 24 * 15; // renew if < 15 days left

export type Session = {
	id: string;
	userId: number;
	expiresAt: Date;
};

export type SessionValidationResult =
	| { session: Session; user: User }
	| { session: null; user: null };

export function generateSessionToken(): string {
	const bytes = new Uint8Array(20);
	crypto.getRandomValues(bytes);
	return encodeBase32(bytes).toLowerCase();
}

export function createSession(token: string, userId: number): Session {
	const sessionId = encodeHexLowerCase(sha256(new TextEncoder().encode(token)));
	const session: Session = {
		id: sessionId,
		userId,
		expiresAt: new Date(Date.now() + SESSION_LIFETIME_MS)
	};

	db.prepare('INSERT INTO session (id, user_id, expires_at) VALUES (?, ?, ?)').run(
		session.id,
		session.userId,
		Math.floor(session.expiresAt.getTime() / 1000)
	);

	return session;
}

export function validateSessionToken(token: string): SessionValidationResult {
	const sessionId = encodeHexLowerCase(sha256(new TextEncoder().encode(token)));

	const row = db
		.prepare(
			`SELECT session.id AS session_id, session.user_id, session.expires_at,
			        user.id AS user_pk, user.entra_id, user.email, user.display_name
			 FROM session
			 INNER JOIN user ON session.user_id = user.id
			 WHERE session.id = ?`
		)
		.get(sessionId) as
		| {
				session_id: string;
				user_id: number;
				expires_at: number;
				user_pk: number;
				entra_id: string;
				email: string | null;
				display_name: string | null;
		  }
		| undefined;

	if (!row) {
		return { session: null, user: null };
	}

	const session: Session = {
		id: row.session_id,
		userId: row.user_id,
		expiresAt: new Date(row.expires_at * 1000)
	};

	const user: User = {
		id: row.user_pk,
		entraId: row.entra_id,
		email: row.email,
		displayName: row.display_name
	};

	if (Date.now() >= session.expiresAt.getTime()) {
		db.prepare('DELETE FROM session WHERE id = ?').run(session.id);
		return { session: null, user: null };
	}

	if (Date.now() >= session.expiresAt.getTime() - SESSION_RENEW_WINDOW_MS) {
		session.expiresAt = new Date(Date.now() + SESSION_LIFETIME_MS);
		db.prepare('UPDATE session SET expires_at = ? WHERE id = ?').run(
			Math.floor(session.expiresAt.getTime() / 1000),
			session.id
		);
	}

	return { session, user };
}

export function invalidateSession(sessionId: string): void {
	db.prepare('DELETE FROM session WHERE id = ?').run(sessionId);
}

export function setSessionTokenCookie(event: RequestEvent, token: string, expiresAt: Date): void {
	event.cookies.set(SESSION_COOKIE, token, {
		httpOnly: true,
		path: '/',
		secure: import.meta.env.PROD,
		sameSite: 'lax',
		expires: expiresAt
	});
}

export function deleteSessionTokenCookie(event: RequestEvent): void {
	event.cookies.set(SESSION_COOKIE, '', {
		httpOnly: true,
		path: '/',
		secure: import.meta.env.PROD,
		sameSite: 'lax',
		maxAge: 0
	});
}

export function getSessionCookieName(): string {
	return SESSION_COOKIE;
}
