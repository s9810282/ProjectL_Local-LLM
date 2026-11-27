using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Definitions;

namespace ProjectL.Tests.Core
{
    public sealed class SoundWaveBossDefinitionTests
    {
        [TestCase(5, 2)]
        [TestCase(8, 3)]
        public void RegistryRetainsBothWaveParameters(int damage, int distance)
        {
            var wave = (SoundWaveTraitDefinition)TraitRegistry.CreateDefault()
                .BuildDefinition(new SoundWaveTraitSpec(damage, distance));
            Assert.That((wave.Damage, wave.DistanceCells), Is.EqualTo((damage, distance)));
        }

        [TestCase(CategoryKey.Main, 3, false)]
        [TestCase(CategoryKey.Boss, 1, false)]
        [TestCase(CategoryKey.Boss, 3, true)]
        public void ProfileRejectsNonBossBodiesAndLegacyCounter(CategoryKey category, int side, bool counter)
        {
            var cells = (from y in Enumerable.Range(0, side) from x in Enumerable.Range(0, side)
                         select new CellCoord(x, y)).ToArray();
            var wave = new SoundWaveTraitSpec(5, 2);
            TraitSpec[] traits = counter ? new TraitSpec[] { wave, new RoarTraitSpec(5) } : new TraitSpec[] { wave };
            var unit = new UnitSpec(EntityKey.Unit_Stage1Boss, UnitRole.Regular, side, side, cells, 100,
                MoveMethod.LiftAndPlace, 7, category, 10, 0, 1, traits, UnitOwnerEligibility.EnemyOnly,
                behavior: new UnitBehaviorSpec(false, false, true));
            Assert.Throws<ArgumentException>(() => new CombatAttackProfile(unit, UnitSpecTestFactory.DefaultMethod()));
        }
    }
}
