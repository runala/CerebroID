<script lang="ts">
	let {
		endMode = $bindable<'endAt' | 'duration'>('duration'),
		disabled = false
	}: {
		endMode?: 'endAt' | 'duration';
		disabled?: boolean;
	} = $props();
</script>

<label class="form-control w-full">
	<div class="label min-h-8 flex-nowrap py-0">
		<span class="label-text">End mode</span>
		<span class="btn btn-xs invisible shrink-0 pointer-events-none" aria-hidden="true">Now</span>
	</div>
	<select
		class="select select-bordered select-sm w-full"
		bind:value={endMode}
		{disabled}
	>
		<option value="endAt">End at</option>
		<option value="duration">Duration (minutes)</option>
	</select>
</label>
