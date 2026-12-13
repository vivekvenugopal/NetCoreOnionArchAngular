using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Demo.DAL;
using Demo.Common;
using Microsoft.Extensions.Configuration;
using System.IO;

namespace Migrations
{
    class Program
    {
        static void Main(string[] args)
        {
            
        }
    }
    public class DemoDbContextFactory : IDesignTimeDbContextFactory<DemoDbContext>
    {
        public DemoDbContext CreateDbContext(string[] args)
        {
              IConfigurationRoot configuration = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json")
                .Build();
            string ConnectionString = configuration.GetConnectionString("DemoDbContext");
            var optionsBuilder = new DbContextOptionsBuilder<DemoDbContext>();
            // The seed data in DemoDbContext uses DateTime.UtcNow, so the model differs on every build and
            // EF Core 9+ would always report pending model changes and refuse to apply migrations.
            // Changing the seed data would need a new migration, so the warning is ignored here, at design time only.
            optionsBuilder.ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning));
            optionsBuilder.
            UseNpgsql(ConnectionString
            , b => b.MigrationsAssembly("Migrations"));

            return new DemoDbContext(optionsBuilder.Options);
        }
    }
}
