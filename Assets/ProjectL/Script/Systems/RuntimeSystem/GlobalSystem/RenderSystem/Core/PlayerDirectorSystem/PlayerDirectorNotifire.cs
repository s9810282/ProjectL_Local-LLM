using UnityEngine;
using UnityEngine.Playables;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.PlayerDirectorSystem
{
    public enum PlayerDirectorKey
    {
        None = 0,
        Stage1BossIntro = 1,
        Stage2BossIntro = 2
    }

    /// <summary>같은 오브젝트의 PlayableDirector를 씬 연출 키에 연결합니다.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayableDirector))]
    public sealed class PlayerDirectorNotifire : MonoBehaviour
    {
        [SerializeField] private PlayerDirectorKey key;

        public PlayerDirectorKey Key => key;

        private void Reset()
        {
            GetComponent<PlayableDirector>().playOnAwake = false;
        }
    }
}
