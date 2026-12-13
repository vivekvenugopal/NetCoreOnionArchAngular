using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Demo.APIModel;
using Demo.Common.ErrorHandling;
using Demo.Test.Infrastructure;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using NSubstitute;

namespace Demo.Test.Controllers
{
    [TestClass]
    public class JsonContractTests
    {
        private static EmployeeAPIModel SampleEmployee() => new EmployeeAPIModel
        {
            Id = 3,
            EmployeeId = "E-3",
            FirstName = "Ada",
            LastName = "Lovelace",
            Email = "ada@test.invalid",
            DateOfJoining = new DateTime(2020, 1, 2, 0, 0, 0, DateTimeKind.Unspecified),
            Address = "1 Test Street",
            DOB = new DateTime(1990, 5, 6, 0, 0, 0, DateTimeKind.Unspecified),
            Skills = new List<SkillAPIModel>
            {
                new SkillAPIModel { Id = 9, Technology = "C#", StartDate = new DateTime(2021, 3, 4), EndDate = null }
            }
        };

        private static JObject ParseRaw(string s) => JObject.Load(new Newtonsoft.Json.JsonTextReader(new System.IO.StringReader(s)) { DateParseHandling = Newtonsoft.Json.DateParseHandling.None });

        private static async Task<string> Body(HttpResponseMessage r) => await r.Content.ReadAsStringAsync();

        [TestMethod]
        public async Task Get_EmployeeList_UsesExactPropertyNamesAndDoj()
        {
            using var host = new TestHost();
            host.EmployeeService.GetAllEmployees().Returns(new[] { SampleEmployee() });

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/Employee", TestHost.CreateToken()));

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            var employee = (JObject)JArray.Parse(await Body(response)).Single();
            CollectionAssert.AreEquivalent(
                new[] { "Id", "EmployeeId", "FirstName", "LastName", "Email", "DOJ", "Address", "DOB", "Skills" },
                employee.Properties().Select(p => p.Name).ToList());
            Assert.IsNull(employee["DateOfJoining"]);
            var skill = (JObject)((JArray)employee["Skills"]).Single();
            CollectionAssert.AreEquivalent(
                new[] { "Id", "Technology", "StartDate", "EndDate" },
                skill.Properties().Select(p => p.Name).ToList());
        }

        [TestMethod]
        public async Task Get_EmployeeById_WritesDatesWithoutTimeZoneAndNullEndDate()
        {
            using var host = new TestHost();
            host.EmployeeService.GetEmployee(3).Returns(SampleEmployee());

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/Employee/3", TestHost.CreateToken()));

            var json = ParseRaw(await Body(response));
            Assert.AreEqual("2020-01-02T00:00:00", json["DOJ"].Value<string>());
            Assert.AreEqual("1990-05-06T00:00:00", json["DOB"].Value<string>());
            Assert.AreEqual(3L, json["Id"].Value<long>());
            var skill = json["Skills"][0];
            Assert.AreEqual("2021-03-04T00:00:00", skill["StartDate"].Value<string>());
            Assert.AreEqual(JTokenType.Null, skill["EndDate"].Type);
        }

        [TestMethod]
        public async Task Post_EmployeeWithDoj_BindsDateOfJoiningAndEchoesDoj()
        {
            using var host = new TestHost();
            var json = "{\"Id\":0,\"EmployeeId\":\"E-1\",\"FirstName\":\"A\",\"LastName\":\"B\",\"Email\":\"a@test.invalid\"," +
                       "\"DOJ\":\"2020-01-02T00:00:00\",\"Address\":\"x\",\"DOB\":null," +
                       "\"Skills\":[{\"Id\":0,\"Technology\":\"C#\",\"StartDate\":\"2021-03-04T00:00:00\",\"EndDate\":null}]}";

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Post, "/api/Employee", TestHost.CreateToken(), json));

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            host.EmployeeService.Received(1).AddEmployee(Arg.Is<EmployeeAPIModel>(e =>
                e.DateOfJoining == new DateTime(2020, 1, 2) && e.EmployeeId == "E-1" && e.DOB == null &&
                e.Skills.Count == 1 && e.Skills[0].Technology == "C#" && e.Skills[0].StartDate == new DateTime(2021, 3, 4)));
            var echoed = ParseRaw(await Body(response));
            Assert.AreEqual("2020-01-02T00:00:00", echoed["DOJ"].Value<string>());
            Assert.IsNull(echoed["DateOfJoining"]);
        }

        [TestMethod]
        public async Task Put_EmployeeWithDoj_BindsDateOfJoining()
        {
            using var host = new TestHost();
            var json = "{\"Id\":3,\"EmployeeId\":\"E-3\",\"FirstName\":\"A\",\"LastName\":\"B\",\"DOJ\":\"2019-07-08T00:00:00\",\"Skills\":[]}";

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Put, "/api/Employee", TestHost.CreateToken(), json));

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            host.EmployeeService.Received(1).UpdateEmployee(Arg.Is<EmployeeAPIModel>(e =>
                e.Id == 3 && e.DateOfJoining == new DateTime(2019, 7, 8)));
        }

        [TestMethod]
        public async Task Post_EmployeeWithPropertyNameInsteadOfDoj_DoesNotBindDateOfJoining()
        {
            using var host = new TestHost();
            var json = "{\"EmployeeId\":\"E-1\",\"DateOfJoining\":\"2020-01-02T00:00:00\",\"Skills\":[]}";

            await host.Client.SendAsync(host.Request(HttpMethod.Post, "/api/Employee", TestHost.CreateToken(), json));

            host.EmployeeService.Received(1).AddEmployee(Arg.Is<EmployeeAPIModel>(e => e.DateOfJoining == default(DateTime)));
        }

        [TestMethod]
        public async Task Post_MalformedJson_Returns400()
        {
            using var host = new TestHost();

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Post, "/api/Employee", TestHost.CreateToken(), "{ not json"));

            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            host.EmployeeService.DidNotReceiveWithAnyArgs().AddEmployee(default);
        }

        [TestMethod]
        public async Task Get_EmployeeWithNonNumericId_Returns400()
        {
            using var host = new TestHost();

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/Employee/abc", TestHost.CreateToken()));

            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [TestMethod]
        public async Task Post_DuplicateEmployeeId_Returns400WithFieldKeyedErrors()
        {
            using var host = new TestHost();
            host.EmployeeService.When(s => s.AddEmployee(Arg.Any<EmployeeAPIModel>()))
                .Do(_ => throw new DemoAPIException("employeeId", "The employee Id already exists"));

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Post, "/api/Employee", TestHost.CreateToken(),
                "{\"EmployeeId\":\"E-1\",\"Skills\":[]}"));

            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            var json = JObject.Parse(await Body(response));
            Assert.AreEqual("The employee Id already exists", json["employeeId"][0].Value<string>());
        }

        [TestMethod]
        public async Task Put_ServiceThrowsSingleValidationError_Returns422WithMessageAndFieldName()
        {
            using var host = new TestHost();
            host.EmployeeService.When(s => s.UpdateEmployee(Arg.Any<EmployeeAPIModel>()))
                .Do(_ => throw new DemoAPIException("EmployeeId", "Bad value"));

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Put, "/api/Employee", TestHost.CreateToken(),
                "{\"Id\":1,\"Skills\":[]}"));

            Assert.AreEqual(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.AreEqual("application/json", response.Content.Headers.ContentType.MediaType);
            var json = JObject.Parse(await Body(response));
            CollectionAssert.AreEquivalent(new[] { "Message", "FieldName" }, json.Properties().Select(p => p.Name).ToList());
            Assert.AreEqual("Bad value", json["Message"].Value<string>());
            Assert.AreEqual("EmployeeId", json["FieldName"].Value<string>());
        }

        [TestMethod]
        public async Task Put_ServiceThrowsSeveralValidationErrors_Returns422WithArray()
        {
            using var host = new TestHost();
            host.EmployeeService.When(s => s.UpdateEmployee(Arg.Any<EmployeeAPIModel>()))
                .Do(_ => throw new DemoAPIException(new List<DemoValidationResult>
                {
                    new DemoValidationResult("A", "first"), new DemoValidationResult("B", "second")
                }));

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Put, "/api/Employee", TestHost.CreateToken(),
                "{\"Id\":1,\"Skills\":[]}"));

            Assert.AreEqual(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            var array = JArray.Parse(await Body(response));
            Assert.AreEqual(2, array.Count);
            Assert.AreEqual("A", array[0]["FieldName"].Value<string>());
            Assert.AreEqual("first", array[0]["Message"].Value<string>());
            Assert.AreEqual("B", array[1]["FieldName"].Value<string>());
            Assert.AreEqual("second", array[1]["Message"].Value<string>());
        }

        [TestMethod]
        public async Task Authenticate_InvalidCredentials_Returns422WithMessage()
        {
            using var host = new TestHost();
            host.UserService.Authenticate("u", "p").Returns(_ => throw new DemoAPIException("The username and password combination is invalid."));

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Post, "/api/User/Authenticate", null,
                "{\"Username\":\"u\",\"Password\":\"p\"}"));

            Assert.AreEqual(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            var json = JObject.Parse(await Body(response));
            Assert.AreEqual("The username and password combination is invalid.", json["Message"].Value<string>());
            Assert.AreEqual("", json["FieldName"].Value<string>());
        }

        [TestMethod]
        public async Task Get_UnexpectedExceptionInDevelopment_Returns500WithDetails()
        {
            using var host = new TestHost("Development");
            host.EmployeeService.GetAllEmployees().Returns(_ => throw new InvalidOperationException("boom"));

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/Employee", TestHost.CreateToken()));

            Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
            var json = JObject.Parse(await Body(response));
            Assert.AreEqual(500, json["StatusCode"].Value<int>());
            Assert.AreEqual("boom", json["Message"].Value<string>());
            Assert.AreEqual("Please refer log", json["Description"].Value<string>());
            host.Logger.Received(1).LogError(Arg.Is<string>(m => m.Contains("boom")));
        }

        [TestMethod]
        public async Task Get_UnexpectedExceptionInProduction_Returns500WithoutExceptionMessage()
        {
            using var host = new TestHost("Production");
            host.EmployeeService.GetAllEmployees().Returns(_ => throw new InvalidOperationException("secret detail"));

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/Employee", TestHost.CreateToken()));

            Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
            var body = await Body(response);
            Assert.AreEqual("Internal Server Error.", JObject.Parse(body)["Message"].Value<string>());
            Assert.IsFalse(body.Contains("secret detail"));
        }

        [TestMethod]
        public async Task ActivateUser_IntegerBody_PassesRegistrationId()
        {
            using var host = new TestHost();

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Post, "/api/User/ActivateUser", TestHost.CreateToken(), "12"));

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            host.UserService.Received(1).ActivateUser(12);
        }

        [TestMethod]
        public async Task DeActivateUser_IntegerBody_PassesRegistrationId()
        {
            using var host = new TestHost();

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Post, "/api/User/DeActivateUser", TestHost.CreateToken(), "34"));

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            host.UserService.Received(1).DeativateUser(34);
        }

        [TestMethod]
        public async Task UserRegistrations_ReturnsExactPropertyNames()
        {
            using var host = new TestHost();
            host.UserService.GetAllUserRegistrations().Returns(new[]
            {
                new UserRegistrationAPIModel { Id = 1, FirstName = "F", LastName = "L", Username = "u", Email = "e@test.invalid", IsActivated = true }
            });

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Get, "/api/User/UserRegistrations", TestHost.CreateToken()));

            var item = (JObject)JArray.Parse(await Body(response)).Single();
            CollectionAssert.AreEquivalent(
                new[] { "Id", "FirstName", "LastName", "Username", "IsInternal", "Email", "IsActivated" },
                item.Properties().Select(p => p.Name).ToList());
        }

        [TestMethod]
        public async Task Authenticate_Success_ReturnsUserModelWithTokenProperty()
        {
            using var host = new TestHost();
            host.UserService.Authenticate("u", "p").Returns(new UserAPIModel { Username = "u", FirstName = "F", LastName = "L", Token = "tok" });

            var response = await host.Client.SendAsync(host.Request(HttpMethod.Post, "/api/User/Authenticate", null,
                "{\"Username\":\"u\",\"Password\":\"p\"}"));

            var json = JObject.Parse(await Body(response));
            Assert.AreEqual("tok", json["Token"].Value<string>());
            Assert.AreEqual("u", json["Username"].Value<string>());
        }
    }
}
