export type AllowedGroupDto = {
	groupId: string;
	displayName: string | null;
	appRoleId: string | null;
};

export type UserGroupMembershipDto = {
	groupId: string;
	groupDisplayName: string | null;
};

export type EligibleUserDto = {
	userId: string;
	displayName: string | null;
	userPrincipalName: string | null;
	groups: UserGroupMembershipDto[];
};

export type GroupMemberDto = {
	id: string;
	displayName: string | null;
	userPrincipalName: string | null;
};

export type ScheduledMembershipStatus =
	| 'Pending'
	| 'Active'
	| 'Completed'
	| 'Cancelled'
	| 'Failed';

export const scheduleStatuses = [
	'Pending',
	'Active',
	'Completed',
	'Cancelled',
	'Failed'
] as const satisfies readonly ScheduledMembershipStatus[];

export type ScheduledMembershipDto = {
	id: string;
	groupId: string;
	userId: string;
	userDisplayName: string | null;
	userPrincipalName: string | null;
	startsAt: string;
	endsAt: string;
	status: ScheduledMembershipStatus;
	createdAt: string;
	addedAt: string | null;
	removedAt: string | null;
	lastError: string | null;
};

export type AddGroupMemberRequest = {
	userId?: string;
	userPrincipalName?: string;
};

export type ScheduleGroupMemberRequest = {
	groupId: string;
	userId?: string;
	userPrincipalName?: string;
	startsAt: string;
	endAt?: string;
	endsAt?: string;
	durationMinutes?: number;
	duration?: number;
};

export type ScheduleTimeWindowFields = Pick<
	ScheduleGroupMemberRequest,
	'startsAt' | 'endAt' | 'endsAt' | 'durationMinutes' | 'duration'
>;

export type HealthResponse = {
	status: string;
};

export type DashboardStatsDto = {
	allowedGroupsCount: number;
	eligibleUsersCount: number;
	singleSchedulesCount: number;
	scheduleBatchesCount: number;
	totalSchedulesCount: number;
	pendingSchedulesCount: number;
	activeSchedulesCount: number;
	failedSchedulesCount: number;
	inFlightSchedulesCount: number;
};

export type ScheduleFilters = {
	status?: ScheduledMembershipStatus;
	groupId?: string;
	userId?: string;
};

export type ScheduledMembershipBatchMemberDto = {
	id: string;
	userId: string;
	userDisplayName: string | null;
	userPrincipalName: string | null;
	status: ScheduledMembershipStatus;
	endsAt: string | null;
	addedAt: string | null;
	removedAt: string | null;
	lastError: string | null;
};

export type ScheduledMembershipBatchSummaryDto = {
	id: string;
	groupId: string;
	sourceGroupId: string | null;
	startsAt: string;
	endsAt: string;
	status: ScheduledMembershipStatus;
	createdAt: string;
	startedAt: string | null;
	completedAt: string | null;
	totalMembers: number;
	pendingCount: number;
	activeCount: number;
	completedCount: number;
	cancelledCount: number;
	failedCount: number;
	lastError: string | null;
};

export type ScheduledMembershipBatchDetailDto = ScheduledMembershipBatchSummaryDto & {
	members: ScheduledMembershipBatchMemberDto[];
};

export type ScheduleBulkGroupMembersRequest = ScheduleGroupMemberRequest & {
	userIds: string[];
	sourceGroupId?: string;
};
