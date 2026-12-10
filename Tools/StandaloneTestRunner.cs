using System;
using System.Reflection;
using Leidian.Tests.EditMode;

public static class StandaloneTestRunner
{
    public static int Main()
    {
        CoreVerificationSuite suite = new CoreVerificationSuite();
        MethodInfo[] methods = typeof(CoreVerificationSuite).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Array.Sort(methods, (a, b) => string.CompareOrdinal(a.Name, b.Name));

        int passed = 0;
        int failed = 0;
        for (int i = 0; i < methods.Length; i++)
        {
            MethodInfo m = methods[i];
            if (!m.Name.StartsWith("T")) continue;
            try
            {
                m.Invoke(suite, null);
                Console.WriteLine("[PASS] " + m.Name);
                passed++;
            }
            catch (Exception ex)
            {
                Exception inner = ex.InnerException ?? ex;
                Console.WriteLine("[FAIL] " + m.Name + " -> " + inner.Message);
                failed++;
            }
        }
        Console.WriteLine(string.Format("\nC# Core Tests Summary: {0} passed, {1} failed.", passed, failed));
        return failed == 0 ? 0 : 1;
    }
}
