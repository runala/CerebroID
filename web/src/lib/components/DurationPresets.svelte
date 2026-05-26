<script lang="ts">
	const presets = [
		{ label: '1h', minutes: 60 },
		{ label: '4h', minutes: 240 },
		{ label: '8h', minutes: 480 },
		{ label: '1 day', minutes: 1440 }
	] as const;

	let {
		durationMinutes = $bindable(60),
		disabled = false
	}: {
		durationMinutes?: number;
		disabled?: boolean;
	} = $props();
</script>

<div class="flex flex-wrap items-center gap-1">
	<span class="text-xs opacity-60">Presets:</span>
	{#each presets as preset (preset.minutes)}
		<button
			type="button"
			class="btn btn-xs btn-outline"
			class:btn-active={durationMinutes === preset.minutes}
			{disabled}
			onclick={() => (durationMinutes = preset.minutes)}
		>
			{preset.label}
		</button>
	{/each}
</div>
