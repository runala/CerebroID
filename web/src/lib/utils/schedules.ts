import { formatDurationMs } from '$lib/utils/datetime';
import {
	scheduleStatuses,
	type AllowedGroupDto,
	type ScheduledMembershipDto,
	type ScheduledMembershipStatus
} from '$lib/types/cerebroid';

const statusByNumber: ScheduledMembershipStatus[] = [
	'Pending',
	'Active',
	'Completed',
	'Cancelled',
	'Failed'
];

/** API may send enum names (preferred) or numeric enum values. */
export function normalizeScheduleStatus(status: unknown): ScheduledMembershipStatus | null {
	if (typeof status === 'number' && status >= 0 && status < statusByNumber.length) {
		return statusByNumber[status];
	}
	if (typeof status === 'string') {
		const exact = scheduleStatuses.find((s) => s === status);
		if (exact) return exact;
		const ignoreCase = scheduleStatuses.find((s) => s.toLowerCase() === status.toLowerCase());
		if (ignoreCase) return ignoreCase;
	}
	return null;
}

export function scheduleStatusLabel(status: unknown): string {
	return normalizeScheduleStatus(status) ?? String(status ?? '—');
}

export function groupDisplayName(
	groups: AllowedGroupDto[],
	groupId: string
): string {
	return groups.find((g) => g.groupId === groupId)?.displayName ?? groupId;
}

export function scheduleBatchKey(row: Pick<ScheduledMembershipDto, 'groupId' | 'startsAt' | 'endsAt'>) {
	return `${row.groupId}|${row.startsAt}|${row.endsAt}`;
}

/** Count schedules sharing the same target group and time window (bulk runs). */
export function buildBatchCounts(schedules: ScheduledMembershipDto[]): Map<string, number> {
	const counts = new Map<string, number>();
	for (const row of schedules) {
		const key = scheduleBatchKey(row);
		counts.set(key, (counts.get(key) ?? 0) + 1);
	}
	return counts;
}

export type ScheduleRowKind = 'single' | 'bulk';

export function scheduleRowKind(
	batchCounts: Map<string, number>,
	row: ScheduledMembershipDto
): { kind: ScheduleRowKind; batchSize: number } {
	const batchSize = batchCounts.get(scheduleBatchKey(row)) ?? 1;
	return { kind: batchSize >= 2 ? 'bulk' : 'single', batchSize };
}

export type ScheduleTimeLeftTone = 'info' | 'success' | 'warning' | 'ghost' | 'error';

export type ScheduleTimeLeft = {
	text: string;
	tone: ScheduleTimeLeftTone;
};

/** Remaining or upcoming time label for a schedule row. */
export function scheduleTimeLeft(
	status: unknown,
	startsAt: string,
	endsAt: string,
	nowMs = Date.now()
): ScheduleTimeLeft {
	const normalized = normalizeScheduleStatus(status);
	const start = new Date(startsAt).getTime();
	const end = new Date(endsAt).getTime();

	if (normalized === 'Completed') {
		return { text: 'Ended', tone: 'ghost' };
	}
	if (normalized === 'Cancelled') {
		return { text: 'Cancelled', tone: 'ghost' };
	}
	if (normalized === 'Failed') {
		return { text: '—', tone: 'error' };
	}

	if (normalized === 'Pending') {
		if (!Number.isNaN(start) && nowMs < start) {
			return {
				text: `Starts in ${formatDurationMs(start - nowMs)}`,
				tone: 'info'
			};
		}
		return { text: 'Awaiting start', tone: 'warning' };
	}

	if (normalized === 'Active') {
		if (!Number.isNaN(end) && nowMs < end) {
			return { text: `${formatDurationMs(end - nowMs)} left`, tone: 'success' };
		}
		return { text: 'Ending soon', tone: 'warning' };
	}

	return { text: '—', tone: 'ghost' };
}

export function timeLeftBadgeClass(tone: ScheduleTimeLeftTone): string {
	switch (tone) {
		case 'info':
			return 'badge-info';
		case 'success':
			return 'badge-success';
		case 'warning':
			return 'badge-warning';
		case 'error':
			return 'badge-error';
		default:
			return 'badge-ghost';
	}
}
