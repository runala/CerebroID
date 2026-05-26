import { utcIsoToLocalDatetimeInput } from '$lib/utils/datetime';

/** Minutes between two API instants (minimum 1). */
export function durationMinutesFromWindow(startsAt: string, endsAt: string): number {
	const start = new Date(startsAt).getTime();
	const end = new Date(endsAt).getTime();
	if (Number.isNaN(start) || Number.isNaN(end) || end <= start) return 60;
	return Math.max(1, Math.round((end - start) / 60_000));
}

export type ScheduleAgainPrefill = {
	groupId: string;
	upn?: string;
	sourceGroupId?: string;
	memberIds?: string[];
	startsAtLocal: string;
	endMode: 'endAt' | 'duration';
	endAtLocal: string;
	durationMinutes: number;
};

export function prefillFromSingleSchedule(row: {
	groupId: string;
	userPrincipalName: string | null;
	startsAt: string;
	endsAt: string;
}): ScheduleAgainPrefill {
	return {
		groupId: row.groupId,
		upn: row.userPrincipalName ?? undefined,
		startsAtLocal: utcIsoToLocalDatetimeInput(row.startsAt),
		endMode: 'duration',
		endAtLocal: '',
		durationMinutes: durationMinutesFromWindow(row.startsAt, row.endsAt)
	};
}

export function prefillFromBatchSchedule(row: {
	groupId: string;
	sourceGroupId: string | null;
	startsAt: string;
	endsAt: string;
}): ScheduleAgainPrefill {
	return {
		groupId: row.groupId,
		sourceGroupId: row.sourceGroupId ?? undefined,
		startsAtLocal: utcIsoToLocalDatetimeInput(row.startsAt),
		endMode: 'duration',
		endAtLocal: '',
		durationMinutes: durationMinutesFromWindow(row.startsAt, row.endsAt)
	};
}
