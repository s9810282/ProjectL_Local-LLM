using System;
using ProjectL.Framework.DataBase;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.InputSettings.Item
{
    /// <summary>
    /// 입력 연결 계층이 쓰는 액션 에셋입니다. 런타임은 이 에셋을 복제해 쓰고 원본은 바꾸지 않습니다.
    /// ActionMap·Action 이름과 선택 버튼 설정은 입력 연결 계층이 시작할 때 검증합니다.
    /// </summary>
    [Serializable]
    internal sealed class InputSettingsData : IData
    {
        [Tooltip("스테이지 입력이 쓰는 액션 에셋입니다(Assets/ProjectL/Input/PlayerInputActions).")]
        [SerializeField] private InputActionAsset actions;

        [Header("Development Shortcuts")]
        [SerializeField] private Key developmentVictoryKey = Key.F1;
        [SerializeField] private Key developmentGrantRunGoldKey = Key.F2;
        [SerializeField] private Key developmentNextChapterKey = Key.F3;
        [Tooltip("StageSelect에서 1장 보스 전투로 바로 들어갑니다(보스 앞까지 일반 전투를 건너뜀, 개발 빌드·에디터 전용). None이면 키 없음.")]
        [SerializeField] private Key developmentChapter1BossKey = Key.F8;
        [Tooltip("StageSelect에서 2장 보스 전투로 바로 들어갑니다. 1장이면 다음 챕터로 옮긴 뒤 들어갑니다(개발 빌드·에디터 전용). None이면 키 없음.")]
        [SerializeField] private Key developmentChapter2BossKey = Key.F9;

        public InputActionAsset Actions => actions;
        internal Key DevelopmentVictoryKey => developmentVictoryKey;
        internal Key DevelopmentGrantRunGoldKey => developmentGrantRunGoldKey;
        internal Key DevelopmentNextChapterKey => developmentNextChapterKey;
        internal Key DevelopmentChapter1BossKey => developmentChapter1BossKey;
        internal Key DevelopmentChapter2BossKey => developmentChapter2BossKey;

        internal void Validate()
        {
            if (actions == null)
                throw new InvalidOperationException("[InputSettingsData] Input action asset is required.");
        }
    }

    [CreateAssetMenu(fileName = "NewInputSettingsData", menuName = "ProjectL/Database/View/InputSettingsData")]
    internal sealed class InputSettingsDataSO : DatabaseItem
    {
        [SerializeField] private InputSettingsData inputSettingsData = new();

        public override IData GetData() => inputSettingsData;
    }
}
