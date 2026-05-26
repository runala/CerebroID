import { CerebroidApiError } from '$lib/cerebroid-error';

export function errorMessage(err: unknown): string {
	if (err instanceof CerebroidApiError) {
		return err.detail || err.title;
	}
	if (err instanceof Error) {
		return err.message;
	}
	return 'An unexpected error occurred';
}
