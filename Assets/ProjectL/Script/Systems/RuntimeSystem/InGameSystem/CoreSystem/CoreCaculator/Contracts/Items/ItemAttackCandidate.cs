using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items
{
    public sealed class ItemAttackCandidate
    {
        public EntityId TargetId { get; }
        public CellCoord AnchorAtDelivery { get; }
        public int ActualHealthLoss { get; }

        public ItemAttackCandidate(EntityId targetId, CellCoord anchorAtDelivery)
            : this(targetId, anchorAtDelivery, 0)
        {
        }

        public ItemAttackCandidate(EntityId targetId, CellCoord anchorAtDelivery, int actualHealthLoss)
        {
            if (targetId.IsEmpty) throw new ArgumentException("피격 대상 ID가 필요합니다.", nameof(targetId));
            if (actualHealthLoss < 0) throw new ArgumentOutOfRangeException(nameof(actualHealthLoss));
            TargetId = targetId;
            AnchorAtDelivery = anchorAtDelivery;
            ActualHealthLoss = actualHealthLoss;
        }
    }
}
