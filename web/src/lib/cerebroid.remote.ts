import { command, query, requested } from '$app/server';
import * as v from 'valibot';
import type {
	AddGroupMemberRequest,
	AllowedGroupDto,
	EligibleUserDto,
	GroupMemberDto,
	DashboardStatsDto,
	HealthResponse,
	ScheduleBulkGroupMembersRequest,
	ScheduleFilters,
	ScheduleGroupMemberRequest,
	ScheduledMembershipBatchDetailDto,
	ScheduledMembershipBatchMemberDto,
	ScheduledMembershipBatchSummaryDto,
	ScheduledMembershipDto
} from '$lib/types/cerebroid';
import * as api from '$lib/server/cerebroid';

const guid = v.pipe(v.string(), v.uuid());
const optionalGuid = v.optional(guid);

const scheduleFiltersSchema = v.optional(
	v.object({
		status: v.optional(
			v.picklist(['Pending', 'Active', 'Completed', 'Cancelled', 'Failed'] as const)
		),
		groupId: optionalGuid,
		userId: optionalGuid
	})
);

const addMemberBodySchema = v.object({
	userId: v.optional(v.string()),
	userPrincipalName: v.optional(v.string())
});

const scheduleBodySchema = v.object({
	userId: v.optional(v.string()),
	userPrincipalName: v.optional(v.string()),
	startsAt: v.string(),
	endAt: v.optional(v.string()),
	endsAt: v.optional(v.string()),
	durationMinutes: v.optional(v.number()),
	duration: v.optional(v.number())
});

export const getHealth = query(async (): Promise<HealthResponse> => api.fetchHealth());

export const getStats = query(async (): Promise<DashboardStatsDto> => api.fetchStats());

export const listGroups = query(async (): Promise<AllowedGroupDto[]> => api.fetchGroups());

export const refreshCaches = command(async (): Promise<void> => {
	await api.postRefreshCaches();
});

export const listGroupMembers = query(guid, async (groupId): Promise<GroupMemberDto[]> =>
	api.fetchGroupMembers(groupId)
);

export const addGroupMember = command(
	v.object({ groupId: guid, body: addMemberBodySchema }),
	async ({ groupId, body }): Promise<void> => {
		await api.postGroupMember(groupId, body as AddGroupMemberRequest);
	}
);

export const removeGroupMember = command(
	v.object({ groupId: guid, userId: guid }),
	async ({ groupId, userId }): Promise<void> => {
		await api.deleteGroupMember(groupId, userId);
	}
);

export const listUsers = query(async (): Promise<EligibleUserDto[]> => api.fetchUsers());

export const searchEligibleUsers = query(
	v.object({
		q: v.pipe(v.string(), v.minLength(2)),
		limit: v.optional(v.pipe(v.number(), v.maxValue(50)))
	}),
	async ({ q, limit }): Promise<EligibleUserDto[]> => api.fetchUserSearch(q, limit ?? 15)
);

export const getUser = query(guid, async (userId): Promise<EligibleUserDto> =>
	api.fetchUser(userId)
);

export const listSchedules = query(
	scheduleFiltersSchema,
	async (filters): Promise<ScheduledMembershipDto[]> =>
		api.fetchSchedules(filters as ScheduleFilters | undefined)
);

/** Accept client `.updates(...)` refresh requests after schedule mutations. */
async function refreshRequestedScheduleQueries() {
	await Promise.all([
		requested(listSchedules, Number.POSITIVE_INFINITY).refreshAll(),
		requested(listScheduleBatches, Number.POSITIVE_INFINITY).refreshAll(),
		requested(getScheduleBatch, Number.POSITIVE_INFINITY).refreshAll()
	]);
}

export const scheduleMembership = command(
	v.object({ groupId: guid, body: scheduleBodySchema }),
	async ({ groupId, body }): Promise<ScheduledMembershipDto> => {
		const created = await api.postScheduleMembership(groupId, body as ScheduleGroupMemberRequest);
		await refreshRequestedScheduleQueries();
		return created;
	}
);

export const cancelSchedule = command(guid, async (id): Promise<ScheduledMembershipDto> => {
	const cancelled = await api.deleteSchedule(id);
	await refreshRequestedScheduleQueries();
	return cancelled;
});

export const deleteScheduleRecord = command(guid, async (id): Promise<void> => {
	await api.deleteScheduleRecord(id);
	await refreshRequestedScheduleQueries();
});

export const endScheduleSoon = command(guid, async (id): Promise<ScheduledMembershipDto> => {
	const updated = await api.postScheduleEndSoon(id);
	await refreshRequestedScheduleQueries();
	return updated;
});

const scheduleBulkBodySchema = v.object({
	startsAt: v.string(),
	endAt: v.optional(v.string()),
	endsAt: v.optional(v.string()),
	durationMinutes: v.optional(v.number()),
	duration: v.optional(v.number()),
	userIds: v.array(guid),
	sourceGroupId: v.optional(guid)
});

export const listScheduleBatches = query(
	v.optional(
		v.object({
			status: v.optional(
				v.picklist(['Pending', 'Active', 'Completed', 'Cancelled', 'Failed'] as const)
			),
			groupId: optionalGuid
		})
	),
	async (filters): Promise<ScheduledMembershipBatchSummaryDto[]> =>
		api.fetchScheduleBatches(filters)
);

export const getScheduleBatch = query(guid, async (id): Promise<ScheduledMembershipBatchDetailDto> =>
	api.fetchScheduleBatch(id)
);

export const scheduleBulkMembership = command(
	v.object({
		targetGroupId: guid,
		body: scheduleBulkBodySchema
	}),
	async ({ targetGroupId, body }): Promise<ScheduledMembershipBatchDetailDto> => {
		const created = await api.postScheduleBulk(
			targetGroupId,
			body as ScheduleBulkGroupMembersRequest
		);
		await refreshRequestedScheduleQueries();
		return created;
	}
);

export const cancelScheduleBatch = command(guid, async (id): Promise<ScheduledMembershipBatchDetailDto> => {
	const cancelled = await api.deleteScheduleBatch(id);
	await refreshRequestedScheduleQueries();
	return cancelled;
});

export const deleteScheduleBatchRecord = command(guid, async (id): Promise<void> => {
	await api.deleteScheduleBatchRecord(id);
	await refreshRequestedScheduleQueries();
});

export const endScheduleBatchSoon = command(
	guid,
	async (id): Promise<ScheduledMembershipBatchDetailDto> => {
		const updated = await api.postScheduleBatchEndSoon(id);
		await refreshRequestedScheduleQueries();
		return updated;
	}
);

export const endBatchMembersSoon = command(
	v.object({ batchId: guid, userIds: v.array(guid) }),
	async ({ batchId, userIds }): Promise<ScheduledMembershipBatchDetailDto> => {
		const updated = await api.postScheduleBatchMembersEndSoon(batchId, userIds);
		await refreshRequestedScheduleQueries();
		return updated;
	}
);

export const removeBatchMember = command(
	v.object({ batchId: guid, userId: guid }),
	async ({ batchId, userId }): Promise<ScheduledMembershipBatchMemberDto> => {
		const removed = await api.deleteScheduleBatchMember(batchId, userId);
		await refreshRequestedScheduleQueries();
		return removed;
	}
);
