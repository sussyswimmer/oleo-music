using System.Runtime.CompilerServices;

namespace Cadence.Checks;

/// <summary>A minimal assertion helper: records failures and keeps going.</summary>
public static class Check
{
    public static int Passed { get; private set; }

    public static List<string> Failures { get; } = [];

    public static void That(bool condition, string description, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (condition)
        {
            Passed++;
        }
        else
        {
            Failures.Add($"{Path.GetFileName(file)}:{line}: {description}");
        }
    }

    public static void Near(double actual, double expected, double tolerance, string description,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        That(Math.Abs(actual - expected) <= tolerance, $"{description} (expected {expected}, got {actual})", file, line);
}
