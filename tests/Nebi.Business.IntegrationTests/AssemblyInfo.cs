using Xunit;

// Scenarios run one at a time.
//
// Each one starts a whole application with its own in-memory store, so they are isolated by
// construction and would be safe to run together. They are kept sequential deliberately: the
// brief states a scenario must be independently executable and repeatable first, and parallel
// hosts would make a failure harder to read — several applications logging at once, and timing
// that varies between runs. Turning this on later is one attribute, once the suite has earned it.
[assembly: CollectionBehavior(DisableTestParallelization = true, MaxParallelThreads = 1)]
