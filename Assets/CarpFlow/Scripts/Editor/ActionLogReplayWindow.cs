#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CarpFlow.Analytics;
using CarpFlow.Core;
using CarpFlow.Gameplay;
using CarpFlow.RemoteConfig;
using CarpFlow.UI;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Replays a recorded <c>action_log</c> in Play Mode: opens the same level (curve + seed) and re-issues every
    /// player action at its recorded game time. Menu: CarpFlow &gt; Action Log Replay.
    /// Paste either raw tokens ("120L0,35L2,...") or the event lines (Console / Firebase "key=value | key=value").
    /// </summary>
    public class ActionLogReplayWindow : EditorWindow
    {
        private const string PendingKey = "CarpFlow_Replay_Pending";
        private const string DataKey = "CarpFlow_Replay_Data"; // parsed tokens survive the domain reload on entering Play Mode
        private const float StepTimeout = 6f; // seconds of game time to wait for a required state (targeting / lost)

        // ---------------- input
        [SerializeField] private string _input = "";
        [SerializeField] private int _level = 1;
        [SerializeField] private string _curve = "default";
        [SerializeField] private int _seed;
        [SerializeField] private string _hash = "";
        [SerializeField] private int _speed = 1;
        private string _parseInfo = "";
        private Vector2 _inputScroll, _listScroll;

        // ---------------- replay state (static: survives the window being closed / Play Mode entry)
        private static List<ActionLogFormat.Action> _actions = new();
        private static int _index;
        private static bool _running;
        private static float _startTime;
        private static float _offset;      // accumulated wait time when a step had to wait for the game
        private static float _waitSince = -1f;
        private static int _mismatches;
        private static LaneTapResult? _lastTapResult;
        private static string _status = "Chưa chạy.";
        private static readonly List<string> _log = new();

        [MenuItem("CarpFlow/Action Log Replay")]
        public static void Open() => GetWindow<ActionLogReplayWindow>("Action Log Replay");

        // ------------------------------------------------------------------ lifecycle
        [InitializeOnLoadMethod]
        private static void Hook()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        private static void OnPlayMode(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.ExitingPlayMode) TrackingControl.Muted = false;
            if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                EditorApplication.update -= WaitForGameThenStart;
                EditorApplication.update += WaitForGameThenStart;
            }
            else if (s == PlayModeStateChange.ExitingPlayMode)
            {
                SessionState.EraseBool(PendingKey);
                Stop("Đã thoát Play Mode.");
            }
        }

        private void OnEnable()
        {
            EditorApplication.update += RepaintWhileRunning;
            if (_actions.Count == 0) _actions = ActionLogFormat.Parse(SessionState.GetString(DataKey, ""));
        }
        private void OnDisable() => EditorApplication.update -= RepaintWhileRunning;
        private void RepaintWhileRunning() { if (_running) Repaint(); }

        // ------------------------------------------------------------------ GUI
        private void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Dán chuỗi action_log (token thô hoặc các dòng event 'key=value | ...' của nhiều part), bấm Phân tích rồi Replay.\n" +
                "Replay mở đúng level / curve / seed và phát lại từng thao tác theo thời gian game đã ghi.", MessageType.Info);

            EditorGUILayout.LabelField("Dữ liệu", EditorStyles.boldLabel);
            _inputScroll = EditorGUILayout.BeginScrollView(_inputScroll, GUILayout.Height(90));
            _input = EditorGUILayout.TextArea(_input, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("Phân tích")) ParseInput();
            if (!string.IsNullOrEmpty(_parseInfo)) EditorGUILayout.HelpBox(_parseInfo, MessageType.None);

            EditorGUILayout.Space(4);
            _level = Mathf.Max(1, EditorGUILayout.IntField("Level", _level));
            DrawCurvePopup();
            _seed = EditorGUILayout.IntField(new GUIContent("Seed", "0 = ngẫu nhiên (Vortex sẽ không khớp)"), _seed);
            _speed = EditorGUILayout.IntPopup(new GUIContent("Tốc độ lúc vào màn", "Lấy từ tham số 'spd' của log"),
                _speed == 2 ? 2 : 1, new[] { new GUIContent("x1"), new GUIContent("x2") }, new[] { 1, 2 });
            EditorGUILayout.LabelField("Hash ghi lại", string.IsNullOrEmpty(_hash) ? "-" : _hash);

            var def = ResolveLevel();
            if (def != null && !string.IsNullOrEmpty(_hash) && _hash != "0")
            {
                string now = ActionLogFormat.LevelHash(def);
                if (now != _hash)
                    EditorGUILayout.HelpBox($"Nội dung level đã thay đổi so với lúc ghi (hash hiện tại {now}). Replay có thể lệch.", MessageType.Warning);
            }

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(_actions.Count == 0 || _running))
                {
                    GUI.backgroundColor = new Color(0.4f, 0.95f, 0.5f);
                    if (GUILayout.Button("▶ Replay", GUILayout.Height(28))) StartReplay();
                }
                GUI.backgroundColor = new Color(1f, 0.45f, 0.45f);
                using (new EditorGUI.DisabledScope(!_running))
                {
                    if (GUILayout.Button("⏹ Dừng", GUILayout.Height(28))) Stop("Đã dừng.");
                }
                GUI.backgroundColor = Color.white;
            }

            ShowClicks = EditorGUILayout.ToggleLeft("Hiện vfx_click tại chỗ người chơi bấm", ShowClicks);
            var liveCtrl = Application.isPlaying ? Services.Get<GameController>() : null;
            EditorGUILayout.LabelField(
                $"Tốc độ hiện tại: {(liveCtrl != null && liveCtrl.IsFast ? "x2" : "x1")}   |   Tracking: {(TrackingControl.Muted ? "TẮT (đang xem replay)" : "bật")}",
                EditorStyles.miniLabel);

            EditorGUILayout.LabelField($"Trạng thái: {_status}", EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField($"Tiến độ: {_index}/{_actions.Count}   |   Lệch kết quả tap: {_mismatches}");

            _listScroll = EditorGUILayout.BeginScrollView(_listScroll);
            for (int i = 0; i < _actions.Count; i++)
            {
                bool cur = _running && i == _index;
                var style = cur ? EditorStyles.boldLabel : (i < _index ? EditorStyles.miniLabel : EditorStyles.label);
                EditorGUILayout.LabelField($"{(cur ? "👉 " : "")}{i + 1:000}. {Describe(_actions[i])}", style);
            }
            if (_log.Count > 0)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Ghi chú", EditorStyles.boldLabel);
                foreach (var l in _log) EditorGUILayout.LabelField(l, EditorStyles.wordWrappedMiniLabel);
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawCurvePopup()
        {
            var ids = new List<string> { "default" };
            var cfg = LoadConfig();
            if (cfg != null && cfg.levelCurves != null)
                ids.AddRange(cfg.levelCurves.Where(c => c != null && !string.IsNullOrEmpty(c.id) && c.id != "default").Select(c => c.id));
            if (!ids.Contains(_curve)) ids.Add(_curve);
            int i = EditorGUILayout.Popup("Curve", Mathf.Max(0, ids.IndexOf(_curve)), ids.ToArray());
            _curve = ids[i];
        }

        // ------------------------------------------------------------------ parsing
        private static readonly Regex Pair = new(@"(?<k>[A-Za-z_][A-Za-z0-9_]*)\s*=\s*(?<v>[^|\r\n]*)");

        private void ParseInput()
        {
            string text = _input ?? "";
            string data;
            int parts = 0;

            if (Regex.IsMatch(text, @"\bd0\s*="))
            {
                // One line per event part: collect params, order by 'part', join d0..d9.
                var rows = new List<(int part, string data)>();
                foreach (var line in text.Split('\n'))
                {
                    var kv = new Dictionary<string, string>();
                    foreach (Match m in Pair.Matches(line)) kv[m.Groups["k"].Value] = m.Groups["v"].Value.Trim();

                    // Header lives on level_track _start (no d* params); read it from any line.
                    if (kv.TryGetValue("level", out var lv)) int.TryParse(lv, out _level);
                    if (kv.TryGetValue("seed", out var sd)) int.TryParse(sd, out _seed);
                    if (kv.TryGetValue("curve", out var cv) && !string.IsNullOrEmpty(cv)) _curve = cv;
                    if (kv.TryGetValue("hash", out var hs)) _hash = hs;
                    if (kv.TryGetValue("spd", out var sp) && int.TryParse(sp, out var spd)) _speed = spd == 2 ? 2 : 1;

                    if (!kv.Keys.Any(k => k.StartsWith("d") && k.Length <= 3 && char.IsDigit(k[1]))) continue;
                    int part = kv.TryGetValue("part", out var pt) && int.TryParse(pt, out var p) ? p : rows.Count;

                    var chunks = kv.Where(x => x.Key.Length <= 3 && x.Key[0] == 'd' && char.IsDigit(x.Key[1]))
                                   .OrderBy(x => int.Parse(x.Key.Substring(1), CultureInfo.InvariantCulture))
                                   .Select(x => x.Value);
                    rows.Add((part, string.Join(",", chunks)));
                }
                parts = rows.Count;
                data = string.Join(",", rows.OrderBy(r => r.part).Select(r => r.data));
            }
            else
            {
                data = Regex.Replace(text, @"\s+", "");
            }

            _actions = ActionLogFormat.Parse(data);
            SessionState.SetString(DataKey, data);
            _index = 0;
            _parseInfo = _actions.Count == 0
                ? "Không đọc được thao tác nào."
                : $"Đọc được {_actions.Count} thao tác{(parts > 0 ? $" từ {parts} part" : "")}, dài {_actions[_actions.Count - 1].time:0.0}s game.";
        }

        // ------------------------------------------------------------------ start
        private void StartReplay()
        {
            var def = ResolveLevel();
            if (def == null) { _status = "Không tìm thấy level."; return; }

            SessionState.SetInt("CarpFlow_Replay_Level", _level);
            SessionState.SetString("CarpFlow_Replay_Curve", _curve);
            SessionState.SetInt("CarpFlow_Replay_Seed", _seed);
            SessionState.SetInt("CarpFlow_Replay_Speed", _speed);

            if (!Application.isPlaying)
            {
                SessionState.SetBool(PendingKey, true);
                _status = "Đang vào Play Mode...";
                EditorApplication.isPlaying = true;
                return;
            }
            SessionState.SetBool(PendingKey, true);
            EditorApplication.update -= WaitForGameThenStart;
            EditorApplication.update += WaitForGameThenStart;
        }

        private static void WaitForGameThenStart()
        {
            if (!Application.isPlaying) return;
            var ctrl = Services.Get<GameController>();
            if (ctrl == null)
            {
                // Started from the loading scene: jump straight to the main scene.
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "CarpFlow_Main")
                {
                    var loading = UnityEngine.Object.FindFirstObjectByType<LoadingScreen>();
                    if (loading != null)
                    {
                        loading.StopAllCoroutines();
                        UnityEngine.SceneManagement.SceneManager.LoadScene("CarpFlow_Main");
                    }
                }
                return;
            }

            EditorApplication.update -= WaitForGameThenStart;
            SessionState.EraseBool(PendingKey);

            int level = SessionState.GetInt("CarpFlow_Replay_Level", 1);
            string curve = SessionState.GetString("CarpFlow_Replay_Curve", "default");
            int seed = SessionState.GetInt("CarpFlow_Replay_Seed", 0);
            var def = ResolveLevel(level, curve);
            if (def == null) { _status = "Không tìm thấy level."; return; }

            _actions = ActionLogFormat.Parse(SessionState.GetString(DataKey, ""));
            if (_actions.Count == 0) { _status = "Không có dữ liệu để replay."; return; }

            // Watching a replay must never be tracked (action_log, level_track, currency...).
            TrackingControl.Muted = true;
            EventBus<GameStateChangedEvent>.Unsubscribe(UnmuteWhenBoardCleared);

            // Same speed as when the player entered the level; later changes come from 'S' tokens.
            ctrl.SetFast(SessionState.GetInt("CarpFlow_Replay_Speed", 1) == 2);

            OpenLevel(ctrl, def, seed);
            _index = 0;
            _offset = 0f;
            _waitSince = -1f;
            _mismatches = 0;
            _log.Clear();
            _startTime = Time.time;
            _running = true;
            _status = $"Đang replay level {level} (curve {curve}, seed {seed}).";
            EventBus<LaneTappedEvent>.Subscribe(OnTap);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void OpenLevel(GameController ctrl, LevelDefinition def, int seed)
        {
            var router = Services.Get<UIRouter>();
            if (router != null)
            {
                router.Get<HomeScreen>()?.HideImmediate();
                foreach (var p in router.GetComponentsInChildren<UIPopup>(true))
                    if (p.IsVisible) p.HideImmediate();
            }
            ctrl.StartLevel(def, seed);
            Services.Get<Tutorial.TutorialDirector>()?.AbortAll();
            router?.Show<GameHUD>()?.Refresh();

            // Skip the intro tween so lane heads are tappable immediately (recorded times start at level start).
            foreach (var lane in ctrl.Lanes)
                for (int i = 0; i < lane.Queue.Count; i++)
                {
                    DG.Tweening.DOTween.Kill(lane.Queue[i].transform);
                    lane.Queue[i].transform.position = lane.QueuePos(i);
                }
        }

        // ------------------------------------------------------------------ tick
        private static void Tick()
        {
            if (!_running) return;
            var ctrl = Services.Get<GameController>();
            if (!Application.isPlaying || ctrl == null) { Stop("Mất GameController."); return; }

            float now = Time.time - _startTime;
            int guard = 0;
            while (_running && _index < _actions.Count && guard++ < 16)
            {
                var a = _actions[_index];
                if (now < a.time + _offset) break;

                if (!TryExecute(ctrl, a, out bool wait))
                {
                    if (!wait) { _index++; continue; } // skipped
                    if (_waitSince < 0f) _waitSince = now;
                    if (now - _waitSince > StepTimeout)
                    {
                        Note($"#{_index + 1} {Describe(a)}: quá thời gian chờ, bỏ qua.");
                        _offset += now - _waitSince;
                        _waitSince = -1f;
                        _index++;
                        continue;
                    }
                    break;
                }

                if (_waitSince >= 0f) { _offset += now - _waitSince; _waitSince = -1f; }
                _index++;
            }

            if (_running && _index >= _actions.Count)
                Stop($"Xong. State cuối: {ctrl.State}. Lệch kết quả tap: {_mismatches}.");
        }

        /// <returns>true = done. false + wait = retry next frame. false + !wait = skip.</returns>
        private static bool TryExecute(GameController ctrl, ActionLogFormat.Action a, out bool wait)
        {
            wait = false;
            switch (a.kind)
            {
                case ActionLogFormat.Kind.Tap:
                case ActionLogFormat.Kind.TapRejected:
                {
                    if (ctrl.State == GameState.Targeting || ctrl.State == GameState.Paused) { wait = true; return false; }
                    if (a.value < 0 || a.value >= ctrl.Lanes.Count) return false;
                    _lastTapResult = null;
                    var lane = ctrl.Lanes[a.value];
                    ClickFx(lane.Head != null ? lane.Head.transform.position : lane.QueuePos(0));
                    ctrl.TryRelease(lane);
                    var expected = a.kind == ActionLogFormat.Kind.Tap ? LaneTapResult.Released : RejectFromDetail(a.detail);
                    if (_lastTapResult != expected)
                    {
                        _mismatches++;
                        Note($"#{_index + 1} {Describe(a)}: bản gốc {expected}, replay {(_lastTapResult?.ToString() ?? "không có")}.");
                    }
                    return true;
                }
                case ActionLogFormat.Kind.BoosterStart:
                {
                    if (ctrl.State != GameState.Playing) { wait = true; return false; }
                    if (!PreviousWasUiClick() && Tutorial.TutorialAnchor.TryGet($"booster_{(BoosterId)a.value}", out var boosterRt))
                        ClickFx(UiToWorld(boosterRt, ctrl));
                    string reason = ctrl.BeginBooster((BoosterId)a.value);
                    if (reason != null) Note($"#{_index + 1} booster {a.value} không dùng được: {reason}");
                    return true;
                }
                case ActionLogFormat.Kind.BoosterTarget:
                {
                    if (ctrl.State != GameState.Targeting) { wait = true; return false; }
                    Vector3? pos = TargetPosition(ctrl, a);
                    if (pos == null) { Note($"#{_index + 1} không tìm thấy mục tiêu {a.detail}{a.value}."); return false; }
                    if (!ctrl.TapBoosterTarget(pos.Value)) { wait = true; return false; }
                    ClickFx(pos.Value);
                    return true;
                }
                case ActionLogFormat.Kind.Speed:
                    ctrl.SetFast(a.value == 2);
                    return true;
                case ActionLogFormat.Kind.UiClick:
                {
                    // Not re-clicked (its effect is logged as its own token: S, B, R...), only shown where the finger was.
                    var rt = FindButton(a.text);
                    if (rt != null) ClickFx(UiToWorld(rt, ctrl));
                    return true;
                }
                case ActionLogFormat.Kind.Pause:
                case ActionLogFormat.Kind.Resume:
                    return true; // informational: game time already excludes pauses
                case ActionLogFormat.Kind.BoosterCancelled:
                    if (ctrl.ActiveBooster != null) ctrl.CancelBooster();
                    return true;
                case ActionLogFormat.Kind.Revive:
                {
                    if (ctrl.State != GameState.Lost) { wait = true; return false; }
                    var router = Services.Get<UIRouter>();
                    router?.Get<FailedPopup>()?.HideImmediate();
                    ctrl.Continue(RemoteKeys.PlayOnExtraCapacity.Value);
                    router?.Show<GameHUD>()?.Refresh();
                    return true;
                }
                case ActionLogFormat.Kind.Win:
                case ActionLogFormat.Kind.Fail:
                {
                    // End markers: wait for the game to reach the same result, then compare.
                    var want = a.kind == ActionLogFormat.Kind.Win ? GameState.Won : GameState.Lost;
                    if (ctrl.State != want && ctrl.State != GameState.Won && ctrl.State != GameState.Lost) { wait = true; return false; }
                    if (ctrl.State != want) Note($"Kết quả lệch: bản gốc {want}, replay {ctrl.State}.");
                    return true;
                }
                default: // BoosterApplied (result marker), Quit
                    return true;
            }
        }

        private static Vector3? TargetPosition(GameController ctrl, ActionLogFormat.Action a)
        {
            if (a.detail == 's' && a.value >= 0 && a.value < ctrl.Tasks.SlotCount)
                return ctrl.Tasks.Slots[a.value].transform.position;
            if (a.detail == 'p' && a.value >= 0 && a.value < ctrl.Pond.Fish.Count)
                return ctrl.Pond.Fish[a.value].transform.position;
            return null;
        }

        // ------------------------------------------------------------------ click vfx
        private static bool ShowClicks
        {
            get => EditorPrefs.GetBool("CarpFlow_Replay_ShowClicks", true);
            set => EditorPrefs.SetBool("CarpFlow_Replay_ShowClicks", value);
        }

        /// <summary>Spawns vfx_click (VfxId.Click) where the player tapped.</summary>
        private static void ClickFx(Vector3 world)
        {
            if (!ShowClicks) return;
            Vfx.Spawn(VfxId.Click, new Vector3(world.x, world.y, 0f));
        }

        private static bool PreviousWasUiClick() =>
            _index > 0 && _actions[_index - 1].kind == ActionLogFormat.Kind.UiClick &&
            _actions[_index].time - _actions[_index - 1].time < 0.1f;

        /// <summary>Finds the button logged as "Screen.Button" (same sanitizing as the recorder).</summary>
        private static RectTransform FindButton(string screenDotButton)
        {
            if (string.IsNullOrEmpty(screenDotButton)) return null;
            int dot = screenDotButton.IndexOf('.');
            string screen = dot > 0 ? screenDotButton.Substring(0, dot) : "";
            string button = dot >= 0 ? screenDotButton.Substring(dot + 1) : screenDotButton;
            foreach (var fx in UnityEngine.Object.FindObjectsByType<UIButtonFx>(FindObjectsSortMode.None))
            {
                if (!fx.isActiveAndEnabled || ActionLogFormat.SafeName(fx.TrackingName, 24) != button) continue;
                var view = fx.GetComponentInParent<UIView>(true);
                if (view != null && ActionLogFormat.SafeName(view.ScreenName, 16) != screen) continue;
                return fx.transform as RectTransform;
            }
            return null;
        }

        private static Vector3 UiToWorld(RectTransform rt, GameController ctrl)
        {
            var canvas = rt.GetComponentInParent<Canvas>()?.rootCanvas;
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCam, rt.position);
            var cam = ctrl.WorldCamera != null ? ctrl.WorldCamera : Camera.main;
            return cam != null ? cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f)) : rt.position;
        }

        private static LaneTapResult RejectFromDetail(char d) => d switch
        {
            'k' => LaneTapResult.Locked,
            'f' => LaneTapResult.PondFull,
            _ => LaneTapResult.NotReady,
        };

        private static void OnTap(LaneTappedEvent e) => _lastTapResult = e.result;

        private static void Stop(string status)
        {
            _running = false;
            _status = status;
            EditorApplication.update -= Tick;
            EditorApplication.update -= WaitForGameThenStart;
            EventBus<LaneTappedEvent>.Unsubscribe(OnTap);

            // Keep tracking muted while the replayed board is still on screen (victory popup, rewards...),
            // re-enable it once that board is cleared (home / next level / restart).
            if (TrackingControl.Muted)
            {
                EventBus<GameStateChangedEvent>.Unsubscribe(UnmuteWhenBoardCleared);
                EventBus<GameStateChangedEvent>.Subscribe(UnmuteWhenBoardCleared);
            }
        }

        private static void UnmuteWhenBoardCleared(GameStateChangedEvent e)
        {
            if (_running || e.state != GameState.Idle) return;
            TrackingControl.Muted = false;
            EventBus<GameStateChangedEvent>.Unsubscribe(UnmuteWhenBoardCleared);
        }

        private static void Note(string msg)
        {
            _log.Add(msg);
            Debug.Log("[Replay] " + msg);
        }

        // ------------------------------------------------------------------ helpers
        private static GameConfig LoadConfig() =>
            GameServices.Config ?? AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CarpFlow/Data/GameConfig.asset");

        private LevelDefinition ResolveLevel() => ResolveLevel(_level, _curve);

        private static LevelDefinition ResolveLevel(int level, string curve)
        {
            var cfg = LoadConfig();
            if (cfg == null) return null;
            LevelDatabase db = cfg.levels;
            if (curve != "default" && cfg.levelCurves != null)
            {
                var c = cfg.levelCurves.FirstOrDefault(x => x != null && x.id == curve);
                if (c?.database != null) db = c.database;
            }
            return db != null ? db.Get(level) : null;
        }

        private static string Describe(ActionLogFormat.Action a)
        {
            string t = $"{a.time,7:0.00}s  ";
            return t + a.kind switch
            {
                ActionLogFormat.Kind.Tap => $"Tap rãnh {a.value + 1}",
                ActionLogFormat.Kind.TapRejected => $"Tap rãnh {a.value + 1} (bị từ chối: {a.detail})",
                ActionLogFormat.Kind.BoosterStart => $"Bắt đầu booster {(BoosterId)a.value}",
                ActionLogFormat.Kind.BoosterTarget => a.detail == 's' ? $"Chọn ô task {a.value}" : $"Chọn cá hồ #{a.value}",
                ActionLogFormat.Kind.BoosterApplied => $"Booster {(BoosterId)a.value} áp dụng",
                ActionLogFormat.Kind.BoosterCancelled => $"Booster {(BoosterId)a.value} huỷ",
                ActionLogFormat.Kind.Revive => "Hồi sinh",
                ActionLogFormat.Kind.Speed => $"Đổi tốc độ x{a.value}",
                ActionLogFormat.Kind.Pause => "Tạm dừng",
                ActionLogFormat.Kind.Resume => $"Tiếp tục (đã dừng {a.value}s thực)",
                ActionLogFormat.Kind.UiClick => $"Bấm UI {a.text}",
                ActionLogFormat.Kind.Win => "THẮNG",
                ActionLogFormat.Kind.Fail => "THUA",
                _ => "Bỏ màn",
            };
        }
    }
}
#endif
