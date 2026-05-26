<script lang="ts">
	import { listGroups } from '$lib/cerebroid.remote';
	import { app } from '$lib/stores/app.svelte';

	const groups = await listGroups();

	let search = $state('');

	const filteredGroups = $derived.by(() => {
		const q = search.trim().toLowerCase();
		if (!q) return groups;
		return groups.filter(
			(g) =>
				g.displayName?.toLowerCase().includes(q) ||
				g.groupId.toLowerCase().includes(q)
		);
	});
</script>

<h1 class="mb-6 text-2xl font-bold">Allowed groups</h1>

<label class="form-control mb-4 max-w-md">
	<span class="label-text">Filter groups</span>
	<input
		type="search"
		class="input input-bordered input-sm"
		placeholder="Name or group ID…"
		bind:value={search}
	/>
</label>

<div class="overflow-x-auto rounded-box bg-base-100 shadow">
	<table class="table table-zebra">
		<thead>
			<tr>
				<th>Display name</th>
				<th>Group ID</th>
				<th></th>
			</tr>
		</thead>
		<tbody>
			{#each filteredGroups as group (group.groupId)}
				<tr
					class="hover cursor-pointer"
					class:bg-base-200={app.selectedGroupId === group.groupId}
					onclick={() => (app.selectedGroupId = group.groupId)}
				>
					<td>{group.displayName ?? '—'}</td>
					<td class="font-mono text-xs">{group.groupId}</td>
					<td>
						<a href="/groups/{group.groupId}" class="btn btn-ghost btn-xs">Members →</a>
					</td>
				</tr>
			{:else}
				<tr>
					<td colspan="3" class="text-center opacity-60">
						{search.trim() ? 'No groups match your filter' : 'No groups found'}
					</td>
				</tr>
			{/each}
		</tbody>
	</table>
</div>
