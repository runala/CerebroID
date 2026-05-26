<script lang="ts">
	let { children } = $props();
</script>

<!-- Wider than the default max-w-6xl app container -->
<div class="relative left-1/2 w-screen max-w-[100vw] -translate-x-1/2 px-4 sm:px-6 lg:px-8">
	<div class="mx-auto w-full max-w-384">
		{@render children()}
	</div>
</div>
