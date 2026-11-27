using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Tests.Core
{
    public sealed class Stage1ThresholdTests
    {
        [TestCase(75, 25, 3)]
        [TestCase(71, 70, 1)]
        [TestCase(70, 69, 0)]
        [TestCase(31, 30, 2)]
        [TestCase(30, 29, 0)]
        [TestCase(20, 75, 0)]
        public void UsesSettledHpAndInclusiveLowerBoundary(int before, int after, int expected)
        {
            Assert.That(Stage1BossSchedule.Crossings(new HealthStateSnapshot(before, 100),
                new HealthStateSnapshot(after, 100)), Is.EqualTo(expected));
        }
    }
}
