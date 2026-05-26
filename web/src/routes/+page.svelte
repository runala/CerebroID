<script lang="ts">
	import { invalidateAll } from '$app/navigation';
	import { getHealth, getStats, refreshCaches } from '$lib/cerebroid.remote';
	import { app } from '$lib/stores/app.svelte';
	import { notifications } from '$lib/stores/notifications.svelte';
	import { errorMessage } from '$lib/utils/errors';

	// Reactive remote queries (same pattern as layout navbar) — shared cache, SSR-safe.
	const health = getHealth();
	const stats = getStats();

	async function onRefreshCaches() {
		app.refreshing = true;
		try {
			await refreshCaches();
			notifications.success('Caches refreshed');
			await invalidateAll();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			app.refreshing = false;
		}
	}
</script>

<h1 class="mb-6 text-2xl font-bold">Dashboard</h1>

<div class="stats stats-vertical mb-6 w-full shadow lg:stats-horizontal">
	<div class="stat">
		<div class="stat-title">API status</div>
		<div class="stat-value flex min-h-8 items-center text-lg">
			{#if health.loading}
				<div class="skeleton h-7 w-20 rounded-full"></div>
			{:else if health.error}
				<span class="badge badge-error">Offline</span>
			{:else}
				<span class="badge badge-success">{health.current?.status ?? 'ok'}</span>
			{/if}
		</div>
	</div>
	<div class="stat">
		<div class="stat-title">Allowed groups</div>
		{#if stats.loading}
			<div class="stat-value flex min-h-10 items-center">
				<div class="skeleton h-9 w-14"></div>
			</div>
			<div class="stat-desc"><div class="skeleton mt-1 h-3 w-24"></div></div>
		{:else if stats.error}
			<div class="stat-value text-error">—</div>
		{:else}
			<div class="stat-value">{stats.current?.allowedGroupsCount ?? 0}</div>
			<div class="stat-desc"><a href="/groups" class="link link-primary">View groups</a></div>
		{/if}
	</div>
	<div class="stat">
		<div class="stat-title">Eligible users</div>
		{#if stats.loading}
			<div class="stat-value flex min-h-10 items-center">
				<div class="skeleton h-9 w-14"></div>
			</div>
			<div class="stat-desc"><div class="skeleton mt-1 h-3 w-28"></div></div>
		{:else if stats.error}
			<div class="stat-value text-error">—</div>
		{:else}
			<div class="stat-value">{stats.current?.eligibleUsersCount ?? 0}</div>
			<div class="stat-desc"><a href="/users" class="link link-primary">Search users</a></div>
		{/if}
	</div>
	<div class="stat">
		<div class="stat-title">Schedules</div>
		{#if stats.loading}
			<div class="stat-value flex min-h-10 items-center">
				<div class="skeleton h-9 w-14"></div>
			</div>
			<div class="stat-desc"><div class="skeleton mt-1 h-3 w-36"></div></div>
		{:else if stats.error}
			<div class="stat-value text-error">—</div>
		{:else}
			<div class="stat-value">{stats.current?.totalSchedulesCount ?? 0}</div>
			<div class="stat-desc">
				<a href="/schedules" class="link link-primary">View schedules</a>
				{#if stats.current && stats.current.scheduleBatchesCount > 0}
					<span class="opacity-60">
						· {stats.current.singleSchedulesCount} single, {stats.current.scheduleBatchesCount}
						bulk
					</span>
				{/if}
			</div>
		{/if}
	</div>
</div>

<div class="mb-6 grid gap-4 md:grid-cols-3">
	<a
		href="/schedules?hideFinished=1"
		class="card bg-base-100 shadow transition hover:shadow-md"
		class:pointer-events-none={stats.loading}
		class:opacity-80={stats.loading}
	>
		<div class="card-body py-4">
			<h2 class="card-title text-base">In flight</h2>
			{#if stats.loading}
				<div class="skeleton mt-1 h-9 w-16"></div>
				<div class="skeleton mt-3 h-4 w-40"></div>
			{:else if stats.error}
				<p class="text-3xl font-bold text-error">—</p>
				<p class="text-sm opacity-70">Could not load</p>
			{:else}
				<p class="text-3xl font-bold">{stats.current?.inFlightSchedulesCount ?? 0}</p>
				<p class="text-sm opacity-70">
					{stats.current?.pendingSchedulesCount ?? 0} pending ·
					{stats.current?.activeSchedulesCount ?? 0} active
				</p>
			{/if}
		</div>
	</a>
	{#if stats.loading}
		<div class="card bg-base-100 opacity-80 shadow">
			<div class="card-body py-4">
				<h2 class="card-title text-base">Failed</h2>
				<div class="skeleton mt-1 h-9 w-12"></div>
				<div class="skeleton mt-3 h-4 w-28"></div>
			</div>
		</div>
	{:else if stats.error}
		<div class="card bg-base-100 shadow">
			<div class="card-body py-4">
				<h2 class="card-title text-base">Failed</h2>
				<p class="text-3xl font-bold text-error">—</p>
				<p class="text-sm opacity-70">Could not load</p>
			</div>
		</div>
	{:else}
		<a
			href="/schedules?status=Failed"
			class="card bg-base-100 shadow transition hover:shadow-md"
			class:ring-2={(stats.current?.failedSchedulesCount ?? 0) > 0}
			class:ring-error={(stats.current?.failedSchedulesCount ?? 0) > 0}
		>
			<div class="card-body py-4">
				<h2 class="card-title text-base">Failed</h2>
				<p class="text-3xl font-bold">{stats.current?.failedSchedulesCount ?? 0}</p>
				<p class="text-sm opacity-70">Needs attention</p>
			</div>
		</a>
	{/if}
	<div class="card bg-base-100 shadow">
		<div class="card-body py-4">
			<h2 class="card-title text-base">Quick actions</h2>
			<div class="flex flex-wrap gap-2">
				<a href="/schedules" class="btn btn-outline btn-sm">Schedule one user</a>
				<a href="/groups" class="btn btn-primary btn-sm">Bulk from group</a>
			</div>
		</div>
	</div>
</div>

{#if stats.error}
	<div class="alert alert-warning mb-6">
		<span>Dashboard stats failed to load: {errorMessage(stats.error)}</span>
	</div>
{/if}

<div class="card bg-base-100 shadow">
	<div class="card-body">
		<h2 class="card-title">Cache</h2>
		<p class="text-sm opacity-70">
			Invalidate the allowlist and eligible-users caches on the API (same as
			<code class="text-xs">POST /groups/refresh</code>).
		</p>
		<div class="card-actions justify-end">
			<button
				type="button"
				class="btn btn-primary"
				disabled={app.refreshing}
				onclick={onRefreshCaches}
			>
				{#if app.refreshing}
					<span class="loading loading-spinner loading-sm"></span>
				{/if}
				Refresh caches
			</button>
		</div>
	</div>
</div>
