using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;

namespace ProjectL.Tests.Core
{
    public sealed class TailBossThresholdsTests
    {
        [TestCase(1000, 80, 800)]
        [TestCase(999, 50, 499)]
        [TestCase(20, 10, 2)]
        [TestCase(15, 30, 4)]
        [TestCase(1, 99, 0)]
        public void HealthAtIsTheFlooredShareOfTheMaximum(int maximum, int percent, int expected)
        {
            Assert.That(TailBossThresholds.HealthAt(maximum, percent), Is.EqualTo(expected));
        }

        [TestCase(801, 800, true)]
        [TestCase(1000, 0, true)]
        [TestCase(800, 799, false)]
        [TestCase(900, 801, false)]
        [TestCase(700, 900, false)]
        public void CrossingRequiresGoingFromAboveToAtOrBelow(int before, int after, bool expected)
        {
            Assert.That(TailBossThresholds.IsCrossed(before, after, 1000, 80), Is.EqualTo(expected));
        }

        [Test]
        public void CrossingMatchesTheOriginalHundredfoldComparison()
        {
            int[] percents = { 99, 80, 50, 30, 10, 1 };
            for (int maximum = 1; maximum <= 60; maximum++)
            foreach (int percent in percents)
            for (int before = 0; before <= maximum; before++)
            for (int after = 0; after <= maximum; after++)
            {
                long threshold = (long)maximum * percent;
                bool original = (long)before * 100 > threshold && (long)after * 100 <= threshold;
                if (TailBossThresholds.IsCrossed(before, after, maximum, percent) != original)
                    Assert.Fail($"max={maximum} percent={percent} before={before} after={after}");
            }
        }
    }
}
