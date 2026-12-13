using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Demo.APIModel;
using Demo.Business.Service;
using Demo.Common;
using Demo.Model;
using Demo.Business.InfraStructure;
using Demo.Test.Infrastructure;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;

namespace Demo.Test.Controllers
{
    [TestClass]
    public class AuthorizationTests
    {
        public static IEnumerable<object[]> ProtectedRoutes => new[]
        {
            new object[] { "GET", "/api/Employee", null },
            new object[] { "GET", "/api/Employee/1", null },
            new object[] { "POST", "/api/Employee", "{\"Skills\":[]}" },
            new object[] { "PUT", "/api/Employee", "{\"Skills\":[]}" },
            new object[] { "DELETE", "/api/Employee/1", null },
            new object[] { "GET", "/api/User/UserRegistrations", null },
            new object[] { "POST", "/api/User/ActivateUser", "1" },
            new object[] { "POST", "/api/User/DeActivateUser", "1" },
        };

        public static IEnumerable<object[]> AnonymousRoutes => new[]
        {
            new object[] { "/api/User/Authenticate" },
            new object[] { "/api/User/SetPassword" },
            new object[] { "/api/User/Register" },
        };

        [TestMethod]
        [DynamicData(nameof(ProtectedRoutes))]
        public async Task ProtectedRoute_WithoutToken_Returns401(string method, string url, string json)
        {
            using var host = new TestHost();

            var response = await host.Client.SendAsync(host.Request(new HttpMethod(method), url, null, json));

            Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [TestMethod]
        [DynamicData(nameof(ProtectedRoutes))]
        public async Task ProtectedRoute_WithValidToken_IsNotRejected(string method, string url, string json)
        {
            using var host = new TestHost();

            var response = await host.Client.SendAsync(host.Request(new HttpMethod(method), url, TestHost.CreateToken(), json));

            Assert.IsTrue(response.IsSuccessStatusCode, "Status was " + response.StatusCode);
        }

        [TestMethod]
        [DynamicData(nameof(AnonymousRoutes))]
        public async Task AnonymousRoute_WithoutToken_IsReachable(string url)
        {
            using var host = new TestHost();

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Post, url, null,
                "{\"Username\":\"u\",\"Password\":\"p\"}"));

            Assert.IsTrue(response.IsSuccessStatusCode, "Status was " + response.StatusCode);
        }

        [TestMethod]
        public async Task Request_TokenSignedWithOtherKey_Returns401()
        {
            using var host = new TestHost();
            var token = TestHost.CreateToken(key: "another-signing-key-0123456789-abcdefghij");

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/Employee", token));

            Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
            host.EmployeeService.DidNotReceive().GetAllEmployees();
        }

        [TestMethod]
        public async Task Request_TokenWithWrongIssuer_Returns401()
        {
            using var host = new TestHost();
            var token = TestHost.CreateToken(issuer: "https://other-issuer.test.invalid");

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/Employee", token));

            Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [TestMethod]
        public async Task Request_TokenWithWrongAudience_Returns401()
        {
            using var host = new TestHost();
            var token = TestHost.CreateToken(audience: "https://other-audience.test.invalid");

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/Employee", token));

            Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [TestMethod]
        // Real Kestrel on loopback: Startup writes TOKEN_EXPIRED inside OnStarting, and TestServer recurses forever on that.
        public async Task Request_ExpiredToken_Returns401WithTokenExpiredBody()
        {
            using var host = new TestHost(useKestrel: true);
            var token = TestHost.CreateToken(notBefore: DateTime.UtcNow.AddMinutes(-60), expires: DateTime.UtcNow.AddMinutes(-30));

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/Employee", token));

            Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.AreEqual("TOKEN_EXPIRED", await response.Content.ReadAsStringAsync());
        }

        [TestMethod]
        public async Task Request_BadSignatureToken_DoesNotReturnTokenExpiredBody()
        {
            using var host = new TestHost();
            var token = TestHost.CreateToken(key: "another-signing-key-0123456789-abcdefghij");

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/Employee", token));

            Assert.AreNotEqual("TOKEN_EXPIRED", await response.Content.ReadAsStringAsync());
        }

        [TestMethod]
        public async Task Request_TokenFromGenerateToken_IsAcceptedAndSetsUserState()
        {
            using var host = new TestHost();
            var users = Substitute.For<IRepository<User>>();
            var user = new User { Id = 42, UserName = "alice", IsSuperAdmin = true };
            users.SelectOne(Arg.Any<System.Linq.Expressions.Expression<Func<User, bool>>>()).Returns(user);
            var options = Options.Create(new AppSettingsModel
            {
                TokenOptions = new TokenInfoAPIModel
                {
                    Issuer = TestHost.Issuer,
                    Audience = TestHost.Audience,
                    AccessTokenExpiration = 30,
                    SecretKey = TestHost.SigningKey
                }
            });
            var service = new AuthenticationService(Substitute.For<IConfiguration>(), users,
                Substitute.For<IRepository<UserPassword>>(), options, Substitute.For<IUnitOfWork>());
            var token = service.GenerateToken("alice");
            UserStateManagement.UserId = 0;
            UserStateManagement.IsSuperAdmin = false;

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/Employee", token));

            Assert.IsTrue(response.IsSuccessStatusCode, "Status was " + response.StatusCode);
            Assert.AreEqual(42L, UserStateManagement.UserId);
            Assert.IsTrue(UserStateManagement.IsSuperAdmin);
        }

        [TestMethod]
        public async Task Request_ValidTokenForNonAdmin_SetsUserId()
        {
            using var host = new TestHost();
            UserStateManagement.UserId = 0;

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/Employee",
                TestHost.CreateToken(userId: "7", isSuperAdmin: false)));

            Assert.IsTrue(response.IsSuccessStatusCode, "Status was " + response.StatusCode);
            Assert.AreEqual(7L, UserStateManagement.UserId);
        }

        [TestMethod]
        public async Task Preflight_FromAllowedOriginWithoutToken_IsAnsweredWithCorsHeaders()
        {
            using var host = new TestHost();
            var request = new HttpRequestMessage(HttpMethod.Options, "/api/Employee");
            request.Headers.Add("Origin", "http://allowed.test.invalid");
            request.Headers.Add("Access-Control-Request-Method", "POST");
            request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

            var response = await host.Client.SendAsync(request);

            Assert.IsTrue(response.IsSuccessStatusCode, "Status was " + response.StatusCode);
            Assert.AreEqual("http://allowed.test.invalid", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
            Assert.IsTrue(response.Headers.GetValues("Access-Control-Allow-Methods").Any());
            StringAssert.Contains(string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")).ToLowerInvariant(), "authorization");
        }

        [TestMethod]
        public async Task Preflight_FromUnlistedOrigin_GetsNoAllowOriginHeader()
        {
            using var host = new TestHost();
            var request = new HttpRequestMessage(HttpMethod.Options, "/api/Employee");
            request.Headers.Add("Origin", "http://evil.test.invalid");
            request.Headers.Add("Access-Control-Request-Method", "POST");

            var response = await host.Client.SendAsync(request);

            Assert.IsFalse(response.Headers.Contains("Access-Control-Allow-Origin"));
        }
    }
}
