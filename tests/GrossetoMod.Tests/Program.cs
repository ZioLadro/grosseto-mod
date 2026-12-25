using System.Reflection;

// Every public static void method of a *Tests class is a test.
var tests = Assembly.GetExecutingAssembly().GetTypes()
    .Where(t => t.Name.EndsWith("Tests"))
    .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
    .ToList();
var failed = 0;
foreach (var test in tests)
{
    var name = $"{test.DeclaringType!.Name}.{test.Name}";
    try
    {
        test.Invoke(null, null);
        Console.WriteLine($"PASS {name}");
    }
    catch (TargetInvocationException e)
    {
        failed++;
        Console.WriteLine($"FAIL {name}: {e.InnerException}");
    }
}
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
