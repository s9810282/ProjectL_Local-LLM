using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Terrain.Enum;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Terrain.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class Chapter2TerrainAuthoringTests
    {
        [TestCase(10, 7)]
        [TestCase(12, 9)]
        public void AuthoredKindReachesTheStaticTerrainFact(int authoredKind, int runtimeKind)
        {
            var asset = ScriptableObject.CreateInstance<TerrainDefinitionDataSO>();
            try
            {
                using var serialized = new SerializedObject(asset);
                serialized.FindProperty("kind").intValue = authoredKind;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var fact = Read(asset);

                Assert.That((int)asset.Kind, Is.EqualTo(authoredKind));
                Assert.That((int)fact.Kind, Is.EqualTo(runtimeKind));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void FumaroleTuningReachesCoreAndSurvivesAVisibilityCopy()
        {
            var asset = ScriptableObject.CreateInstance<TerrainDefinitionDataSO>();
            try
            {
                using var serialized = new SerializedObject(asset);
                serialized.FindProperty("kind").intValue = (int)TerrainContentKind.Fumarole;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var initial = Read(asset);
                Assert.That(initial.EndOccupancy.FumaroleRolls.Select(roll => (roll.HpCostPercent, roll.ShieldGainPercent)),
                    Is.EqualTo(new[] { (10, 15), (20, 30), (30, 45) }));

                serialized.FindProperty("fumaroleRolls").GetArrayElementAtIndex(1)
                    .FindPropertyRelative("shieldGainPercent").intValue = 35;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var authored = Read(asset);
                var copied = (StaticTerrainFact)authored.WithKnownTo(new[] { Owner.Player, Owner.Enemy });

                Assert.That(copied.Id, Is.EqualTo(31));
                Assert.That(copied.Cell, Is.EqualTo(CellCoord.Right));
                Assert.That(copied.KnownTo, Is.EqualTo(new[] { Owner.Player, Owner.Enemy }));
                Assert.That(copied.EndOccupancy.FumaroleRolls[1].ShieldGainPercent, Is.EqualTo(35));
                Assert.That(initial.EndOccupancy.FumaroleRolls[1].ShieldGainPercent, Is.EqualTo(30));
                Assert.That(authored.SameValues(Read(asset)), Is.True);
                Assert.That(authored.SameValues(initial), Is.False);
                Assert.That(authored.SuccessorFailure(copied), Is.Null);
                Assert.That(initial.SuccessorFailure(authored), Is.Not.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void QuicksandSurvivesAVisibilityCopyAndWeakGroundRetainsItsEntryThreshold()
        {
            var asset = ScriptableObject.CreateInstance<TerrainDefinitionDataSO>();
            try
            {
                using var serialized = new SerializedObject(asset);
                serialized.FindProperty("kind").intValue = (int)TerrainContentKind.Quicksand;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var pit = Read(asset);
                var revealed = (StaticTerrainFact)pit.WithKnownTo(new[] { Owner.Player, Owner.Enemy });
                Assert.That(revealed.Kind, Is.EqualTo(StaticTerrainKind.Quicksand));
                Assert.That(revealed.Id, Is.EqualTo(31L));
                Assert.That(revealed.Cell, Is.EqualTo(CellCoord.Right));
                Assert.That(pit.KnownTo, Is.EqualTo(new[] { Owner.Enemy }));
                Assert.That(revealed.KnownTo, Is.EqualTo(new[] { Owner.Player, Owner.Enemy }));
                Assert.That(revealed.EndOccupancy, Is.Null);
                Assert.That(pit.SuccessorFailure(revealed), Is.Null);

                serialized.FindProperty("kind").intValue = (int)TerrainContentKind.WeakGround;
                serialized.FindProperty("entryThreshold").intValue = 4;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var legacy = Read(asset);
                Assert.That(legacy.Kind, Is.EqualTo(StaticTerrainKind.WeakGround));
                Assert.That(legacy.EntryThreshold, Is.EqualTo(4));
                Assert.That(legacy.EndOccupancy, Is.Null);
                Assert.That(pit.SuccessorFailure(legacy), Is.Not.Null);
                Assert.That(legacy.SuccessorFailure(pit), Is.Not.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void RetiredValuesAreRejectedByTerrainDefinitionAndLegacyStageAuthoring()
        {
            var asset = ScriptableObject.CreateInstance<TerrainDefinitionDataSO>();
            var stage = ScriptableObject.CreateInstance<CombatStageData>();
            try
            {
                using var definition = new SerializedObject(asset);
                definition.FindProperty("kind").intValue = 11;
                definition.ApplyModifiedPropertiesWithoutUndo();
                Assert.Throws<System.InvalidOperationException>(() => asset.GetData());

                using var serialized = new SerializedObject(stage);
                var placements = serialized.FindProperty("staticTerrainPlacements");
                placements.arraySize = 1;
                var placement = placements.GetArrayElementAtIndex(0);
                placement.FindPropertyRelative("sourceId").longValue = 31;
                placement.FindPropertyRelative("kind").intValue = 8;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.Throws<System.ArgumentOutOfRangeException>(() => stage.GetData());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(stage);
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        internal static StaticTerrainFact Read(TerrainDefinitionDataSO asset, CellCoord? cell = null)
        {
            var stage = ScriptableObject.CreateInstance<CombatStageData>();
            try
            {
                using var serialized = new SerializedObject(stage);
                var placements = serialized.FindProperty("environment.terrainPlacements");
                placements.arraySize = 1;
                var placement = placements.GetArrayElementAtIndex(0);
                placement.FindPropertyRelative("definition").objectReferenceValue = asset;
                placement.FindPropertyRelative("sourceId").longValue = 31;
                var coordinate = cell ?? CellCoord.Right;
                placement.FindPropertyRelative("cell").FindPropertyRelative("x").intValue = coordinate.X;
                placement.FindPropertyRelative("cell").FindPropertyRelative("y").intValue = coordinate.Y;
                var knownTo = placement.FindPropertyRelative("knownTo");
                knownTo.arraySize = 1;
                knownTo.GetArrayElementAtIndex(0).intValue = (int)Owner.Enemy;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var detail = (CombatStageDetail)stage.GetData();
                var (environment, bindings) = StageEnvironmentAdapter.Read(8, 8, detail.TerrainPresencePlacements,
                    detail.StaticTerrainPlacements);
                Assert.That(bindings.TerrainSourceIds, Is.EqualTo(new[] { 31L }));
                return (StaticTerrainFact)environment.Tiles.Single();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(stage);
            }
        }
    }
}
