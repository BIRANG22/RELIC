#if RELIC_STANDALONE_TEST_RUNNER
using System;
using System.Reflection;
using NUnit.Framework;

// Runs the selected managed regression fixtures without launching Unity.
public static class RelicStandaloneTestRunner
{
    public static int Main()
    {
        int passed = 0, failed = 0;
        foreach (Type type in Assembly.GetExecutingAssembly().GetTypes())
        {
            if (!type.Name.EndsWith("Tests", StringComparison.Ordinal)) continue;
            object fixture = Activator.CreateInstance(type);
            foreach (MethodInfo method in type.GetMethods())
            {
                var cases = method.GetCustomAttributes(typeof(TestCaseAttribute), true);
                if (cases.Length == 0 && !method.IsDefined(typeof(TestAttribute), true)) continue;
                if (cases.Length == 0) Run(fixture, method, Array.Empty<object>(), ref passed, ref failed);
                foreach (TestCaseAttribute test in cases) Run(fixture, method, test.Arguments, ref passed, ref failed);
            }
        }
        Console.WriteLine("Passed: " + passed + ", Failed: " + failed);
        return failed == 0 ? 0 : 1;
    }

    private static void Run(object fixture, MethodInfo method, object[] arguments, ref int passed, ref int failed)
    {
        try { method.Invoke(fixture, arguments); passed++; }
        catch (Exception error)
        {
            failed++;
            Console.WriteLine("FAIL " + method.DeclaringType.Name + "." + method.Name +
                "(" + string.Join(", ", arguments) + "): " + (error.InnerException ?? error));
        }
    }
}
#endif
