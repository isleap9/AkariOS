namespace AkariOS.Foundation.Engine;

/// <summary>
/// Last line of defense for tests: every live adapter calls this before touching the machine.
/// Test assemblies set <c>AKARI_UNDER_TEST=1</c> in a module initializer, so a wiring mistake
/// fails loudly instead of changing the developer PC.
/// </summary>
public static class LiveSystemGuard
{
    public const string EnvironmentVariable = "AKARI_UNDER_TEST";

    public static bool IsUnderTest
    {
        get
        {
            var value = Environment.GetEnvironmentVariable(EnvironmentVariable);
            return value is not null
                   && (value.Equals("1", StringComparison.OrdinalIgnoreCase)
                       || value.Equals("true", StringComparison.OrdinalIgnoreCase)
                       || value.Equals("yes", StringComparison.OrdinalIgnoreCase));
        }
    }

    public static void ThrowIfUnderTest(string operation)
    {
        if (IsUnderTest)
        {
            throw new InvalidOperationException(
                $"Live system operation '{operation}' is blocked because {EnvironmentVariable} is set. Use fake adapters in tests.");
        }
    }
}
