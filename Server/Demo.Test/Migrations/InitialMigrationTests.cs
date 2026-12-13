using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Demo.Test.Migrations
{
    /// <summary>Generates the migration SQL offline. No connection is ever opened.</summary>
    [TestClass]
    public class InitialMigrationTests
    {
        private static string GenerateScript()
        {
            using var context = new global::Migrations.DemoDbContextFactory().CreateDbContext(new string[0]);
            return context.GetService<IMigrator>().GenerateScript();
        }

        [TestMethod]
        public void GenerateScript_InitialMigration_CreatesAllFiveTables()
        {
            var script = GenerateScript();

            foreach (var table in new[] { "Employee", "Skill", "Users", "UserPassword", "UserRegistration" })
                StringAssert.Contains(script, "CREATE TABLE `" + table + "`");
        }

        [TestMethod]
        public void GenerateScript_InitialMigration_GivesEveryTableAnAutoIncrementId()
        {
            var script = GenerateScript();

            foreach (var table in new[] { "Employee", "Skill", "Users", "UserPassword", "UserRegistration" })
            {
                var create = Regex.Match(script, "CREATE TABLE `" + table + @"` \((.*?)\r?\n\s*CONSTRAINT", RegexOptions.Singleline);
                Assert.IsTrue(create.Success, "No CREATE TABLE found for " + table);
                var idLine = create.Groups[1].Value.Split('\n').First(l => l.Contains("`Id`"));
                StringAssert.Contains(idLine, "AUTO_INCREMENT", "Id column of " + table + " is not auto-increment");
            }
        }

        [TestMethod]
        public void GenerateScript_InitialMigration_HasFiveAutoIncrementIdColumns()
        {
            var script = GenerateScript();

            var count = Regex.Matches(script, @"`Id` bigint NOT NULL AUTO_INCREMENT").Count;

            Assert.AreEqual(5, count);
        }
    }
}
