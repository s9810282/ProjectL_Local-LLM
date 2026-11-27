using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaChain.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 직전 접촉 위치부터 다음 접촉까지 머리를 뻗습니다. 꼬리 회수는 정산 조각만 맡습니다.
    /// 발동의 첫 조각은 뻗기 전에 머리가 제자리에서 도는 대기 시간을 먼저 보냅니다(회전 자체는 머리 연출 컴포넌트가 그림).
    /// 머리가 마지막 칸에 닿으면 벽에 박히듯 조금 더 파고들고, 뻗은 채 멈춘 동안 팽팽한 사슬이 떨다가 잦아듭니다.
    /// 회수는 청소기 선처럼 점점 빨라지며 빨려 들어가고, 그동안 몸통이 고리 하나하나 출렁이며 머리는 감아들이듯 반대로 돌고, 끝에 스냅을 알립니다.
    /// </summary>
    internal sealed class CombatLavaChainMovePiece : ICombatPresentationPiece
    {
        // 회수 시간 중 이 비율 동안 출렁임이 0에서 최대로 붙습니다. 당기는 순간 꼬리가 확 휘둘리게 짧게 둡니다.
        private const float WhipRampRatio = .12f;
        // 멈춤 시간 중 이 비율 동안 떨림이 0에서 최대로 붙습니다. 박힌 직후 바로 떨리되, 곧던 줄이 첫 프레임에 튀어 보이지 않게 아주 짧게 둡니다.
        private const float TwangAttackRatio = .08f;

        private readonly FieldLavaChainMotion _motion;
        private readonly LavaChainRetractFeel _feel;
        private readonly float _target;
        private readonly bool _retract;
        private readonly float _headSpeed;
        private readonly float _start;
        private readonly float _windupSeconds;
        private readonly float _headSeconds;
        private readonly float _holdSeconds;
        private readonly float _retractSeconds;
        private float _elapsed;
        private bool _ended;

        /// <param name="windupSeconds">뻗기 전 제자리 회전 시간입니다. 발동의 첫 조각만 0보다 큰 값을 받습니다. 앞으로 뻗지 않는 조각이면 쓰지 않습니다.</param>
        internal CombatLavaChainMovePiece(FieldLavaChainMotion motion, float target, bool retract,
            float windupSeconds, float extendSpeed, float retractSpeed, float retractHoldSeconds, LavaChainRetractFeel feel)
        {
            _motion = motion;
            _feel = feel ?? throw new ArgumentNullException(nameof(feel));
            _start = motion.HeadDistance;
            _target = target;
            _retract = retract;
            _windupSeconds = target > _start ? windupSeconds : 0f;
            _headSpeed = target >= _start ? extendSpeed : retractSpeed;
            _headSeconds = Mathf.Abs(target - _start) / _headSpeed;
            // 몸통이 없으면(제자리) 멈춤 없이 바로 닫습니다. 회수 시간은 평균 속도로 정하고 곡선만 입힙니다.
            bool hasBody = retract && target > 0f;
            _holdSeconds = hasBody ? retractHoldSeconds : 0f;
            _retractSeconds = hasBody ? target / retractSpeed : 0f;
        }

        public bool IsEnded => _ended || _motion.Closed;

        public void Begin(CombatPieceContext context) => Tick(0f);

        public void Tick(float deltaTime)
        {
            if (IsEnded) return;
            _elapsed += deltaTime;
            if (_elapsed < _windupSeconds)
            {
                // 머리는 출발 자리에 둔 채 돌기만 합니다. 대기가 끝난 다음 프레임부터 전진 속도로 뻗습니다.
                _motion.MarkDrilling();
                _motion.PoseFlight(_start, _target);
                return;
            }
            float elapsed = _elapsed - _windupSeconds;
            if (elapsed < _headSeconds)
            {
                float distance = Mathf.MoveTowards(_start, _target, elapsed * _headSpeed);
                if (_retract && _target < _start)
                    _motion.PoseArrived(distance, 0f, elapsed);
                else
                    _motion.PoseFlight(distance, _target);
                return;
            }

            if (!_retract)
            {
                // 완료 콜백이 다음 이동·피격을 열기 전에 정확한 접촉 자세를 남깁니다.
                _motion.PoseFlight(_target, _target);
                _ended = true;
                return;
            }

            float holdElapsed = elapsed - _headSeconds;
            // 진입이 막혀 머리가 뒤로 돌아오는 경우에는 전진이 끝난 순간부터 이미 식고 있습니다.
            float sinceArrival = _target < _start ? elapsed : holdElapsed;
            if (holdElapsed < _holdSeconds)
            {
                // 뻗은 채 멈춤: 머리가 박힌 충격으로 팽팽한 사슬이 떨고, 멈춤이 끝날 때까지 잦아들어 곧은 줄에서 회수를 시작합니다.
                float held = holdElapsed / _holdSeconds;
                float fade = 1f - held;
                _motion.PoseArrived(_target, 0f, sinceArrival,
                    FieldLavaChainSway.Twanging(Mathf.Clamp01(held / TwangAttackRatio) * fade * fade, holdElapsed),
                    Impale(holdElapsed, 0f));
                return;
            }
            float retractElapsed = holdElapsed - _holdSeconds;
            if (retractElapsed >= _retractSeconds)
            {
                // 마지막 고리가 머리로 들어갑니다. 머리 튕김 등 스냅 연출을 알리고 닫습니다.
                _motion.Snap();
                return;
            }
            // 빠르기 변화는 진행 곡선이 정합니다(기본: 처음엔 느리다가 점점 빨라져 빨려 들어감).
            float t = retractElapsed / _retractSeconds;
            _motion.MarkWinding();
            _motion.PoseArrived(_target, _target * _feel.Progress(t), sinceArrival,
                FieldLavaChainSway.Whipping(Mathf.Clamp01(t / WhipRampRatio), retractElapsed),
                Impale(holdElapsed, retractElapsed));
        }

        // 머리가 마지막 칸에 닿은 뒤 진행 방향으로 더 파고든 거리입니다(보이는 자리만, Core의 머리 칸은 그대로).
        // 닿자마자 빠르게 박혀 멈춤 동안 박혀 있다가, 회수를 시작하며 당겨져 빠져나옵니다. 멈춤 시간이 0이어도 같은 식으로 박혔다 빠집니다.
        private float Impale(float sinceArrival, float sinceRetract)
        {
            if (_feel.ImpaleDepth <= 0f) return 0f;
            // 박힐 때는 처음이 가장 빠르고 끝에서 멎습니다(쾅 박히는 느낌).
            float remaining = _feel.ImpaleSeconds > 0f ? 1f - Mathf.Clamp01(sinceArrival / _feel.ImpaleSeconds) : 0f;
            float driven = 1f - remaining * remaining * remaining;
            // 빠질 때는 버티다가 확 뽑힙니다. 회수가 그보다 짧으면 회수 시간 안에 다 빠집니다.
            float releaseSeconds = Mathf.Min(_feel.ImpaleReleaseSeconds, _retractSeconds);
            float released = releaseSeconds > 0f ? Mathf.Clamp01(sinceRetract / releaseSeconds) : (sinceRetract > 0f ? 1f : 0f);
            return _feel.ImpaleDepth * driven * (1f - released * released);
        }

        public void Cancel()
        {
            if (!IsEnded) _motion.Close();
        }
    }
}
