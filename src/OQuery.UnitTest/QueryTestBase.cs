namespace OQuery.UnitTest;

// Query tests share the engine and seed opened once per fixture, so they inherit TestBase unchanged.
public abstract class QueryTestBase(DbTarget target) : TestBase(target);
