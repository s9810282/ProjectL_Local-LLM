using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.Completion
{
    /// <summary>제어 입자를 제외한 파괴 효과의 실제 입자와 남은 방출을 관찰합니다. 재생이나 자원 반환은 하지 않습니다.</summary>
    internal sealed class StageNodeBreakParticles
    {
        private readonly struct ParticleTrack
        {
            internal ParticleTrack(ParticleSystem system, bool waitForSystemStop, float lastBurstTime)
            {
                System = system;
                WaitForSystemStop = waitForSystemStop;
                LastBurstTime = lastBurstTime;
            }

            internal ParticleSystem System { get; }
            internal bool WaitForSystemStop { get; }
            internal float LastBurstTime { get; }
        }

        private readonly List<ParticleSystem> _systems = new();
        private readonly List<ParticleTrack> _tracks = new();

        internal void Capture(Transform effectRoot)
        {
            if (effectRoot == null) throw new ArgumentNullException(nameof(effectRoot));
            Clear();
            ParticleSystem control = effectRoot.GetComponent<ParticleSystem>();
            ParticleSystemRenderer renderer = effectRoot.GetComponent<ParticleSystemRenderer>();
            if (control == null || renderer == null || renderer.enabled)
                throw new InvalidOperationException("[StageNodeBreakParticles] 파괴 효과 루트에는 Renderer가 꺼진 제어 ParticleSystem이 필요합니다.");

            effectRoot.GetComponentsInChildren(true, _systems);
            foreach (ParticleSystem system in _systems)
            {
                if (system == control) continue;
                bool burstOnly = TryGetLastBurstTime(system, out float lastBurstTime);
                _tracks.Add(new ParticleTrack(system, !burstOnly, lastBurstTime));
            }
            _systems.Clear();
            if (_tracks.Count == 0)
                throw new InvalidOperationException("[StageNodeBreakParticles] 파괴 효과에 관찰할 자식 ParticleSystem이 없습니다.");
        }

        internal bool IsComplete
        {
            get
            {
                if (_tracks.Count == 0)
                    throw new InvalidOperationException("[StageNodeBreakParticles] 재생별 입자 관찰이 준비되지 않았습니다.");
                foreach (ParticleTrack track in _tracks)
                {
                    ParticleSystem system = track.System;
                    if (system == null)
                        throw new InvalidOperationException("[StageNodeBreakParticles] 효과 반환 전에 관찰 중인 ParticleSystem이 사라졌습니다.");
                    if (!system.gameObject.activeInHierarchy) continue;
                    if (track.WaitForSystemStop)
                    {
                        if (system.IsAlive(false)) return false;
                        continue;
                    }
                    if (system.particleCount > 0 || system.isPaused) return false;
                    // Burst 전의 빈 프레임을 완료로 보지 않습니다. 방출 뒤에는 빈 Duration을 기다리지 않습니다.
                    if (system.isPlaying && system.time <= track.LastBurstTime) return false;
                }
                return true;
            }
        }

        internal void Clear()
        {
            _systems.Clear();
            _tracks.Clear();
        }

        private static bool TryGetLastBurstTime(ParticleSystem system, out float lastBurstTime)
        {
            lastBurstTime = -1f;
            ParticleSystem.MainModule main = system.main;
            ParticleSystem.EmissionModule emission = system.emission;
            // 복합 효과는 Unity의 종료 판정을 사용해 지연 방출·잔여 Trail 등을 보존합니다.
            if (main.loop || !IsZero(main.startDelay) || system.trails.enabled || system.subEmitters.enabled)
                return false;
            if (!emission.enabled) return true;
            if (!IsZero(emission.rateOverTime) || !IsZero(emission.rateOverDistance)) return false;

            for (int i = 0; i < emission.burstCount; i++)
            {
                ParticleSystem.Burst burst = emission.GetBurst(i);
                if (burst.probability <= 0f) continue;
                if (burst.cycleCount == 0) return false;
                float last = burst.time + burst.repeatInterval * (burst.cycleCount - 1);
                if (!float.IsFinite(last)) return false;
                lastBurstTime = Mathf.Max(lastBurstTime, last);
            }
            return true;
        }

        private static bool IsZero(ParticleSystem.MinMaxCurve curve) =>
            (curve.mode == ParticleSystemCurveMode.Constant && curve.constant == 0f) ||
            (curve.mode == ParticleSystemCurveMode.TwoConstants && curve.constantMin == 0f && curve.constantMax == 0f);
    }
}
