<script lang="ts">
	import { browser } from '$app/environment';
	import { page } from '$app/state';
	import type { RemoteQueryUpdate } from '@sveltejs/kit';
	import {
		cancelSchedule,
		cancelScheduleBatch,
		deleteScheduleBatchRecord,
		deleteScheduleRecord,
		endBatchMembersSoon,
		endScheduleBatchSoon,
		endScheduleSoon,
		getScheduleBatch,
		listGroupMembers,
		listGroups,
		listScheduleBatches,
		listSchedules,
		removeBatchMember,
		scheduleBulkMembership,
		scheduleMembership
	} from '$lib/cerebroid.remote';
	import BulkMemberPicker from '$lib/components/BulkMemberPicker.svelte';
	import ScheduleDurationField from '$lib/components/ScheduleDurationField.svelte';
	import ScheduleEndModeField from '$lib/components/ScheduleEndModeField.svelte';
	import ScheduleStartsField from '$lib/components/ScheduleStartsField.svelte';
	import UserUpnPicker from '$lib/components/UserUpnPicker.svelte';
	import type { ScheduleGroupMemberRequest } from '$lib/types/cerebroid';
	import {
		scheduleStatuses,
		type ScheduledMembershipBatchSummaryDto,
		type ScheduledMembershipDto,
		type ScheduledMembershipStatus
	} from '$lib/types/cerebroid';
	import { notifications } from '$lib/stores/notifications.svelte';
	import { errorMessage } from '$lib/utils/errors';
	import {
		formatScheduleInstant,
		formatScheduleSpan,
		localDatetimeToUtcIso,
		nowLocalDatetimeInput
	} from '$lib/utils/datetime';
	import { prefillFromBatchSchedule, prefillFromSingleSchedule } from '$lib/utils/schedule-form';
	import { readScheduleFiltersFromUrl, writeScheduleFiltersToUrl } from '$lib/utils/url-filters';
	import {
		groupDisplayName,
		normalizeScheduleStatus,
		scheduleStatusLabel,
		scheduleTimeLeft,
		timeLeftBadgeClass
	} from '$lib/utils/schedules';

	const groups = await listGroups();

	/** Refresh list + open batch detail via single-flight (avoids invalidateAll + window.fetch warning). */
	const SCHEDULE_QUERY_UPDATES: RemoteQueryUpdate[] = [
		listSchedules,
		listScheduleBatches,
		getScheduleBatch
	];

	type ScheduleCommand<T> = Promise<T> & {
		updates: (...updates: RemoteQueryUpdate[]) => Promise<T>;
	};

	function scheduleCommand<T>(cmd: ScheduleCommand<T>) {
		return cmd.updates(...SCHEDULE_QUERY_UPDATES);
	}

	const urlFilters = readScheduleFiltersFromUrl(page.url.searchParams);
	const initialGroupId = page.url.searchParams.get('groupId') ?? urlFilters.groupId ?? '';
	const initialUpn = page.url.searchParams.get('upn') ?? '';
	const initialSourceGroupId = page.url.searchParams.get('sourceGroupId') ?? '';

	let statusFilter = $state<ScheduledMembershipStatus | ''>(
		(urlFilters.status as ScheduledMembershipStatus) ?? ''
	);
	let groupFilter = $state(initialGroupId);
	let userFilter = $state(urlFilters.userId ?? '');
	let hideFinished = $state(urlFilters.hideFinished ?? true);
	let autoRefresh = $state(true);
	let urlSyncReady = $state(false);

	const filters = $derived({
		status: statusFilter || undefined,
		groupId: groupFilter || undefined,
		userId: userFilter || undefined
	});

	const batchFilters = $derived({
		status: statusFilter || undefined,
		groupId: groupFilter || undefined
	});

	type ScheduleListEntry =
		| { kind: 'single'; key: string; sortAt: string; single: ScheduledMembershipDto }
		| {
				kind: 'batch';
				key: string;
				sortAt: string;
				batch: ScheduledMembershipBatchSummaryDto;
		  };

	const listEntries = $derived(
		await (async (): Promise<ScheduleListEntry[]> => {
			const [schedules, scheduleBatches] = await Promise.all([
				listSchedules(filters),
				listScheduleBatches(batchFilters)
			]);

			return [
				...schedules.map(
					(s): ScheduleListEntry => ({
						kind: 'single',
						key: `single-${s.id}`,
						sortAt: s.createdAt,
						single: s
					})
				),
				...scheduleBatches.map(
					(b): ScheduleListEntry => ({
						kind: 'batch',
						key: `batch-${b.id}`,
						sortAt: b.createdAt,
						batch: b
					})
				)
			].sort((a, b) => b.sortAt.localeCompare(a.sortAt));
		})()
	);

	function isFinishedStatus(status: unknown): boolean {
		const s = normalizeScheduleStatus(status);
		return s === 'Completed' || s === 'Cancelled';
	}

	const visibleListEntries = $derived(
		hideFinished && !statusFilter
			? listEntries.filter((e) => !isFinishedStatus(listEntryStatus(e)))
			: listEntries
	);

	$effect(() => {
		if (!browser) return;
		const filters = {
			status: statusFilter || undefined,
			groupId: groupFilter || undefined,
			userId: userFilter || undefined,
			hideFinished
		};
		if (!urlSyncReady) {
			urlSyncReady = true;
			return;
		}
		writeScheduleFiltersToUrl(filters);
	});

	$effect(() => {
		if (!browser || !autoRefresh) return;
		const id = setInterval(() => {
			void reload();
		}, 30_000);
		return () => clearInterval(id);
	});

	// —— Single user ——
	let createGroupId = $state(initialGroupId);
	let createUpn = $state(initialUpn);
	let singleStartsAtLocal = $state('');
	let singleEndMode = $state<'endAt' | 'duration'>('endAt');
	let singleEndAtLocal = $state('');
	let singleDurationMinutes = $state(60);

	// —— Bulk ——
	let bulkSourceGroupId = $state(initialSourceGroupId);
	let bulkTargetGroupId = $state(initialGroupId);
	let bulkStartsAtLocal = $state('');
	let bulkEndMode = $state<'endAt' | 'duration'>('duration');
	let bulkEndAtLocal = $state('');
	let bulkDurationMinutes = $state(60);
	let selectedMemberIds = $state<Set<string>>(new Set());
	let detailBatchId = $state<string | null>(null);
	let batchDetailOpen = $state(false);
	let memberSearch = $state('');
	let selectedListKeys = $state<Set<string>>(new Set());
	let selectedDetailMemberIds = $state<Set<string>>(new Set());

	let busy = $state(false);
	let singleOpen = $state(false);
	let bulkOpen = $state(false);

	function showDialog(id: string) {
		(document.getElementById(id) as HTMLDialogElement | null)?.showModal();
	}

	function hideDialog(id: string) {
		(document.getElementById(id) as HTMLDialogElement | null)?.close();
	}

	function openSingleDialog() {
		singleOpen = true;
		showDialog('single_schedule_modal');
	}

	function closeSingleDialog() {
		singleOpen = false;
		hideDialog('single_schedule_modal');
	}

	function openBulkDialog() {
		bulkOpen = true;
		if (initialSourceGroupId && !bulkSourceGroupId) {
			bulkSourceGroupId = initialSourceGroupId;
		}
		showDialog('bulk_schedule_modal');
	}

	function closeBulkDialog() {
		bulkOpen = false;
		hideDialog('bulk_schedule_modal');
	}

	function scheduleAgainSingle(row: ScheduledMembershipDto) {
		const prefill = prefillFromSingleSchedule(row);
		createGroupId = prefill.groupId;
		createUpn = prefill.upn ?? '';
		singleStartsAtLocal = prefill.startsAtLocal;
		singleEndMode = prefill.endMode;
		singleEndAtLocal = prefill.endAtLocal;
		singleDurationMinutes = prefill.durationMinutes;
		openSingleDialog();
	}

	function scheduleAgainBatch(row: ScheduledMembershipBatchSummaryDto) {
		const prefill = prefillFromBatchSchedule(row);
		bulkSourceGroupId = prefill.sourceGroupId ?? '';
		bulkTargetGroupId = prefill.groupId;
		bulkStartsAtLocal = prefill.startsAtLocal;
		bulkEndMode = prefill.endMode;
		bulkEndAtLocal = prefill.endAtLocal;
		bulkDurationMinutes = prefill.durationMinutes;
		openBulkDialog();
	}

	function setSingleStartsNow() {
		singleStartsAtLocal = nowLocalDatetimeInput();
	}

	function setBulkStartsNow() {
		bulkStartsAtLocal = nowLocalDatetimeInput();
	}

	let autoOpened = $state(false);
	$effect(() => {
		if (autoOpened) return;
		if (initialSourceGroupId) {
			autoOpened = true;
			openBulkDialog();
		} else if (initialUpn) {
			autoOpened = true;
			openSingleDialog();
		}
	});

	const bulkMembersQuery = $derived(bulkSourceGroupId ? listGroupMembers(bulkSourceGroupId) : null);
	const bulkMembersLoading = $derived(bulkMembersQuery?.loading ?? false);
	const bulkMembersError = $derived(bulkMembersQuery?.error ?? null);
	const bulkMembers = $derived(bulkMembersQuery?.current ?? []);
	const bulkTargetGroups = $derived(groups.filter((g) => g.groupId !== bulkSourceGroupId));

	const createTargetName = $derived(createGroupId ? groupDisplayName(groups, createGroupId) : null);
	const bulkSourceName = $derived(
		bulkSourceGroupId ? groupDisplayName(groups, bulkSourceGroupId) : ''
	);
	const bulkTargetName = $derived(
		bulkTargetGroupId ? groupDisplayName(groups, bulkTargetGroupId) : ''
	);

	const singlePreview = $derived(
		createGroupId && createUpn.trim()
			? `Temporarily add ${createUpn.trim()} to “${createTargetName}”`
			: null
	);

	const bulkSelectedCount = $derived(selectedMemberIds.size);
	const bulkPreview = $derived(
		bulkSourceGroupId && bulkTargetGroupId && bulkSelectedCount > 0
			? `Temporarily add ${bulkSelectedCount} member${bulkSelectedCount === 1 ? '' : 's'} to “${bulkTargetName}” (picked from “${bulkSourceName}” — they stay in the source group)`
			: null
	);

	$effect(() => {
		if (!bulkSourceGroupId) {
			selectedMemberIds = new Set();
			return;
		}
		if (bulkMembersLoading) return;
		const members = bulkMembersQuery?.current;
		if (!members) return;
		selectedMemberIds = new Set(members.map((m) => m.id));
		if (!bulkTargetGroupId || bulkTargetGroupId === bulkSourceGroupId) {
			bulkTargetGroupId = bulkTargetGroups[0]?.groupId ?? '';
		}
	});

	function buildScheduleBody(
		startsAtLocal: string,
		endMode: 'endAt' | 'duration',
		endAtLocal: string,
		durationMinutes: number
	): ScheduleGroupMemberRequest | null {
		if (!startsAtLocal) return null;
		const body: ScheduleGroupMemberRequest = {
			startsAt: localDatetimeToUtcIso(startsAtLocal)
		};
		if (endMode === 'endAt') {
			if (!endAtLocal) return null;
			body.endAt = localDatetimeToUtcIso(endAtLocal);
		} else {
			body.durationMinutes = durationMinutes;
		}
		return body;
	}

	async function reload() {
		const refreshes = [
			listSchedules(filters).refresh(),
			listScheduleBatches(batchFilters).refresh()
		];
		if (detailBatchId) {
			refreshes.push(getScheduleBatch(detailBatchId).refresh());
		}
		await Promise.all(refreshes);
	}

	async function onCreateSingle() {
		if (!createGroupId || !createUpn.trim() || !singleStartsAtLocal) {
			notifications.error('Target group, user UPN, and start time are required');
			return;
		}
		const body = buildScheduleBody(
			singleStartsAtLocal,
			singleEndMode,
			singleEndAtLocal,
			singleDurationMinutes
		);
		if (!body) {
			notifications.error('Complete the time window (end time or duration)');
			return;
		}
		body.userPrincipalName = createUpn.trim();

		if (!confirm(`${singlePreview}?\n\nThis schedules one user only.`)) return;

		busy = true;
		try {
			await scheduleCommand(scheduleMembership({ groupId: createGroupId, body }));
			notifications.success('Single-user schedule created');
			createUpn = '';
			singleStartsAtLocal = '';
			singleEndAtLocal = '';
			closeSingleDialog();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onCreateBulk() {
		if (!bulkSourceGroupId) {
			notifications.error('Select a source group');
			return;
		}
		if (!bulkTargetGroupId) {
			notifications.error('Select a target group');
			return;
		}
		if (bulkSourceGroupId === bulkTargetGroupId) {
			notifications.error('Source and target must be different groups');
			return;
		}
		if (bulkSelectedCount === 0) {
			notifications.error('Select at least one member');
			return;
		}
		const body = buildScheduleBody(
			bulkStartsAtLocal,
			bulkEndMode,
			bulkEndAtLocal,
			bulkDurationMinutes
		);
		if (!body) {
			notifications.error('Start time and end window are required');
			return;
		}

		if (
			!confirm(
				`${bulkPreview}?\n\nCreates one batch task with ${bulkSelectedCount} member(s). No one is removed from the source group.`
			)
		) {
			return;
		}

		busy = true;
		try {
			const batch = await scheduleCommand(
				scheduleBulkMembership({
					targetGroupId: bulkTargetGroupId,
					body: {
						...body,
						userIds: [...selectedMemberIds],
						sourceGroupId: bulkSourceGroupId
					}
				})
			);
			notifications.success(`Created batch with ${batch.totalMembers} members`);
			groupFilter = bulkTargetGroupId;
			bulkStartsAtLocal = '';
			bulkEndAtLocal = '';
			closeBulkDialog();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onCancel(id: string, status: unknown) {
		const normalized = normalizeScheduleStatus(status);
		if (normalized !== 'Pending' && normalized !== 'Active') {
			notifications.error('Only pending or active schedules can be cancelled');
			return;
		}
		if (!confirm('Cancel this schedule?')) return;
		busy = true;
		try {
			await scheduleCommand(cancelSchedule(id));
			notifications.success('Schedule cancelled');
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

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

	function kindBadgeClass(kind: 'single' | 'batch'): string {
		return kind === 'batch' ? 'badge-primary' : 'badge-outline';
	}

	const batchDetailQuery = $derived(detailBatchId ? getScheduleBatch(detailBatchId) : null);
	const batchDetail = $derived(batchDetailQuery?.current ?? null);
	const batchDetailLoading = $derived(batchDetailQuery?.loading ?? false);

	const filteredBatchMembers = $derived.by(() => {
		const members = batchDetail?.members ?? [];
		const q = memberSearch.trim().toLowerCase();
		if (!q) return members;
		return members.filter(
			(m) =>
				m.userDisplayName?.toLowerCase().includes(q) ||
				m.userPrincipalName?.toLowerCase().includes(q) ||
				m.userId.toLowerCase().includes(q)
		);
	});

	function openBatchDetail(batchId: string) {
		detailBatchId = batchId;
		memberSearch = '';
		selectedDetailMemberIds = new Set();
		batchDetailOpen = true;
		showDialog('batch_detail_modal');
	}

	function closeBatchDetail() {
		batchDetailOpen = false;
		detailBatchId = null;
		selectedDetailMemberIds = new Set();
		hideDialog('batch_detail_modal');
	}

	async function onCancelBatch(batchId: string) {
		if (
			!confirm('Cancel this entire batch? Active members will be removed from the target group.')
		) {
			return;
		}
		busy = true;
		try {
			await scheduleCommand(cancelScheduleBatch(batchId));
			notifications.success('Batch cancelled');
			closeBatchDetail();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onRemoveBatchMember(batchId: string, userId: string, name: string) {
		if (!confirm(`Cancel ${name} in this batch? Active members are removed from the target group.`)) return;
		busy = true;
		try {
			await scheduleCommand(removeBatchMember({ batchId, userId }));
			notifications.success('Member cancelled');
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	function canRemoveMember(status: unknown): boolean {
		const s = normalizeScheduleStatus(status);
		return s === 'Pending' || s === 'Active';
	}

	function canEndSoon(status: unknown): boolean {
		const s = normalizeScheduleStatus(status);
		return s === 'Pending' || s === 'Active';
	}

	function canDeleteRecord(status: unknown): boolean {
		const s = normalizeScheduleStatus(status);
		return s === 'Completed' || s === 'Cancelled' || s === 'Failed';
	}

	function listEntryStatus(entry: ScheduleListEntry): unknown {
		return entry.kind === 'single' ? entry.single.status : entry.batch.status;
	}

	function isListEntryEndable(entry: ScheduleListEntry): boolean {
		return canEndSoon(listEntryStatus(entry));
	}

	function isListEntryDeletable(entry: ScheduleListEntry): boolean {
		return canDeleteRecord(listEntryStatus(entry));
	}

	function isListEntrySelectable(entry: ScheduleListEntry): boolean {
		return isListEntryEndable(entry) || isListEntryDeletable(entry);
	}

	const endableListEntries = $derived(visibleListEntries.filter(isListEntryEndable));
	const deletableListEntries = $derived(visibleListEntries.filter(isListEntryDeletable));
	const selectableListEntries = $derived(visibleListEntries.filter(isListEntrySelectable));

	const selectedEndableCount = $derived(
		[...selectedListKeys].filter((key) => {
			const entry = visibleListEntries.find((e) => e.key === key);
			return entry !== undefined && isListEntryEndable(entry);
		}).length
	);

	const selectedDeletableCount = $derived(
		[...selectedListKeys].filter((key) => {
			const entry = visibleListEntries.find((e) => e.key === key);
			return entry !== undefined && isListEntryDeletable(entry);
		}).length
	);

	const allFinishedRowsSelected = $derived(
		deletableListEntries.length > 0 &&
			deletableListEntries.every((e) => selectedListKeys.has(e.key))
	);

	const allListRowsSelected = $derived(
		selectableListEntries.length > 0 &&
			selectableListEntries.every((e) => selectedListKeys.has(e.key))
	);

	const someListRowsSelected = $derived(
		selectedListKeys.size > 0 && !allListRowsSelected && !allFinishedRowsSelected
	);

	let listSelectAllEl = $state<HTMLInputElement | null>(null);

	$effect(() => {
		if (listSelectAllEl) {
			listSelectAllEl.indeterminate = someListRowsSelected;
		}
	});

	const filteredEndableDetailMembers = $derived(
		filteredBatchMembers.filter((m) => canEndSoon(m.status))
	);

	const allFilteredDetailSelected = $derived(
		filteredEndableDetailMembers.length > 0 &&
			filteredEndableDetailMembers.every((m) => selectedDetailMemberIds.has(m.userId))
	);

	function toggleListKey(key: string, checked: boolean) {
		const next = new Set(selectedListKeys);
		if (checked) next.add(key);
		else next.delete(key);
		selectedListKeys = next;
	}

	function setAllListSelectable(checked: boolean) {
		selectedListKeys = checked ? new Set(selectableListEntries.map((e) => e.key)) : new Set();
	}

	function setAllListDeletable(checked: boolean) {
		selectedListKeys = checked ? new Set(deletableListEntries.map((e) => e.key)) : new Set();
	}

	function toggleDetailMember(userId: string, checked: boolean) {
		const next = new Set(selectedDetailMemberIds);
		if (checked) next.add(userId);
		else next.delete(userId);
		selectedDetailMemberIds = next;
	}

	function setAllDetailMembers(checked: boolean) {
		selectedDetailMemberIds = checked
			? new Set(filteredEndableDetailMembers.map((m) => m.userId))
			: new Set();
	}

	async function onEndSoonSingle(id: string) {
		busy = true;
		try {
			await scheduleCommand(endScheduleSoon(id));
			notifications.success('End time set to ~1 minute from now');
			selectedListKeys = new Set([...selectedListKeys].filter((k) => k !== `single-${id}`));
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onEndSoonBatch(batchId: string) {
		busy = true;
		try {
			await scheduleCommand(endScheduleBatchSoon(batchId));
			notifications.success('End time set to ~1 minute from now for entire batch');
			selectedListKeys = new Set([...selectedListKeys].filter((k) => k !== `batch-${batchId}`));
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onEndSoonBatchMember(batchId: string, userId: string) {
		busy = true;
		try {
			await scheduleCommand(endBatchMembersSoon({ batchId, userIds: [userId] }));
			notifications.success('End time set to ~1 minute from now');
			const next = new Set(selectedDetailMemberIds);
			next.delete(userId);
			selectedDetailMemberIds = next;
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onDeleteSingleRecord(id: string) {
		if (!confirm('Remove this schedule from the list? This cannot be undone.')) return;
		busy = true;
		try {
			await scheduleCommand(deleteScheduleRecord(id));
			notifications.success('Schedule removed');
			selectedListKeys = new Set([...selectedListKeys].filter((k) => k !== `single-${id}`));
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onDeleteBatchRecord(id: string) {
		if (!confirm('Remove this batch from the list? This cannot be undone.')) return;
		busy = true;
		try {
			await scheduleCommand(deleteScheduleBatchRecord(id));
			notifications.success('Batch removed');
			selectedListKeys = new Set([...selectedListKeys].filter((k) => k !== `batch-${id}`));
			if (detailBatchId === id) closeBatchDetail();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onEndSoonList() {
		if (selectedEndableCount === 0) return;

		busy = true;
		let done = 0;
		try {
			for (const key of selectedListKeys) {
				const entry = visibleListEntries.find((e) => e.key === key);
				if (!entry || !isListEntryEndable(entry)) continue;

				if (key.startsWith('single-')) {
					await scheduleCommand(endScheduleSoon(key.slice('single-'.length)));
				} else if (key.startsWith('batch-')) {
					await scheduleCommand(endScheduleBatchSoon(key.slice('batch-'.length)));
				}
				done++;
			}
			notifications.success(`End now set for ${done} schedule${done === 1 ? '' : 's'}`);
			selectedListKeys = new Set();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onDeleteSelectedList() {
		if (selectedDeletableCount === 0) return;

		if (
			!confirm(
				`Delete ${selectedDeletableCount} finished record${selectedDeletableCount === 1 ? '' : 's'} from the list? This cannot be undone.`
			)
		) {
			return;
		}

		busy = true;
		let done = 0;
		try {
			for (const key of selectedListKeys) {
				const entry = visibleListEntries.find((e) => e.key === key);
				if (!entry || !isListEntryDeletable(entry)) continue;

				if (key.startsWith('single-')) {
					await scheduleCommand(deleteScheduleRecord(key.slice('single-'.length)));
				} else if (key.startsWith('batch-')) {
					await scheduleCommand(deleteScheduleBatchRecord(key.slice('batch-'.length)));
				}
				done++;
			}
			notifications.success(`Deleted ${done} record${done === 1 ? '' : 's'}`);
			selectedListKeys = new Set();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}

	async function onEndSoonDetailMembers() {
		if (!batchDetail || selectedDetailMemberIds.size === 0) return;

		busy = true;
		try {
			await scheduleCommand(
				endBatchMembersSoon({
					batchId: batchDetail.id,
					userIds: [...selectedDetailMemberIds]
				})
			);
			notifications.success(
				`End time set to ~1 minute from now for ${selectedDetailMemberIds.size} member${selectedDetailMemberIds.size === 1 ? '' : 's'}`
			);
			selectedDetailMemberIds = new Set();
		} catch (err) {
			notifications.error(errorMessage(err));
		} finally {
			busy = false;
		}
	}
</script>

<h1 class="mb-2 text-2xl font-bold">Scheduled memberships</h1>
<p class="mb-6 text-sm opacity-70">
	Temporary group access: users are added at <strong>starts</strong> and removed at
	<strong>ends</strong>. Select rows below: <strong>End now</strong> for Pending/Active, or select
	finished rows and
	<strong>Delete selected</strong>. Use <strong>Select all finished</strong> for everything visible with
	Completed/Cancelled/Failed status.
</p>

<div class="mb-6 flex flex-wrap gap-3">
	<button type="button" class="btn gap-2 btn-outline" onclick={openSingleDialog}>
		<span class="badge badge-outline badge-sm">Single user</span>
		Schedule one user…
	</button>
	<button type="button" class="btn gap-2 btn-primary" onclick={openBulkDialog}>
		<span class="badge badge-sm badge-primary">Bulk</span>
		Bulk from group…
	</button>
</div>

<dialog id="single_schedule_modal" class="modal" class:modal-open={singleOpen}>
	<div class="modal-box max-w-lg">
		<div class="mb-2 flex flex-wrap items-center gap-2">
			<h3 class="text-lg font-bold">Schedule one user</h3>
			<span class="badge badge-outline">Single user</span>
		</div>
		<p class="mb-4 text-sm opacity-70">
			Add <strong>one</strong> user (by UPN) to a target group for a limited time.
		</p>

		{#if singlePreview}
			<div class="mb-4 alert py-2 alert-success">
				<span class="text-sm">{singlePreview}</span>
			</div>
		{/if}

		<div class="grid gap-4">
			<label class="form-control w-full">
				<span class="label-text">Target group</span>
				<select
					class="select-bordered select mt-1 w-full select-sm"
					bind:value={createGroupId}
					disabled={busy}
				>
					<option value="">Select group…</option>
					{#each groups as g (g.groupId)}
						<option value={g.groupId}>{g.displayName ?? g.groupId}</option>
					{/each}
				</select>
			</label>
			<div class="form-control">
				<span class="label-text">User UPN</span>
				<UserUpnPicker bind:value={createUpn} disabled={busy} inputId="single-schedule-upn" />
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
						class="input-bordered input input-sm mt-1 w-full"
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
			<button type="button" class="btn btn-primary" disabled={busy} onclick={onCreateSingle}>
				{#if busy}
					<span class="loading loading-sm loading-spinner"></span>
				{/if}
				Schedule this user
			</button>
		</div>
	</div>
	<form method="dialog" class="modal-backdrop">
		<button type="submit" onclick={closeSingleDialog}>close</button>
	</form>
</dialog>

<dialog id="bulk_schedule_modal" class="modal" class:modal-open={bulkOpen}>
	<div class="modal-box max-h-[90vh] max-w-3xl overflow-y-auto">
		<div class="mb-2 flex flex-wrap items-center gap-2">
			<h3 class="text-lg font-bold">Bulk from group</h3>
			<span class="badge badge-primary">Bulk · from group</span>
		</div>
		<p class="mb-4 text-sm opacity-70">
			Pick members from a <strong>source</strong> group and schedule <strong>temporary</strong>
			membership in a <strong>target</strong> group. Users remain in the source group.
		</p>

		{#if bulkSourceGroupId && bulkTargetGroupId}
			<div class="mb-4 alert py-2 alert-info">
				<div class="text-sm">
					<p class="font-medium">Temporary membership</p>
					<p>
						<span class="badge badge-ghost badge-sm">Pick from</span>
						{bulkSourceName}
						<span class="mx-1">·</span>
						<span class="badge badge-sm badge-primary">Temp add to</span>
						{bulkTargetName}
					</p>
					<p class="mt-1 opacity-80">Removed from target only when the schedule ends.</p>
				</div>
			</div>
		{/if}

		{#if bulkPreview}
			<div class="mb-4 alert py-2 alert-success">
				<span class="text-sm">{bulkPreview}</span>
			</div>
		{/if}

		<div class="grid gap-4 md:grid-cols-2 md:items-end">
			<label class="form-control w-full">
				<span class="label-text">Source group (pick members — they stay here)</span>
				<select
					class="select-bordered select mt-1 w-full select-sm"
					bind:value={bulkSourceGroupId}
					disabled={busy}
				>
					<option value="">Select source…</option>
					{#each groups as g (g.groupId)}
						<option value={g.groupId}>{g.displayName ?? g.groupId}</option>
					{/each}
				</select>
			</label>
			<label class="form-control w-full">
				<span class="label-text">Target group (temporary membership)</span>
				<select
					class="select-bordered select mt-1 w-full select-sm"
					bind:value={bulkTargetGroupId}
					disabled={busy || !bulkSourceGroupId}
				>
					<option value="">Select target…</option>
					{#each bulkTargetGroups as g (g.groupId)}
						<option value={g.groupId}>{g.displayName ?? g.groupId}</option>
					{/each}
				</select>
			</label>
			<ScheduleStartsField
				bind:startsAtLocal={bulkStartsAtLocal}
				disabled={busy}
				onNow={setBulkStartsNow}
			/>
			<ScheduleEndModeField bind:endMode={bulkEndMode} disabled={busy} />
			{#if bulkEndMode === 'endAt'}
				<label class="form-control w-full md:col-span-2">
					<span class="label-text">Ends at (local)</span>
					<input
						type="datetime-local"
						class="input-bordered input input-sm mt-1 w-full max-w-md"
						bind:value={bulkEndAtLocal}
						disabled={busy}
					/>
				</label>
			{:else}
				<ScheduleDurationField
					class="md:col-span-2"
					bind:durationMinutes={bulkDurationMinutes}
					disabled={busy}
				/>
			{/if}
		</div>

		{#if bulkSourceGroupId}
			<div class="mt-4">
				<BulkMemberPicker
					members={bulkMembers}
					loading={bulkMembersLoading}
					error={bulkMembersError}
					sourceName={bulkSourceName}
					disabled={busy}
					bind:selectedMemberIds
				/>
			</div>
		{/if}

		<div class="sticky bottom-0 modal-action bg-base-100 pt-2">
			<button type="button" class="btn" disabled={busy} onclick={closeBulkDialog}>Cancel</button>
			<button
				type="button"
				class="btn btn-primary"
				disabled={busy || bulkMembersLoading || !bulkSourceGroupId || bulkSelectedCount === 0}
				onclick={onCreateBulk}
			>
				{#if busy}
					<span class="loading loading-sm loading-spinner"></span>
				{/if}
				Bulk schedule {bulkSelectedCount || ''} member{bulkSelectedCount === 1 ? '' : 's'}
			</button>
		</div>
	</div>
	<form method="dialog" class="modal-backdrop">
		<button type="submit" onclick={closeBulkDialog}>close</button>
	</form>
</dialog>

<div class="card mb-6 bg-base-100 shadow">
	<div class="card-body">
		<div class="mb-2 flex flex-wrap items-center justify-between gap-2">
			<h2 class="card-title text-base">Filters</h2>
			<span class="text-xs opacity-60">
				Showing {visibleListEntries.length} of {listEntries.length} rows
			</span>
		</div>
		<div class="grid gap-4 md:grid-cols-3">
			<label class="form-control">
				<span class="label-text">Status</span>
				<select class="select-bordered select" bind:value={statusFilter}>
					<option value="">All</option>
					{#each scheduleStatuses as s (s)}
						<option value={s}>{s}</option>
					{/each}
				</select>
			</label>
			<label class="form-control">
				<span class="label-text">Target group</span>
				<select class="select-bordered select" bind:value={groupFilter}>
					<option value="">All groups</option>
					{#each groups as g (g.groupId)}
						<option value={g.groupId}>{g.displayName ?? g.groupId}</option>
					{/each}
				</select>
			</label>
			<label class="form-control">
				<span class="label-text">User ID</span>
				<input
					type="text"
					class="input-bordered input font-mono text-sm"
					placeholder="UUID"
					bind:value={userFilter}
				/>
			</label>
		</div>
		<div class="mt-4 flex flex-wrap items-center gap-4">
			<label class="flex cursor-pointer items-center gap-2 text-sm">
				<input
					type="checkbox"
					class="checkbox checkbox-sm"
					bind:checked={hideFinished}
					disabled={!!statusFilter}
				/>
				<span>Hide completed &amp; cancelled</span>
			</label>
			<label class="flex cursor-pointer items-center gap-2 text-sm">
				<input type="checkbox" class="checkbox checkbox-sm" bind:checked={autoRefresh} />
				<span>Auto-refresh every 30s</span>
			</label>
			<button type="button" class="btn btn-ghost btn-xs" onclick={reload}>Refresh now</button>
		</div>
	</div>
</div>

<div class="mb-4 flex flex-col gap-3 rounded-box bg-base-100 px-4 py-3 shadow">
	<div class="flex flex-wrap items-center gap-4">
		<label class="flex cursor-pointer items-center gap-2 text-sm">
			<input
				bind:this={listSelectAllEl}
				type="checkbox"
				class="checkbox checkbox-sm"
				checked={allListRowsSelected}
				disabled={busy || selectableListEntries.length === 0}
				onchange={(e) => setAllListSelectable(e.currentTarget.checked)}
			/>
			<span class="font-medium">Select all visible</span>
			<span class="opacity-60">({selectableListEntries.length} selectable)</span>
		</label>
		<label class="flex cursor-pointer items-center gap-2 text-sm">
			<input
				type="checkbox"
				class="checkbox checkbox-sm"
				checked={allFinishedRowsSelected}
				disabled={busy || deletableListEntries.length === 0}
				onchange={(e) => setAllListDeletable(e.currentTarget.checked)}
			/>
			<span class="font-medium">Select all finished</span>
			<span class="opacity-60">({deletableListEntries.length} in view)</span>
		</label>
	</div>
	<div class="flex flex-wrap items-center gap-2">
		<span class="text-sm opacity-70">
			{selectedListKeys.size === 0
				? 'None selected'
				: `${selectedListKeys.size} selected (${selectedEndableCount} active, ${selectedDeletableCount} finished)`}
		</span>
		<button
			type="button"
			class="btn btn-sm btn-warning"
			disabled={busy || selectedEndableCount === 0}
			onclick={onEndSoonList}
		>
			End now
		</button>
		<button
			type="button"
			class="btn btn-sm btn-error"
			disabled={busy || selectedDeletableCount === 0}
			onclick={onDeleteSelectedList}
		>
			Delete selected
		</button>
		<button
			type="button"
			class="btn btn-ghost btn-sm"
			disabled={busy || selectedListKeys.size === 0}
			onclick={() => (selectedListKeys = new Set())}
		>
			Clear selection
		</button>
	</div>
</div>

<div class="w-full overflow-x-auto rounded-box bg-base-100 shadow">
	<table class="table w-full min-w-352 table-zebra table-md">
		<colgroup>
			<col class="w-12" />
			<col class="w-36" />
			<col class="w-56" />
			<col class="w-44" />
			<col class="w-52" />
			<col class="w-52" />
			<col class="w-36" />
			<col class="w-28" />
			<col class="w-16" />
		</colgroup>
		<thead>
			<tr class="text-sm">
				<th>
					<label class="flex cursor-pointer flex-col items-center gap-1 text-xs font-normal">
						<span>Select</span>
						<input
							type="checkbox"
							class="checkbox checkbox-sm"
							checked={allListRowsSelected}
							disabled={busy || selectableListEntries.length === 0}
							onchange={(e) => setAllListSelectable(e.currentTarget.checked)}
							aria-label="Select all in table"
						/>
					</label>
				</th>
				<th>Type</th>
				<th>User</th>
				<th>Target group</th>
				<th class="whitespace-nowrap">From</th>
				<th class="whitespace-nowrap">To</th>
				<th class="whitespace-nowrap">Time left</th>
				<th>Status</th>
				<th class="text-xs font-normal">Actions</th>
			</tr>
		</thead>
		<tbody>
			{#each visibleListEntries as entry (entry.key)}
				{#if entry.kind === 'single'}
					{@const row = entry.single}
					{@const timeLeft = scheduleTimeLeft(row.status, row.startsAt, row.endsAt)}
					<tr>
						<td class="py-3 align-middle" onclick={(e) => e.stopPropagation()}>
							<input
								type="checkbox"
								class="checkbox checkbox-sm"
								checked={selectedListKeys.has(entry.key)}
								disabled={busy || !isListEntrySelectable(entry)}
								onchange={(e) => toggleListKey(entry.key, e.currentTarget.checked)}
								aria-label="Select schedule"
							/>
						</td>
						<td class="py-3 pr-4 align-middle">
							<span class="badge badge-sm {kindBadgeClass('single')}">Single user</span>
						</td>
						<td class="py-3 align-top">
							<a href="/users/{row.userId}" class="link link-hover">
								{row.userDisplayName ?? row.userPrincipalName ?? row.userId}
							</a>
							<div class="font-mono text-xs opacity-60">{row.userId}</div>
						</td>
						<td class="align-middle">
							<a href="/groups/{row.groupId}" class="link link-hover">
								{groupDisplayName(groups, row.groupId)}
							</a>
						</td>
						<td class="align-middle text-sm whitespace-nowrap">
							<time class="tabular-nums" datetime={row.startsAt}>
								{formatScheduleInstant(row.startsAt)}
							</time>
						</td>
						<td class="align-middle text-sm">
							<time class="whitespace-nowrap tabular-nums" datetime={row.endsAt}>
								{formatScheduleInstant(row.endsAt)}
							</time>
							<div class="mt-0.5 text-xs whitespace-nowrap opacity-60">
								{formatScheduleSpan(row.startsAt, row.endsAt)} total
							</div>
						</td>
						<td class="align-middle whitespace-nowrap">
							<span class="badge badge-sm {timeLeftBadgeClass(timeLeft.tone)}">
								{timeLeft.text}
							</span>
						</td>
						<td class="align-middle">
							<span class="badge {statusBadgeClass(row.status)}"
								>{scheduleStatusLabel(row.status)}</span
							>
							{#if row.lastError}
								<div class="mt-1 text-xs text-error">{row.lastError}</div>
							{/if}
						</td>
						<td class="align-middle" onclick={(e) => e.stopPropagation()}>
							<div class="dropdown dropdown-end">
								<button type="button" class="btn px-2 btn-ghost btn-xs">⋯</button>
								<ul
									class="dropdown-content menu z-20 w-44 rounded-box border border-base-300 bg-base-100 p-1 shadow"
								>
									{#if canEndSoon(row.status)}
										<li>
											<button type="button" disabled={busy} onclick={() => onEndSoonSingle(row.id)}>
												End now
											</button>
										</li>
										<li>
											<button
												type="button"
												class="text-error"
												disabled={busy}
												onclick={() => onCancel(row.id, row.status)}
											>
												Cancel
											</button>
										</li>
									{/if}
									{#if canDeleteRecord(row.status)}
										<li>
											<button
												type="button"
												class="text-error"
												disabled={busy}
												onclick={() => onDeleteSingleRecord(row.id)}
											>
												Delete record
											</button>
										</li>
									{/if}
									<li>
										<button type="button" disabled={busy} onclick={() => scheduleAgainSingle(row)}>
											Schedule again
										</button>
									</li>
								</ul>
							</div>
						</td>
					</tr>
				{:else}
					{@const row = entry.batch}
					{@const timeLeft = scheduleTimeLeft(row.status, row.startsAt, row.endsAt)}
					<tr class="hover cursor-pointer" onclick={() => openBatchDetail(row.id)}>
						<td class="py-3 align-middle" onclick={(e) => e.stopPropagation()}>
							<input
								type="checkbox"
								class="checkbox checkbox-sm"
								checked={selectedListKeys.has(entry.key)}
								disabled={busy || !isListEntrySelectable(entry)}
								onchange={(e) => toggleListKey(entry.key, e.currentTarget.checked)}
								aria-label="Select batch schedule"
							/>
						</td>
						<td class="py-3 pr-4 align-middle">
							<span class="badge badge-sm whitespace-nowrap {kindBadgeClass('batch')}">
								Bulk · {row.totalMembers} users
							</span>
						</td>
						<td class="py-3 align-top">
							<div>Batch {row.id.slice(0, 8)}…</div>
							<div class="text-xs opacity-60">
								{row.activeCount} active · {row.pendingCount} pending · {row.cancelledCount} removed
							</div>
						</td>
						<td class="align-middle">
							<a href="/groups/{row.groupId}" class="link link-hover">
								{groupDisplayName(groups, row.groupId)}
							</a>
							{#if row.sourceGroupId}
								<div class="text-xs opacity-60">
									from
									<a href="/groups/{row.sourceGroupId}" class="link link-hover">
										{groupDisplayName(groups, row.sourceGroupId)}
									</a>
								</div>
							{/if}
						</td>
						<td class="align-middle text-sm whitespace-nowrap">
							<time class="tabular-nums" datetime={row.startsAt}>
								{formatScheduleInstant(row.startsAt)}
							</time>
						</td>
						<td class="align-middle text-sm">
							<time class="whitespace-nowrap tabular-nums" datetime={row.endsAt}>
								{formatScheduleInstant(row.endsAt)}
							</time>
							<div class="mt-0.5 text-xs whitespace-nowrap opacity-60">
								{formatScheduleSpan(row.startsAt, row.endsAt)} total
							</div>
						</td>
						<td class="align-middle whitespace-nowrap">
							<span class="badge badge-sm {timeLeftBadgeClass(timeLeft.tone)}">
								{timeLeft.text}
							</span>
						</td>
						<td class="align-middle">
							<span class="badge {statusBadgeClass(row.status)}"
								>{scheduleStatusLabel(row.status)}</span
							>
						</td>
						<td class="align-middle" onclick={(e) => e.stopPropagation()}>
							<div class="dropdown dropdown-end">
								<button type="button" class="btn px-2 btn-ghost btn-xs">⋯</button>
								<ul
									class="dropdown-content menu z-20 w-48 rounded-box border border-base-300 bg-base-100 p-1 shadow"
								>
									<li>
										<button type="button" disabled={busy} onclick={() => openBatchDetail(row.id)}>
											View members
										</button>
									</li>
									{#if canEndSoon(row.status)}
										<li>
											<button type="button" disabled={busy} onclick={() => onEndSoonBatch(row.id)}>
												End all now
											</button>
										</li>
										<li>
											<button
												type="button"
												class="text-error"
												disabled={busy}
												onclick={() => onCancelBatch(row.id)}
											>
												Cancel batch
											</button>
										</li>
									{/if}
									{#if canDeleteRecord(row.status)}
										<li>
											<button
												type="button"
												class="text-error"
												disabled={busy}
												onclick={() => onDeleteBatchRecord(row.id)}
											>
												Delete record
											</button>
										</li>
									{/if}
									<li>
										<button type="button" disabled={busy} onclick={() => scheduleAgainBatch(row)}>
											Schedule again
										</button>
									</li>
								</ul>
							</div>
						</td>
					</tr>
				{/if}
			{:else}
				<tr>
					<td colspan="9" class="text-center opacity-60">No schedules</td>
				</tr>
			{/each}
		</tbody>
	</table>
</div>

<dialog id="batch_detail_modal" class="modal" class:modal-open={batchDetailOpen}>
	<div class="modal-box max-h-[90vh] max-w-3xl">
		{#if batchDetailLoading && !batchDetail}
			<div class="flex justify-center py-12">
				<span class="loading loading-lg loading-spinner text-primary"></span>
			</div>
		{:else if batchDetail}
			<div class="flex flex-wrap items-center gap-2">
				<h3 class="text-lg font-bold">Batch schedule</h3>
				<span class="badge badge-primary">Bulk · {batchDetail.totalMembers} users</span>
				<span class="badge {statusBadgeClass(batchDetail.status)}"
					>{scheduleStatusLabel(batchDetail.status)}</span
				>
			</div>
			<p class="mt-2 text-sm opacity-70">
				Target: {groupDisplayName(groups, batchDetail.groupId)}
				{#if batchDetail.sourceGroupId}
					· Picked from {groupDisplayName(groups, batchDetail.sourceGroupId)}
				{/if}
			</p>
			<p class="font-mono text-xs opacity-60">{batchDetail.id}</p>

			<div class="mt-4 flex flex-wrap gap-2 text-xs">
				<span class="badge badge-ghost">{batchDetail.pendingCount} pending</span>
				<span class="badge badge-info">{batchDetail.activeCount} active</span>
				<span class="badge badge-success">{batchDetail.completedCount} completed</span>
				<span class="badge badge-ghost">{batchDetail.cancelledCount} removed</span>
				{#if batchDetail.failedCount > 0}
					<span class="badge badge-error">{batchDetail.failedCount} failed</span>
				{/if}
			</div>

			<input
				type="search"
				class="input-bordered input input-sm mt-4 w-full"
				placeholder="Search members…"
				bind:value={memberSearch}
				disabled={busy}
			/>

			{#if selectedDetailMemberIds.size > 0}
				<div class="mt-4 flex flex-wrap items-center gap-2">
					<span class="text-sm">{selectedDetailMemberIds.size} selected</span>
					<button
						type="button"
						class="btn btn-xs btn-warning"
						disabled={busy}
						onclick={onEndSoonDetailMembers}
					>
						End access in ~1 min
					</button>
					<button
						type="button"
						class="btn btn-ghost btn-xs"
						disabled={busy}
						onclick={() => (selectedDetailMemberIds = new Set())}
					>
						Clear
					</button>
				</div>
			{/if}

			<div class="mt-2 max-h-[min(20rem,40vh)] overflow-y-auto rounded-box border border-base-300">
				<table class="table-pin-rows table table-xs">
					<thead>
						<tr>
							<th class="w-8">
								{#if filteredEndableDetailMembers.length > 0}
									<input
										type="checkbox"
										class="checkbox checkbox-xs"
										checked={allFilteredDetailSelected}
										indeterminate={selectedDetailMemberIds.size > 0 && !allFilteredDetailSelected}
										disabled={busy}
										onchange={(e) => setAllDetailMembers(e.currentTarget.checked)}
										aria-label="Select all endable members"
									/>
								{/if}
							</th>
							<th>User</th>
							<th>Status</th>
							<th class="text-xs font-normal">Actions</th>
						</tr>
					</thead>
					<tbody>
						{#each filteredBatchMembers as member (member.id)}
							<tr>
								<td>
									<input
										type="checkbox"
										class="checkbox checkbox-sm"
										checked={selectedDetailMemberIds.has(member.userId)}
										disabled={busy || !canEndSoon(member.status)}
										onchange={(e) => toggleDetailMember(member.userId, e.currentTarget.checked)}
										aria-label="Select member"
									/>
								</td>
								<td>
									<div>{member.userDisplayName ?? member.userPrincipalName ?? member.userId}</div>
									<div class="font-mono text-xs opacity-60">{member.userPrincipalName ?? '—'}</div>
								</td>
								<td>
									<span class="badge badge-xs {statusBadgeClass(member.status)}">
										{scheduleStatusLabel(member.status)}
									</span>
									{#if member.lastError}
										<div class="text-xs text-error">{member.lastError}</div>
									{/if}
								</td>
								<td>
									<div class="dropdown dropdown-end">
										<button type="button" class="btn px-2 btn-ghost btn-xs">⋯</button>
										<ul
											class="dropdown-content menu z-30 w-44 rounded-box border border-base-300 bg-base-100 p-1 shadow"
										>
											{#if canEndSoon(member.status)}
												<li>
													<button
														type="button"
														disabled={busy}
														onclick={() => onEndSoonBatchMember(batchDetail.id, member.userId)}
													>
														End now
													</button>
												</li>
											{/if}
											{#if canRemoveMember(member.status)}
												<li>
													<button
														type="button"
														class="text-error"
														disabled={busy}
														onclick={() =>
															onRemoveBatchMember(
																batchDetail.id,
																member.userId,
																member.userDisplayName ?? member.userPrincipalName ?? member.userId
															)}
													>
														Cancel member
													</button>
												</li>
											{/if}
										</ul>
									</div>
								</td>
							</tr>
						{:else}
							<tr>
								<td colspan="4" class="text-center opacity-50">No matching members</td>
							</tr>
						{/each}
					</tbody>
				</table>
			</div>

			<div class="modal-action">
				<button type="button" class="btn" disabled={busy} onclick={closeBatchDetail}>Close</button>
				{#if selectedDetailMemberIds.size > 0}
					<button
						type="button"
						class="btn btn-warning"
						disabled={busy}
						onclick={onEndSoonDetailMembers}
					>
						End {selectedDetailMemberIds.size} in ~1 min
					</button>
				{/if}
				{#if canEndSoon(batchDetail.status)}
					<button
						type="button"
						class="btn btn-error"
						disabled={busy}
						onclick={() => onCancelBatch(batchDetail.id)}
					>
						Cancel entire batch
					</button>
				{/if}
				{#if canDeleteRecord(batchDetail.status)}
					<button
						type="button"
						class="btn btn-outline btn-error"
						disabled={busy}
						onclick={() => onDeleteBatchRecord(batchDetail.id)}
					>
						Delete record
					</button>
				{/if}
			</div>
		{/if}
	</div>
	<form method="dialog" class="modal-backdrop">
		<button type="submit" onclick={closeBatchDetail}>close</button>
	</form>
</dialog>
