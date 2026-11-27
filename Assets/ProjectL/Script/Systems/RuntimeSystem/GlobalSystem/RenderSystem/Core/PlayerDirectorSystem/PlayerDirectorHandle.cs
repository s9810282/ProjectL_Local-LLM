using System;
using UnityEngine.Playables;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.PlayerDirectorSystem
{
    /// <summary>씬 연출을 제어하는 대여 핸들입니다. 복사본도 같은 대여 수명을 공유합니다.</summary>
    public readonly struct PlayerDirectorHandle : IDisposable
    {
        internal PlayerDirectorSystem Owner { get; }
        internal PlayerDirectorSlot Slot { get; }
        internal ulong Version { get; }

        internal PlayerDirectorHandle(PlayerDirectorSystem owner, PlayerDirectorSlot slot)
        {
            Owner = owner;
            Slot = slot;
            Version = slot.Version;
        }

        public void Play()
        {
            PlayableDirector director = RequireDirector();
            if (!director.isActiveAndEnabled || director.playableAsset == null)
            {
                throw new InvalidOperationException(
                    $"연출 '{director.name}' 재생에는 활성 PlayableDirector와 Playable Asset이 필요합니다.");
            }

            director.GetComponent<IPlayerDirectorPreparation>()?.Prepare(director);
            director.Play();
        }

        public void Stop() => RequireDirector().Stop();

        internal bool IsPlaying => RequireDirector().state == PlayState.Playing;

        /// <summary>재생 상태를 유지하고 핸들을 반납합니다.</summary>
        public void Dispose() => Owner?.ReturnHandle(this);

        private PlayableDirector RequireDirector()
        {
            if (Slot == null || Slot.Version != Version || Slot.Director == null)
            {
                throw new ObjectDisposedException(nameof(PlayerDirectorHandle),
                    "반납되었거나 씬 연결이 해제된 연출 핸들입니다.");
            }

            return Slot.Director;
        }
    }

    /// <summary>고정 씬 참조와 재생 직전 대상의 연결 시점을 구분합니다.</summary>
    internal interface IPlayerDirectorPreparation
    {
        void BindScene(PlayableDirector director);
        void Prepare(PlayableDirector director);
    }

    /// <summary>버전으로 이전 핸들과 새 대여를 구별하는 풀 항목입니다.</summary>
    internal sealed class PlayerDirectorSlot
    {
        internal PlayableDirector Director { get; private set; }
        internal ulong Version { get; private set; }

        internal void Bind(PlayableDirector director)
        {
            Version++;
            Director = director;
        }

        internal void Clear() => Director = null;
    }
}
