using ScoreCard.Integration.Tests.Infrastructure;

// Selector: every test here is full-only (docs/testing.md, Two speeds rule 4) — set once, cannot be forgotten.
[assembly: Trait("Category", "Integration")]
[assembly: AssemblyFixture(typeof(ApiFixture))]
// One shared database, reset per test: a single collection, so tests here never run in parallel.
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]
