<script lang="ts">
	import './layout.css';
	import { page } from '$app/state';
	import favicon from '$lib/assets/favicon.svg';
	import { getHealth } from '$lib/cerebroid.remote';
	import { notifications } from '$lib/stores/notifications.svelte';

	let { data, children } = $props();

	const user = $derived(data.user);
	const showAppChrome = $derived(page.url.pathname !== '/login');

	const health = getHealth();
	const nav = [
		{ href: '/', label: 'Home' },
		{ href: '/groups', label: 'Groups' },
		{ href: '/users', label: 'Users' },
		{ href: '/schedules', label: 'Schedules' }
	];

	let mobileNavOpen = $state(false);

	function navActive(href: string): boolean {
		return page.url.pathname === href || (href !== '/' && page.url.pathname.startsWith(href));
	}

	function closeMobileNav() {
		mobileNavOpen = false;
	}
</script>

<svelte:head>
	<link rel="icon" href={favicon} />
	<title>Cerebroid test UI</title>
</svelte:head>

{#if showAppChrome}
	<div class="min-h-screen bg-base-200">
		<div class="navbar bg-base-100 shadow-sm">
			<div class="navbar-start gap-2">
				<label class="btn swap btn-circle swap-rotate btn-ghost md:hidden" aria-label="Open menu">
					<input type="checkbox" bind:checked={mobileNavOpen} />
					<svg
						class="swap-off fill-current"
						xmlns="http://www.w3.org/2000/svg"
						width="24"
						height="24"
						viewBox="0 0 512 512"
					>
						<path d="M64,384H448V341.33H64Zm0-106.67H448V234.67H64ZM64,128v42.67H448V128Z" />
					</svg>
					<svg
						class="swap-on fill-current"
						xmlns="http://www.w3.org/2000/svg"
						width="24"
						height="24"
						viewBox="0 0 512 512"
					>
						<polygon
							points="400 145.49 366.51 112 256 222.51 145.49 112 112 145.49 222.51 256 112 366.51 145.49 400 256 289.49 366.51 400 400 366.51 289.49 256 400 145.49"
						/>
					</svg>
				</label>
				<a href="/" class="btn text-xl btn-ghost" onclick={closeMobileNav}>Cerebroid</a>
			</div>
			<div class="navbar-center hidden gap-1 md:flex">
				{#each nav as item (item.href)}
					<a href={item.href} class="btn btn-ghost btn-sm" class:btn-active={navActive(item.href)}>
						{item.label}
					</a>
				{/each}
			</div>
			<div class="navbar-end gap-2">
				{#if user}
					<span class="hidden max-w-48 truncate text-sm opacity-80 sm:inline">
						{user.displayName ?? user.email ?? 'Signed in'}
					</span>
					<a href="/auth/logout" data-sveltekit-reload class="btn btn-ghost btn-sm">Sign out</a>
				{/if}
				{#if health.error}
					<span class="badge badge-error">API offline</span>
				{:else if health.loading}
					<span class="badge badge-ghost">Connecting…</span>
				{:else}
					<span class="badge badge-success">{health.current?.status ?? 'ok'}</span>
				{/if}
			</div>
		</div>

		{#if mobileNavOpen}
			<ul class="menu bg-base-100 px-4 pb-4 shadow-sm md:hidden">
				{#each nav as item (item.href)}
					<li>
						<a href={item.href} class:menu-active={navActive(item.href)} onclick={closeMobileNav}>
							{item.label}
						</a>
					</li>
				{/each}
			</ul>
		{/if}

		<main class="container mx-auto max-w-6xl p-4 md:p-6">
			{@render children()}
		</main>
	</div>
{:else}
	{@render children()}
{/if}

<div class="toast toast-end toast-top z-50">
	{#each notifications.items as item (item.id)}
		<div
			role="alert"
			class="alert shadow-lg {item.kind === 'success' ? 'alert-success' : 'alert-error'}"
		>
			<span>{item.message}</span>
			<button
				type="button"
				class="btn btn-ghost btn-xs"
				onclick={() => notifications.dismiss(item.id)}
			>
				✕
			</button>
		</div>
	{/each}
</div>
