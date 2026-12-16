using Xunit;

namespace GnollHackX.UnitTests
{
    /* GHUiStallDetector: the gap rule, the report count and the breadcrumb text */
    public class GHUiStallDetectorTests
    {
        private static readonly string[] ScrubbedWords =
        {
            "password", "secret", "passwd", "api_key", "apikey", "auth", "credentials", "mysql_pwd",
            "privatekey", "private_key", "token", "bearer"
        };

        [Fact]
        public void OnFrame_FirstFrameOnlySetsTheBaseline()
        {
            GHUiStallDetector detector = new GHUiStallDetector();
            Assert.Equal(-1L, detector.OnFrame(50000000000L));
        }

        [Fact]
        public void OnFrame_BelowThreshold_IsNotReported()
        {
            GHUiStallDetector detector = new GHUiStallDetector();
            detector.OnFrame(1000000000L);
            Assert.Equal(-1L, detector.OnFrame(2999000000L));
        }

        [Fact]
        public void OnFrame_AtThreshold_IsReturnedButNotCounted()
        {
            GHUiStallDetector detector = new GHUiStallDetector();
            detector.OnFrame(1000000000L);
            Assert.Equal(2000L, detector.OnFrame(3000000000L));
            Assert.Equal(0L, detector.LongestMilliseconds);
        }

        [Fact]
        public void OnFrame_AboveMaxGap_IsNotReturned()
        {
            GHUiStallDetector detector = new GHUiStallDetector();
            detector.OnFrame(1000000000L);
            Assert.Equal(-1L, detector.OnFrame(601001000000L));

            GHUiStallDetector atMax = new GHUiStallDetector();
            atMax.OnFrame(1000000000L);
            Assert.Equal(GHUiStallDetector.MaxGapMilliseconds, atMax.OnFrame(601000000000L));
        }

        [Fact]
        public void OnFrame_NonIncreasingTime_IsNotReported()
        {
            GHUiStallDetector detector = new GHUiStallDetector();
            detector.OnFrame(9000000000L);
            Assert.Equal(-1L, detector.OnFrame(9000000000L));
            Assert.Equal(-1L, detector.OnFrame(1000000000L));
        }

        [Fact]
        public void Stop_DropsTheBaseline()
        {
            GHUiStallDetector detector = new GHUiStallDetector();
            detector.OnFrame(1000000000L);
            detector.Stop();
            Assert.Equal(-1L, detector.OnFrame(11000000000L));
        }

        [Fact]
        public void Restart_MeasuresFromTheGivenTime()
        {
            GHUiStallDetector detector = new GHUiStallDetector();
            detector.Restart(1000000000L);
            Assert.Equal(8100L, detector.OnFrame(9100000000L));
        }

        [Fact]
        public void TryCount_TracksTheLongestCountedGap()
        {
            GHUiStallDetector detector = new GHUiStallDetector();
            Assert.True(detector.TryCount(3000L));
            Assert.True(detector.TryCount(17670L));
            Assert.True(detector.TryCount(2500L));
            Assert.Equal(17670L, detector.LongestMilliseconds);
        }

        [Fact]
        public void TryCount_StopsAfterMaxReports()
        {
            GHUiStallDetector detector = new GHUiStallDetector();
            int i;
            for (i = 0; i < GHUiStallDetector.MaxReports; i++)
                Assert.True(detector.TryCount(2000L + i));
            Assert.False(detector.TryCount(90000L));
            Assert.Equal(2000L + GHUiStallDetector.MaxReports - 1, detector.LongestMilliseconds);
        }

        [Theory]
        [InlineData(2000L, "2-5 s")]
        [InlineData(4999L, "2-5 s")]
        [InlineData(5000L, "5-10 s")]
        [InlineData(9999L, "5-10 s")]
        [InlineData(10000L, "10 s+")]
        public void Bucket_Boundaries(long gapMs, string expected)
        {
            Assert.Equal(expected, GHUiStallDetector.Bucket(gapMs));
        }

        [Fact]
        public void Format_WithACollection()
        {
            Assert.Equal("UI stall: no frame for 17670 ms; last forced collection CollectGarbageAtStart returned 40 ms "
                + "before; .NET JNI refs 1234 (weak 56); game",
                GHUiStallDetector.Format(17670, "CollectGarbageAtStart", 40, 1234, 56, "game"));
        }

        [Fact]
        public void Format_WithoutACollectionOrCounts()
        {
            Assert.Equal("UI stall: no frame for 2500 ms; no forced collection on record; .NET JNI refs ? (weak ?); no game",
                GHUiStallDetector.Format(2500, null, -1, -1, -1, "no game"));
        }

        [Fact]
        public void Format_AvoidsSentryScrubbedWords()
        {
            string[] texts =
            {
                GHUiStallDetector.Format(17670, "CollectNursery from CompleteMenuHide", 40, 1234, 56, "game"),
                GHUiStallDetector.Format(2500, null, -1, -1, -1, "no game")
            };
            foreach (string text in texts)
            {
                foreach (string word in ScrubbedWords)
                    Assert.DoesNotContain(word, text.ToLowerInvariant());
            }
        }
    }
}
