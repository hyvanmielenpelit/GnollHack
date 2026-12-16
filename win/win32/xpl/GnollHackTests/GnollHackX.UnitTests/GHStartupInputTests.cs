using Xunit;

namespace GnollHackX.UnitTests
{
    /* The names GHStartupInput gives the input events an Android process receives before its main menu */
    public class GHStartupInputTests
    {
        private static readonly string[] ScrubbedWords =
        {
            "password", "secret", "passwd", "api_key", "apikey", "auth", "credentials", "mysql_pwd",
            "privatekey", "private_key", "token", "bearer"
        };

        [Theory]
        [InlineData(4, false, false, true, "back")]
        [InlineData(24, false, false, true, "volume")]
        [InlineData(25, false, false, true, "volume")]
        [InlineData(164, false, false, true, "volume")]
        [InlineData(79, false, false, false, "media")]
        [InlineData(85, false, false, false, "media")]
        [InlineData(127, false, false, false, "media")]
        [InlineData(222, false, false, false, "media")]
        [InlineData(96, true, true, false, "gamepad")]
        [InlineData(23, false, true, false, "gamepad")]
        [InlineData(3, false, false, true, "system")]
        [InlineData(29, false, false, false, "keyboard")]
        [InlineData(4, true, true, true, "back")]
        public void KeyClass_TestsInOrder(int keyCode, bool isGamepadButton, bool fromGamepadSource, bool isSystemKey, string expected)
        {
            Assert.Equal(expected, GHStartupInput.KeyClass(keyCode, isGamepadButton, fromGamepadSource, isSystemKey));
        }

        [Fact]
        public void Describe_FormatsBothAges()
        {
            Assert.Equal("volume key up, 12.4 s old, built-in device, process 17.6 s",
                GHStartupInput.Describe("volume", "key up", 12449, "built-in", 17551));
        }

        [Fact]
        public void Describe_NegativeEventAge_IsZero()
        {
            Assert.Equal("back key down, 0.0 s old, virtual device, process 3.0 s",
                GHStartupInput.Describe("back", "key down", -40, "virtual", 3000));
        }

        [Fact]
        public void Describe_UnknownProcessAge_LeavesItOut()
        {
            Assert.Equal("joystick event, 1.5 s old, external device",
                GHStartupInput.Describe("joystick", "event", 1500, "external", -1));
        }

        [Theory]
        [InlineData(-1, "0")]
        [InlineData(0, "0")]
        [InlineData(1, "1")]
        [InlineData(2, "2+")]
        [InlineData(7, "2+")]
        public void GamepadCountBucket_Boundaries(int count, string expected)
        {
            Assert.Equal(expected, GHStartupInput.GamepadCountBucket(count));
        }

        [Fact]
        public void Texts_AvoidSentryScrubbedWords()
        {
            string[] texts =
            {
                GHStartupInput.KeyClass(4, false, false, false), GHStartupInput.KeyClass(24, false, false, false),
                GHStartupInput.KeyClass(85, false, false, false), GHStartupInput.KeyClass(96, true, true, false),
                GHStartupInput.KeyClass(3, false, false, true), GHStartupInput.KeyClass(29, false, false, false),
                "joystick", "motion",
                GHStartupInput.Describe("volume", "key multiple", 12449, "built-in", 17551)
            };
            foreach (string text in texts)
            {
                foreach (string word in ScrubbedWords)
                    Assert.DoesNotContain(word, text.ToLowerInvariant());
            }
        }
    }
}
