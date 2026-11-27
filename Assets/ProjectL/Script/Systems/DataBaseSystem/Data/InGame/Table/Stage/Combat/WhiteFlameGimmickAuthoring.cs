using System;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat
{
    [Serializable]
    public sealed class WhiteFlameGimmickAuthoring
    {
        [SerializeField] private bool enabled;
        [SerializeField, Range(1, WhiteFlameGimmickSpec.MaximumFlames)] private int flameCount = 1;
        [Tooltip("비워 두면 무작위로 배치합니다. 지정할 때는 백염 하나당 시작 칸 하나를 순서대로 입력합니다.")]
        [SerializeField] private CellInput[] startingCells = Array.Empty<CellInput>();

        public WhiteFlameGimmickData ToData() => enabled
            ? new WhiteFlameGimmickData(flameCount, CellInput.ToCellCoords(startingCells)) : null;
    }
}
