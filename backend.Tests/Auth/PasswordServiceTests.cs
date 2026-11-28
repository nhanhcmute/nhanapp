using ECommerceAI.Services.Auth;

namespace backend.Tests.Auth
{
    public class PasswordServiceTests
    {
        [Fact]
        public void Hash_does_not_contain_plaintext_and_is_salted()
        {
            var first = PasswordService.Hash("Secret!123");
            var second = PasswordService.Hash("Secret!123");

            Assert.StartsWith("v1:", first);
            Assert.DoesNotContain("Secret!123", first);
            Assert.NotEqual(first, second);
        }

        [Fact]
        public void Verify_accepts_only_the_correct_password()
        {
            var stored = PasswordService.Hash("Secret!123");

            Assert.True(PasswordService.Verify(stored, "Secret!123", out var upgrade));
            Assert.False(upgrade);
            Assert.False(PasswordService.Verify(stored, "secret!123", out _));
        }

        [Fact]
        public void Legacy_plaintext_password_works_and_asks_for_upgrade()
        {
            Assert.True(PasswordService.Verify("oldpass", "oldpass", out var upgrade));
            Assert.True(upgrade);

            Assert.False(PasswordService.Verify("oldpass", "wrong", out upgrade));
            Assert.False(upgrade);
        }

        [Fact]
        public void Knowing_the_stored_hash_is_not_enough_to_log_in()
        {
            var stored = PasswordService.Hash("Secret!123");

            Assert.False(PasswordService.Verify(stored, stored, out _));
        }

        [Fact]
        public void Empty_stored_password_never_matches()
        {
            Assert.False(PasswordService.Verify("", "", out _));
        }
    }
}
