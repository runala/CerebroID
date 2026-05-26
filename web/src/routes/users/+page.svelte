<script lang="ts">
	import { invalidateAll } from '$app/navigation';
	import {
		addGroupMember,
		listGroups,
		removeGroupMember,
		searchEligibleUsers
	} from '$lib/cerebroid.remote';
	import { app } from '$lib/stores/app.svelte';
	import { notifications } from '$lib/stores/notifications.svelte';
	import { errorMessage } from '$lib/utils/errors';

	const groups = await listGroups();

	let searchQuery = $state('');
	let debouncedQuery = $state('');
	let moveUserId = $state<string | null>(null);
	let sourceGroupId = $state('');
	let targetGroupId = $state('');
	let busy = $state(false);

	const searchResult = $derived(
		debouncedQuery.length >= 2 ? searchEligibleUsers({ q: debouncedQuery, limit: 50 }) : null
	);
	const users = $derived(searchResult?.current ?? []);
	const searching = $derived(searchResult?.loading ?? false);
	const searchError = $derived(searchResult?.error ?? null);

	let debounceTimer: ReturnType<typeof setTimeout> | undefined;
	$effect(() => {
		const q = searchQuery;
		clearTimeout(debounceTimer);
		debounceTimer = setTimeout(() => {
			debouncedQuery = q.trim();
		}, 280);
		return () => clearTimeout(debounceTimer);
	});

	const moveUser = $derived(users.find((u) => u.userId === moveUserId));

	function openMove(userId: string) {
		moveUserId = userId;
		app.selectedUserId = userId;
		const user = users.find((u) => u.userId === userId);
		sourceGroupId = user?.groups[0]?.groupId ?? '';
		targetGroupId = '';
		const dialog = document.getElementById('move_modal') as HTMLDialogElement | null;
		dialog?.showModal();
	}

	function closeMove() {
		moveUserId = null;
		const dialog = document.getElementById('move_modal') as HTMLDialogElement | null;
		dialog?.close();
	}

	function tempScheduleHref(user: { userPrincipalName: string | null; userId: string }) {
		if (user.userPrincipalName) {
			return `/schedules?upn=${encodeURIComponent(user.userPrincipalName)}`;
		}
		return `/schedules?userId=${user.userId}`;
	}

	async function onMove() {
		if (!moveUserId || !sourceGroupId || !targetGroupId) {
			notifications.error('Select source and target groups');
			return;
		}
		if (sourceGroupId === targetGroupId) {
			notifications.error('Source and target must differ');
			return;
		}
		busy = true;
		try {
			await removeGroupMember({ groupId: sourceGroupId, userId: moveUserId });
			await addGroupMember({ groupId: targetGroupId, body: { userId: moveUserId } });
			notifications.success('User moved (permanent)');
			closeMove();
			await invalidateAll();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}
</script>

<h1 class="mb-2 text-2xl font-bold">Eligible users</h1>
<p class="mb-6 text-sm opacity-70">
	Search by UPN or name (min. 2 characters). <strong>Move user</strong> changes group membership
	permanently. <strong>Temp access</strong> schedules temporary membership without removing the user
	from their current groups.
</p>

<label class="form-control mb-6 max-w-xl">
	<span class="label-text">Search users</span>
	<input
		type="search"
		class="input input-bordered"
		placeholder="UPN or display name…"
		bind:value={searchQuery}
	/>
</label>

<div class="overflow-x-auto rounded-box bg-base-100 shadow">
	<table class="table table-zebra">
		<thead>
			<tr>
				<th>Name</th>
				<th>UPN</th>
				<th>Groups</th>
				<th></th>
			</tr>
		</thead>
		<tbody>
			{#if debouncedQuery.length < 2}
				<tr>
					<td colspan="4" class="text-center opacity-60 py-8">
						Type at least 2 characters to search eligible users
					</td>
				</tr>
			{:else if searching && users.length === 0}
				<tr>
					<td colspan="4" class="text-center opacity-60 py-8">Searching…</td>
				</tr>
			{:else if searchError}
				<tr>
					<td colspan="4" class="text-center text-error py-8">{errorMessage(searchError)}</td>
				</tr>
			{:else}
				{#each users as user (user.userId)}
					<tr class:bg-base-200={app.selectedUserId === user.userId}>
						<td>
							<a href="/users/{user.userId}" class="link link-hover font-medium">
								{user.displayName ?? '—'}
							</a>
						</td>
						<td>{user.userPrincipalName ?? '—'}</td>
						<td>
							<div class="flex flex-wrap gap-1">
								{#each user.groups as g (g.groupId)}
									<a
										href="/groups/{g.groupId}"
										class="badge badge-outline badge-sm hover:badge-primary"
									>
										{g.groupDisplayName ?? g.groupId}
									</a>
								{:else}
									<span class="opacity-50">—</span>
								{/each}
							</div>
						</td>
						<td class="space-x-1 whitespace-nowrap">
							<a href={tempScheduleHref(user)} class="btn btn-primary btn-xs">Temp access</a>
							<button
								type="button"
								class="btn btn-ghost btn-xs"
								disabled={user.groups.length === 0}
								onclick={() => openMove(user.userId)}
							>
								Move
							</button>
						</td>
					</tr>
				{:else}
					<tr>
						<td colspan="4" class="text-center opacity-60 py-8">
							No eligible users match “{debouncedQuery}”
						</td>
					</tr>
				{/each}
			{/if}
		</tbody>
	</table>
</div>

<dialog id="move_modal" class="modal">
	<div class="modal-box">
		<h3 class="text-lg font-bold">Move user (permanent)</h3>
		<p class="text-sm opacity-70">
			Removes the user from one group and adds them to another. For time-limited access, use
			<strong>Temp access</strong> instead.
		</p>
		{#if moveUser}
			<p class="py-2 text-sm">
				{moveUser.displayName ?? moveUser.userPrincipalName ?? moveUser.userId}
			</p>
			<label class="form-control mt-4 w-full">
				<span class="label-text">Remove from group</span>
				<select class="select select-bordered" bind:value={sourceGroupId} disabled={busy}>
					{#each moveUser.groups as g (g.groupId)}
						<option value={g.groupId}>{g.groupDisplayName ?? g.groupId}</option>
					{/each}
				</select>
			</label>
			<label class="form-control mt-4 w-full">
				<span class="label-text">Add to group</span>
				<select class="select select-bordered" bind:value={targetGroupId} disabled={busy}>
					<option value="">Select target…</option>
					{#each groups as g (g.groupId)}
						{#if g.groupId !== sourceGroupId}
							<option value={g.groupId}>{g.displayName ?? g.groupId}</option>
						{/if}
					{/each}
				</select>
			</label>
		{/if}
		<div class="modal-action">
			<button type="button" class="btn" disabled={busy} onclick={closeMove}>Cancel</button>
			<button type="button" class="btn btn-primary" disabled={busy} onclick={onMove}>Move</button>
		</div>
	</div>
	<form method="dialog" class="modal-backdrop">
		<button type="submit">close</button>
	</form>
</dialog>
