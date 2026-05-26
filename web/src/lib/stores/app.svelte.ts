export class AppStore {
	selectedGroupId = $state<string | null>(null);
	selectedUserId = $state<string | null>(null);
	refreshing = $state(false);
	loading = $state(false);
}

export const app = new AppStore();
