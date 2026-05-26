<script lang="ts">
	let {
		startsAtLocal = $bindable(''),
		disabled = false,
		onNow
	}: {
		startsAtLocal?: string;
		disabled?: boolean;
		onNow: () => void;
	} = $props();
</script>

<label class="form-control w-full">
	<div class="label min-h-8 flex-nowrap gap-2 py-0">
		<span class="label-text">Starts at (local)</span>
		<button
			type="button"
			class="btn btn-outline btn-xs shrink-0"
			{disabled}
			onclick={onNow}
		>
			Now
		</button>
	</div>
	<input
		type="datetime-local"
		class="input input-bordered input-sm w-full"
		bind:value={startsAtLocal}
		{disabled}
	/>
</label>
