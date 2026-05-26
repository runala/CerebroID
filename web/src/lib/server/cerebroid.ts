import { env } from '$env/dynamic/private';
import { CerebroidApiError } from '$lib/cerebroid-error';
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

const baseUrl = (env.CEREBROID_API_URL ?? 'http://localhost:5122').replace(/\/$/, '');

function requireApiKey(): string {
	const key = env.CEREBROID_API_KEY;
	if (!key?.trim()) {
		throw new CerebroidApiError(
			'Configuration incomplete',
			'Set CEREBROID_API_KEY in web/.env',
			503
		);
	}
	return key;
}

type ProblemBody = {
	title?: string;
	detail?: string;
	status?: number;
};

export async function cerebroidFetch<T>(path: string, init?: RequestInit): Promise<T> {
	const url = `${baseUrl}${path.startsWith('/') ? path : `/${path}`}`;
	const headers = new Headers(init?.headers);
	headers.set('X-Api-Key', requireApiKey());
	if (init?.body != null && !headers.has('Content-Type')) {
		headers.set('Content-Type', 'application/json');
	}

	const response = await fetch(url, { ...init, headers });

	if (!response.ok) {
		let problem: ProblemBody = {};
		const contentType = response.headers.get('content-type') ?? '';
		if (contentType.includes('application/json') || contentType.includes('problem+json')) {
			try {
				problem = (await response.json()) as ProblemBody;
			} catch {
				/* ignore */
			}
		}
		throw new CerebroidApiError(
			problem.title ?? response.statusText,
			problem.detail ?? `Request failed with status ${response.status}`,
			response.status
		);
	}

	if (response.status === 204) {
		return undefined as T;
	}

	const text = await response.text();
	if (!text) {
		return undefined as T;
	}

	return JSON.parse(text) as T;
}

export function fetchHealth() {
	return cerebroidFetch<HealthResponse>('/health');
}

export function fetchStats() {
	return cerebroidFetch<DashboardStatsDto>('/stats');
}

export function fetchGroups() {
	return cerebroidFetch<AllowedGroupDto[]>('/groups');
}

export function postRefreshCaches() {
	return cerebroidFetch<void>('/groups/refresh', { method: 'POST' });
}

export function fetchGroupMembers(groupId: string) {
	return cerebroidFetch<GroupMemberDto[]>(`/groups/${groupId}/members`);
}

export function postGroupMember(groupId: string, body: AddGroupMemberRequest) {
	return cerebroidFetch<void>(`/groups/${groupId}/members`, {
		method: 'POST',
		body: JSON.stringify(body)
	});
}

export function deleteGroupMember(groupId: string, userId: string) {
	return cerebroidFetch<void>(`/groups/${groupId}/members/${userId}`, { method: 'DELETE' });
}

export function fetchUsers() {
	return cerebroidFetch<EligibleUserDto[]>('/users');
}

export function fetchUserSearch(query: string, limit = 15) {
	const params = new URLSearchParams({ q: query, limit: String(limit) });
	return cerebroidFetch<EligibleUserDto[]>(`/users/search?${params}`);
}

export function fetchUser(userId: string) {
	return cerebroidFetch<EligibleUserDto>(`/users/${userId}`);
}

export function fetchSchedules(filters?: ScheduleFilters) {
	const params = new URLSearchParams();
	if (filters?.status) params.set('status', filters.status);
	if (filters?.groupId) params.set('groupId', filters.groupId);
	if (filters?.userId) params.set('userId', filters.userId);
	const qs = params.toString();
	return cerebroidFetch<ScheduledMembershipDto[]>(`/schedules${qs ? `?${qs}` : ''}`);
}

export function postScheduleMembership(groupId: string, body: ScheduleGroupMemberRequest) {
	return cerebroidFetch<ScheduledMembershipDto>(`/groups/${groupId}/members/schedule`, {
		method: 'POST',
		body: JSON.stringify(body)
	});
}

export function deleteSchedule(id: string) {
	return cerebroidFetch<ScheduledMembershipDto>(`/schedules/${id}`, { method: 'DELETE' });
}

export function deleteScheduleRecord(id: string) {
	return cerebroidFetch<void>(`/schedules/${id}/record`, { method: 'DELETE' });
}

export function postScheduleEndSoon(id: string) {
	return cerebroidFetch<ScheduledMembershipDto>(`/schedules/${id}/end-soon`, { method: 'POST' });
}

export function postScheduleBulk(
	groupId: string,
	body: ScheduleBulkGroupMembersRequest
) {
	return cerebroidFetch<ScheduledMembershipBatchDetailDto>(
		`/groups/${groupId}/members/schedule/bulk`,
		{
			method: 'POST',
			body: JSON.stringify(body)
		}
	);
}

export function fetchScheduleBatches(filters?: {
	status?: string;
	groupId?: string;
}) {
	const params = new URLSearchParams();
	if (filters?.status) params.set('status', filters.status);
	if (filters?.groupId) params.set('groupId', filters.groupId);
	const qs = params.toString();
	return cerebroidFetch<ScheduledMembershipBatchSummaryDto[]>(
		`/schedules/batches${qs ? `?${qs}` : ''}`
	);
}

export function fetchScheduleBatch(id: string) {
	return cerebroidFetch<ScheduledMembershipBatchDetailDto>(`/schedules/batches/${id}`);
}

export function deleteScheduleBatch(id: string) {
	return cerebroidFetch<ScheduledMembershipBatchDetailDto>(`/schedules/batches/${id}`, {
		method: 'DELETE'
	});
}

export function deleteScheduleBatchRecord(id: string) {
	// Same handler resolves batch or single records by id.
	return deleteScheduleRecord(id);
}

export function postScheduleBatchEndSoon(id: string) {
	return cerebroidFetch<ScheduledMembershipBatchDetailDto>(`/schedules/batches/${id}/end-soon`, {
		method: 'POST'
	});
}

export function postScheduleBatchMembersEndSoon(batchId: string, userIds: string[]) {
	return cerebroidFetch<ScheduledMembershipBatchDetailDto>(
		`/schedules/batches/${batchId}/members/end-soon`,
		{
			method: 'POST',
			body: JSON.stringify({ userIds })
		}
	);
}

export function deleteScheduleBatchMember(batchId: string, userId: string) {
	return cerebroidFetch<ScheduledMembershipBatchMemberDto>(
		`/schedules/batches/${batchId}/members/${userId}`,
		{ method: 'DELETE' }
	);
}
