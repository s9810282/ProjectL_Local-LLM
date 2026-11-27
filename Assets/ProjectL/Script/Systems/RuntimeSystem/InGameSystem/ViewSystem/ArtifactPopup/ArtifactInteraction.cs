using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.BufferSystems.ArtifactView;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>선택·임시 회전과 후보 좌표만 소유합니다. 확정 상태·배치 규칙은 Core 소유입니다.</summary>
    internal sealed class ArtifactInteraction
    {
        internal bool IsDragging { get; private set; }
        internal bool IsPlaced { get; private set; }
        internal int ArtifactId { get; private set; }
        internal int InstanceId { get; private set; }
        internal CellCoord Anchor { get; private set; }
        internal Rotation4 Rotation { get; private set; }
        internal uint Revision { get; private set; }
        internal bool HasCandidate { get; private set; }
        private bool _previewDirty;

        internal void BeginPool(int artifactId, Rotation4 rotation)
        {
            Cancel();
            IsDragging = true;
            ArtifactId = artifactId;
            Rotation = rotation;
        }

        internal void BeginPlaced(int artifactId, int instanceId, Rotation4 rotation)
        {
            BeginPool(artifactId, rotation);
            IsPlaced = true;
            InstanceId = instanceId;
        }

        internal void SetCandidate(CellCoord anchor, bool usable)
        {
            if (!IsDragging) return;
            if (HasCandidate == usable && (!usable || Anchor == anchor)) return;
            HasCandidate = usable;
            Anchor = anchor;
            InvalidateCandidate();
        }

        internal void Rotate(int steps)
        {
            if (!IsDragging) return;
            // 포인터의 피벗을 기준으로 후보 앵커를 다시 구하고, 점유·충돌 판정은 Core 답을 사용합니다.
            Rotation = (Rotation4)(((int)Rotation + steps % 4 + 4) % 4);
            InvalidateCandidate();
        }

        private void InvalidateCandidate()
        {
            Revision++;
            _previewDirty = true;
        }

        internal bool TryTakePreview(out ArtifactViewPreviewData request)
        {
            request = default;
            if (!IsDragging || !HasCandidate || !_previewDirty) return false;
            _previewDirty = false;
            request = IsPlaced
                ? ArtifactViewPreviewData.Move(InstanceId, Anchor, Rotation)
                : ArtifactViewPreviewData.Place(ArtifactId, Anchor, Rotation);
            return true;
        }

        internal ArtifactViewCommandData? Release(bool overBoard, bool overReturnArea)
        {
            if (!IsDragging) return null;
            ArtifactViewCommandData? request = null;
            if (overReturnArea && IsPlaced) request = ArtifactViewCommandData.Return(InstanceId);
            else if (overBoard && HasCandidate)
                request = IsPlaced ? ArtifactViewCommandData.Move(InstanceId, Anchor, Rotation)
                    : ArtifactViewCommandData.Place(ArtifactId, Anchor, Rotation);
            Cancel();
            return request;
        }

        internal void Cancel()
        {
            IsDragging = false;
            IsPlaced = false;
            ArtifactId = InstanceId = 0;
            Anchor = CellCoord.Zero;
            Rotation = Rotation4.R0;
            HasCandidate = _previewDirty = false;
            Revision++;
        }
    }
}
