using System;
using System.Collections.Generic;
using System.Linq;
using Demo.Business.InfraStructure;
using Demo.DAL;
using Demo.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;

namespace Demo.Test.Business.Infrastructure
{
    /// <summary>EF Core model and query translation checks. The context is created but never connects.</summary>
    [TestClass]
    public class RepositoryQueryTests
    {
        private DemoDbContext _context;
        private IDatabaseFactory _factory;

        [TestInitialize]
        public void Setup()
        {
            _context = new DemoDbContext();
            _factory = Substitute.For<IDatabaseFactory>();
            _factory.GetContext().Returns(_context);
        }

        [TestCleanup]
        public void Cleanup() => _context.Dispose();

        [TestMethod]
        public void GetIncludePaths_Employee_ReturnsSkills()
        {
            CollectionAssert.AreEqual(new[] { "Skills" }, _context.GetIncludePaths(typeof(Employee)).ToList());
        }

        [TestMethod]
        public void GetIncludePaths_Skill_ReturnsEmployeeOnly()
        {
            CollectionAssert.AreEqual(new[] { "Employee" }, _context.GetIncludePaths(typeof(Skill)).ToList());
        }

        [TestMethod]
        public void GetIncludePaths_UserPassword_ReturnsUser()
        {
            CollectionAssert.AreEqual(new[] { "User" }, _context.GetIncludePaths(typeof(UserPassword)).ToList());
        }

        [TestMethod]
        public void GetIncludePaths_UserAndUserRegistration_ReturnNoPaths()
        {
            Assert.AreEqual(0, _context.GetIncludePaths(typeof(User)).Count());
            Assert.AreEqual(0, _context.GetIncludePaths(typeof(UserRegistration)).Count());
        }

        [TestMethod]
        public void SelectAllWithRelatedEntities_Employee_TranslatesToSqlJoiningSkill()
        {
            var sql = new RepositoryBase<Employee>(_factory).SelectAllWithRelatedEntities().ToQueryString();

            StringAssert.Contains(sql, "FROM");
            StringAssert.Contains(sql, "Employee");
            StringAssert.Contains(sql, "JOIN");
            StringAssert.Contains(sql, "Skill");
        }

        [TestMethod]
        public void SelectAllWithRelatedEntities_WithFilter_TranslatesWhereAndJoin()
        {
            var sql = new RepositoryBase<Employee>(_factory)
                .SelectAllWithRelatedEntities(x => x.EmployeeId == "E-1").ToQueryString();

            StringAssert.Contains(sql, "WHERE");
            StringAssert.Contains(sql, "EmployeeId");
            StringAssert.Contains(sql, "JOIN");
        }

        [TestMethod]
        public void SelectAll_WithFilterOnUsers_TranslatesWhereOnUserName()
        {
            var sql = new RepositoryBase<User>(_factory).SelectAll(x => x.UserName == "alice").ToQueryString();

            StringAssert.Contains(sql, "WHERE");
            StringAssert.Contains(sql, "UserName");
            StringAssert.Contains(sql, "Users");
        }

        [TestMethod]
        public void SelectOneShape_SkillByEmployeeId_TranslatesWithEmployeeJoinAndLimit()
        {
            // The shape used by RepositoryBase.SelectOne: Where + Include(all paths) + FirstOrDefault.
            var query = _context.Set<Skill>().Where(x => x.Employee.Id == 5).Include(_context.GetIncludePaths(typeof(Skill))).Take(1);

            var sql = query.ToQueryString();

            StringAssert.Contains(sql, "JOIN");
            StringAssert.Contains(sql, "LIMIT");
        }

        [TestMethod]
        public void SelectOneShape_UserPasswordByUserId_TranslatesWithUserJoin()
        {
            var sql = _context.Set<UserPassword>().Where(x => x.UserId == 9)
                .Include(_context.GetIncludePaths(typeof(UserPassword))).Take(1).ToQueryString();

            StringAssert.Contains(sql, "UserId");
            StringAssert.Contains(sql, "JOIN");
        }

        [TestMethod]
        public void SelectAll_EveryEntity_TranslatesToSelect()
        {
            var queries = new[]
            {
                new RepositoryBase<Employee>(_factory).SelectAll().ToQueryString(),
                new RepositoryBase<Skill>(_factory).SelectAll().ToQueryString(),
                new RepositoryBase<User>(_factory).SelectAll().ToQueryString(),
                new RepositoryBase<UserPassword>(_factory).SelectAll().ToQueryString(),
                new RepositoryBase<UserRegistration>(_factory).SelectAll().ToQueryString(),
            };

            foreach (var sql in queries)
                StringAssert.StartsWith(sql, "SELECT");
        }

        [TestMethod]
        public void Model_UsersEntity_DoesNotMapTheBooleanHelperProperties()
        {
            var user = _context.Model.FindEntityType(typeof(User));
            var registration = _context.Model.FindEntityType(typeof(UserRegistration));

            Assert.IsNull(user.FindProperty("IsSuperAdmin"));
            Assert.IsNull(user.FindProperty("IsActive"));
            Assert.IsNull(user.FindProperty("IsInternalUser"));
            Assert.IsNotNull(user.FindProperty("SuperAdmin"));
            Assert.IsNull(registration.FindProperty("IsActivated"));
            Assert.IsNotNull(registration.FindProperty("Activated"));
        }
    }
}
