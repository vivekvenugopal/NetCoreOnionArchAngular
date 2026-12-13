using System;
using ApiStartup = Demo.API.Startup;
using Demo.Test.Infrastructure;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Demo.Test.Hosting
{
    [TestClass]
    public class StartupTests
    {
        private const string ShortKey = "short-key-31-chars-abcdefghijk";

        [TestMethod]
        public void StartHost_SigningKeyMissing_StopsWithMessageNamingTheSetting()
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => new TestHost(signingKey: null));

            StringAssert.Contains(ex.Message, "AppSettings__TokenOptions__SecretKey");
            StringAssert.Contains(ex.Message, "not configured");
        }

        [TestMethod]
        public void StartHost_SigningKeyEmpty_StopsWithMessageNamingTheSetting()
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => new TestHost(signingKey: ""));

            StringAssert.Contains(ex.Message, "AppSettings__TokenOptions__SecretKey");
        }

        [TestMethod]
        public void StartHost_SigningKeyTooShort_StopsWithoutRevealingTheKey()
        {
            Assert.AreEqual(30, ShortKey.Length);

            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => new TestHost(signingKey: ShortKey));

            StringAssert.Contains(ex.Message, "too short");
            StringAssert.Contains(ex.Message, "32");
            Assert.IsFalse(ex.Message.Contains(ShortKey));
        }

        [TestMethod]
        public void GetSigningKey_KeyOfExactlyMinimumLength_IsAccepted()
        {
            var key = new string('k', ApiStartup.MinimumSecretKeyLength);

            var bytes = ApiStartup.GetSigningKey(key);

            Assert.AreEqual(32, bytes.Length);
        }

        [TestMethod]
        public void GetSigningKey_KeyOneCharacterBelowMinimum_IsRejected()
        {
            var key = new string('k', ApiStartup.MinimumSecretKeyLength - 1);

            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => ApiStartup.GetSigningKey(key));

            Assert.IsFalse(ex.Message.Contains(key));
        }

        [TestMethod]
        public void GetSigningKey_NonAsciiKey_IsRejected()
        {
            // ASCII encoding turns every such character into '?', which would make the key guessable.
            var key = new string('\u00e9', ApiStartup.MinimumSecretKeyLength);

            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => ApiStartup.GetSigningKey(key));

            StringAssert.Contains(ex.Message, "AppSettings__TokenOptions__SecretKey");
            Assert.IsFalse(ex.Message.Contains(key));
        }

        [TestMethod]
        public void GetSigningKey_WhitespaceKey_IsRejected()
        {
            var key = new string(' ', ApiStartup.MinimumSecretKeyLength);

            Assert.ThrowsExactly<InvalidOperationException>(() => ApiStartup.GetSigningKey(key));
        }

        [TestMethod]
        public void StartHost_ValidSigningKey_Starts()
        {
            using var host = new TestHost();

            Assert.IsNotNull(host.Client);
        }
    }
}
