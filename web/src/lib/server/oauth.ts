import { env } from '$env/dynamic/private';
import { MicrosoftEntraId } from 'arctic';

const tenantId = env.ENTRA_TENANT_ID ?? '';
const clientId = env.ENTRA_CLIENT_ID ?? '';
const clientSecret = env.ENTRA_CLIENT_SECRET ?? '';
const redirectUri =
	env.ENTRA_REDIRECT_URI ?? 'http://localhost:5173/auth/callback/entra';

export const entraConfigured =
	Boolean(tenantId) && Boolean(clientId) && Boolean(clientSecret) && Boolean(redirectUri);

export const entraId = entraConfigured
	? new MicrosoftEntraId(tenantId, clientId, clientSecret, redirectUri)
	: null;

export type EntraIdClaims = {
	oid?: string;
	sub?: string;
	preferred_username?: string;
	email?: string;
	name?: string;
};

export function entraObjectId(claims: EntraIdClaims): string | null {
	return claims.oid ?? claims.sub ?? null;
}
