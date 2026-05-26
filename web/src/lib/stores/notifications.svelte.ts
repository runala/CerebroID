export type NotificationKind = 'success' | 'error';

export type Notification = {
	id: string;
	kind: NotificationKind;
	message: string;
};

let nextId = 0;

export class NotificationStore {
	items = $state<Notification[]>([]);

	success(message: string) {
		this.push('success', message);
	}

	error(message: string) {
		this.push('error', message);
	}

	dismiss(id: string) {
		this.items = this.items.filter((n) => n.id !== id);
	}

	private push(kind: NotificationKind, message: string) {
		const id = String(++nextId);
		this.items = [...this.items, { id, kind, message }];
		setTimeout(() => this.dismiss(id), 6000);
	}
}

export const notifications = new NotificationStore();
