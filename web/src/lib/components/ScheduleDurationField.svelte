<script lang="ts">
	import DurationPresets from '$lib/components/DurationPresets.svelte';

	let {
		durationMinutes = $bindable(60),
		disabled = false,
		class: className = ''
	}: {
		durationMinutes?: number;
		disabled?: boolean;
		class?: string;
	} = $props();
</script>

<div class="form-control w-full {className}">
	<span class="label-text">Duration (minutes)</span>
	<input
		type="number"
		class="input input-bordered input-sm mt-1 w-28 max-w-full"
		min="1"
		bind:value={durationMinutes}
		{disabled}
	/>
	<div class="mt-2">
		<DurationPresets bind:durationMinutes {disabled} />
	</div>
</div>
