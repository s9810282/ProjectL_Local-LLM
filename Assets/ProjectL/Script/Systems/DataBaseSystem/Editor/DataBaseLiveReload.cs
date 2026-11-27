#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using ProjectL.Framework.DataBase;
using ProjectL.Framework.SystemBase;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.DataBaseSystem.Editor
{
    /// <summary>
    /// 재생 중 DB 입력 SO를 고치면 같은 재생에 반영합니다(DB SO 실시간 반영 설계 LR1~LR5, 계획 Ta.3). 에디터 전용이고 빌드에는 없습니다.
    /// </summary>
    /// <remarks>
    /// 판 번호 둘을 냅니다(2026-11-17 사용자 결정 "둘로 나눔" — 계획 TP-1의 "판 번호 하나"를 바꿈, 계획 §7.2).
    /// <list type="bullet">
    /// <item><see cref="ViewEditRevision"/>: View 입력 SO(DB 밖 카메라 설정 포함)가 바뀐 에디터 프레임마다 1 오릅니다. 끄는 동안 바로 보이는 가벼운 다시 적용(필드 색·카메라)이 봅니다.</item>
    /// <item><see cref="ViewRevision"/>: 마지막 바뀜에서 <see cref="SettleSeconds"/>초 뒤 View 표를 바꿔 끼웠을 때 1 오릅니다. 표시 다시 세우기가 봅니다.</item>
    /// </list>
    /// 다시 읽기는 부트와 같은 길(넘겨받은 DB 생성 함수)로 후보 DB를 만들고, 산 표의 안을 후보 표 것으로 바꿔 끼웁니다(<see cref="DataBaseTableSwap"/>).
    /// InGame 표도 같은 때 바꿔 끼우지만 판 번호는 내지 않습니다(받는 쪽이 View뿐, 계획 TP-15). Render 표는 바꾸지 않습니다(Q-LR6 A).
    /// DB에 들어 있지 않은 SO(카메라 설정 등)만 바뀌면 후보 DB를 만들지 않습니다. 후보 DB를 만들지 못하면 산 표를 그대로 두고 같은 경고는 한 번만 냅니다(Q-LR4 A).
    /// </remarks>
    internal static class DataBaseLiveReload
    {
        /// <summary>마지막 바뀜에서 이만큼 지나야 다시 읽습니다. 기다림은 이 한 곳에만 둡니다(계획 TP-4).</summary>
        internal const double SettleSeconds = 0.25;

        private const string LogPrefix = "[DB 실시간 반영]";

        private static Session _session;

        /// <summary>View 입력 SO가 바뀐 에디터 프레임마다 1 오릅니다. 재생을 시작할 때 0입니다.</summary>
        internal static int ViewEditRevision { get; private set; }

        /// <summary>View 표를 새 값으로 바꿔 끼울 때마다 1 오릅니다. 재생을 시작할 때 0입니다.</summary>
        internal static int ViewRevision { get; private set; }

        // 도메인을 다시 읽지 않고 재생을 다시 시작해도 지난 재생의 구독·판 번호가 남지 않게 한다(계획 TP-17, 선례 GameBootstrap.ResetActiveInstance).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlay()
        {
            End();
            ViewEditRevision = 0;
            ViewRevision = 0;
        }

        /// <summary>
        /// 이번 재생의 산 DB(<paramref name="live"/>)에 실시간 반영을 겁니다. 재생 중이 아니면 아무것도 하지 않습니다.
        /// <paramref name="rebuild"/>는 부트가 쓴 DB 생성 함수입니다(DB 층은 Factory를 참조하지 않음, 계획 TP-5).
        /// </summary>
        internal static void Begin(DatabaseCatalogSO catalog, IServiceModule live, Func<DatabaseCatalogSO, IServiceModule> rebuild)
        {
            if (catalog == null)
                throw new ArgumentNullException(nameof(catalog));
            if (live == null)
                throw new ArgumentNullException(nameof(live));
            if (rebuild == null)
                throw new ArgumentNullException(nameof(rebuild));
            if (live is not IDataBaseQueryContext context)
                throw new InvalidOperationException($"{LogPrefix} 산 DB가 DB 조회 묶음이 아닙니다: {live.GetType().Name}.");
            if (!Application.isPlaying)
                return;

            End();
            ViewEditRevision = 0;
            ViewRevision = 0;
            _session = new Session(catalog, context, rebuild);
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        /// <summary>
        /// 마지막으로 바꿔 끼운 View 표를 바꾸기 전 값으로 되돌립니다(묶음 끝 검토 M1). 표시 다시 세우기가 새 값으로 조립하지 못했을 때
        /// 전투 View 조정자가 부르고, 그 뒤 옛 값으로 다시 세웁니다. 판 번호는 그대로 둡니다. SO를 다시 고치면 새로 다시 읽습니다.
        /// 되돌리는 것은 마지막 한 번의 바꿔 끼우기뿐입니다. 꺼져 있거나 되돌릴 기록이 없으면 거짓입니다.
        /// </summary>
        internal static bool TryRevertLastViewSwap() => _session != null && _session.TryRevertLastViewSwap();

        /// <summary>실시간 반영을 끕니다. 여러 번 불러도 됩니다.</summary>
        internal static void End()
        {
            if (_session == null)
                return;

            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            _session.Dispose();
            _session = null;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode)
                End();
        }

        private static void Tick()
        {
            Session session = _session;
            if (session == null)
                return;

            try
            {
                if ((session.Changes.TakeEditedGroups() & DataBaseInputGroups.View) != 0)
                    ViewEditRevision++;
                if (session.IsSettled() && session.Reload())
                    ViewRevision++;
            }
            catch (Exception exception)
            {
                Debug.LogException(new InvalidOperationException(
                    $"{LogPrefix} 다시 읽는 중 예외가 났습니다. 산 표 일부만 새 값일 수 있습니다(다음 재생에서 모두 맞춰짐).", exception));
            }
        }

        /// <summary>한 재생의 실시간 반영 상태입니다. 감지·DB 안 SO 판단·경고 기억을 갖습니다.</summary>
        private sealed class Session : IDisposable
        {
            private readonly DatabaseCatalogSO _catalog;
            private readonly IDataBaseQueryContext _live;
            private readonly Func<DatabaseCatalogSO, IServiceModule> _rebuild;
            // DB(카탈로그에서 닿는 것)에 들어 있는 SO다. null이면 아직 세지 않았다. 처음 보는 SO가 나올 때만 다시 센다.
            private HashSet<int> _inside;
            // 센 뒤 DB 밖으로 판단한 SO다(카메라 설정 등). DB를 다시 읽으면 비운다(그 사이 표에 넣었을 수 있어서).
            private readonly HashSet<int> _outside = new();
            private readonly HashSet<string> _noticedSkips = new();
            private string _lastFailure;
            private bool _renderNoticed;
            // 후보 DB를 만들지 못해 아직 반영하지 못한 그룹이다. 다음 다시 읽기에 합친다(묶음 끝 검토 M2).
            private DataBaseInputGroups _retryGroups;
            // 마지막으로 바꿔 끼운 View 표의 바꾸기 전 값이다. 표시 다시 세우기가 새 값으로 조립하지 못하면 되돌린다(묶음 끝 검토 M1).
            private DataBaseTableSwap.Undo _lastViewUndo;

            internal Session(DatabaseCatalogSO catalog, IDataBaseQueryContext live, Func<DatabaseCatalogSO, IServiceModule> rebuild)
            {
                _catalog = catalog;
                _live = live;
                _rebuild = rebuild;
                Changes.Start();
            }

            internal DataBaseInputChanges Changes { get; } = new();

            internal bool IsSettled() =>
                Changes.HasPending && EditorApplication.timeSinceStartup - Changes.LastChangeTime >= SettleSeconds;

            /// <summary>
            /// 모은 바뀜을 반영합니다. View 표를 바꿔 끼웠으면 참입니다.
            /// 지난번에 후보 DB를 만들지 못해 반영하지 못한 그룹도 함께 다시 읽습니다(묶음 끝 검토 M2). 그래서 잘못된 값을 고치는 바뀜이
            /// Render 쪽뿐이어도, 그동안 고친 InGame·View 값이 같이 반영됩니다.
            /// </summary>
            internal bool Reload()
            {
                DataBaseInputGroups groups = DatabaseGroupsOf(Changes.Take());
                if (groups == DataBaseInputGroups.None)
                    return false;
                if ((groups & DataBaseInputGroups.Render) != 0)
                    NoticeRenderOnce();

                DataBaseInputGroups reload = (groups | _retryGroups) & (DataBaseInputGroups.InGame | DataBaseInputGroups.View);
                if (reload == DataBaseInputGroups.None)
                    return false;

                IDataBaseQueryContext candidate;
                try
                {
                    candidate = _rebuild(_catalog) as IDataBaseQueryContext
                                ?? throw new InvalidOperationException("후보 DB가 DB 조회 묶음이 아닙니다.");
                }
                catch (Exception exception)
                {
                    _retryGroups = reload;
                    WarnFailureOnce(exception);
                    return false;
                }

                var skipped = new List<string>();
                int swapped = 0;
                if ((reload & DataBaseInputGroups.InGame) != 0)
                    swapped += DataBaseTableSwap.Swap(_live.InGameQuery, candidate.InGameQuery, skipped);
                if ((reload & DataBaseInputGroups.View) != 0)
                {
                    var undo = new DataBaseTableSwap.Undo();
                    swapped += DataBaseTableSwap.Swap(_live.ViewQuery, candidate.ViewQuery, skipped, undo);
                    _lastViewUndo = undo;
                }

                _retryGroups = DataBaseInputGroups.None;
                _lastFailure = null;
                _outside.Clear();
                LogReloaded(reload, swapped, skipped);
                return (reload & DataBaseInputGroups.View) != 0;
            }

            /// <summary>마지막으로 바꿔 끼운 View 표를 바꾸기 전 값으로 되돌립니다. 기록은 한 번만 씁니다. 기록이 없으면 거짓입니다.</summary>
            internal bool TryRevertLastViewSwap()
            {
                DataBaseTableSwap.Undo undo = _lastViewUndo;
                _lastViewUndo = null;
                if (undo == null)
                    return false;
                undo.Restore();
                return true;
            }

            public void Dispose()
            {
                _lastViewUndo = null;
                Changes.Stop();
            }

            private DataBaseInputGroups DatabaseGroupsOf(List<(int InstanceId, DataBaseInputGroups Groups)> changes)
            {
                DataBaseInputGroups groups = DataBaseInputGroups.None;
                bool counted = false;
                foreach ((int instanceId, DataBaseInputGroups changed) in changes)
                {
                    if (IsInDatabase(instanceId, ref counted))
                        groups |= changed;
                }

                return groups;
            }

            // 한 번 다시 읽을 때 많아야 한 번만 센다(counted).
            private bool IsInDatabase(int instanceId, ref bool counted)
            {
                if (_inside != null && _inside.Contains(instanceId))
                    return true;
                if (_inside != null && _outside.Contains(instanceId))
                    return false;
                if (!counted)
                {
                    CountInside();
                    counted = true;
                    if (_inside.Contains(instanceId))
                        return true;
                }

                _outside.Add(instanceId);
                return false;
            }

            // 메모리의 참조를 따라가므로 저장하지 않은 표 수정(새 항목 넣기)도 반영된다.
            private void CountInside()
            {
                _inside = new HashSet<int> { _catalog.GetInstanceID() };
                foreach (Object dependency in EditorUtility.CollectDependencies(new Object[] { _catalog }))
                {
                    if (dependency is ScriptableObject)
                        _inside.Add(dependency.GetInstanceID());
                }

                _outside.Clear();
            }

            private void WarnFailureOnce(Exception exception)
            {
                var reason = new StringBuilder();
                for (Exception current = exception; current != null; current = current.InnerException)
                {
                    if (reason.Length > 0)
                        reason.Append(" ← ");
                    reason.Append(current.GetType().Name).Append(": ").Append(current.Message);
                }

                string message = reason.ToString();
                if (message == _lastFailure)
                    return;

                _lastFailure = message;
                Debug.LogWarning($"{LogPrefix} 다시 읽지 못해 옛 값을 그대로 씁니다. 값을 고치면 다시 시도합니다.\n원인: {message}\n" +
                                 "Render 항목이 잘못돼도 실패합니다(Render 입력은 다음 재생부터 반영).");
            }

            private void NoticeRenderOnce()
            {
                if (_renderNoticed)
                    return;

                _renderNoticed = true;
                Debug.Log($"{LogPrefix} Render 입력은 재생 중 다시 읽지 않습니다(다음 재생부터 반영).");
            }

            private void LogReloaded(DataBaseInputGroups reload, int swapped, List<string> skipped)
            {
                var line = new StringBuilder(LogPrefix).Append(" 다시 읽음: ");
                if ((reload & DataBaseInputGroups.InGame) != 0)
                    line.Append("InGame");
                if ((reload & DataBaseInputGroups.View) != 0)
                    line.Append(reload == DataBaseInputGroups.View ? "View" : "·View");
                line.Append(" — 표 ").Append(swapped).Append("개 바꿈.");

                bool first = true;
                foreach (string name in skipped)
                {
                    if (!_noticedSkips.Add(name))
                        continue;

                    line.Append(first ? " 건너뜀(다음 재생부터): " : ", ").Append(name);
                    first = false;
                }

                Debug.Log(line.ToString());
            }
        }
    }
}
#endif
