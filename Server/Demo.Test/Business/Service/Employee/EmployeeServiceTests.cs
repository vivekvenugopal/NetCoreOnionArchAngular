using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Demo.APIModel;
using Demo.Business.InfraStructure;
using Demo.Business.Service;
using Demo.Common;
using Demo.Common.ErrorHandling;
using Demo.Common.Logger;
using Demo.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;

namespace Demo.Test.Business.Service.EmployeeTests
{
    [TestClass]
    public class EmployeeServiceTests
    {
        private IRepository<Employee> _employees;
        private IRepository<Skill> _skills;
        private IUnitOfWork _unitOfWork;
        private ILoggerManager _logger;
        private EmployeeService _service;

        [TestInitialize]
        public void Setup()
        {
            _employees = Substitute.For<IRepository<Employee>>();
            _skills = Substitute.For<IRepository<Skill>>();
            _unitOfWork = Substitute.For<IUnitOfWork>();
            _logger = Substitute.For<ILoggerManager>();
            _service = new EmployeeService(_logger, _employees, _skills, _unitOfWork);
            UserStateManagement.UserId = 77;
        }

        private static EmployeeAPIModel ApiEmployee(params SkillAPIModel[] skills) => new EmployeeAPIModel
        {
            Id = 5,
            EmployeeId = "E-5",
            FirstName = "Grace",
            LastName = "Hopper",
            Email = "grace@test.invalid",
            DateOfJoining = new DateTime(2020, 1, 2),
            Address = "Navy Yard",
            DOB = new DateTime(1906, 12, 9),
            Skills = skills.ToList()
        };

        [TestMethod]
        public void AddEmployee_NewEmployeeId_AddsMappedEmployeeWithSkillsAndCommits()
        {
            var start = new DateTime(2021, 3, 4);
            var model = ApiEmployee(new SkillAPIModel { Technology = "COBOL", StartDate = start, EndDate = null });

            _service.AddEmployee(model);

            _employees.Received(1).Add(Arg.Is<Employee>(e =>
                e.EmployeeId == "E-5" && e.FirstName == "Grace" && e.LastName == "Hopper" &&
                e.Email == "grace@test.invalid" && e.DateOfJoining == new DateTime(2020, 1, 2) &&
                e.Address == "Navy Yard" && e.DOB == new DateTime(1906, 12, 9) &&
                e.Skills.Count == 1 && e.Skills.First().Technology == "COBOL" &&
                e.Skills.First().StartDate == start && e.Skills.First().CreatedBy == 77));
            _unitOfWork.Received(1).Commit();
        }

        [TestMethod]
        public void AddEmployee_EmployeeIdAlreadyExists_ThrowsFieldErrorAndSavesNothing()
        {
            _employees.SelectOne(Arg.Any<Expression<Func<Employee, bool>>>()).Returns(new Employee { EmployeeId = "E-5" });

            var ex = Assert.ThrowsExactly<DemoAPIException>(() => _service.AddEmployee(ApiEmployee()));

            Assert.AreEqual(1, ex.ValidationResult.Count);
            Assert.AreEqual("employeeId", ex.ValidationResult[0].FieldName);
            Assert.AreEqual("The employee Id already exists", ex.ValidationResult[0].Message);
            _employees.DidNotReceiveWithAnyArgs().Add(default);
            _unitOfWork.DidNotReceive().Commit();
        }

        [TestMethod]
        public void DeleteEmployee_ExistingId_DeletesSkillsThenEmployeeCommitsAndLogs()
        {
            Expression<Func<Skill, bool>> skillFilter = null;
            Expression<Func<Employee, bool>> employeeFilter = null;
            _skills.When(r => r.Delete(Arg.Any<Expression<Func<Skill, bool>>>())).Do(c => skillFilter = c.Arg<Expression<Func<Skill, bool>>>());
            _employees.When(r => r.Delete(Arg.Any<Expression<Func<Employee, bool>>>())).Do(c => employeeFilter = c.Arg<Expression<Func<Employee, bool>>>());

            _service.DeleteEmployee(5);

            Assert.IsNotNull(skillFilter);
            Assert.IsTrue(skillFilter.Compile()(new Skill { Employee = new Employee { Id = 5 } }));
            Assert.IsFalse(skillFilter.Compile()(new Skill { Employee = new Employee { Id = 6 } }));
            Assert.IsNotNull(employeeFilter);
            Assert.IsTrue(employeeFilter.Compile()(new Employee { Id = 5 }));
            Assert.IsFalse(employeeFilter.Compile()(new Employee { Id = 6 }));
            _unitOfWork.Received(1).Commit();
            _logger.Received(1).LogInfo(Arg.Is<string>(m => m.Contains("5") && m.Contains("deleted")));
        }

        [TestMethod]
        public void GetEmployee_ExistingEmployee_MapsAllFieldsAndSkills()
        {
            var employee = new Employee
            {
                Id = 5, EmployeeId = "E-5", FirstName = "Grace", LastName = "Hopper", Email = "g@test.invalid",
                DateOfJoining = new DateTime(2020, 1, 2), Address = "Navy Yard", DOB = null,
                Skills = new List<Skill> { new Skill { Id = 8, Technology = "COBOL", StartDate = new DateTime(2021, 1, 1), EndDate = new DateTime(2022, 1, 1) } }
            };
            _employees.SelectOne(Arg.Any<Expression<Func<Employee, bool>>>()).Returns(employee);

            var result = _service.GetEmployee(5);

            Assert.AreEqual(5, result.Id);
            Assert.AreEqual("E-5", result.EmployeeId);
            Assert.AreEqual("Grace", result.FirstName);
            Assert.AreEqual("Hopper", result.LastName);
            Assert.AreEqual("g@test.invalid", result.Email);
            Assert.AreEqual(new DateTime(2020, 1, 2), result.DateOfJoining);
            Assert.AreEqual("Navy Yard", result.Address);
            Assert.IsNull(result.DOB);
            Assert.AreEqual(1, result.Skills.Count);
            Assert.AreEqual(8, result.Skills[0].Id);
            Assert.AreEqual("COBOL", result.Skills[0].Technology);
            Assert.AreEqual(new DateTime(2022, 1, 1), result.Skills[0].EndDate);
        }

        [TestMethod]
        public void GetAllEmployees_TwoEmployees_ReturnsBothMappedUsingRelatedEntities()
        {
            var list = new List<Employee>
            {
                new Employee { Id = 1, FirstName = "A", Skills = new List<Skill>() },
                new Employee { Id = 2, FirstName = "B", Skills = new List<Skill> { new Skill { Id = 3, Technology = "T" } } }
            };
            _employees.SelectAllWithRelatedEntities().Returns(list.AsQueryable());

            var result = _service.GetAllEmployees().ToList();

            Assert.AreEqual(2, result.Count);
            Assert.AreEqual("A", result[0].FirstName);
            Assert.AreEqual(0, result[0].Skills.Count);
            Assert.AreEqual("T", result[1].Skills.Single().Technology);
        }

        [TestMethod]
        public void UpdateEmployee_SkillRemovedFromRequest_DeletesOnlyThatSkill()
        {
            var keep = new Skill { Id = 1, Technology = "Keep" };
            var drop = new Skill { Id = 2, Technology = "Drop" };
            var employee = new Employee { Id = 5, Skills = new List<Skill> { keep, drop } };
            _employees.SelectOne(Arg.Any<Expression<Func<Employee, bool>>>()).Returns(employee);

            _service.UpdateEmployee(ApiEmployee(new SkillAPIModel { Id = 1, Technology = "Keep" }));

            _skills.Received(1).Delete(drop);
            _skills.DidNotReceive().Delete(keep);
            _employees.Received(1).Update(employee);
            _unitOfWork.Received(1).Commit();
        }

        [TestMethod]
        public void UpdateEmployee_NewSkillInRequest_AddsItToEmployeeWithCreatorAndKeepsExisting()
        {
            var existing = new Skill { Id = 1, Technology = "Old" };
            var employee = new Employee { Id = 5, Skills = new List<Skill> { existing } };
            _employees.SelectOne(Arg.Any<Expression<Func<Employee, bool>>>()).Returns(employee);

            _service.UpdateEmployee(ApiEmployee(
                new SkillAPIModel { Id = 1, Technology = "Old" },
                new SkillAPIModel { Id = 0, Technology = "New", StartDate = new DateTime(2023, 5, 6), EndDate = new DateTime(2024, 1, 1) }));

            Assert.AreEqual(2, employee.Skills.Count);
            var added = employee.Skills.Single(s => s.Technology == "New");
            Assert.AreEqual(new DateTime(2023, 5, 6), added.StartDate);
            Assert.AreEqual(new DateTime(2024, 1, 1), added.EndDate);
            Assert.AreEqual(77, added.CreatedBy);
            _skills.DidNotReceiveWithAnyArgs().Delete(default(Skill));
            _unitOfWork.Received(1).Commit();
        }

        [TestMethod]
        public void UpdateEmployee_ChangedFields_AreCopiedToTheStoredEmployee()
        {
            var employee = new Employee { Id = 5, FirstName = "Old", Skills = new List<Skill>() };
            _employees.SelectOne(Arg.Any<Expression<Func<Employee, bool>>>()).Returns(employee);

            _service.UpdateEmployee(ApiEmployee());

            Assert.AreEqual("Grace", employee.FirstName);
            Assert.AreEqual("Hopper", employee.LastName);
            Assert.AreEqual("E-5", employee.EmployeeId);
            Assert.AreEqual("grace@test.invalid", employee.Email);
            Assert.AreEqual(new DateTime(2020, 1, 2), employee.DateOfJoining);
            Assert.AreEqual("Navy Yard", employee.Address);
            Assert.AreEqual(new DateTime(1906, 12, 9), employee.DOB);
        }
    }
}
