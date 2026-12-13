using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.TestHost;

namespace Demo.Test.Infrastructure
{
    internal static class WebHostBuilderExtensions
    {
        /// <summary>In-memory TestServer by default, or real Kestrel on a loopback port chosen by the OS.</summary>
        public static IWebHostBuilder UseTestServerOrKestrel(this IWebHostBuilder builder, bool useKestrel)
        {
            if (!useKestrel)
                return builder.UseTestServer();
            return builder.UseKestrel(o => o.Listen(IPAddress.Loopback, 0));
        }
    }
}
