import type { Session } from '$lib/server/session';
import type { User } from '$lib/server/user';

declare global {
	namespace App {
		interface Locals {
			user: User | null;
			session: Session | null;
		}
		interface PageData {
			user?: {
				id: number;
				email: string | null;
				displayName: string | null;
			} | null;
		}
	}
}

export {};
