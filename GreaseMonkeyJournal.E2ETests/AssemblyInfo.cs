// The E2E tests share one machine-wide browser install and start a full app host
// per test class; run them one class at a time to keep timings predictable.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
