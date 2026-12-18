namespace GreaseMonkeyJournal.E2ETests.Infrastructure;

/// <summary>
/// Marks a browser end-to-end test. These tests are skipped unless the
/// RUN_E2E_TESTS environment variable is set to 1.
/// </summary>
public sealed class E2EFactAttribute : FactAttribute
{
    public const string EnvironmentVariable = "RUN_E2E_TESTS";

    public static bool IsEnabled => Environment.GetEnvironmentVariable(EnvironmentVariable) == "1";

    public E2EFactAttribute()
    {
        if (!IsEnabled)
        {
            Skip = $"E2E test: set {EnvironmentVariable}=1 to run it (requires Playwright Chromium).";
        }
    }
}
