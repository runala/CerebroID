<script lang="ts">
	import type { GroupMemberDto } from '$lib/types/cerebroid';
	import { errorMessage } from '$lib/utils/errors';

	let {
		members = [],
		loading = false,
		error = null,
		sourceName = '',
		disabled = false,
		selectedMemberIds = $bindable(new Set<string>())
	}: {
		members?: GroupMemberDto[];
		loading?: boolean;
		error?: unknown;
		sourceName?: string;
		disabled?: boolean;
		selectedMemberIds?: Set<string>;
	} = $props();

	let expanded = $state(false);
	let search = $state('');

	const normalizedSearch = $derived(search.trim().toLowerCase());
	const filteredMembers = $derived(
		normalizedSearch
			? members.filter(
					(m) =>
						m.displayName?.toLowerCase().includes(normalizedSearch) ||
						m.userPrincipalName?.toLowerCase().includes(normalizedSearch) ||
						m.id.toLowerCase().includes(normalizedSearch)
				)
			: members
	);

	const selectedCount = $derived(selectedMemberIds.size);
	const allFilteredSelected = $derived(
		filteredMembers.length > 0 && filteredMembers.every((m) => selectedMemberIds.has(m.id))
	);

	$effect(() => {
		if (loading) {
			search = '';
			expanded = false;
		}
	});

	function toggleMember(member: GroupMemberDto, checked: boolean) {
		const next = new Set(selectedMemberIds);
		if (checked) next.add(member.id);
		else next.delete(member.id);
		selectedMemberIds = next;
	}

	function toggleAllFiltered(checked: boolean) {
		const next = new Set(selectedMemberIds);
		for (const m of filteredMembers) {
			if (checked) next.add(m.id);
			else next.delete(m.id);
		}
		selectedMemberIds = next;
	}
</script>

<div class="rounded-box border border-base-300 bg-base-200/50">
	<div class="flex flex-wrap items-center justify-between gap-2 border-b border-base-300 px-3 py-2">
		<span class="label-text font-medium">
			Members
			{#if loading}
				<span class="ml-1 font-normal opacity-60">(loading…)</span>
			{:else if members.length > 0}
				<span class="ml-1 font-normal opacity-60">
					({selectedCount} / {members.length} selected)
				</span>
			{/if}
		</span>
		<div class="flex items-center gap-2">
			{#if !loading && members.length > 0}
				<button
					type="button"
					class="btn btn-ghost btn-xs"
					disabled={disabled}
					onclick={() => (expanded = !expanded)}
				>
					{expanded ? 'Collapse' : 'Expand'}
				</button>
			{/if}
			<label class="label cursor-pointer gap-2 py-0">
				<span class="label-text text-xs">Select all{normalizedSearch ? ' shown' : ''}</span>
				<input
					type="checkbox"
					class="checkbox checkbox-xs"
					checked={allFilteredSelected}
					disabled={disabled || loading || filteredMembers.length === 0}
					onchange={(e) => toggleAllFiltered(e.currentTarget.checked)}
				/>
			</label>
		</div>
	</div>

	{#if !loading && members.length > 0}
		<div class="border-b border-base-300 px-3 py-2">
			<input
				type="search"
				class="input input-bordered input-sm w-full"
				placeholder="Search by name, UPN, or object ID…"
				bind:value={search}
				disabled={disabled}
			/>
			{#if normalizedSearch}
				<p class="mt-1 text-xs opacity-60">
					Showing {filteredMembers.length} of {members.length}
				</p>
			{/if}
		</div>
	{/if}

	<div
		class="overflow-y-auto transition-[max-height] duration-200"
		class:max-h-48={!expanded}
		class:max-h-[min(24rem,50vh)]={expanded}
	>
		{#if loading}
			<div class="flex flex-col items-center justify-center gap-3 py-10">
				<span class="loading loading-spinner loading-md text-primary"></span>
				<span class="text-sm opacity-70">
					Loading members{#if sourceName} from {sourceName}{/if}…
				</span>
			</div>
		{:else if error}
			<div class="alert alert-error m-2 text-sm">
				<span>{errorMessage(error)}</span>
			</div>
		{:else if members.length === 0}
			<p class="py-8 text-center text-sm opacity-50">No members in this group</p>
		{:else if filteredMembers.length === 0}
			<p class="py-8 text-center text-sm opacity-50">No members match “{search.trim()}”</p>
		{:else}
			<table class="table table-xs table-pin-rows">
				<thead>
					<tr>
						<th class="w-8"></th>
						<th>Name</th>
						<th>UPN</th>
					</tr>
				</thead>
				<tbody>
					{#each filteredMembers as member (member.id)}
						<tr class:bg-base-300={selectedMemberIds.has(member.id)}>
							<td>
								<input
									type="checkbox"
									class="checkbox checkbox-xs"
									checked={selectedMemberIds.has(member.id)}
									disabled={disabled}
									onchange={(e) => toggleMember(member, e.currentTarget.checked)}
								/>
							</td>
							<td>{member.displayName ?? '—'}</td>
							<td class="font-mono text-xs opacity-80">{member.userPrincipalName ?? '—'}</td>
						</tr>
					{/each}
				</tbody>
			</table>
		{/if}
	</div>
</div>
