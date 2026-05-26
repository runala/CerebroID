<script lang="ts">
	import type { PageData } from './$types';

	let { data }: { data: PageData } = $props();
</script>

<div class="flex min-h-[60vh] items-center justify-center">
	<div class="card w-full max-w-md bg-base-100 shadow-xl">
		<div class="card-body items-center text-center">
			<h1 class="card-title text-2xl">Cerebroid</h1>
			<p class="text-sm opacity-70">Sign in with your Microsoft work or school account to use the test UI.</p>

			{#if !data.entraConfigured}
				<div class="alert alert-warning mt-4 w-full text-left text-sm">
					<span>
						Entra sign-in is not configured. Set
						<code class="text-xs">ENTRA_TENANT_ID</code>,
						<code class="text-xs">ENTRA_CLIENT_ID</code>,
						<code class="text-xs">ENTRA_CLIENT_SECRET</code>, and
						<code class="text-xs">ENTRA_REDIRECT_URI</code> in <code class="text-xs">web/.env</code>.
					</span>
				</div>
			{:else}
				<a href="/auth/login/entra" data-sveltekit-reload class="btn btn-primary mt-4 w-full">
					Sign in with Microsoft
				</a>
				<p class="mt-3 text-xs opacity-60">You will be prompted to sign in on each visit.</p>
			{/if}
		</div>
	</div>
</div>
