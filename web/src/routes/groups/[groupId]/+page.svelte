<script lang="ts">
	import { error } from '@sveltejs/kit';
	import { invalidateAll } from '$app/navigation';
	import { page } from '$app/state';
	import {
		addGroupMember,
		listGroupMembers,
		listGroups,
		removeGroupMember,
		scheduleBulkMembership,
		scheduleMembership
	} from '$lib/cerebroid.remote';
	import BulkMemberPicker from '$lib/components/BulkMemberPicker.svelte';
	import ScheduleDurationField from '$lib/components/ScheduleDurationField.svelte';
	import ScheduleEndModeField from '$lib/components/ScheduleEndModeField.svelte';
	import ScheduleStartsField from '$lib/components/ScheduleStartsField.svelte';
	import UserUpnPicker from '$lib/components/UserUpnPicker.svelte';
	import type { ScheduleGroupMemberRequest } from '$lib/types/cerebroid';
	import { notifications } from '$lib/stores/notifications.svelte';
	import { errorMessage } from '$lib/utils/errors';
	import { localDatetimeToUtcIso, nowLocalDatetimeInput } from '$lib/utils/datetime';
	import { groupDisplayName } from '$lib/utils/schedules';

	const gid = page.params.groupId ?? error(404, 'Group not found');

	const groups = await listGroups();
	const group = $derived(groups.find((g) => g.groupId === gid));
	const members = $derived(await listGroupMembers(gid));
	const targetGroups = $derived(groups.filter((g) => g.groupId !== gid));

	let memberSearch = $state('');
	const filteredMembers = $derived.by(() => {
		const q = memberSearch.trim().toLowerCase();
		if (!q) return members;
		return members.filter(
			(m) =>
				m.displayName?.toLowerCase().includes(q) ||
				m.userPrincipalName?.toLowerCase().includes(q) ||
				m.id.toLowerCase().includes(q)
		);
	});

	let upn = $state('');
	let busy = $state(false);
	let addOpen = $state(false);
	let bulkOpen = $state(false);
	let singleOpen = $state(false);

	let singleUpn = $state('');
	let singleTargetGroupId = $state('');
	let singleStartsAtLocal = $state('');
	let singleEndMode = $state<'endAt' | 'duration'>('duration');
	let singleEndAtLocal = $state('');
	let singleDurationMinutes = $state(60);

	let targetGroupId = $state('');
	let startsAtLocal = $state('');
	let endMode = $state<'endAt' | 'duration'>('duration');
	let endAtLocal = $state('');
	let durationMinutes = $state(60);
	let selectedMemberIds = $state<Set<string>>(new Set());

	function showDialog(id: string) {
		(document.getElementById(id) as HTMLDialogElement | null)?.showModal();
	}

	function hideDialog(id: string) {
		(document.getElementById(id) as HTMLDialogElement | null)?.close();
	}

	function openAddDialog() {
		addOpen = true;
		showDialog('add_member_modal');
	}

	function closeAddDialog() {
		addOpen = false;
		hideDialog('add_member_modal');
	}

	function openSingleDialog(prefillUpn = '') {
		singleUpn = prefillUpn;
		singleTargetGroupId = targetGroups[0]?.groupId ?? '';
		singleStartsAtLocal = '';
		singleEndAtLocal = '';
		singleOpen = true;
		showDialog('single_schedule_modal');
	}

	function closeSingleDialog() {
		singleOpen = false;
		hideDialog('single_schedule_modal');
	}

	const selectedCount = $derived(selectedMemberIds.size);
	const targetGroupName = $derived(
		targetGroupId ? groupDisplayName(groups, targetGroupId) : ''
	);
	const singleTargetName = $derived(
		singleTargetGroupId ? groupDisplayName(groups, singleTargetGroupId) : ''
	);
	const bulkPreview = $derived(
		targetGroupId && selectedCount > 0
			? `Temporarily add ${selectedCount} member${selectedCount === 1 ? '' : 's'} to “${targetGroupName}” (from “${group?.displayName ?? gid}” — source membership unchanged)`
			: null
	);
	const singlePreview = $derived(
		singleTargetGroupId && singleUpn.trim()
			? `Temporarily add ${singleUpn.trim()} to “${singleTargetName}”`
			: null
	);

	function openBulkModal() {
		selectedMemberIds = new Set(members.map((m) => m.id));
		targetGroupId = targetGroups[0]?.groupId ?? '';
		startsAtLocal = '';
		endAtLocal = '';
		bulkOpen = true;
		showDialog('bulk_schedule_modal');
	}

	function closeBulkModal() {
		bulkOpen = false;
		hideDialog('bulk_schedule_modal');
	}

	function setStartsNow() {
		startsAtLocal = nowLocalDatetimeInput();
	}

	function setSingleStartsNow() {
		singleStartsAtLocal = nowLocalDatetimeInput();
	}

	function buildBody(
		starts: string,
		mode: 'endAt' | 'duration',
		endAt: string,
		duration: number
	): ScheduleGroupMemberRequest | null {
		if (!starts) return null;
		const body: ScheduleGroupMemberRequest = {
			startsAt: localDatetimeToUtcIso(starts)
		};
		if (mode === 'endAt') {
			if (!endAt) return null;
			body.endAt = localDatetimeToUtcIso(endAt);
		} else {
			body.durationMinutes = duration;
		}
		return body;
	}

	async function onBulkSchedule() {
		if (!targetGroupId) {
			notifications.error('Select a target group');
			return;
		}
		if (selectedCount === 0) {
			notifications.error('Select at least one member');
			return;
		}
		const body = buildBody(startsAtLocal, endMode, endAtLocal, durationMinutes);
		if (!body) {
			notifications.error('Start time and end window are required');
			return;
		}

		if (
			!confirm(
				`${bulkPreview}?\n\nCreates one batch with ${selectedCount} member(s). No one is removed from the source group.`
			)
		) {
			return;
		}

		busy = true;
		try {
			const batch = await scheduleBulkMembership({
				targetGroupId,
				body: {
					...body,
					userIds: [...selectedMemberIds],
					sourceGroupId: gid
				}
			});
			notifications.success(`Created batch with ${batch.totalMembers} members`);
			closeBulkModal();
			await invalidateAll();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onSingleSchedule() {
		if (!singleTargetGroupId || !singleUpn.trim()) {
			notifications.error('Target group and user are required');
			return;
		}
		const body = buildBody(
			singleStartsAtLocal,
			singleEndMode,
			singleEndAtLocal,
			singleDurationMinutes
		);
		if (!body) {
			notifications.error('Start time and end window are required');
			return;
		}
		body.userPrincipalName = singleUpn.trim();
		if (!confirm(`${singlePreview}?`)) return;

		busy = true;
		try {
			await scheduleMembership({ groupId: singleTargetGroupId, body });
			notifications.success('Schedule created');
			singleUpn = '';
			closeSingleDialog();
			await invalidateAll();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onAdd() {
		if (!upn.trim()) {
			notifications.error('Enter a user principal name');
			return;
		}
		busy = true;
		try {
			await addGroupMember({ groupId: gid, body: { userPrincipalName: upn.trim() } });
			notifications.success(`Added ${upn.trim()}`);
			upn = '';
			closeAddDialog();
			await invalidateAll();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onRemove(userId: string, name: string | null) {
		if (!confirm(`Remove ${name ?? userId} from this group?`)) return;
		busy = true;
		try {
			await removeGroupMember({ groupId: gid, userId });
			notifications.success('Member removed');
			await invalidateAll();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}
</script>

<div class="mb-4">
	<a href="/groups" class="link link-hover text-sm">← Groups</a>
</div>

<div class="mb-4 flex flex-wrap items-start justify-between gap-4">
	<div>
		<h1 class="text-2xl font-bold">{group?.displayName ?? 'Group members'}</h1>
		<p class="font-mono text-xs opacity-70">{gid}</p>
	</div>
	<div class="flex flex-wrap gap-2">
		<button type="button" class="btn btn-outline btn-sm" onclick={openAddDialog}>Add member…</button>
		<button
			type="button"
			class="btn btn-outline btn-sm"
			disabled={targetGroups.length === 0}
			onclick={() => openSingleDialog()}
		>
			Schedule one user…
		</button>
		<button
			type="button"
			class="btn btn-primary btn-sm"
			disabled={busy || members.length === 0 || targetGroups.length === 0}
			onclick={openBulkModal}
		>
			Bulk temp assign…
		</button>
	</div>
</div>

{#if targetGroups.length === 0}
	<div class="alert alert-warning mb-6">
		<span>Need at least two allowed groups to schedule temporary membership in another group.</span>
	</div>
{/if}

<label class="form-control mb-4 max-w-md">
	<span class="label-text">Filter members</span>
	<input
		type="search"
		class="input input-bordered input-sm"
		placeholder="Name, UPN, or ID…"
		bind:value={memberSearch}
	/>
</label>

<div class="overflow-x-auto rounded-box bg-base-100 shadow">
	<table class="table table-zebra">
		<thead>
			<tr>
				<th>Display name</th>
				<th>UPN</th>
				<th>Object ID</th>
				<th></th>
			</tr>
		</thead>
		<tbody>
			{#each filteredMembers as member (member.id)}
				<tr>
					<td>
						<a href="/users/{member.id}" class="link link-hover">
							{member.displayName ?? '—'}
						</a>
					</td>
					<td>{member.userPrincipalName ?? '—'}</td>
					<td class="font-mono text-xs">{member.id}</td>
					<td class="space-x-1 whitespace-nowrap">
						{#if member.userPrincipalName && targetGroups.length > 0}
							<button
								type="button"
								class="btn btn-ghost btn-xs"
								disabled={busy}
								onclick={() => openSingleDialog(member.userPrincipalName ?? '')}
							>
								Schedule
							</button>
						{/if}
						<button
							type="button"
							class="btn btn-error btn-xs"
							disabled={busy}
							onclick={() => onRemove(member.id, member.displayName)}
						>
							Remove
						</button>
					</td>
				</tr>
			{:else}
				<tr>
					<td colspan="4" class="text-center opacity-60">
						{memberSearch.trim() ? 'No members match your filter' : 'No members'}
					</td>
				</tr>
			{/each}
		</tbody>
	</table>
</div>

<dialog id="add_member_modal" class="modal" class:modal-open={addOpen}>
	<div class="modal-box max-w-md">
		<h3 class="text-lg font-bold">Add member</h3>
		<p class="mb-4 text-sm opacity-70">
			Permanently add a user to <strong>{group?.displayName ?? 'this group'}</strong> (not a temporary
			schedule).
		</p>
		<div class="form-control">
			<span class="label-text">User</span>
			<UserUpnPicker bind:value={upn} disabled={busy} inputId="group-add-upn" />
		</div>
		<div class="modal-action">
			<button type="button" class="btn" disabled={busy} onclick={closeAddDialog}>Cancel</button>
			<button type="button" class="btn btn-primary" disabled={busy} onclick={onAdd}>Add member</button>
		</div>
	</div>
	<form method="dialog" class="modal-backdrop">
		<button type="submit" onclick={closeAddDialog}>close</button>
	</form>
</dialog>

<dialog id="single_schedule_modal" class="modal" class:modal-open={singleOpen}>
	<div class="modal-box max-w-lg">
		<h3 class="text-lg font-bold">Schedule one user</h3>
		<p class="mb-4 text-sm opacity-70">
			Temporary access to another group. User stays in <strong>{group?.displayName ?? 'this group'}</strong>.
		</p>
		{#if singlePreview}
			<div class="alert alert-success mb-4 py-2">
				<span class="text-sm">{singlePreview}</span>
			</div>
		{/if}
		<div class="grid gap-3">
			<label class="form-control">
				<span class="label-text">Target group</span>
				<select
					class="select select-bordered select-sm"
					bind:value={singleTargetGroupId}
					disabled={busy}
				>
					{#each targetGroups as g (g.groupId)}
						<option value={g.groupId}>{g.displayName ?? g.groupId}</option>
					{/each}
				</select>
			</label>
			<div class="form-control">
				<span class="label-text">User UPN</span>
				<UserUpnPicker bind:value={singleUpn} disabled={busy} inputId="group-single-upn" />
			</div>
			<ScheduleStartsField
				bind:startsAtLocal={singleStartsAtLocal}
				disabled={busy}
				onNow={setSingleStartsNow}
			/>
			<ScheduleEndModeField bind:endMode={singleEndMode} disabled={busy} />
			{#if singleEndMode === 'endAt'}
				<label class="form-control w-full">
					<span class="label-text">Ends at (local)</span>
					<input
						type="datetime-local"
						class="input input-bordered input-sm mt-1 w-full"
						bind:value={singleEndAtLocal}
						disabled={busy}
					/>
				</label>
			{:else}
				<ScheduleDurationField bind:durationMinutes={singleDurationMinutes} disabled={busy} />
			{/if}
		</div>
		<div class="modal-action">
			<button type="button" class="btn" disabled={busy} onclick={closeSingleDialog}>Cancel</button>
			<button type="button" class="btn btn-primary" disabled={busy} onclick={onSingleSchedule}>
				Schedule
			</button>
		</div>
	</div>
	<form method="dialog" class="modal-backdrop">
		<button type="submit" onclick={closeSingleDialog}>close</button>
	</form>
</dialog>

<dialog id="bulk_schedule_modal" class="modal" class:modal-open={bulkOpen}>
	<div class="modal-box max-w-3xl max-h-[90vh] overflow-y-auto">
		<div class="mb-2 flex flex-wrap items-center gap-2">
			<h3 class="text-lg font-bold">Bulk temporary assignment</h3>
			<span class="badge badge-primary">Bulk · from this group</span>
		</div>

		<div class="alert alert-info py-2">
			<div class="text-sm">
				<p class="font-medium">Temporary membership</p>
				<p>
					<span class="badge badge-ghost badge-sm">Pick from</span>
					{group?.displayName ?? gid}
					<span class="mx-1">·</span>
					<span class="badge badge-primary badge-sm">Temp add to</span>
					{targetGroupName || '…'}
				</p>
				<p class="mt-1 opacity-80">Members stay in the source group; target access ends when the schedule ends.</p>
			</div>
		</div>

		{#if bulkPreview}
			<div class="alert alert-success mt-2 py-2">
				<span class="text-sm">{bulkPreview}</span>
			</div>
		{/if}

		<p class="py-2 text-sm opacity-70">
			Creates <strong>one batch</strong> for all selected members. Each user is added to the target
			group for the window below, then removed from the target only. Membership in
			<strong>{group?.displayName ?? 'the source group'}</strong> is unchanged.
		</p>

		<div class="grid gap-4 py-4 md:grid-cols-2 md:items-end">
			<label class="form-control w-full md:col-span-2">
				<span class="label-text">Target group (temporary membership)</span>
				<select class="select select-bordered mt-1 w-full" bind:value={targetGroupId} disabled={busy}>
					{#each targetGroups as g (g.groupId)}
						<option value={g.groupId}>{g.displayName ?? g.groupId}</option>
					{/each}
				</select>
			</label>
			<ScheduleStartsField bind:startsAtLocal={startsAtLocal} disabled={busy} onNow={setStartsNow} />
			<ScheduleEndModeField bind:endMode={endMode} disabled={busy} />
			{#if endMode === 'endAt'}
				<label class="form-control w-full md:col-span-2">
					<span class="label-text">Ends at (local)</span>
					<input
						type="datetime-local"
						class="input input-bordered mt-1 w-full max-w-md"
						bind:value={endAtLocal}
						disabled={busy}
					/>
				</label>
			{:else}
				<ScheduleDurationField
					class="md:col-span-2"
					bind:durationMinutes={durationMinutes}
					disabled={busy}
				/>
			{/if}
		</div>

		<BulkMemberPicker
			members={members}
			sourceName={group?.displayName ?? gid}
			disabled={busy}
			bind:selectedMemberIds
		/>

		<div class="modal-action">
			<button type="button" class="btn" disabled={busy} onclick={closeBulkModal}>Cancel</button>
			<button
				type="button"
				class="btn btn-primary"
				disabled={busy || selectedCount === 0}
				onclick={onBulkSchedule}
			>
				{#if busy}
					<span class="loading loading-spinner loading-sm"></span>
				{/if}
				Bulk schedule {selectedCount} member{selectedCount === 1 ? '' : 's'}
			</button>
		</div>
	</div>
	<form method="dialog" class="modal-backdrop">
		<button type="submit" onclick={closeBulkModal}>close</button>
	</form>
</dialog>
