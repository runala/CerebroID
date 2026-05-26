<script lang="ts">
	import { searchEligibleUsers } from '$lib/cerebroid.remote';
	import type { EligibleUserDto } from '$lib/types/cerebroid';
	import { errorMessage } from '$lib/utils/errors';

	let {
		value = $bindable(''),
		disabled = false,
		inputId = 'user-upn-input'
	}: {
		value?: string;
		disabled?: boolean;
		inputId?: string;
	} = $props();

	let inputValue = $state(value);
	let debouncedQuery = $state('');
	let listOpen = $state(false);
	let highlightIndex = $state(-1);

	const searchQuery = $derived(
		debouncedQuery.length >= 2 ? searchEligibleUsers({ q: debouncedQuery, limit: 15 }) : null
	);
	const suggestions = $derived(searchQuery?.current ?? []);
	const searching = $derived(searchQuery?.loading ?? false);
	const searchError = $derived(searchQuery?.error ?? null);

	$effect(() => {
		inputValue = value;
	});

	let debounceTimer: ReturnType<typeof setTimeout> | undefined;
	$effect(() => {
		const q = inputValue;
		clearTimeout(debounceTimer);
		debounceTimer = setTimeout(() => {
			debouncedQuery = q.trim();
		}, 280);
		return () => clearTimeout(debounceTimer);
	});

	function selectUser(user: EligibleUserDto) {
		const upn = user.userPrincipalName ?? user.userId;
		inputValue = upn;
		value = upn;
		listOpen = false;
		highlightIndex = -1;
	}

	function onInput() {
		value = inputValue;
		listOpen = true;
		highlightIndex = -1;
	}

	function onBlur() {
		// Allow mousedown on suggestion to fire first
		setTimeout(() => {
			listOpen = false;
			highlightIndex = -1;
		}, 150);
	}

	function onKeydown(e: KeyboardEvent) {
		if (!listOpen || suggestions.length === 0) return;

		if (e.key === 'ArrowDown') {
			e.preventDefault();
			highlightIndex = Math.min(highlightIndex + 1, suggestions.length - 1);
		} else if (e.key === 'ArrowUp') {
			e.preventDefault();
			highlightIndex = Math.max(highlightIndex - 1, 0);
		} else if (e.key === 'Enter' && highlightIndex >= 0) {
			e.preventDefault();
			selectUser(suggestions[highlightIndex]);
		} else if (e.key === 'Escape') {
			listOpen = false;
			highlightIndex = -1;
		}
	}
</script>

<div class="relative">
	<input
		id={inputId}
		type="text"
		role="combobox"
		class="input input-bordered input-sm w-full"
		placeholder="Start typing UPN or name…"
		autocomplete="off"
		aria-autocomplete="list"
		aria-controls="{inputId}-listbox"
		aria-expanded={listOpen && suggestions.length > 0}
		bind:value={inputValue}
		{disabled}
		oninput={onInput}
		onfocus={() => (listOpen = debouncedQuery.length >= 2)}
		onblur={onBlur}
		onkeydown={onKeydown}
	/>
	{#if searching}
		<span class="loading loading-spinner loading-xs absolute top-3 right-3 opacity-60"></span>
	{/if}

	{#if listOpen && debouncedQuery.length >= 2}
		<ul
			id="{inputId}-listbox"
			role="listbox"
			class="absolute z-30 mt-1 max-h-48 w-full overflow-y-auto rounded-box border border-base-300 bg-base-100 py-1 shadow-lg"
		>
			{#if searchError}
				<li class="px-3 py-2 text-sm text-error">{errorMessage(searchError)}</li>
			{:else if searching && suggestions.length === 0}
				<li class="px-3 py-2 text-sm opacity-60">Searching…</li>
			{:else if suggestions.length === 0}
				<li class="px-3 py-2 text-sm opacity-60">No eligible users match “{debouncedQuery}”</li>
			{:else}
				{#each suggestions as user, i (user.userId)}
					<li role="option" aria-selected={highlightIndex === i}>
						<button
							type="button"
							class="flex w-full flex-col px-3 py-2 text-left hover:bg-base-200 {highlightIndex === i
								? 'bg-base-200'
								: ''}"
							onmousedown={(e) => e.preventDefault()}
							onclick={() => selectUser(user)}
						>
							<span class="text-sm font-medium">
								{user.userPrincipalName ?? user.userId}
							</span>
							{#if user.displayName}
								<span class="text-xs opacity-60">{user.displayName}</span>
							{/if}
						</button>
					</li>
				{/each}
			{/if}
		</ul>
	{/if}
	<p class="mt-1 text-xs opacity-60">Search eligible users by UPN or display name (min. 2 characters).</p>
</div>
