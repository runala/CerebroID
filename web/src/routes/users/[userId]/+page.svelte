<script lang="ts">
	import { error } from '@sveltejs/kit';
	import { invalidateAll } from '$app/navigation';
	import { page } from '$app/state';
	import { getUser, listGroups, listSchedules } from '$lib/cerebroid.remote';
	import {
		formatScheduleInstant,
		formatScheduleSpan
	} from '$lib/utils/datetime';
	import {
		groupDisplayName,
		normalizeScheduleStatus,
		scheduleStatusLabel
	} from '$lib/utils/schedules';

	const userId = page.params.userId ?? error(404, 'User not found');

	const user = await getUser(userId);
	const groups = await listGroups();
	const schedules = await listSchedules({ userId });

	function statusBadgeClass(status: unknown): string {
		switch (normalizeScheduleStatus(status)) {
			case 'Pending':
				return 'badge-warning';
			case 'Active':
				return 'badge-info';
			case 'Completed':
				return 'badge-success';
			case 'Cancelled':
				return 'badge-ghost';
			case 'Failed':
				return 'badge-error';
			default:
				return 'badge-ghost';
		}
	}

	const scheduleHref = $derived(
		user.userPrincipalName
			? `/schedules?upn=${encodeURIComponent(user.userPrincipalName)}`
			: '/schedules'
	);
</script>

<div class="mb-4">
	<a href="/users" class="link link-hover text-sm">← Users</a>
</div>

<div class="mb-6 flex flex-wrap items-start justify-between gap-4">
	<div>
		<h1 class="text-2xl font-bold">{user.displayName ?? user.userPrincipalName ?? user.userId}</h1>
		<p class="font-mono text-sm opacity-70">{user.userPrincipalName ?? user.userId}</p>
	</div>
	<div class="flex flex-wrap gap-2">
		<a href={scheduleHref} class="btn btn-primary btn-sm">Grant temporary access…</a>
	</div>
</div>

<div class="mb-6 rounded-box bg-base-100 p-4 shadow">
	<h2 class="mb-2 text-lg font-semibold">Allowed groups</h2>
	<div class="flex flex-wrap gap-2">
		{#each user.groups as g (g.groupId)}
			<a href="/groups/{g.groupId}" class="badge badge-outline badge-lg">
				{g.groupDisplayName ?? g.groupId}
			</a>
		{:else}
			<p class="text-sm opacity-60">No group memberships</p>
		{/each}
	</div>
</div>

<h2 class="mb-3 text-lg font-semibold">Schedules for this user</h2>

<div class="overflow-x-auto rounded-box bg-base-100 shadow">
	<table class="table table-zebra table-sm">
		<thead>
			<tr>
				<th>Target group</th>
				<th>From</th>
				<th>To</th>
				<th>Status</th>
			</tr>
		</thead>
		<tbody>
			{#each schedules as row (row.id)}
				<tr>
					<td>
						<a href="/groups/{row.groupId}" class="link link-hover">
							{groupDisplayName(groups, row.groupId)}
						</a>
					</td>
					<td class="text-sm whitespace-nowrap">{formatScheduleInstant(row.startsAt)}</td>
					<td class="text-sm whitespace-nowrap">
						{formatScheduleInstant(row.endsAt)}
						<span class="text-xs opacity-60">({formatScheduleSpan(row.startsAt, row.endsAt)})</span>
					</td>
					<td>
						<span class="badge badge-sm {statusBadgeClass(row.status)}">
							{scheduleStatusLabel(row.status)}
						</span>
					</td>
				</tr>
			{:else}
				<tr>
					<td colspan="4" class="text-center opacity-60">No schedules for this user</td>
				</tr>
			{/each}
		</tbody>
	</table>
</div>

<p class="mt-4 text-sm opacity-60">
	<a href="/schedules?userId={userId}" class="link link-primary">View in schedules list</a>
</p>
