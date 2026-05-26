import { entraConfigured, entraId } from '$lib/server/oauth';
import { generateCodeVerifier, generateState } from 'arctic';
import { error, redirect } from '@sveltejs/kit';

import type { RequestHandler } from './$types';

export const GET: RequestHandler = async (event) => {
	if (!entraConfigured || !entraId) {
		error(503, 'Entra ID sign-in is not configured');
	}

	const state = generateState();
	const codeVerifier = generateCodeVerifier();
	const nonce = generateState();

	const url = entraId.createAuthorizationURL(state, codeVerifier, ['openid', 'profile', 'email']);
	url.searchParams.set('nonce', nonce);
	// Require Microsoft sign-in each time (no silent SSO).
	url.searchParams.set('prompt', 'login');

	const cookieOptions = {
		path: '/',
		httpOnly: true,
		secure: event.url.protocol === 'https:',
		sameSite: 'lax' as const,
		maxAge: 60 * 10
	};

	event.cookies.set('entra_oauth_state', state, cookieOptions);
	event.cookies.set('entra_code_verifier', codeVerifier, cookieOptions);
	event.cookies.set('entra_oauth_nonce', nonce, cookieOptions);

	redirect(303, url.toString());
};
