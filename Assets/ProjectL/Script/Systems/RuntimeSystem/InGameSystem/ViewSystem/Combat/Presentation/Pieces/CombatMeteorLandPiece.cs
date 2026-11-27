using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 운석이 땅에 닿는 순간 그 운석의 경고를 끄고 그 자리에 불길을 켜는 시간 없는 조각입니다(메테오 View 계획 Tc.3).
    /// 결과 끝 다시 맞추기가 Core 상태로 같은 칸을 맞추므로, 여기서는 사건 시점에만 앞당겨 보입니다.
    /// </summary>
    internal sealed class CombatMeteorLandPiece : ICombatPresentationPiece
    {
        private readonly ICombatMeteorField _meteor;
        private readonly MeteorFootprint _footprint;
        private readonly FieldGridMapper _mapper;

        internal CombatMeteorLandPiece(ICombatMeteorField meteor, MeteorFootprint footprint, FieldGridMapper mapper)
        {
            _meteor = meteor ?? throw new ArgumentNullException(nameof(meteor));
            _footprint = footprint ?? throw new ArgumentNullException(nameof(footprint));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        public bool IsEnded { get; private set; }

        public void Begin(CombatPieceContext context)
        {
            _meteor.ClearWarning(_footprint, _mapper);
            _meteor.AddFlame(_footprint, _mapper);
            IsEnded = true;
        }

        public void Tick(float deltaTime)
        {
        }

        public void Cancel()
        {
        }
    }
}
