import { deleteSessionTokenCookie, invalidateSession } from '$lib/server/session';
import { redirect } from '@sveltejs/kit';

import type { RequestHandler } from './$types';

export const GET: RequestHandler = async (event) => {
	if (event.locals.session) {
		invalidateSession(event.locals.session.id);
	}
	deleteSessionTokenCookie(event);
	redirect(303, '/login');
};

export const POST: RequestHandler = GET;
