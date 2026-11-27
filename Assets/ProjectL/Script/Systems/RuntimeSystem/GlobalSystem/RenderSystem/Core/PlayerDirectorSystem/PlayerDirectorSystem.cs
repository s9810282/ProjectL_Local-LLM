using System;
using System.Collections.Generic;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Framework.Utility;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.LoadingSystem;
using ProjectL.Systems.ServiceKeys.Runtime;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.PlayerDirectorSystem
{
    public interface IPlayerDirectorSystemService : IServiceModule
    {
        PlayerDirectorHandle GetHandle(PlayerDirectorKey key);
        void ReturnHandle(PlayerDirectorHandle handle);
    }

    internal sealed class PlayerDirectorSystem :
        IPlayerDirectorSystemService,
        IExportSystemServices,
        ISystemBindScene,
        ISystemPostBindService,
        ISystemShutdown
    {
        private readonly CustomPool<PlayerDirectorSlot> _pool =
            new(new PoolContext<PlayerDirectorSlot>(() => new PlayerDirectorSlot(), 0));
        private readonly HashSet<PlayerDirectorSlot> _rented = new();
        private Dictionary<PlayerDirectorKey, PlayableDirector> _directors = new();

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<IPlayerDirectorSystemService>(this);
            sink.AddModule(this);
        }

        public void PostBindService(ISystemServiceStoreReader systemServiceResolver)
        {
            var loading = systemServiceResolver.GetService(SystemGroupsService.Global).LodingServiceCommand;
            loading.LodingRegisterService.RegisterAfterLoad(new LodingNode(10, BindScene));
        }

        public void BindScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            var next = new Dictionary<PlayerDirectorKey, PlayableDirector>();

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var notifire in root.GetComponentsInChildren<PlayerDirectorNotifire>(true))
                {
                    PlayerDirectorKey key = notifire.Key;
                    if (key == PlayerDirectorKey.None || !Enum.IsDefined(typeof(PlayerDirectorKey), key))
                    {
                        throw new InvalidOperationException(
                            $"씬 '{scene.name}'의 '{notifire.name}'에 유효한 연출 키를 지정하세요. 현재 값: {key}");
                    }

                    if (!notifire.TryGetComponent<PlayableDirector>(out var director))
                    {
                        throw new InvalidOperationException(
                            $"씬 '{scene.name}'의 '{notifire.name}'에 연출 '{key}'의 PlayableDirector가 없습니다.");
                    }

                    if (!next.TryAdd(key, director))
                    {
                        throw new InvalidOperationException(
                            $"씬 '{scene.name}'에서 '{next[key].name}'와 '{notifire.name}'의 연출 키 '{key}'가 중복됩니다.");
                    }
                }
            }

            foreach (PlayableDirector director in next.Values)
                director.GetComponent<IPlayerDirectorPreparation>()?.BindScene(director);

            ReleaseHandles();
            _directors = next;
        }

        public PlayerDirectorHandle GetHandle(PlayerDirectorKey key)
        {
            if (!_directors.TryGetValue(key, out var director))
            {
                throw new KeyNotFoundException($"현재 씬에 등록된 연출 '{key}'가 없습니다.");
            }

            if (director == null)
            {
                throw new InvalidOperationException($"연출 '{key}'의 PlayableDirector가 제거되었습니다.");
            }

            PlayerDirectorSlot slot = _pool.Get();
            slot.Bind(director);
            _rented.Add(slot);
            return new PlayerDirectorHandle(this, slot);
        }

        public void ReturnHandle(PlayerDirectorHandle handle)
        {
            PlayerDirectorSlot slot = handle.Slot;
            if (handle.Owner == this && slot.Version == handle.Version && _rented.Remove(slot))
            {
                ReturnSlot(slot);
            }
        }

        public void Shutdown()
        {
            ReleaseHandles();
            _directors.Clear();
        }

        private void ReleaseHandles()
        {
            foreach (var slot in _rented)
            {
                ReturnSlot(slot);
            }

            _rented.Clear();
        }

        private void ReturnSlot(PlayerDirectorSlot slot)
        {
            slot.Clear();
            _pool.Return(slot);
        }
    }
}
