using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Demo.APIModel;
using Demo.Business.InfraStructure;
using Demo.Business.Service;
using Demo.Common.ErrorHandling;
using Demo.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;

namespace Demo.Test.Business.Service.UserTests
{
    [TestClass]
    public class UserServiceTests
    {
        private IRepository<User> _users;
        private IRepository<UserRegistration> _registrations;
        private IUnitOfWork _unitOfWork;
        private IAuthenticationService _auth;
        private UserService _service;

        [TestInitialize]
        public void Setup()
        {
            _users = Substitute.For<IRepository<User>>();
            _registrations = Substitute.For<IRepository<UserRegistration>>();
            _unitOfWork = Substitute.For<IUnitOfWork>();
            _auth = Substitute.For<IAuthenticationService>();
            _service = new UserService(_users, _unitOfWork, _auth, _registrations);
        }

        [TestMethod]
        public void Authenticate_ValidCredentials_ReturnsNamesAndToken()
        {
            _auth.IsValidUser("alice", "cHc=").Returns(true);
            _auth.GenerateToken("alice").Returns("the-token");
            _users.SelectOne(Arg.Any<Expression<Func<User, bool>>>()).Returns(new User { UserName = "alice", FirstName = "Alice", LastName = "Smith" });

            var result = _service.Authenticate("alice", "cHc=");

            Assert.AreEqual("alice", result.Username);
            Assert.AreEqual("Alice", result.FirstName);
            Assert.AreEqual("Smith", result.LastName);
            Assert.AreEqual("the-token", result.Token);
            Assert.IsNull(result.Password);
        }

        [TestMethod]
        public void Authenticate_InvalidCredentials_ThrowsAndIssuesNoToken()
        {
            _auth.IsValidUser("alice", "bad").Returns(false);

            var ex = Assert.ThrowsExactly<DemoAPIException>(() => _service.Authenticate("alice", "bad"));

            Assert.AreEqual("The username and password combination is invalid.", ex.ValidationResult.Single().Message);
            _auth.DidNotReceive().GenerateToken(Arg.Any<string>());
        }

        [TestMethod]
        public void Register_InternalUserNotYetRegistered_StoresInactiveRegistrationFromDirectoryDetails()
        {
            _registrations.SelectOne(Arg.Any<Expression<Func<UserRegistration, bool>>>()).Returns((UserRegistration)null);
            _auth.GetADUserDetails("bob").Returns(new User
            {
                UserName = "bob", FirstName = "Bob", LastName = "Jones", Email = "bob@test.invalid", IsInternalUser = true
            });

            _service.Register(new UserAPIModel { Username = "bob", IsInternal = true });

            _registrations.Received(1).Add(Arg.Is<UserRegistration>(r =>
                r.UserName == "bob" && r.FirstName == "Bob" && r.LastName == "Jones" &&
                r.Email == "bob@test.invalid" && r.IsInternalUser && !r.IsActivated));
            _unitOfWork.Received(1).Commit();
        }

        [TestMethod]
        public void Register_AlreadyActivatedUser_ThrowsAlreadyRegistered()
        {
            _registrations.SelectOne(Arg.Any<Expression<Func<UserRegistration, bool>>>()).Returns(new UserRegistration { IsActivated = true });

            var ex = Assert.ThrowsExactly<DemoAPIException>(() => _service.Register(new UserAPIModel { Username = "bob", IsInternal = true }));

            StringAssert.Contains(ex.ValidationResult.Single().Message, "already registered");
            _registrations.DidNotReceiveWithAnyArgs().Add(default);
            _unitOfWork.DidNotReceive().Commit();
        }

        [TestMethod]
        public void Register_PendingRegistration_ThrowsNotYetActivated()
        {
            _registrations.SelectOne(Arg.Any<Expression<Func<UserRegistration, bool>>>()).Returns(new UserRegistration { IsActivated = false });

            var ex = Assert.ThrowsExactly<DemoAPIException>(() => _service.Register(new UserAPIModel { Username = "bob", IsInternal = true }));

            StringAssert.Contains(ex.ValidationResult.Single().Message, "not yet activated");
        }

        [TestMethod]
        public void ActivateUser_PendingRegistration_ActivatesItAndCreatesUser()
        {
            var registration = new UserRegistration
            {
                Id = 4, UserName = "bob", FirstName = "Bob", LastName = "Jones", Email = "bob@test.invalid", IsInternalUser = true
            };
            _registrations.SelectById(4).Returns(registration);

            _service.ActivateUser(4);

            Assert.IsTrue(registration.IsActivated);
            _users.Received(1).Add(Arg.Is<User>(u =>
                u.UserName == "bob" && u.FirstName == "Bob" && u.LastName == "Jones" &&
                u.Email == "bob@test.invalid" && u.IsInternalUser));
            _registrations.Received(1).Update(registration);
            _unitOfWork.Received(1).Commit();
        }

        [TestMethod]
        public void DeativateUser_ExistingUser_DeactivatesRegistrationAndUser()
        {
            var registration = new UserRegistration { Id = 4, UserName = "bob", IsActivated = true };
            var user = new User { UserName = "bob", IsActive = true };
            _registrations.SelectById(4).Returns(registration);
            _users.SelectOne(Arg.Any<Expression<Func<User, bool>>>()).Returns(user);

            _service.DeativateUser(4);

            Assert.IsFalse(registration.IsActivated);
            Assert.IsFalse(user.IsActive);
            _registrations.Received(1).Update(registration);
            _users.Received(1).Update(user);
            _unitOfWork.Received(1).Commit();
        }

        [TestMethod]
        public void DeativateUser_NoMatchingUser_StillDeactivatesRegistration()
        {
            var registration = new UserRegistration { Id = 4, UserName = "bob", IsActivated = true };
            _registrations.SelectById(4).Returns(registration);
            _users.SelectOne(Arg.Any<Expression<Func<User, bool>>>()).Returns((User)null);

            _service.DeativateUser(4);

            Assert.IsFalse(registration.IsActivated);
            _users.DidNotReceiveWithAnyArgs().Update(default);
            _unitOfWork.Received(1).Commit();
        }

        [TestMethod]
        public void GetAllUserRegistrations_ReturnsMappedModels()
        {
            var list = new List<UserRegistration>
            {
                new UserRegistration { Id = 1, UserName = "a", FirstName = "A", LastName = "AA", Email = "a@test.invalid", IsActivated = true },
                new UserRegistration { Id = 2, UserName = "b", FirstName = "B", LastName = "BB", Email = "b@test.invalid", IsActivated = false }
            };
            _registrations.SelectAll().Returns(list.AsQueryable());

            var result = _service.GetAllUserRegistrations().ToList();

            Assert.AreEqual(2, result.Count);
            Assert.AreEqual(1, result[0].Id);
            Assert.AreEqual("a", result[0].Username);
            Assert.AreEqual("A", result[0].FirstName);
            Assert.AreEqual("AA", result[0].LastName);
            Assert.AreEqual("a@test.invalid", result[0].Email);
            Assert.IsTrue(result[0].IsActivated);
            Assert.IsFalse(result[1].IsActivated);
        }
    }
}
