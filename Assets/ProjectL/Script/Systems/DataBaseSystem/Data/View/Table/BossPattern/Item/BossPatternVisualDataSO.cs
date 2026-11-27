using System;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.BossPattern.Item
{
    /// <summary>보스 패턴 하나의 정보창 외형을 입력하고 조회마다 새 읽기 전용 데이터를 만듭니다(DB 규칙 P2, 보스 패턴 정보창 설계 BI2).</summary>
    [CreateAssetMenu(fileName = "NewBossPatternVisualData", menuName = "ProjectL/Database/View/BossPatternVisualData")]
    internal sealed class BossPatternVisualDataSO : DatabaseItem
    {
        [SerializeField] private Input bossPatternVisualData = new();

        public override IData GetData() => bossPatternVisualData.ToData();

        [Serializable]
        private sealed class Input
        {
            [Tooltip("Core 보스 패턴 키입니다. 같은 키는 한 줄만 둡니다. 전투 View 토큰 표(BossPatternDescriptionBindings)에 있는 키마다 줄이 없으면 부트에서 멈춥니다. "
                + "정보창에 안 보이게 하려면 줄을 빼지 말고 아래 Hide In Unit Info를 켭니다.")]
            [SerializeField] private BossPatternKey patternKey = BossPatternKey.None;
            [Tooltip("정보창 패턴 칸 호버 제목입니다. 비우면 안 됩니다.")]
            [SerializeField] private string displayName;
            [Tooltip("정보창 유닛 구역의 패턴 칸 아이콘입니다. 비우면 칸 버튼만 남고 그림은 꺼집니다.")]
            [SerializeField] private Sprite icon;
            [Tooltip("호버 설명 틀입니다. {토큰} 자리에 Core 패턴 값이 들어갑니다. 쓸 수 있는 토큰은 키마다 전투 View 토큰 표(BossPatternDescriptionBindings)가 정합니다. "
                + "체력 경계·예약·단계 줄은 코드가 틀 뒤에 붙입니다. \\n은 줄바꿈입니다.")]
            [SerializeField, TextArea(2, 6)] private string description;
            [Tooltip("그 패턴이 보스의 아군도 다치게 할 때(Core 값)만 설명 뒤에 붙는 줄입니다. 그런 값이 없는 패턴(1장 음파 보스)은 비웁니다.")]
            [SerializeField, TextArea(1, 3)] private string friendlyFireDescription;
            [Tooltip("켜면 정보창에 이 패턴 칸을 붙이지 않습니다. 줄·설명 틀 검사는 그대로 하므로 끄면 바로 다시 보입니다. "
                + "숨긴 패턴은 특성 칸을 대신하지 않고, 그 패턴에 붙는 체력 경계·단계 줄도 보이지 않습니다. 지금은 발구르기를 숨깁니다.")]
            [SerializeField] private bool hideInUnitInfo;

            internal BossPatternVisualData ToData() => new(patternKey, displayName, icon, description, friendlyFireDescription, hideInUnitInfo);
        }
    }
}
