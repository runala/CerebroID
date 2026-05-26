import {
	deleteSessionTokenCookie,
	getSessionCookieName,
	setSessionTokenCookie,
	validateSessionToken
} from '$lib/server/session';
import { redirect } from '@sveltejs/kit';
import { sequence } from '@sveltejs/kit/hooks';

import type { Handle } from '@sveltejs/kit';

const publicPaths = ['/login', '/auth'];

function isPublicPath(pathname: string): boolean {
	return publicPaths.some((p) => pathname === p || pathname.startsWith(`${p}/`));
}

function isRemoteRpc(pathname: string): boolean {
	return pathname.includes('/remote/');
}

const authHandle: Handle = async ({ event, resolve }) => {
	const token = event.cookies.get(getSessionCookieName()) ?? null;

	if (token === null) {
		event.locals.session = null;
		event.locals.user = null;
	} else {
		const { session, user } = validateSessionToken(token);
		if (session) {
			setSessionTokenCookie(event, token, session.expiresAt);
		} else {
			deleteSessionTokenCookie(event);
		}
		event.locals.session = session;
		event.locals.user = user;
	}

	const { pathname } = event.url;

	if (!event.locals.user && isRemoteRpc(pathname)) {
		return new Response('Unauthorized', { status: 401 });
	}

	if (!event.locals.user && !isPublicPath(pathname)) {
		redirect(303, '/login');
	}

	if (event.locals.user && pathname === '/login') {
		redirect(303, '/');
	}

	return resolve(event);
};

export const handle = sequence(authHandle);
