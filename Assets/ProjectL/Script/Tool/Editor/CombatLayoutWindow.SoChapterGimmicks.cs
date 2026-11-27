using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    public sealed partial class CombatLayoutWindow
    {
        private void DrawSoChapterGimmickSettings(CombatStageSoDocument document)
        {
            DrawSoMeteorSettings(document.meteor);
            DrawSoLavaChainSettings(document.lavaChain);
            DrawSoLavaEruptionSettings(document.lavaEruption);
            DrawSoWhiteFlameSettings(document.whiteFlame);
        }

        private void DrawSoMeteorSettings(CombatStageSoMeteor meteor)
        {
            GUILayout.Space(6);
            DrawSoGimmickHeading(SoMeteorEntry);
            EditorGUILayout.LabelField("낙하 위치는 전투 중에 정해집니다. 범위 한 변은 운석 하나가 차지하는 정사각형의 칸 수입니다.", EditorStyles.wordWrappedMiniLabel);
            if (SoToggle("메테오 사용", meteor.enabled, out bool useMeteor)) SoChange("메테오 사용 변경", () => meteor.enabled = useMeteor);
            if (SoInt("발동 주기 (진영 종료 횟수)", meteor.cycleControllerTurns, out int meteorCycle))
                SoChange("메테오 발동 주기 변경", () => meteor.cycleControllerTurns = meteorCycle);
            if (SoInt("경고 선행 횟수", meteor.warningLeadControllerTurns, out int meteorWarning))
                SoChange("메테오 경고 변경", () => meteor.warningLeadControllerTurns = meteorWarning);
            if (SoInt("최소 운석 수", meteor.minimumMeteorCount, out int minMeteors))
                SoChange("최소 운석 수 변경", () => meteor.minimumMeteorCount = minMeteors);
            if (SoInt("최대 운석 수", meteor.maximumMeteorCount, out int maxMeteors))
                SoChange("최대 운석 수 변경", () => meteor.maximumMeteorCount = maxMeteors);
            if (SoInt("운석 범위 한 변 (칸)", meteor.footprintSideLength, out int side))
                SoChange("메테오 범위 변경", () => meteor.footprintSideLength = side);
            if (SoInt("최대 체력 기준 피해율 (%)", meteor.maximumHealthDamagePercent, out int damage))
                SoChange("메테오 피해율 변경", () => meteor.maximumHealthDamagePercent = damage);
            if (SoInt("화상 지속 (대상 진영 시작 횟수)", meteor.fireAffectedSideStarts, out int fire))
                SoChange("메테오 화상 지속 변경", () => meteor.fireAffectedSideStarts = fire);
            if (SoInt("바닥 화염 지속 (진영 종료 횟수)", meteor.flameControllerTurns, out int flame))
                SoChange("메테오 바닥 화염 지속 변경", () => meteor.flameControllerTurns = flame);
        }

        private void DrawSoLavaChainSettings(CombatStageSoLavaChain chain)
        {
            GUILayout.Space(6);
            DrawSoGimmickHeading(SoLavaChainEntry);
            DrawSoStartGimmickControls(false, chain.enabled);
            EditorGUILayout.LabelField("머리 시작 칸", chain.initialHeadCell.ToString());
            if (SoInt("발동 주기 (진영 종료 횟수)", chain.cycleControllerTurns, out int chainCycle))
                SoChange("용암 사슬 발동 주기 변경", () => chain.cycleControllerTurns = chainCycle);
            if (SoInt("경고 선행 횟수", chain.warningLeadControllerTurns, out int chainWarning))
                SoChange("용암 사슬 경고 변경", () => chain.warningLeadControllerTurns = chainWarning);
            if (SoInt("밀기 거리 (칸)", chain.pushDistance, out int push))
                SoChange("용암 사슬 밀기 거리 변경", () => chain.pushDistance = push);
        }

        private void DrawSoLavaEruptionSettings(CombatStageSoLavaEruption eruption)
        {
            GUILayout.Space(6);
            DrawSoGimmickHeading(SoLavaEruptionEntry);
            EditorGUILayout.LabelField("분출 위치는 전투 중에 정해집니다. 경고는 발동 주기보다 짧아야 합니다.", EditorStyles.wordWrappedMiniLabel);
            if (SoToggle("용암 분출 사용", eruption.enabled, out bool useEruption))
                SoChange("용암 분출 사용 변경", () => eruption.enabled = useEruption);
            if (SoInt("발동 주기 (진영 종료 횟수)", eruption.cycleControllerTurns, out int eruptionCycle))
                SoChange("용암 분출 발동 주기 변경", () => eruption.cycleControllerTurns = eruptionCycle);
            if (SoInt("경고 선행 횟수", eruption.warningLeadControllerTurns, out int eruptionWarning))
                SoChange("용암 분출 경고 변경", () => eruption.warningLeadControllerTurns = eruptionWarning);
            if (SoInt("최소 십자 수", eruption.minimumCrossCount, out int minCrosses))
                SoChange("최소 분출 십자 수 변경", () => eruption.minimumCrossCount = minCrosses);
            if (SoInt("최대 십자 수", eruption.maximumCrossCount, out int maxCrosses))
                SoChange("최대 분출 십자 수 변경", () => eruption.maximumCrossCount = maxCrosses);
            if (SoInt("착지 반경 (칸)", eruption.landingRadius, out int radius))
                SoChange("용암 분출 착지 반경 변경", () => eruption.landingRadius = radius);
            if (SoInt("최대 체력 기준 손실률 (%)", eruption.maximumHealthLossPercent, out int loss))
                SoChange("용암 분출 체력 손실률 변경", () => eruption.maximumHealthLossPercent = loss);
            if (SoInt("공격 배율 (%)", eruption.attackMultiplierPercent, out int multiplier))
                SoChange("용암 분출 공격 배율 변경", () => eruption.attackMultiplierPercent = multiplier);
            if (SoInt("공격 배율 적용 (자기 턴)", eruption.attackWindowOwnTurns, out int duration))
                SoChange("용암 분출 공격 적용 턴 변경", () => eruption.attackWindowOwnTurns = duration);
        }

        private void DrawSoWhiteFlameSettings(CombatStageSoWhiteFlame whiteFlame)
        {
            GUILayout.Space(6);
            DrawSoGimmickHeading(SoWhiteFlameEntry);
            DrawSoStartGimmickControls(true, whiteFlame.enabled);
            EditorGUILayout.LabelField("백염 수", whiteFlame.flameCount.ToString());
            EditorGUILayout.LabelField("시작 위치 (지정 순서)", whiteFlame.startingCells.Count == 0 ? "무작위"
                : string.Join(" → ", whiteFlame.startingCells), EditorStyles.wordWrappedLabel);
        }

        private void DrawSoStartGimmickControls(bool whiteFlame, bool enabled)
        {
            string name = whiteFlame ? SoWhiteFlameEntry.Name : SoLavaChainEntry.Name;
            if (SoToggle(name + " 사용", enabled, out bool next))
            {
                if (next) BeginSoStartPlacement(whiteFlame);
                else if (whiteFlame) SoChange("백염 끄기", () => soDocument.whiteFlame.enabled = false);
                else SoChange("용암 사슬 끄기", () => soDocument.lavaChain.enabled = false);
            }
            if (GUILayout.Button(whiteFlame ? "지도에서 백염 수·시작 위치 편집" : "지도에서 사슬 머리 시작 칸 지정", CombatStageSoTheme.Button))
                BeginSoStartPlacement(whiteFlame);
        }
    }
}
