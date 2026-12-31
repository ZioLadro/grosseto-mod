using System.Reflection;

// Every public static void method of a *Tests class is a test. With a word after the command, only those with it in the name.
var tests = Assembly.GetExecutingAssembly().GetTypes()
    .Where(t => t.Name.EndsWith("Tests"))
    .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
    .Where(m => args.Length == 0 || args.Any(a => $"{m.DeclaringType!.Name}.{m.Name}".Contains(a, StringComparison.OrdinalIgnoreCase)))
    .ToList();
var failed = 0;
// Half of the processors: the computer stays usable meanwhile.
Parallel.ForEach(tests, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, test =>
{
    var clock = System.Diagnostics.Stopwatch.StartNew();
    var name = $"{test.DeclaringType!.Name}.{test.Name}";
    try
    {
        test.Invoke(null, null);
        Console.WriteLine($"PASS {name}{(clock.ElapsedMilliseconds > 3000 ? $" ({clock.ElapsedMilliseconds / 1000.0:0.0} s)" : "")}");
    }
    catch (TargetInvocationException e)
    {
        Interlocked.Increment(ref failed);
        Console.WriteLine($"FAIL {name}: {e.InnerException}");
    }
});
Console.WriteLine($"{tests.Count - failed}/{tests.Count} passed");
return failed == 0 && tests.Count > 0 ? 0 : 1;

internal static class Check
{
    public static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"expected {expected}, got {actual}");
    }

    public static void True(bool condition, string what)
    {
        if (!condition) throw new Exception(what);
    }
}
