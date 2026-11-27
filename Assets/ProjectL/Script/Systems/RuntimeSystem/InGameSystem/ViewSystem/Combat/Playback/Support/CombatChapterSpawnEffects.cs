using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.CombatPresentationSettings.Item;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 이번 전투 챕터의 소환 이펙트입니다(2026-11-21 사용자 "챕터 별 소환 이펙트 세팅"). 줄의 원본은 View DB 설정 표(<see cref="CombatChapterSpawnEffect"/>)이고,
    /// 표시 설치 때 지금 챕터(맵 키)를 받아 그 줄 하나를 고릅니다(<see cref="BindChapter"/>). 보스 소환·Nexus 증원·전투 진입 때 적 등장 조립이
    /// 같은 입구(<see cref="AddTo"/>)로 올라오기 시작하는 순간 이펙트 조각을 더합니다. 조각은 기다리지 않아 등장 시간은 그대로입니다.
    /// </summary>
    internal sealed class CombatChapterSpawnEffects
    {
        private readonly IReadOnlyList<CombatChapterSpawnEffect> _rows;
        private readonly float _defaultEndSeconds;
        private readonly CombatEffectWindow _effects;
        private readonly IAudioSystemService _audio;
        private readonly Action _playEnemyAppearance;
        private CombatChapterSpawnEffect _current;
        private bool _hasChapter;

        /// <param name="rows">설정 표의 챕터별 줄입니다. 표가 만들 때 검사했습니다.</param>
        /// <param name="defaultEndSeconds">줄의 끝 시간이 0일 때 쓰는 시간입니다(소환 연출의 올라오는 시간).</param>
        internal CombatChapterSpawnEffects(IReadOnlyList<CombatChapterSpawnEffect> rows, float defaultEndSeconds, CombatEffectWindow effects,
            IAudioSystemService audio)
        {
            _rows = rows ?? throw new ArgumentNullException(nameof(rows));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            _defaultEndSeconds = defaultEndSeconds;
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _playEnemyAppearance = () => _audio.Play(UnitEvent.EnemyAppear);
        }

        /// <summary>지금 챕터의 줄을 고릅니다. 그 맵 키 줄이 없으면(또는 0이면) 이펙트 없이 등장합니다.</summary>
        internal void BindChapter(int mapKey)
        {
            _current = null;
            _hasChapter = mapKey > 0;
            if (_hasChapter)
                _audio.SetPreset(UnitEvent.EnemyAppear, mapKey - 1);
            for (int i = 0; i < _rows.Count; i++)
                if (_rows[i].MapKey == mapKey)
                {
                    _current = _rows[i];
                    return;
                }
        }

        /// <summary>
        /// 고른 줄이 있으면 <paramref name="unit"/>이 올라오기 시작하는 시각(<paramref name="riseStartSeconds"/>, 조립 시작 기준) + 줄의 지연에
        /// 이펙트 조각을 더합니다. 기다리지 않는 조각입니다.
        /// </summary>
        internal void AddTo(CombatComposition composition, EntityId unit, float riseStartSeconds, bool isEnemy = true)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (isEnemy && _hasChapter)
                composition.Add(new CombatInvokePiece(_playEnemyAppearance), CombatPieceStart.AtStart(riseStartSeconds), waits: false);
            CombatChapterSpawnEffect row = _current;
            if (row == null) return;
            float end = row.EndSeconds > 0f ? row.EndSeconds : _defaultEndSeconds;
            composition.Add(new SpawnEffectPiece(_effects, unit, row.Effect, row.PositionOffset, Quaternion.Euler(row.RotationOffset), end),
                CombatPieceStart.AtStart(riseStartSeconds + row.DelaySeconds), waits: false);
        }

        /// <summary>시작 순간 그 유닛 칸 바닥에 이펙트를 내고 바로 끝나는 조각입니다. 유닛을 따라가지 않고, 끝 시간에 창구가 거둡니다.</summary>
        private sealed class SpawnEffectPiece : ICombatPresentationPiece
        {
            private readonly CombatEffectWindow _effects;
            private readonly EntityId _unit;
            private readonly EffectType _effect;
            private readonly Vector3 _offset;
            private readonly Quaternion _rotation;
            private readonly float _endSeconds;

            internal SpawnEffectPiece(CombatEffectWindow effects, EntityId unit, EffectType effect, Vector3 offset, Quaternion rotation, float endSeconds)
            {
                _effects = effects;
                _unit = unit;
                _effect = effect;
                _offset = offset;
                _rotation = rotation;
                _endSeconds = endSeconds;
            }

            public bool IsEnded { get; private set; }

            public void Begin(CombatPieceContext context)
            {
                IsEnded = true;
                // 올라오는 동안 몸은 바닥 아래에 있지만, 칸 바닥 높이로 맞춘 위치를 씁니다. 표시가 없으면 내지 않습니다.
                Vector3? surface = _effects.SurfacePositionOf(_unit);
                if (!surface.HasValue) return;
                _effects.Play(_effect, new Pose(surface.Value + _offset, _rotation), CombatEffectPlacement.ForSeconds(_endSeconds));
            }

            public void Tick(float deltaTime)
            {
            }

            public void Cancel()
            {
            }
        }
    }
}
