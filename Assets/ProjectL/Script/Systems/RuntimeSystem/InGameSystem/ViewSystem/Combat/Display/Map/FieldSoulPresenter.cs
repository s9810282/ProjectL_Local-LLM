using System;
using System.Collections.Generic;
using ProjectL.Framework.Utility;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.SoulField.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>Core가 발급한 영혼 ID마다 불꽃 하나를 표시하고 수집·만료한 몸은 풀로 돌려보낸다.</summary>
    internal sealed class FieldSoulPresenter
    {
        private readonly Transform _parent;
        private readonly SoulFieldVisualData _settings;
        private readonly CustomPool<Transform> _pool;
        private readonly Dictionary<long, Transform> _active = new();
        private readonly HashSet<long> _wanted = new();
        private readonly List<long> _removed = new();
        private readonly List<CombatSoulRemovalPiece> _retiring = new();
        private Transform _root;
        private bool _released;

        internal FieldSoulPresenter(Transform parent, SoulFieldVisualData settings)
        {
            _parent = parent != null ? parent : throw new ArgumentNullException(nameof(parent));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _pool = new CustomPool<Transform>(new PoolContext<Transform>(Create, 0));
        }

        internal void Sync(SoulFieldSnapshot field, FieldGridMapper mapper)
        {
            Reconcile(field, mapper, null, false);
        }

        internal CombatComposition Present(CombatSoulEvent fact, FieldGridMapper mapper, bool overlap)
        {
            Sync(fact.Field.Expected, mapper);
            return Reconcile(fact.Field.Final, mapper, fact, overlap);
        }

        private CombatComposition Reconcile(SoulFieldSnapshot field, FieldGridMapper mapper, CombatSoulEvent fact, bool overlap)
        {
            if (_released) throw new InvalidOperationException("해제한 영혼 표시는 갱신할 수 없습니다.");
            if (field == null) throw new ArgumentNullException(nameof(field));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));

            _wanted.Clear();
            foreach (SoulFieldFacts soul in field.Entries)
            {
                if (!mapper.IsInside(soul.Cell))
                    throw new InvalidOperationException($"영혼 {soul.Id}의 칸 {soul.Cell}이 전장 밖입니다.");
                _wanted.Add(soul.Id);
            }
            _removed.Clear();
            foreach (long id in _active.Keys)
                if (!_wanted.Contains(id)) _removed.Add(id);

            CombatComposition composition = null;
            foreach (long id in _removed)
            {
                Transform body = _active[id];
                bool collected = fact != null && Contains(fact.ConsumedIds, id);
                float seconds = fact == null ? 0f : collected ? _settings.CollectSeconds : _settings.RemoveSeconds;
                Vector3 target = collected && seconds > 0f ? CollectorPosition(fact, mapper) : body.position;
                _active.Remove(id);
                if (seconds == 0f)
                {
                    Return(body);
                    continue;
                }

                var piece = new CombatSoulRemovalPiece(body, target, seconds, FinishRemoval);
                _retiring.Add(piece);
                composition ??= overlap ? CombatComposition.ForAccent() : CombatComposition.ForFieldAction();
                composition.Add(piece, CombatPieceStart.AtStart(), waits: true);
            }
            foreach (SoulFieldFacts soul in field.Entries)
            {
                bool rented = !_active.TryGetValue(soul.Id, out Transform body);
                if (rented)
                {
                    body = _pool.Get();
                    _active.Add(soul.Id, body);
                    body.localScale = _settings.Prefab.transform.localScale;
                }
                body.SetPositionAndRotation(Position(mapper, soul.Cell, _settings.FieldHeight),
                    mapper.RotationToWorld(Rotation4.R0) * _settings.Prefab.transform.localRotation);
                if (rented)
                {
                    body.gameObject.SetActive(true);
                    if (body.TryGetComponent(out ParticleSystem particles)) particles.Play(true);
                }
            }
            return composition;
        }

        private Vector3 CollectorPosition(CombatSoulEvent fact, FieldGridMapper mapper)
        {
            if (fact.Characters != null)
                foreach (CharacterStateChange change in fact.Characters.Characters)
                    if (change.Final.EntityId == fact.CollectorId && change.Final.Anchor is CellCoord cell)
                        return Position(mapper, cell, _settings.CollectorHeight);
            throw new InvalidOperationException($"영혼 수집자 {fact.CollectorId}의 도착 칸이 없습니다.");
        }

        private static Vector3 Position(FieldGridMapper mapper, CellCoord cell, float height) =>
            mapper.CellSurfaceToWorld(cell) + mapper.WorldUp * (mapper.WorldCellWidth * height);

        private static bool Contains(IReadOnlyList<long> ids, long id)
        {
            for (int i = 0; i < ids.Count; i++)
                if (ids[i] == id) return true;
            return false;
        }

        private Transform Create()
        {
            if (_root == null)
            {
                _root = new GameObject("FieldSouls").transform;
                _root.SetParent(_parent, false);
            }
            GameObject instance = Object.Instantiate(_settings.Prefab, _root, false);
            instance.SetActive(false);
            return instance.transform;
        }

        private void Return(Transform body)
        {
            if (body == null) return;
            if (body.TryGetComponent(out ParticleSystem particles))
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            body.gameObject.SetActive(false);
            _pool.Return(body);
        }

        private void FinishRemoval(CombatSoulRemovalPiece piece)
        {
            if (_retiring.Remove(piece)) Return(piece.Body);
        }

        internal void Clear()
        {
            while (_retiring.Count != 0) _retiring[_retiring.Count - 1].Cancel();
            foreach (Transform body in _active.Values) Return(body);
            _active.Clear();
            _wanted.Clear();
            _removed.Clear();
        }

        internal void Release()
        {
            if (_released) return;
            _released = true;
            Clear();
            if (_root == null) return;
            _root.gameObject.SetActive(false);
            if (Application.isPlaying) Object.Destroy(_root.gameObject);
            else Object.DestroyImmediate(_root.gameObject);
            _root = null;
        }
    }
}
