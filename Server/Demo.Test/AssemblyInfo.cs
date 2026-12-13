using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: DoNotParallelize]

namespace Demo.Test
{
    [TestClass]
    public static class AssemblySetup
    {
        // ApplicationManagement reads appsettings.json from the current directory in a static
        // initializer, so point it at the fake settings before anything touches it.
        [AssemblyInitialize]
        public static void Initialize(TestContext context)
        {
            Directory.SetCurrentDirectory(Path.Combine(AppContext.BaseDirectory, "TestConfig"));
        }
    }
}
