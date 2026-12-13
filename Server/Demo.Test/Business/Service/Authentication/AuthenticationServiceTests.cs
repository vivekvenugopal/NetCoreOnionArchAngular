using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Linq.Expressions;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Demo.APIModel;
using Demo.Business.InfraStructure;
using Demo.Business.Service;
using Demo.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;

namespace Demo.Test.Business.Service.AuthenticationTests
{
    [TestClass]
    public class AuthenticationServiceTests
    {
        private const string Salt = "00112233445566778899aabbccddeeff";
        private const string Key = "unit-test-signing-key-0123456789-abcdefghij";

        private IRepository<User> _users;
        private IRepository<UserPassword> _passwords;
        private IUnitOfWork _unitOfWork;
        private AuthenticationService _service;

        [TestInitialize]
        public void Setup()
        {
            _users = Substitute.For<IRepository<User>>();
            _passwords = Substitute.For<IRepository<UserPassword>>();
            _unitOfWork = Substitute.For<IUnitOfWork>();
            var options = Options.Create(new AppSettingsModel
            {
                TokenOptions = new TokenInfoAPIModel
                {
                    Issuer = "https://issuer.test.invalid",
                    Audience = "https://audience.test.invalid",
                    AccessTokenExpiration = 30,
                    SecretKey = Key
                }
            });
            _service = new AuthenticationService(Substitute.For<IConfiguration>(), _users, _passwords, options, _unitOfWork);
        }

        // Independent of the production code: SHA-256 of UTF-8 text, lowercase hex.
        private static string Sha256Hex(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
        private static string Base64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

        private void GivenLocalUser(string password)
        {
            _users.SelectOne(Arg.Any<Expression<Func<User, bool>>>()).Returns(new User { Id = 9, UserName = "alice", IsInternalUser = false });
            _passwords.SelectOne(Arg.Any<Expression<Func<UserPassword, bool>>>())
                .Returns(new UserPassword { UserId = 9, HashSalt = Salt, Password = Sha256Hex(password + Salt) });
        }

        [TestMethod]
        public void IsValidUser_PasswordMatchesStoredHash_ReturnsTrue()
        {
            GivenLocalUser("correct horse");

            Assert.IsTrue(_service.IsValidUser("alice", Base64("correct horse")));
        }

        [TestMethod]
        public void IsValidUser_WrongPassword_ReturnsFalse()
        {
            GivenLocalUser("correct horse");

            Assert.IsFalse(_service.IsValidUser("alice", Base64("wrong horse")));
        }

        [TestMethod]
        public void IsValidUser_UnknownUser_ReturnsFalse()
        {
            _users.SelectOne(Arg.Any<Expression<Func<User, bool>>>()).Returns((User)null);

            Assert.IsFalse(_service.IsValidUser("nobody", Base64("x")));
        }

        [TestMethod]
        public void IsValidUser_UserWithoutStoredPassword_ReturnsFalse()
        {
            _users.SelectOne(Arg.Any<Expression<Func<User, bool>>>()).Returns(new User { Id = 9, UserName = "alice" });
            _passwords.SelectOne(Arg.Any<Expression<Func<UserPassword, bool>>>()).Returns((UserPassword)null);

            Assert.IsFalse(_service.IsValidUser("alice", Base64("x")));
        }

        [TestMethod]
        public void IsValidUser_StoredSaltedSha256Hash_IsAccepted()
        {
            // Stored passwords are SHA-256(password + salt); recompute it independently
            // to prove the stored format (lowercase hex of the UTF-8 SHA-256) is unchanged.
            var hash = Sha256Hex("pw" + Salt);
            _users.SelectOne(Arg.Any<Expression<Func<User, bool>>>()).Returns(new User { Id = 1, UserName = "SuperAdmin" });
            _passwords.SelectOne(Arg.Any<Expression<Func<UserPassword, bool>>>())
                .Returns(new UserPassword { UserId = 1, HashSalt = Salt, Password = hash });

            Assert.AreEqual(64, hash.Length);
            Assert.IsTrue(_service.IsValidUser("SuperAdmin", Base64("pw")));
        }

        [TestMethod]
        public void SetUserPassWord_ExistingUser_StoresSaltedSha256AndCommits()
        {
            _users.SelectOne(Arg.Any<Expression<Func<User, bool>>>()).Returns(new User { Id = 9, UserName = "alice" });
            UserPassword stored = null;
            _passwords.When(r => r.Add(Arg.Any<UserPassword>())).Do(c => stored = c.Arg<UserPassword>());

            _service.SetUserPassWord("alice", "s3cret");

            Assert.IsNotNull(stored);
            Assert.AreEqual(9, stored.UserId);
            Assert.AreEqual(32, stored.HashSalt.Length);
            Assert.IsTrue(stored.HashSalt.All(Uri.IsHexDigit));
            Assert.AreEqual(Sha256Hex("s3cret" + stored.HashSalt), stored.Password);
            _unitOfWork.Received(1).Commit();
        }

        [TestMethod]
        public void SetUserPassWord_TwoCalls_UseDifferentSalts()
        {
            _users.SelectOne(Arg.Any<Expression<Func<User, bool>>>()).Returns(new User { Id = 9, UserName = "alice" });
            var salts = new System.Collections.Generic.List<string>();
            _passwords.When(r => r.Add(Arg.Any<UserPassword>())).Do(c => salts.Add(c.Arg<UserPassword>().HashSalt));

            _service.SetUserPassWord("alice", "s3cret");
            _service.SetUserPassWord("alice", "s3cret");

            Assert.AreNotEqual(salts[0], salts[1]);
        }

        [TestMethod]
        public void SetUserPassWord_UnknownUser_StoresNothing()
        {
            _users.SelectOne(Arg.Any<Expression<Func<User, bool>>>()).Returns((User)null);

            _service.SetUserPassWord("nobody", "s3cret");

            _passwords.DidNotReceiveWithAnyArgs().Add(default);
            _unitOfWork.DidNotReceive().Commit();
        }

        [TestMethod]
        public void GenerateToken_ExistingUser_ProducesSignedTokenWithIdentityIssuerAudienceAndExpiry()
        {
            _users.SelectOne(Arg.Any<Expression<Func<User, bool>>>()).Returns(new User { Id = 9, UserName = "alice", IsSuperAdmin = true });

            var token = _service.GenerateToken("alice");

            var parameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(Key)),
                ValidIssuer = "https://issuer.test.invalid",
                ValidAudience = "https://audience.test.invalid",
                ValidateLifetime = true
            };
            var principal = new JwtSecurityTokenHandler().ValidateToken(token, parameters, out var validated);
            Assert.AreEqual("9", principal.Identity.Name);
            Assert.AreEqual("True", principal.Claims.Single(c => c.Type == "IsSuperAdmin").Value);
            var minutesLeft = (validated.ValidTo - DateTime.UtcNow).TotalMinutes;
            Assert.IsTrue(minutesLeft > 28 && minutesLeft <= 30, "Minutes left: " + minutesLeft);
        }

        [TestMethod]
        public void GenerateToken_SignedWithDifferentKey_FailsValidation()
        {
            _users.SelectOne(Arg.Any<Expression<Func<User, bool>>>()).Returns(new User { Id = 9, UserName = "alice" });
            var token = _service.GenerateToken("alice");
            var parameters = new TokenValidationParameters
            {
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes("a-different-key-0123456789-abcdefghijklmn")),
                ValidateIssuer = false,
                ValidateAudience = false
            };

            Assert.ThrowsExactly<SecurityTokenSignatureKeyNotFoundException>(() =>
                new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _));
        }
    }
}
