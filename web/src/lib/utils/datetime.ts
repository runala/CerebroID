/** Convert a `datetime-local` value to a UTC ISO-8601 string for the API. */
export function localDatetimeToUtcIso(value: string): string {
	if (!value) return '';
	return new Date(value).toISOString();
}

/** Current local time formatted for `datetime-local` inputs. */
export function nowLocalDatetimeInput(): string {
	return utcIsoToLocalDatetimeInput(new Date().toISOString());
}

/** Format an API ISO timestamp for `datetime-local` inputs (local timezone). */
export function utcIsoToLocalDatetimeInput(iso: string): string {
	if (!iso) return '';
	const d = new Date(iso);
	const pad = (n: number) => String(n).padStart(2, '0');
	return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

/** Human-readable local date/time for schedule tables. */
export function formatScheduleInstant(iso: string): string {
	if (!iso) return '—';
	const d = new Date(iso);
	if (Number.isNaN(d.getTime())) return iso;
	return d.toLocaleString(undefined, {
		weekday: 'short',
		month: 'short',
		day: 'numeric',
		hour: '2-digit',
		minute: '2-digit'
	});
}

/** Compact duration between two instants or from milliseconds. */
export function formatDurationMs(ms: number): string {
	if (ms <= 0) return '0 min';
	const totalMinutes = Math.round(ms / 60_000);
	if (totalMinutes < 60) return `${totalMinutes} min`;
	const hours = Math.floor(totalMinutes / 60);
	const minutes = totalMinutes % 60;
	if (hours < 48) {
		return minutes > 0 ? `${hours} h ${minutes} min` : `${hours} h`;
	}
	const days = Math.floor(hours / 24);
	const remHours = hours % 24;
	return remHours > 0 ? `${days} d ${remHours} h` : `${days} d`;
}

export function formatScheduleSpan(startsAt: string, endsAt: string): string {
	const start = new Date(startsAt).getTime();
	const end = new Date(endsAt).getTime();
	if (Number.isNaN(start) || Number.isNaN(end)) return '';
	return formatDurationMs(end - start);
}
