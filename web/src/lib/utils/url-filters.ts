import { goto } from '$app/navigation';

export type ScheduleUrlFilters = {
	status?: string;
	groupId?: string;
	userId?: string;
	hideFinished?: boolean;
};

export function readScheduleFiltersFromUrl(searchParams: URLSearchParams): ScheduleUrlFilters {
	const hideFinished = searchParams.get('hideFinished');
	return {
		status: searchParams.get('status') ?? undefined,
		groupId: searchParams.get('groupId') ?? undefined,
		userId: searchParams.get('userId') ?? undefined,
		hideFinished: hideFinished === null ? true : hideFinished !== '0' && hideFinished !== 'false'
	};
}

export function writeScheduleFiltersToUrl(filters: ScheduleUrlFilters): void {
	const params = new URLSearchParams();
	if (filters.status) params.set('status', filters.status);
	if (filters.groupId) params.set('groupId', filters.groupId);
	if (filters.userId) params.set('userId', filters.userId);
	if (filters.hideFinished === false) params.set('hideFinished', '0');
	const qs = params.toString();
	goto(`/schedules${qs ? `?${qs}` : ''}`, { replaceState: true, keepFocus: true, noScroll: true });
}
