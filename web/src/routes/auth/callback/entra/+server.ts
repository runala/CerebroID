import { entraConfigured, entraId, entraObjectId, type EntraIdClaims } from '$lib/server/oauth';
import {
	createSession,
	generateSessionToken,
	setSessionTokenCookie
} from '$lib/server/session';
import { createUser, getUserByEntraId } from '$lib/server/user';
import { decodeIdToken } from 'arctic';
import { error, redirect } from '@sveltejs/kit';

import type { RequestHandler } from './$types';

export const GET: RequestHandler = async (event) => {
	if (!entraConfigured || !entraId) {
		error(503, 'Entra ID sign-in is not configured');
	}

	const code = event.url.searchParams.get('code');
	const state = event.url.searchParams.get('state');
	const storedState = event.cookies.get('entra_oauth_state') ?? null;
	const codeVerifier = event.cookies.get('entra_code_verifier') ?? null;

	event.cookies.delete('entra_oauth_state', { path: '/' });
	event.cookies.delete('entra_code_verifier', { path: '/' });
	event.cookies.delete('entra_oauth_nonce', { path: '/' });

	if (!code || !state || !storedState || !codeVerifier) {
		error(400, 'Invalid OAuth callback');
	}

	if (state !== storedState) {
		error(400, 'Invalid OAuth state');
	}

	let idToken: string;
	try {
		const tokens = await entraId.validateAuthorizationCode(code, codeVerifier);
		idToken = tokens.idToken();
	} catch {
		error(400, 'Invalid authorization code');
	}

	const claims = decodeIdToken(idToken) as EntraIdClaims;
	const entraIdValue = entraObjectId(claims);
	if (!entraIdValue) {
		error(400, 'Entra user id missing from token');
	}

	const email = claims.email ?? claims.preferred_username ?? null;
	const displayName = claims.name ?? claims.preferred_username ?? email;

	let user = getUserByEntraId(entraIdValue);
	if (!user) {
		user = createUser(entraIdValue, email, displayName);
	}

	const sessionToken = generateSessionToken();
	const session = createSession(sessionToken, user.id);
	setSessionTokenCookie(event, sessionToken, session.expiresAt);

	redirect(303, '/');
};
