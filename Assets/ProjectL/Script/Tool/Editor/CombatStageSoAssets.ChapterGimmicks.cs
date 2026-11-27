using System.Linq;
using UnityEditor;

namespace ProjectL.Tool.Editor
{
    // 사용을 끄더라도 모든 세부 값과 시작 칸을 읽고 씁니다. 백염 시작 칸 순서가 각 불꽃의 번호입니다.
    internal static partial class CombatStageSoAssets
    {
        private static void ReadChapterGimmicks(SerializedObject combat, CombatStageSoDocument document)
        {
            SerializedProperty meteor = Require(combat, nameof(document.meteor));
            document.meteor = new CombatStageSoMeteor
            {
                enabled = Require(meteor, nameof(document.meteor.enabled)).boolValue,
                cycleControllerTurns = Require(meteor, nameof(document.meteor.cycleControllerTurns)).intValue,
                warningLeadControllerTurns = Require(meteor, nameof(document.meteor.warningLeadControllerTurns)).intValue,
                minimumMeteorCount = Require(meteor, nameof(document.meteor.minimumMeteorCount)).intValue,
                maximumMeteorCount = Require(meteor, nameof(document.meteor.maximumMeteorCount)).intValue,
                footprintSideLength = Require(meteor, nameof(document.meteor.footprintSideLength)).intValue,
                maximumHealthDamagePercent = Require(meteor, nameof(document.meteor.maximumHealthDamagePercent)).intValue,
                fireAffectedSideStarts = Require(meteor, nameof(document.meteor.fireAffectedSideStarts)).intValue,
                flameControllerTurns = Require(meteor, nameof(document.meteor.flameControllerTurns)).intValue,
            };

            SerializedProperty lavaChain = Require(combat, nameof(document.lavaChain));
            document.lavaChain = new CombatStageSoLavaChain
            {
                enabled = Require(lavaChain, nameof(document.lavaChain.enabled)).boolValue,
                initialHeadCell = Require(lavaChain, nameof(document.lavaChain.initialHeadCell)).vector2IntValue,
                cycleControllerTurns = Require(lavaChain, nameof(document.lavaChain.cycleControllerTurns)).intValue,
                warningLeadControllerTurns = Require(lavaChain, nameof(document.lavaChain.warningLeadControllerTurns)).intValue,
                pushDistance = Require(lavaChain, nameof(document.lavaChain.pushDistance)).intValue,
            };

            SerializedProperty lavaEruption = Require(combat, nameof(document.lavaEruption));
            document.lavaEruption = new CombatStageSoLavaEruption
            {
                enabled = Require(lavaEruption, nameof(document.lavaEruption.enabled)).boolValue,
                cycleControllerTurns = Require(lavaEruption, nameof(document.lavaEruption.cycleControllerTurns)).intValue,
                warningLeadControllerTurns = Require(lavaEruption, nameof(document.lavaEruption.warningLeadControllerTurns)).intValue,
                minimumCrossCount = Require(lavaEruption, nameof(document.lavaEruption.minimumCrossCount)).intValue,
                maximumCrossCount = Require(lavaEruption, nameof(document.lavaEruption.maximumCrossCount)).intValue,
                landingRadius = Require(lavaEruption, nameof(document.lavaEruption.landingRadius)).intValue,
                maximumHealthLossPercent = Require(lavaEruption, nameof(document.lavaEruption.maximumHealthLossPercent)).intValue,
                attackMultiplierPercent = Require(lavaEruption, nameof(document.lavaEruption.attackMultiplierPercent)).intValue,
                attackWindowOwnTurns = Require(lavaEruption, nameof(document.lavaEruption.attackWindowOwnTurns)).intValue,
            };

            SerializedProperty whiteFlame = Require(combat, nameof(document.whiteFlame));
            document.whiteFlame = new CombatStageSoWhiteFlame
            {
                enabled = Require(whiteFlame, nameof(document.whiteFlame.enabled)).boolValue,
                flameCount = Require(whiteFlame, nameof(document.whiteFlame.flameCount)).intValue,
                startingCells = Elements(Require(whiteFlame, nameof(document.whiteFlame.startingCells))).Select(ReadCell).ToList(),
            };
        }

        private static void WriteChapterGimmicks(SerializedObject combat, CombatStageSoDocument document)
        {
            SerializedProperty meteor = Require(combat, nameof(document.meteor));
            Require(meteor, nameof(document.meteor.enabled)).boolValue = document.meteor.enabled;
            Require(meteor, nameof(document.meteor.cycleControllerTurns)).intValue = document.meteor.cycleControllerTurns;
            Require(meteor, nameof(document.meteor.warningLeadControllerTurns)).intValue = document.meteor.warningLeadControllerTurns;
            Require(meteor, nameof(document.meteor.minimumMeteorCount)).intValue = document.meteor.minimumMeteorCount;
            Require(meteor, nameof(document.meteor.maximumMeteorCount)).intValue = document.meteor.maximumMeteorCount;
            Require(meteor, nameof(document.meteor.footprintSideLength)).intValue = document.meteor.footprintSideLength;
            Require(meteor, nameof(document.meteor.maximumHealthDamagePercent)).intValue = document.meteor.maximumHealthDamagePercent;
            Require(meteor, nameof(document.meteor.fireAffectedSideStarts)).intValue = document.meteor.fireAffectedSideStarts;
            Require(meteor, nameof(document.meteor.flameControllerTurns)).intValue = document.meteor.flameControllerTurns;

            SerializedProperty lavaChain = Require(combat, nameof(document.lavaChain));
            Require(lavaChain, nameof(document.lavaChain.enabled)).boolValue = document.lavaChain.enabled;
            Require(lavaChain, nameof(document.lavaChain.initialHeadCell)).vector2IntValue = document.lavaChain.initialHeadCell;
            Require(lavaChain, nameof(document.lavaChain.cycleControllerTurns)).intValue = document.lavaChain.cycleControllerTurns;
            Require(lavaChain, nameof(document.lavaChain.warningLeadControllerTurns)).intValue = document.lavaChain.warningLeadControllerTurns;
            Require(lavaChain, nameof(document.lavaChain.pushDistance)).intValue = document.lavaChain.pushDistance;

            SerializedProperty lavaEruption = Require(combat, nameof(document.lavaEruption));
            Require(lavaEruption, nameof(document.lavaEruption.enabled)).boolValue = document.lavaEruption.enabled;
            Require(lavaEruption, nameof(document.lavaEruption.cycleControllerTurns)).intValue = document.lavaEruption.cycleControllerTurns;
            Require(lavaEruption, nameof(document.lavaEruption.warningLeadControllerTurns)).intValue = document.lavaEruption.warningLeadControllerTurns;
            Require(lavaEruption, nameof(document.lavaEruption.minimumCrossCount)).intValue = document.lavaEruption.minimumCrossCount;
            Require(lavaEruption, nameof(document.lavaEruption.maximumCrossCount)).intValue = document.lavaEruption.maximumCrossCount;
            Require(lavaEruption, nameof(document.lavaEruption.landingRadius)).intValue = document.lavaEruption.landingRadius;
            Require(lavaEruption, nameof(document.lavaEruption.maximumHealthLossPercent)).intValue = document.lavaEruption.maximumHealthLossPercent;
            Require(lavaEruption, nameof(document.lavaEruption.attackMultiplierPercent)).intValue = document.lavaEruption.attackMultiplierPercent;
            Require(lavaEruption, nameof(document.lavaEruption.attackWindowOwnTurns)).intValue = document.lavaEruption.attackWindowOwnTurns;

            SerializedProperty whiteFlame = Require(combat, nameof(document.whiteFlame));
            Require(whiteFlame, nameof(document.whiteFlame.enabled)).boolValue = document.whiteFlame.enabled;
            Require(whiteFlame, nameof(document.whiteFlame.flameCount)).intValue = document.whiteFlame.flameCount;
            WriteArray(Require(whiteFlame, nameof(document.whiteFlame.startingCells)), document.whiteFlame.startingCells, (element, cell) => WriteCell(element, cell.x, cell.y));
        }
    }
}
