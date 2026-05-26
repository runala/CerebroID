export class CerebroidApiError extends Error {
	readonly status: number;
	readonly title: string;
	readonly detail: string;

	constructor(title: string, detail: string, status: number) {
		super(detail || title);
		this.name = 'CerebroidApiError';
		this.title = title;
		this.detail = detail;
		this.status = status;
	}
}
