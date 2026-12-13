using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net.Http;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using Demo.API;
using Demo.Business.Service;
using Demo.Common.Logger;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace Demo.Test.Infrastructure
{
    /// <summary>A TestServer built from Startup with faked services. Never touches a database.</summary>
    public sealed class TestHost : IDisposable
    {
        public const string Issuer = "https://issuer.test.invalid";
        public const string Audience = "https://audience.test.invalid";
        public const string SigningKey = "unit-test-signing-key-0123456789-abcdefghij";

        public IHost Host { get; }
        public HttpClient Client { get; }
        public IEmployeeService EmployeeService { get; } = Substitute.For<IEmployeeService>();
        public IUserService UserService { get; } = Substitute.For<IUserService>();
        public IAuthenticationService AuthenticationService { get; } = Substitute.For<IAuthenticationService>();
        public ILoggerManager Logger { get; } = Substitute.For<ILoggerManager>();

        public TestHost(string environment = "Development", string signingKey = SigningKey, bool useKestrel = false)
        {
            var settings = new Dictionary<string, string>
            {
                ["AppSettings:TokenOptions:Issuer"] = Issuer,
                ["AppSettings:TokenOptions:Audience"] = Audience,
                ["AppSettings:TokenOptions:AccessTokenExpiration"] = "30",
                ["AppSettings:TokenOptions:SecretKey"] = signingKey,
            };
            Host = new HostBuilder()
                .UseEnvironment(environment)
                .ConfigureAppConfiguration(c => c.AddInMemoryCollection(settings))
                .ConfigureWebHost(web => web
                    .UseTestServerOrKestrel(useKestrel)
                    .UseStartup<Startup>()
                    .ConfigureTestServices(services =>
                    {
                        services.AddSingleton(EmployeeService);
                        services.AddSingleton(UserService);
                        services.AddSingleton(AuthenticationService);
                        services.AddSingleton(Logger);
                    }))
                .Build();
            Host.Start();
            Client = useKestrel ? CreateKestrelClient() : Host.GetTestClient();
        }

        private HttpClient CreateKestrelClient()
        {
            var address = Host.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>()
                .Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>().Addresses.First();
            return new HttpClient { BaseAddress = new Uri(address) };
        }

        public static string CreateToken(string issuer = Issuer, string audience = Audience,
            string key = SigningKey, DateTime? expires = null, DateTime? notBefore = null,
            string userId = "7", bool? isSuperAdmin = false)
        {
            var claims = new List<Claim> { new Claim(ClaimTypes.Name, userId) };
            if (isSuperAdmin.HasValue)
                claims.Add(new Claim("IsSuperAdmin", isSuperAdmin.Value.ToString()));
            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = issuer,
                Audience = audience,
                Subject = new ClaimsIdentity(claims),
                NotBefore = notBefore,
                Expires = expires ?? DateTime.UtcNow.AddMinutes(10),
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.ASCII.GetBytes(key)), SecurityAlgorithms.HmacSha256Signature)
            };
            var handler = new JwtSecurityTokenHandler();
            return handler.WriteToken(handler.CreateToken(descriptor));
        }

        public HttpRequestMessage Request(HttpMethod method, string url, string token = null, string json = null)
        {
            var request = new HttpRequestMessage(method, url);
            if (token != null)
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            if (json != null)
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            return request;
        }

        public void Dispose()
        {
            Client.Dispose();
            Host.Dispose();
        }
    }
}
