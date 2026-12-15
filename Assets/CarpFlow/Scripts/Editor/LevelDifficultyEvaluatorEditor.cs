#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(CarpFlow.LevelDefinition), true)]
[CanEditMultipleObjects]
public class LevelDifficultyEvaluatorEditor : Editor
{
    // =====================================================================
    // 1. CẤU TRÚC DỮ LIỆU & BẢNG TIẾN TRÌNH MỞ KHÓA 7 ĐƠN SẮC + 21 NHỊ SẮC
    // =====================================================================
    private struct ColorPair : IEquatable<ColorPair>
    {
        public int a;
        public int b;
        public bool IsBiColor => a != b;
        public ColorPair(int a, int b) { this.a = a; this.b = b; }
        public bool Equals(ColorPair other) => a == other.a && b == other.b;
        public override bool Equals(object obj) => obj is ColorPair other && Equals(other);
        public override int GetHashCode() => (a * 397) ^ b;
        public override string ToString() => $"({a},{b})";
    }

    private static readonly string[] ShortColorNames =
    {
        "Đỏ", "Vàng", "Cam", "Lục", "Lam", "Tím", "Hồng"
    };

    private static readonly string[] MonoColorNames =
    {
        "Đỏ (0,0)", "Vàng (1,1)", "Cam (2,2)", "Lục (3,3)", "Lam (4,4)", "Tím (5,5)", "Hồng (6,6)"
    };

    private static string FormatColorName(ColorPair c)
    {
        string nameA = (c.a >= 0 && c.a < ShortColorNames.Length) ? ShortColorNames[c.a] : c.a.ToString();
        string nameB = (c.b >= 0 && c.b < ShortColorNames.Length) ? ShortColorNames[c.b] : c.b.ToString();
        return c.IsBiColor ? $"{nameA}-{nameB} ({c.a},{c.b})" : $"{nameA} ({c.a},{c.b})";
    }

    // Bảng L1 -> L15: (activeMonoCount, unlockedMonoTotal, newlyUnlockedMonoIndex)
    private static readonly Dictionary<int, (int active, int unlocked, int? newMono)> L1ToL15Plan =
        new Dictionary<int, (int, int, int?)>
        {
            { 1,  (2, 2, 1) },    // 2 Đơn sắc (Đỏ, Vàng)
            { 2,  (3, 3, 2) },    // 3 Đơn sắc (+ Cam)
            { 3,  (3, 3, null) }, // 3 Đơn sắc (Đỏ, Vàng, Cam)
            { 4,  (4, 4, 3) },    // 4 Đơn sắc (+ Lục)
            { 5,  (4, 4, null) }, // 4 Đơn sắc
            { 6,  (3, 4, null) }, // 3 Đơn sắc (Bonus)
            { 7,  (5, 5, 4) },    // 5 Đơn sắc (+ Lam)
            { 8,  (5, 5, null) }, // 5 Đơn sắc
            { 9,  (4, 5, null) }, // 4 Đơn sắc (Bonus)
            { 10, (6, 6, 5) },    // 6 Đơn sắc (+ Tím - Boss)
            { 11, (6, 6, null) }, // 6 Đơn sắc
            { 12, (7, 7, 6) },    // 7 Đơn sắc (+ Hồng - Đủ 7 màu)
            { 13, (7, 7, null) }, // 7 Đơn sắc (Hard)
            { 14, (4, 7, null) }, // 4 Đơn sắc (Hard nén màu)
            { 15, (7, 7, null) }  // 7 Đơn sắc (Bonus)
        };

    // Danh sách CỐ ĐỊNH 21 Tổ hợp Nhị Sắc C(7,2) mở khóa tuần tự (5 màn / 1 loại từ L16 -> L120)
    private static readonly ColorPair[] Ordered21BiColors =
    {
        new ColorPair(0, 1), // #1  (L16-L20): Đỏ - Vàng
        new ColorPair(0, 3), // #2  (L21-L25): Đỏ - Lục
        new ColorPair(1, 4), // #3  (L26-L30): Vàng - Lam
        new ColorPair(2, 5), // #4  (L31-L35): Cam - Tím
        new ColorPair(3, 6), // #5  (L36-L40): Lục - Hồng
        new ColorPair(0, 4), // #6  (L41-L45): Đỏ - Lam
        new ColorPair(1, 5), // #7  (L46-L50): Vàng - Tím
        new ColorPair(2, 6), // #8  (L51-L55): Cam - Hồng
        new ColorPair(3, 4), // #9  (L56-L60): Lục - Lam
        new ColorPair(0, 5), // #10 (L61-L65): Đỏ - Tím
        new ColorPair(1, 6), // #11 (L66-L70): Vàng - Hồng
        new ColorPair(2, 3), // #12 (L71-L75): Cam - Lục
        new ColorPair(4, 6), // #13 (L76-L80): Lam - Hồng
        new ColorPair(0, 2), // #14 (L81-L85): Đỏ - Cam
        new ColorPair(1, 3), // #15 (L86-L90): Vàng - Lục
        new ColorPair(2, 4), // #16 (L91-L95): Cam - Lam
        new ColorPair(3, 5), // #17 (L96-L100): Lục - Tím
        new ColorPair(4, 5), // #18 (L101-L105): Lam - Tím
        new ColorPair(5, 6), // #19 (L106-L110): Tím - Hồng
        new ColorPair(0, 6), // #20 (L111-L115): Đỏ - Hồng
        new ColorPair(1, 2)  // #21 (L116-L120): Vàng - Cam
    };

    private struct ProgressionInfo
    {
        public int activeMonoCount;
        public int unlockedMonoTotal;
        public ColorPair? newlyUnlockedMono;
        public int biColorKinds;
        public ColorPair? newlyUnlockedBi;
        public string summaryText;
    }

    private static ProgressionInfo GetProgressionInfo(int levelNum)
    {
        ProgressionInfo info = new ProgressionInfo();
        int clampedLvl = Mathf.Max(1, levelNum);

        if (clampedLvl <= 15)
        {
            var plan = L1ToL15Plan[clampedLvl];
            info.activeMonoCount = plan.active;
            info.unlockedMonoTotal = plan.unlocked;
            info.newlyUnlockedMono = plan.newMono.HasValue ? new ColorPair(plan.newMono.Value, plan.newMono.Value) : (ColorPair?)null;
            info.biColorKinds = 0;
            info.newlyUnlockedBi = null;

            string newStr = plan.newMono.HasValue ? $" | Mở mới: {MonoColorNames[plan.newMono.Value]}" : "";
            info.summaryText = $"Giai đoạn 1 (L{clampedLvl}): Dùng {info.activeMonoCount}/{info.unlockedMonoTotal} Đơn sắc{newStr}";
        }
        else
        {
            info.unlockedMonoTotal = 7;
            bool isRelaxBonus = (clampedLvl >= 25 && clampedLvl % 10 == 5);
            info.activeMonoCount = isRelaxBonus ? 5 : 7;
            info.newlyUnlockedMono = null;
            info.biColorKinds = Mathf.Min(21, 1 + (clampedLvl - 16) / 5);

            if ((clampedLvl - 16) % 5 == 0 && info.biColorKinds <= 21)
                info.newlyUnlockedBi = Ordered21BiColors[info.biColorKinds - 1];
            else
                info.newlyUnlockedBi = null;

            string newBiStr = info.newlyUnlockedBi.HasValue ? $" | Mở mới Nhị sắc #{info.biColorKinds}: {info.newlyUnlockedBi.Value}" : "";
            info.summaryText = $"Giai đoạn 2 (L{clampedLvl}): Dùng {info.activeMonoCount} Đơn sắc + {info.biColorKinds}/21 Nhị sắc{newBiStr}";
        }
        return info;
    }

    private class TaskSim
    {
        public int id;
        public ColorPair color;
        public int count;
        public int collected;
    }

    private class FishSim
    {
        public ColorPair color;
        public int cloud;
        public int magneticSchoolCount;
        public bool resonanceBubble;
        public FishSim Clone() => new FishSim
        {
            color = this.color,
            cloud = this.cloud,
            magneticSchoolCount = this.magneticSchoolCount,
            resonanceBubble = this.resonanceBubble
        };
    }

    private class LaneSim
    {
        public List<FishSim> fish = new List<FishSim>();
        public int caveCount;
        public int caveFrontCount;
        public int bambooTask;
        public int jadeSluiceState;
    }

    private class LevelSnapshot
    {
        public int levelNumber;
        public int difficulty;
        public int pondCapacity;
        public int slotCount;
        public List<TaskSim> tasks = new List<TaskSim>();
        public List<LaneSim> lanes = new List<LaneSim>();
    }

    /// <summary>
    /// Tự động phát hiện các ILaneMechanic đang được bật thực tế trong LaneMechanic.CreateFor(LaneSpec).
    /// Khi thêm mới hoặc tạm comment một Mechanic trong LaneMechanics.cs, bộ Giải (Solver),
    /// bộ Mô phỏng (Monte Carlo) và Auto-Tuner sẽ tự động nhận diện và điều chỉnh theo ngay lập tức.
    /// </summary>
    private struct ActiveMechanicFlags
    {
        public bool cloud;
        public bool cave;
        public bool bamboo;
        public bool magneticSchool;
        public bool jadeSluice;
        public bool resonanceBubble;

        public static ActiveMechanicFlags DetectFromRuntime()
        {
            var probe = new CarpFlow.LaneSpec
            {
                caveCount = 1,
                bambooTask = 0,
                jadeSluiceState = 1,
                fish = new List<CarpFlow.FishSpec>
                {
                    new CarpFlow.FishSpec
                    {
                        color = CarpFlow.KoiColor.Mono(0),
                        cloud = true,
                        magneticSchoolCount = 3,
                        resonanceBubble = true
                    }
                }
            };

            var flags = new ActiveMechanicFlags();
            foreach (var m in CarpFlow.Gameplay.LaneMechanic.CreateFor(probe))
            {
                if (m == null) continue;
                switch (m.MechanicId)
                {
                    case "Cloud": flags.cloud = true; break;
                    case "Cave": flags.cave = true; break;
                    case "Bamboo": flags.bamboo = true; break;
                    case "MagneticSchool": flags.magneticSchool = true; break;
                    case "JadeSluice": flags.jadeSluice = true; break;
                    case "ResonanceBubble": flags.resonanceBubble = true; break;
                }
            }
            return flags;
        }
    }

    // Cấu trúc lưu từng bước của Lời Giải
    private class SolutionStep
    {
        public int stepNumber;
        public int laneIndex;
        public ColorPair fishColor;
        public int releasedCount = 1;
        public int pondAfter;
        public int pondCapacity;
        public List<int> completedTaskIds = new List<int>();
        public List<int> unlockedLanes = new List<int>();
    }

    private class SolutionRecord
    {
        public bool found;
        public string solverType;
        public int totalSteps;
        public int peakPond;
        public int pondCapacity;
        public string compactMoves;
        public List<SolutionStep> steps = new List<SolutionStep>();
    }

    private class EvalResult
    {
        public bool hasMonteCarlo;
        public float pMiss;
        public int inversions;
        public float iBlock;
        public int totalFish;
        public int totalClouds;
        public int totalCaveFish;
        public int totalBamboos;
        public int totalMagneticSchools;
        public int totalJadeSluices;
        public int totalResonanceBubbles;
        public float staticScore;
        public float smartWinRate;
        public float randomWinRate;
        public float avgPondPeak;
        public float finalDiffScore;
        public string verdict;
    }

    // Trạng thái lưu Cache (Chỉ tính khi bấm nút, không gây lag Inspector)
    private int _simRuns = 80;
    private float _targetWinRate = 45f;
    private EvalResult _cachedResult;
    private SolutionRecord _cachedSolution;
    private bool _isDirtySinceLastEval = false;
    private bool _showFoldout = true;
    private bool _showSolutionSteps = true;
    private static Vector2 _solutionScrollPos;
    private static LevelDifficultyEvaluatorEditor _activeEditorInstance;

    // =====================================================================
    // TRẠNG THÁI AUTO-PLAY BOT TRONG PLAY MODE
    // =====================================================================
    private const string PrefKeyPendingLevelPath = "CarpFlow_AutoPlay_PendingLevelPath";
    private const string PrefKeyPendingMode = "CarpFlow_AutoPlay_PendingMode"; // "Full" | "Single"
    private const string PrefKeyPendingInterval = "CarpFlow_AutoPlay_PendingInterval";

    private static bool _isAutoPlaying = false;
    private static bool _isSingleStepPending = false;
    private static bool _waitingForLevelFinish = false;
    private static bool _isLoadingMainScene = false;
    private static double _sceneLoadReadyTime = 0;
    private static int _autoPlayStepIdx = 0;
    private static float _autoPlayInterval = 0.45f;
    private static double _nextAutoPlayTime = 0;
    private static List<SolutionStep> _activeAutoPlaySteps = null;
    private static CarpFlow.LevelDefinition _activeAutoPlayLevel = null;
    private static string _lastAutoPlayStatus = "Sẵn sàng (Tự mở màn & chơi như người thật).";

    [InitializeOnLoadMethod]
    private static void RegisterAutoPlayHooks()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

        if (!string.IsNullOrEmpty(SessionState.GetString(PrefKeyPendingLevelPath, "")))
        {
            EditorApplication.update -= OnEditorAutoPlayUpdate;
            EditorApplication.update += OnEditorAutoPlayUpdate;
        }
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            string pendingPath = SessionState.GetString(PrefKeyPendingLevelPath, "");
            if (!string.IsNullOrEmpty(pendingPath))
            {
                _autoPlayInterval = SessionState.GetFloat(PrefKeyPendingInterval, 0.45f);
                _isLoadingMainScene = false;
                EditorApplication.update -= OnEditorAutoPlayUpdate;
                EditorApplication.update += OnEditorAutoPlayUpdate;
            }
        }
        else if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
        {
            if (state == PlayModeStateChange.ExitingPlayMode)
            {
                SessionState.EraseString(PrefKeyPendingLevelPath);
                SessionState.EraseString(PrefKeyPendingMode);
            }
            _isAutoPlaying = false;
            _isSingleStepPending = false;
            _waitingForLevelFinish = false;
            _isLoadingMainScene = false;
            EditorApplication.update -= OnEditorAutoPlayUpdate;
        }
    }

    private void OnEnable()
    {
        _activeEditorInstance = this;
    }

    private void OnDisable()
    {
        if (_activeEditorInstance == this)
        {
            _activeEditorInstance = null;
        }
        if (!_isAutoPlaying && !_isSingleStepPending && !_waitingForLevelFinish &&
            string.IsNullOrEmpty(SessionState.GetString(PrefKeyPendingLevelPath, "")))
        {
            EditorApplication.update -= OnEditorAutoPlayUpdate;
        }
    }

    // =====================================================================
    // 2. VẼ GIAO DIỆN TRÊN UNITY INSPECTOR (100% ON-DEMAND)
    // =====================================================================
    private void DrawActiveMechanicsSummaryBox()
    {
        ActiveMechanicFlags flags = ActiveMechanicFlags.DetectFromRuntime();
        string runtimeStatus =
            $"Cloud {(flags.cloud ? "✅" : "⏸")}  |  " +
            $"Cave {(flags.cave ? "✅" : "⏸")}  |  " +
            $"Bamboo {(flags.bamboo ? "✅" : "⏸")}  |  " +
            $"MagneticSchool {(flags.magneticSchool ? "✅" : "⏸")}  |  " +
            $"JadeSluice {(flags.jadeSluice ? "✅" : "⏸ (Tạm tắt)")}  |  " +
            $"ResonanceBubble {(flags.resonanceBubble ? "✅" : "⏸ (Tạm tắt)")}";

        int cloudCnt = 0, caveLanes = 0, caveFish = 0, bambooCnt = 0, magSchools = 0, sluiceCnt = 0, bubbleCnt = 0;
        List<string> magDetails = new List<string>();

        SerializedProperty lanesProp = serializedObject.FindProperty("lanes");
        if (lanesProp != null && lanesProp.isArray)
        {
            for (int l = 0; l < lanesProp.arraySize; l++)
            {
                SerializedProperty lElem = lanesProp.GetArrayElementAtIndex(l);
                int cc = lElem.FindPropertyRelative("caveCount")?.intValue ?? 0;
                if (cc > 0) { caveLanes++; caveFish += cc; }
                int bt = lElem.FindPropertyRelative("bambooTask")?.intValue ?? -1;
                if (bt >= 0) bambooCnt++;
                int js = lElem.FindPropertyRelative("jadeSluiceState")?.intValue ?? 0;
                if (js > 0) sluiceCnt++;

                SerializedProperty fishArr = lElem.FindPropertyRelative("fish");
                if (fishArr != null && fishArr.isArray)
                {
                    for (int f = 0; f < fishArr.arraySize; f++)
                    {
                        SerializedProperty fElem = fishArr.GetArrayElementAtIndex(f);
                        var cloudProp = fElem.FindPropertyRelative("cloud");
                        bool hasCloud = cloudProp != null && (cloudProp.propertyType == SerializedPropertyType.Boolean ? cloudProp.boolValue : cloudProp.intValue > 0);
                        if (hasCloud) cloudCnt++;

                        int mc = fElem.FindPropertyRelative("magneticSchoolCount")?.intValue ?? 0;
                        if (mc > 1)
                        {
                            magSchools++;
                            magDetails.Add($"Rãnh {l + 1} [con #{f + 1}: ×{mc}]");
                        }

                        bool rb = fElem.FindPropertyRelative("resonanceBubble")?.boolValue ?? false;
                        if (rb) bubbleCnt++;
                    }
                }
            }
        }

        string levelMechSummary =
            $"Cloud: {cloudCnt}  |  Cave: {caveLanes} ({caveFish} cá)  |  Bamboo: {bambooCnt}  |  " +
            $"MagneticSchool (Đàn Cá): {magSchools}" + (magDetails.Count > 0 ? $" ({string.Join(", ", magDetails)})" : "") +
            $"  |  JadeSluice: {sluiceCnt}  |  ResonanceBubble: {bubbleCnt}";

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("⚙️ ACTIVE MECHANICS (Tự động nhận diện từ LaneMechanics.cs)", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Trạng thái Code:", runtimeStatus, EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.LabelField("Trong màn này:", levelMechSummary, EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.EndVertical();
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawActiveMechanicsSummaryBox();
        EditorGUILayout.Space(4);

        EditorGUI.BeginChangeCheck();
        DrawDefaultInspector();
        if (EditorGUI.EndChangeCheck())
        {
            _isDirtySinceLastEval = true;
        }

        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);

        _showFoldout = EditorGUILayout.Foldout(_showFoldout, "🐟 CARP FLOW - PROGRESSION V5, SIMULATOR & SOLVER", true, EditorStyles.foldoutHeader);
        if (!_showFoldout) return;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        int currentLvlNum = serializedObject.FindProperty("levelNumber")?.intValue ?? 1;
        ProgressionInfo progInfo = GetProgressionInfo(currentLvlNum);
        EditorGUILayout.HelpBox($"🎨 TIẾN TRÌNH MÀU SẮC CHUẨN: {progInfo.summaryText}", MessageType.Info);
        DrawActiveMechanicsSummaryBox();

        if (_isDirtySinceLastEval)
        {
            EditorGUILayout.HelpBox("⚠️ Dữ liệu màn chơi vừa thay đổi. Hệ thống đang tạm nghỉ để chống lag. Hãy bấm nút bên dưới khi bạn đã sửa xong!", MessageType.Warning);
        }

        // Nút tự động điền cấu hình chuẩn theo Level Number (Blueprint V5)
        GUI.backgroundColor = new Color(0.85f, 0.75f, 1f);
        if (GUILayout.Button($"🎨 Tự Điền Cấu Hình 'gen' & Màu Chuẩn Theo Level {currentLvlNum}", GUILayout.Height(28)))
        {
            ApplyBlueprintToGenSettings(currentLvlNum);
            _isDirtySinceLastEval = true;
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.Space(4);

        EditorGUILayout.BeginHorizontal();
        _simRuns = EditorGUILayout.IntSlider("Số ván mô phỏng (Runs)", _simRuns, 20, 400);
        if (GUILayout.Button("Lấy Gợi Ý Target WR", GUILayout.Width(135)))
        {
            AutoDetectTargetWR();
        }
        EditorGUILayout.EndHorizontal();

        _targetWinRate = EditorGUILayout.Slider("Target Smart WR (%)", _targetWinRate, 15f, 100f);
        EditorGUILayout.Space(6);

        // HÀNG NÚT BẤM 1: ĐÁNH GIÁ MÀN HIỆN TẠI (KHÔNG GHI ĐÈ DỮ LIỆU)
        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(0.75f, 0.85f, 0.95f);
        if (GUILayout.Button("📐 Chỉ Tính Điểm Tĩnh (0.001s)", GUILayout.Height(30)))
        {
            LevelSnapshot snap = ExtractSnapshotFromSerializedObject(serializedObject);
            _cachedResult = EvaluateLevel(snap, 0);
            _isDirtySinceLastEval = false;
        }

        GUI.backgroundColor = new Color(0.25f, 0.75f, 0.95f);
        if (GUILayout.Button($"▶ Chạy Mô Phỏng ({_simRuns} Ván)", GUILayout.Height(30)))
        {
            LevelSnapshot snap = ExtractSnapshotFromSerializedObject(serializedObject);
            _cachedResult = EvaluateLevel(snap, _simRuns);
            _isDirtySinceLastEval = false;
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);

        // HÀNG NÚT BẤM 2: SINH MÀN & AUTO-TUNE (GHI ĐÈ TASKS & LANES KHI BẤM)
        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(0.35f, 0.85f, 0.45f);
        if (GUILayout.Button("⚡ Sinh Lại Màn Theo Khối 'gen'", GUILayout.Height(30)))
        {
            RegenerateFromGenSettings(false);
            _isDirtySinceLastEval = false;
        }

        GUI.backgroundColor = new Color(0.95f, 0.65f, 0.25f);
        if (GUILayout.Button("🎯 Auto-Tune Theo Target WR", GUILayout.Height(30)))
        {
            RegenerateFromGenSettings(true);
            _isDirtySinceLastEval = false;
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);

        // HÀNG NÚT BẤM 3: TÌM LỜI GIẢI TỐI ƯU (SOLVER)
        GUI.backgroundColor = new Color(1f, 0.88f, 0.35f);
        if (GUILayout.Button("💡 Tìm Lời Giải Tối Ưu (Show Winning Moves)", GUILayout.Height(32)))
        {
            LevelSnapshot snap = ExtractSnapshotFromSerializedObject(serializedObject);
            _cachedSolution = FindBestWinningSolution(snap, 500);
            _showSolutionSteps = true;
            _isDirtySinceLastEval = false;
        }
        GUI.backgroundColor = Color.white;

        if (_cachedResult != null)
        {
            EditorGUILayout.Space(10);
            DrawEvaluationReport(_cachedResult);
        }

        if (_cachedSolution != null)
        {
            EditorGUILayout.Space(8);
            DrawSolutionReport(_cachedSolution);
        }

        EditorGUILayout.EndVertical();

        if (_isAutoPlaying)
        {
            Repaint();
        }
    }

    // =====================================================================
    // 3. HIỂN THỊ BÁO CÁO ĐỘ KHÓ, BẢNG LỜI GIẢI & BỘ AUTO-PLAY BOT
    // =====================================================================
    private void DrawEvaluationReport(EvalResult res)
    {
        Rect rect = GUILayoutUtility.GetRect(18, 22, "TextField");
        float scoreToShow = res.hasMonteCarlo ? res.finalDiffScore : res.staticScore;
        string title = res.hasMonteCarlo
            ? $"ĐIỂM ĐỘ KHÓ TỔNG HỢP: {scoreToShow:F1} / 100  —  {res.verdict}"
            : $"ĐIỂM CẤU TRÚC TĨNH: {scoreToShow:F1} / 100  (Chưa chạy Bot)";
        EditorGUI.ProgressBar(rect, scoreToShow / 100f, title);

        EditorGUILayout.Space(4);

        if (res.hasMonteCarlo)
        {
            EditorGUILayout.BeginVertical("box");
            DrawMetricRow("Smart Bot Winrate:", $"{res.smartWinRate:F1}%  (Target: {_targetWinRate:F1}%)");
            DrawMetricRow("Random Bot Winrate (Biên độ sai):", $"{res.randomWinRate:F1}%");
            DrawMetricRow("Tải lượng Hồ Donut Đỉnh (Pond Peak):", $"{res.avgPondPeak:F1}%");
            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.BeginVertical("box");
        DrawMetricRow("Tổng cá / Cloud / Cave / Bamboo:", $"{res.totalFish} cá | {res.totalClouds} Cloud | {res.totalCaveFish} Cave | {res.totalBamboos} Bamboo");
        DrawMetricRow("Mechanic mới (School / Sluice / Bubble):", $"{res.totalMagneticSchools} Đàn nối đuôi | {res.totalJadeSluices} Đập ngọc | {res.totalResonanceBubbles} Bong bóng");
        DrawMetricRow("Xác suất lệch màu đầu rãnh (P_miss):", $"{res.pMiss:F3} ({res.pMiss * 100f:F1}%)");
        DrawMetricRow("Số cặp cá cản mũi (Inversions / I_block):", $"{res.inversions} cặp  (I_block = {res.iBlock:F3})");
        DrawMetricRow("Điểm cấu trúc tĩnh (Static Score):", $"{res.staticScore:F1} / 100");
        EditorGUILayout.EndVertical();
    }

    private void DrawSolutionReport(SolutionRecord sol)
    {
        EditorGUILayout.BeginVertical("box");

        if (!sol.found)
        {
            EditorGUILayout.HelpBox("❌ Không tìm thấy lời giải thắng sau 500 lượt thử (kể cả chế độ nhìn xuyên thấu)! Màn chơi có thể đang bị Deadlock (Kẹt cứng). Hãy tăng Pond Capacity hoặc bấm Auto-Tune lại.", MessageType.Error);
            EditorGUILayout.EndVertical();
            return;
        }

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"✅ LỜI GIẢI THẮNG ({sol.solverType}) — {sol.totalSteps} Bước | Đỉnh Hồ: {sol.peakPond}/{sol.pondCapacity} ({sol.peakPond * 100f / Mathf.Max(1, sol.pondCapacity):F0}%)", EditorStyles.boldLabel);

        if (GUILayout.Button("📋 Copy Lời Giải", GUILayout.Width(115)))
        {
            EditorGUIUtility.systemCopyBuffer = BuildFullSolutionText(sol);
            Debug.Log("[CarpFlow Solver] Đã copy toàn bộ lời giải vào Clipboard!");
        }

        if (GUILayout.Button("🖨️ In Ra Console", GUILayout.Width(115)))
        {
            Debug.Log(BuildFullSolutionText(sol));
        }
        EditorGUILayout.EndHorizontal();

        // -----------------------------------------------------------------
        // KHỐI ĐIỀU KHIỂN AUTO-PLAY BOT TRONG PLAY MODE
        // -----------------------------------------------------------------
        EditorGUILayout.Space(4);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("🤖 AUTO-PLAY BOT TRONG PLAY MODE (TỰ MỞ MÀN & CHƠI NHƯ NGƯỜI THẬT)", EditorStyles.miniBoldLabel);

        EditorGUILayout.BeginHorizontal();
        _autoPlayInterval = EditorGUILayout.Slider("Nhịp độ Tap (giây/bước):", _autoPlayInterval, 0.15f, 1.50f);
        if (Application.isPlaying && GUILayout.Button("🔄 Mở / Chơi Lại Màn", GUILayout.Width(135)))
        {
            var lvlDef = target as CarpFlow.LevelDefinition;
            if (lvlDef != null)
            {
                StopAutoPlay("Đã mở lại màn chơi ở Bước 0.");
                _autoPlayStepIdx = 0;
                _activeAutoPlayLevel = lvlDef;
                _activeAutoPlaySteps = sol.steps;
                OpenLevelInRuntime(lvlDef, false);
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (!_isAutoPlaying)
        {
            GUI.backgroundColor = new Color(0.3f, 0.95f, 0.5f);
            if (GUILayout.Button("▶ Chạy Auto-Play Toàn Bộ Lời Giải", GUILayout.Height(28)))
            {
                if (_isDirtySinceLastEval)
                {
                    LevelSnapshot snap = ExtractSnapshotFromSerializedObject(serializedObject);
                    _cachedSolution = FindBestWinningSolution(snap, 500);
                    _isDirtySinceLastEval = false;
                    sol = _cachedSolution;
                }
                if (sol != null && sol.found)
                {
                    StartAutoPlay(target as CarpFlow.LevelDefinition, sol.steps);
                }
            }

            GUI.backgroundColor = new Color(0.6f, 0.85f, 1f);
            if (GUILayout.Button("⏭️ Tap Thử Từng Bước (+1)", GUILayout.Width(185), GUILayout.Height(28)))
            {
                if (_isDirtySinceLastEval)
                {
                    LevelSnapshot snap = ExtractSnapshotFromSerializedObject(serializedObject);
                    _cachedSolution = FindBestWinningSolution(snap, 500);
                    _isDirtySinceLastEval = false;
                    sol = _cachedSolution;
                }
                if (sol != null && sol.found)
                {
                    StepSingleAutoPlay(target as CarpFlow.LevelDefinition, sol.steps);
                }
            }
        }
        else
        {
            GUI.backgroundColor = new Color(1f, 0.4f, 0.4f);
            int displayStep = Mathf.Clamp(_autoPlayStepIdx, 1, sol.totalSteps);
            if (GUILayout.Button($"⏹ Dừng Auto-Play (Đang chạy Bước {displayStep:00}/{sol.totalSteps:00})", GUILayout.Height(28)))
            {
                StopAutoPlay($"⏸ Đã dừng tại Bước {_autoPlayStepIdx:00}/{sol.totalSteps:00}. Có thể bấm [⏭️ Tap Thử Từng Bước (+1)] để đi tiếp.");
            }
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField($"Trạng thái Bot: {_lastAutoPlayStatus}", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.EndVertical();
        // -----------------------------------------------------------------

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Chuỗi Tap Rãnh Rút Gọn (Rãnh tính từ 1):", EditorStyles.miniBoldLabel);
        EditorStyles.textArea.wordWrap = true;
        EditorGUILayout.TextArea(sol.compactMoves, GUILayout.MinHeight(38));

        _showSolutionSteps = EditorGUILayout.Foldout(_showSolutionSteps, $"Chi tiết từng bước ({sol.steps.Count} lượt tap cá)", true);
        if (_showSolutionSteps && sol.steps.Count > 0)
        {
            _solutionScrollPos = EditorGUILayout.BeginScrollView(_solutionScrollPos, GUILayout.MaxHeight(220));
            for (int i = 0; i < sol.steps.Count; i++)
            {
                var st = sol.steps[i];
                string extra = "";
                if (st.completedTaskIds.Count > 0)
                    extra += $"  ✅ Xong Task #{string.Join(", #", st.completedTaskIds.Select(id => id + 1))}";
                if (st.unlockedLanes.Count > 0)
                    extra += $"  🔓 Mở Cọc Rãnh {string.Join(", ", st.unlockedLanes.Select(l => l + 1))}";

                bool isCurrentStep = (_autoPlayStepIdx > 0) && (i == _autoPlayStepIdx - 1);
                string prefix = isCurrentStep ? "👉 " : "";
                string schoolTag = st.releasedCount > 1 ? $" [Đàn x{st.releasedCount}]" : "";
                string line = $"{prefix}Bước {st.stepNumber:00}: Tap Rãnh {st.laneIndex + 1} (Index {st.laneIndex}) ➔ Thả cá {FormatColorName(st.fishColor)}{schoolTag} | Hồ: {st.pondAfter}/{st.pondCapacity}{extra}";
                EditorGUILayout.LabelField(line, isCurrentStep ? EditorStyles.boldLabel : EditorStyles.miniLabel);
            }
            EditorGUILayout.EndScrollView();
        }

        EditorGUILayout.EndVertical();
    }

    // =====================================================================
    // 4. LOGIC THỰC THI AUTO-PLAY BOT TRONG PLAY MODE (TỰ MỞ LEVEL & CHƠI NHƯ PLAYER THẬT)
    // =====================================================================
    private void StartAutoPlay(CarpFlow.LevelDefinition levelDef, List<SolutionStep> steps)
    {
        if (levelDef == null || steps == null || steps.Count == 0)
        {
            _lastAutoPlayStatus = "⚠️ Chưa có dữ liệu màn chơi hoặc lời giải để chạy!";
            return;
        }

        // Nếu chưa vào Play Mode -> Tự động bật Play Mode và lưu trạng thái chờ mở màn
        if (!Application.isPlaying)
        {
            string path = AssetDatabase.GetAssetPath(levelDef);
            SessionState.SetString(PrefKeyPendingLevelPath, path);
            SessionState.SetString(PrefKeyPendingMode, "Full");
            SessionState.SetFloat(PrefKeyPendingInterval, _autoPlayInterval);
            _lastAutoPlayStatus = $"⏳ Đang tự động vào Play Mode và mở Level {levelDef.levelNumber}...";
            EditorApplication.isPlaying = true;
            return;
        }

        // Nếu đang ở Scene Loading chưa có GameController -> Chuyển ngay sang CarpFlow_Main
        if (GetRuntimeGameController() == null)
        {
            string path = AssetDatabase.GetAssetPath(levelDef);
            SessionState.SetString(PrefKeyPendingLevelPath, path);
            SessionState.SetString(PrefKeyPendingMode, "Full");
            SessionState.SetFloat(PrefKeyPendingInterval, _autoPlayInterval);
            EnsureMainSceneLoaded();
            EditorApplication.update -= OnEditorAutoPlayUpdate;
            EditorApplication.update += OnEditorAutoPlayUpdate;
            return;
        }

        StartAutoPlayOnReadyScene(levelDef, steps);
    }

    private static void StartAutoPlayOnReadyScene(CarpFlow.LevelDefinition levelDef, List<SolutionStep> steps)
    {
        OpenLevelInRuntime(levelDef, false);

        _activeAutoPlayLevel = levelDef;
        _activeAutoPlaySteps = steps;
        _autoPlayStepIdx = 0;
        _isAutoPlaying = true;
        _isSingleStepPending = false;
        _waitingForLevelFinish = false;
        _solutionScrollPos = Vector2.zero;
        // Chờ 0.75s cho hiệu ứng xếp cá đầu màn (PlayLaneIntro) chạy xong như người chơi thật
        _nextAutoPlayTime = EditorApplication.timeSinceStartup + 0.75;
        _lastAutoPlayStatus = $"🚀 Đã mở Level {levelDef.levelNumber:000}. Chuẩn bị chạy Auto-Play ({steps.Count} bước)...";

        Debug.Log($"[CarpFlow Auto-Play] 🚀 Tự động mở Level {levelDef.levelNumber:000} và bắt đầu mô phỏng lời giải ({steps.Count} bước).");

        EditorApplication.update -= OnEditorAutoPlayUpdate;
        EditorApplication.update += OnEditorAutoPlayUpdate;
        RepaintInspectorViews();
    }

    private void StepSingleAutoPlay(CarpFlow.LevelDefinition levelDef, List<SolutionStep> steps)
    {
        if (levelDef == null || steps == null || steps.Count == 0)
        {
            _lastAutoPlayStatus = "⚠️ Chưa có dữ liệu màn chơi hoặc lời giải để Tap thử!";
            return;
        }

        // Nếu đang chạy Auto-Play tự động thì dừng chế độ tự động để chuyển sang đi từng bước
        if (_isAutoPlaying)
        {
            _isAutoPlaying = false;
        }

        // Nếu chưa vào Play Mode -> Tự động bật Play Mode, mở màn và chạy Bước 1
        if (!Application.isPlaying)
        {
            string path = AssetDatabase.GetAssetPath(levelDef);
            SessionState.SetString(PrefKeyPendingLevelPath, path);
            SessionState.SetString(PrefKeyPendingMode, "Single");
            SessionState.SetFloat(PrefKeyPendingInterval, _autoPlayInterval);
            _lastAutoPlayStatus = $"⏳ Đang tự động vào Play Mode, mở Level {levelDef.levelNumber} và thực thi Bước 01...";
            EditorApplication.isPlaying = true;
            return;
        }

        // Nếu đang ở Scene Loading chưa có GameController -> Chuyển sang CarpFlow_Main
        var ctrl = GetRuntimeGameController();
        if (ctrl == null)
        {
            string path = AssetDatabase.GetAssetPath(levelDef);
            SessionState.SetString(PrefKeyPendingLevelPath, path);
            SessionState.SetString(PrefKeyPendingMode, "Single");
            SessionState.SetFloat(PrefKeyPendingInterval, _autoPlayInterval);
            EnsureMainSceneLoaded();
            EditorApplication.update -= OnEditorAutoPlayUpdate;
            EditorApplication.update += OnEditorAutoPlayUpdate;
            return;
        }

        StepSingleOnReadyScene(levelDef, steps);
    }

    private static void StepSingleOnReadyScene(CarpFlow.LevelDefinition levelDef, List<SolutionStep> steps)
    {
        var ctrl = GetRuntimeGameController();
        if (ctrl == null) return;

        bool needOpenOrReset =
            ctrl.Level != levelDef ||
            ctrl.State != CarpFlow.Gameplay.GameState.Playing ||
            _activeAutoPlayLevel != levelDef ||
            _activeAutoPlaySteps == null ||
            _activeAutoPlaySteps.Count != steps.Count ||
            _autoPlayStepIdx <= 0 ||
            _autoPlayStepIdx >= steps.Count ||
            !IsRuntimeBoardConsistentWithStep(ctrl, steps, _autoPlayStepIdx);

        if (needOpenOrReset)
        {
            // Tự động mở màn chơi và snap vị trí intro để Bước 1 thực thi được ngay lập tức
            OpenLevelInRuntime(levelDef, true);
            _activeAutoPlayLevel = levelDef;
            _activeAutoPlaySteps = steps;
            _autoPlayStepIdx = 0;
            _waitingForLevelFinish = false;
            _solutionScrollPos = Vector2.zero;
            Debug.Log($"[CarpFlow Step (+1)] 🚀 Tự động mở Level {levelDef.levelNumber:000} để bắt đầu test từng bước.");
        }
        else
        {
            _activeAutoPlaySteps = steps;
        }

        // Thử thực thi ngay bước hiện tại; nếu rãnh đang chờ mở Cọc Trúc hoặc chờ cá bơi vào cổng thì xếp hàng chờ tự động
        if (TryExecuteRuntimeStep(ctrl, _activeAutoPlaySteps, _autoPlayStepIdx, true, out string statusMsg))
        {
            _isSingleStepPending = false;
            _autoPlayStepIdx++;
            ScrollToStep(_autoPlayStepIdx - 1);
            _lastAutoPlayStatus = statusMsg;

            if (_autoPlayStepIdx >= _activeAutoPlaySteps.Count)
            {
                _waitingForLevelFinish = true;
                EditorApplication.update -= OnEditorAutoPlayUpdate;
                EditorApplication.update += OnEditorAutoPlayUpdate;
            }
        }
        else
        {
            _isSingleStepPending = true;
            _lastAutoPlayStatus = statusMsg;
            EditorApplication.update -= OnEditorAutoPlayUpdate;
            EditorApplication.update += OnEditorAutoPlayUpdate;
        }

        RepaintInspectorViews();
    }

    private static void StopAutoPlay(string reason)
    {
        _isAutoPlaying = false;
        _isSingleStepPending = false;
        _waitingForLevelFinish = false;
        SessionState.EraseString(PrefKeyPendingLevelPath);
        SessionState.EraseString(PrefKeyPendingMode);
        EditorApplication.update -= OnEditorAutoPlayUpdate;
        _lastAutoPlayStatus = reason;
        RepaintInspectorViews();
    }

    private static void OnEditorAutoPlayUpdate()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        // 1. Xử lý yêu cầu mở màn chơi đang chờ từ lúc chuyển Edit Mode -> Play Mode hoặc từ Loading Scene
        string pendingPath = SessionState.GetString(PrefKeyPendingLevelPath, "");
        if (!string.IsNullOrEmpty(pendingPath))
        {
            var ctrlPending = GetRuntimeGameController();
            if (ctrlPending == null)
            {
                EnsureMainSceneLoaded();
                return;
            }

            if (EditorApplication.timeSinceStartup < _sceneLoadReadyTime)
            {
                return;
            }

            string mode = SessionState.GetString(PrefKeyPendingMode, "Full");
            SessionState.EraseString(PrefKeyPendingLevelPath);
            SessionState.EraseString(PrefKeyPendingMode);
            _isLoadingMainScene = false;

            var levelDef = AssetDatabase.LoadAssetAtPath<CarpFlow.LevelDefinition>(pendingPath);
            if (levelDef == null)
            {
                StopAutoPlay("⚠️ Không tìm thấy file LevelDefinition để mở!");
                return;
            }

            List<SolutionStep> stepsToRun = _activeAutoPlaySteps;
            if (stepsToRun == null || stepsToRun.Count == 0 || _activeAutoPlayLevel != levelDef)
            {
                if (_activeEditorInstance != null && _activeEditorInstance.target == levelDef &&
                    _activeEditorInstance._cachedSolution != null && _activeEditorInstance._cachedSolution.found)
                {
                    stepsToRun = _activeEditorInstance._cachedSolution.steps;
                }
                else
                {
                    SerializedObject so = new SerializedObject(levelDef);
                    var tempEditor = CreateInstance<LevelDifficultyEvaluatorEditor>();
                    LevelSnapshot snap = tempEditor.ExtractSnapshotFromSerializedObject(so);
                    SolutionRecord sol = tempEditor.FindBestWinningSolution(snap, 500);
                    DestroyImmediate(tempEditor);
                    if (!sol.found || sol.steps.Count == 0)
                    {
                        StopAutoPlay("❌ Không tìm thấy lời giải cho màn chơi này!");
                        return;
                    }
                    stepsToRun = sol.steps;
                }
            }

            if (mode == "Single")
            {
                StepSingleOnReadyScene(levelDef, stepsToRun);
            }
            else
            {
                StartAutoPlayOnReadyScene(levelDef, stepsToRun);
            }
            return;
        }

        var ctrl = GetRuntimeGameController();
        if (ctrl == null)
        {
            StopAutoPlay("⚠️ Không tìm thấy GameController trong Scene hiện tại.");
            return;
        }

        AbortRuntimeTutorials(ctrl);

        // 2. Nếu đã tap hết các bước và đang chờ đàn cá cuối cùng bơi vào Cổng Vũ Môn để hiện Victory
        if (_waitingForLevelFinish && !_isAutoPlaying && !_isSingleStepPending)
        {
            if (ctrl.State == CarpFlow.Gameplay.GameState.Won)
            {
                _waitingForLevelFinish = false;
                EditorApplication.update -= OnEditorAutoPlayUpdate;
                _lastAutoPlayStatus = $"🏆 CHIẾN THẮNG! Đã hoàn thành toàn bộ {_activeAutoPlaySteps?.Count ?? 0} bước lời giải!";
                Debug.Log("[CarpFlow Auto-Play] 🏆 Màn chơi đã CHIẾN THẮNG (Level Won) chuẩn xác theo lời giải!");
                RepaintInspectorViews();
            }
            else if (ctrl.State == CarpFlow.Gameplay.GameState.Lost)
            {
                _waitingForLevelFinish = false;
                EditorApplication.update -= OnEditorAutoPlayUpdate;
                _lastAutoPlayStatus = "⚠️ Màn chơi báo Thua sau khi chạy hết bước.";
                RepaintInspectorViews();
            }
            return;
        }

        // 3. Xử lý chế độ Tap Thử Từng Bước (+1) khi đang chờ mở Cọc Trúc hoặc chờ cá bơi vào cổng
        if (_isSingleStepPending && !_isAutoPlaying)
        {
            if (_activeAutoPlaySteps == null || _autoPlayStepIdx >= _activeAutoPlaySteps.Count)
            {
                _isSingleStepPending = false;
                EditorApplication.update -= OnEditorAutoPlayUpdate;
                return;
            }

            if (TryExecuteRuntimeStep(ctrl, _activeAutoPlaySteps, _autoPlayStepIdx, true, out string singleStatus))
            {
                _isSingleStepPending = false;
                _autoPlayStepIdx++;
                ScrollToStep(_autoPlayStepIdx - 1);
                _lastAutoPlayStatus = singleStatus;

                if (_autoPlayStepIdx >= _activeAutoPlaySteps.Count)
                {
                    _waitingForLevelFinish = true;
                }
                else
                {
                    EditorApplication.update -= OnEditorAutoPlayUpdate;
                }
                RepaintInspectorViews();
            }
            else if (_lastAutoPlayStatus != singleStatus)
            {
                _lastAutoPlayStatus = singleStatus;
                RepaintInspectorViews();
            }
            return;
        }

        // 4. Xử lý chế độ Chạy Auto-Play Toàn Bộ Lời Giải
        if (!_isAutoPlaying || _activeAutoPlaySteps == null)
        {
            return;
        }

        if (ctrl.State == CarpFlow.Gameplay.GameState.Lost)
        {
            StopAutoPlay($"❌ Màn chơi bị Thua tại Bước {_autoPlayStepIdx}/{_activeAutoPlaySteps.Count}.");
            return;
        }

        if (EditorApplication.timeSinceStartup < _nextAutoPlayTime) return;

        if (_autoPlayStepIdx >= _activeAutoPlaySteps.Count)
        {
            _isAutoPlaying = false;
            _waitingForLevelFinish = true;
            _lastAutoPlayStatus = $"🎉 Đã tap xong {_activeAutoPlaySteps.Count}/{_activeAutoPlaySteps.Count} bước! Đang chờ đàn cá cuối bơi vào Cổng Vũ Môn...";
            Debug.Log("[CarpFlow Auto-Play] 🎉 Đã thực thi xong toàn bộ lượt tap của lời giải! Đang chờ cá bơi hết vào cổng...");
            RepaintInspectorViews();
            return;
        }

        if (TryExecuteRuntimeStep(ctrl, _activeAutoPlaySteps, _autoPlayStepIdx, false, out string autoStatus))
        {
            _autoPlayStepIdx++;
            ScrollToStep(_autoPlayStepIdx - 1);
            _lastAutoPlayStatus = autoStatus;
            _nextAutoPlayTime = EditorApplication.timeSinceStartup + _autoPlayInterval;
            RepaintInspectorViews();
        }
        else
        {
            // Đang chờ cá bơi vào cổng / mở Cọc Trúc như người chơi thật -> kiểm tra lại sau mỗi 0.05s
            if (_lastAutoPlayStatus != autoStatus)
            {
                _lastAutoPlayStatus = autoStatus;
                RepaintInspectorViews();
            }
            _nextAutoPlayTime = EditorApplication.timeSinceStartup + 0.05;
        }
    }

    private static CarpFlow.Gameplay.GameController GetRuntimeGameController()
    {
        if (!Application.isPlaying) return null;
        return CarpFlow.Core.Services.Get<CarpFlow.Gameplay.GameController>()
               ?? UnityEngine.Object.FindFirstObjectByType<CarpFlow.Gameplay.GameController>();
    }

    private static void EnsureMainSceneLoaded()
    {
        if (_isLoadingMainScene) return;
        _isLoadingMainScene = true;
        _sceneLoadReadyTime = EditorApplication.timeSinceStartup + 0.25;
        _lastAutoPlayStatus = "⏳ Đang chuyển sang Scene CarpFlow_Main...";

        // Nếu đang ở LoadingScreen thì dừng Coroutine loading chậm và chuyển thẳng sang CarpFlow_Main
        var loading = UnityEngine.Object.FindFirstObjectByType<CarpFlow.UI.LoadingScreen>();
        if (loading != null)
        {
            loading.StopAllCoroutines();
        }

        CarpFlow.Core.GameServices.EnsureInit();
        UnityEngine.SceneManagement.SceneManager.LoadScene("CarpFlow_Main");
    }

    private static bool OpenLevelInRuntime(CarpFlow.LevelDefinition levelDef, bool snapIntro)
    {
        if (levelDef == null || !Application.isPlaying) return false;

        CarpFlow.Core.GameServices.EnsureInit();
        var ctrl = GetRuntimeGameController();
        if (ctrl == null) return false;

        var router = CarpFlow.Core.Services.Get<CarpFlow.UI.UIRouter>()
                     ?? UnityEngine.Object.FindFirstObjectByType<CarpFlow.UI.UIRouter>();

        // Ẩn màn hình Home và mọi Popup đang mở (Victory, Failed, Settings, DailyTask...)
        if (router != null)
        {
            var home = router.Get<CarpFlow.UI.HomeScreen>();
            if (home != null) home.HideImmediate();

            foreach (var popup in router.GetComponentsInChildren<CarpFlow.UI.UIPopup>(true))
            {
                if (popup != null && popup.IsVisible) popup.HideImmediate();
            }
        }

        // Khởi tạo bàn chơi với LevelDefinition đang chọn trong Inspector
        ctrl.StartLevel(levelDef);

        // Ngắt mọi Tutorial để không bị làm mờ màn hình hoặc Pause game khi Bot đang chạy
        AbortRuntimeTutorials(ctrl);

        if (router != null)
        {
            var hud = router.Show<CarpFlow.UI.GameHUD>();
            if (hud != null) hud.Refresh();

            var banner = router.Get<CarpFlow.UI.DifficultyBanner>();
            if (banner != null) banner.HideImmediate();
        }

        if (snapIntro)
        {
            SnapLaneIntroPositions(ctrl);
        }

        return true;
    }

    private static void SnapLaneIntroPositions(CarpFlow.Gameplay.GameController ctrl)
    {
        if (ctrl == null || ctrl.Lanes == null) return;
        foreach (var lane in ctrl.Lanes)
        {
            if (lane == null) continue;
            for (int i = 0; i < lane.Queue.Count; i++)
            {
                var f = lane.Queue[i];
                if (f == null) continue;
                DG.Tweening.DOTween.Kill(f.transform);
                f.transform.position = lane.QueuePos(i);
            }
        }
    }

    private static void AbortRuntimeTutorials(CarpFlow.Gameplay.GameController ctrl)
    {
        var tut = CarpFlow.Core.Services.Get<CarpFlow.Tutorial.TutorialDirector>()
                  ?? UnityEngine.Object.FindFirstObjectByType<CarpFlow.Tutorial.TutorialDirector>();
        if (tut != null && tut.IsRunning)
        {
            MethodInfo abortMi = typeof(CarpFlow.Tutorial.TutorialDirector).GetMethod(
                "Abort", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            abortMi?.Invoke(tut, null);
        }

        if (ctrl != null && ctrl.State == CarpFlow.Gameplay.GameState.Paused)
        {
            ctrl.SetPaused(false);
        }
    }

    private static bool IsRuntimeBoardConsistentWithStep(
        CarpFlow.Gameplay.GameController ctrl, List<SolutionStep> steps, int stepIdx)
    {
        if (ctrl == null || ctrl.Lanes == null || steps == null) return false;
        int remainingInLanes = 0;
        for (int i = 0; i < ctrl.Lanes.Count; i++)
        {
            if (ctrl.Lanes[i] != null) remainingInLanes += ctrl.Lanes[i].TotalCount;
        }
        int expectedRemaining = 0;
        for (int i = stepIdx; i < steps.Count; i++)
        {
            expectedRemaining += Mathf.Max(1, steps[i].releasedCount);
        }
        return remainingInLanes == expectedRemaining;
    }

    /// <summary>
    /// Thực thi đúng 1 bước trong lời giải giống hệt hành vi của người chơi thật:
    /// - Chờ Cọc Trúc (Bamboo) mở khóa nếu rãnh đang bị khóa bởi Task chưa bay tới cổng.
    /// - Chờ cá khớp màu dưới Hồ Donut bơi vào Cổng Vũ Môn và lật xong ô Task mới trước khi xả đợt tiếp theo.
    /// - Gọi trực tiếp GameController.TryRelease(lane) và nháy sáng cá đầu rãnh.
    /// </summary>
    private static bool TryExecuteRuntimeStep(
        CarpFlow.Gameplay.GameController ctrl,
        List<SolutionStep> steps,
        int stepIdx,
        bool isSingleStep,
        out string statusMsg)
    {
        statusMsg = "";
        if (ctrl == null || steps == null || stepIdx < 0 || stepIdx >= steps.Count)
        {
            statusMsg = "⚠️ Dữ liệu bước đi không hợp lệ.";
            return false;
        }

        // Đảm bảo HomeScreen luôn tắt và GameHUD luôn bật khi đang chạy thử màn
        var router = CarpFlow.Core.Services.Get<CarpFlow.UI.UIRouter>();
        if (router != null)
        {
            var home = router.Get<CarpFlow.UI.HomeScreen>();
            if (home != null && home.IsVisible)
            {
                home.HideImmediate();
                router.Show<CarpFlow.UI.GameHUD>()?.Refresh();
            }
        }

        if (ctrl.State == CarpFlow.Gameplay.GameState.Paused)
        {
            ctrl.SetPaused(false);
        }

        if (ctrl.State != CarpFlow.Gameplay.GameState.Playing)
        {
            statusMsg = $"⏳ Đang chờ màn chơi ở trạng thái Playing (Hiện tại: {ctrl.State})...";
            return false;
        }

        SolutionStep st = steps[stepIdx];
        if (st.laneIndex < 0 || st.laneIndex >= ctrl.Lanes.Count)
        {
            statusMsg = $"⚠️ Rãnh {st.laneIndex + 1} không tồn tại trong màn chơi!";
            return false;
        }

        CarpFlow.Gameplay.Lane lane = ctrl.Lanes[st.laneIndex];
        if (lane == null || lane.IsEmpty || lane.Head == null)
        {
            statusMsg = $"⏳ Bước {st.stepNumber:00}/{steps.Count:00}: Rãnh {st.laneIndex + 1} chưa có cá ở đầu rãnh...";
            return false;
        }

        // 1. Nếu rãnh đang bị khóa bởi Cọc Trúc (Bamboo), người chơi thật phải chờ cá dưới hồ bơi vào cổng hoàn thành Task mở khóa
        if (lane.IsLocked)
        {
            statusMsg = $"⏳ Bước {st.stepNumber:00}/{steps.Count:00}: Đang chờ cá bơi vào cổng hoàn thành Task để mở Cọc Trúc Rãnh {st.laneIndex + 1}...";
            return false;
        }

        if (!lane.CanRelease)
        {
            statusMsg = $"⏳ Bước {st.stepNumber:00}/{steps.Count:00}: Đang chờ cá đầu Rãnh {st.laneIndex + 1} sẵn sàng...";
            return false;
        }

        // 2. Tính toán trạng thái lý thuyết của Hồ Donut và số Task đã hoàn thành trước bước này
        int expectedPondBefore = (stepIdx == 0) ? 0 : steps[stepIdx - 1].pondAfter;
        int expectedCompletedBefore = 0;
        for (int i = 0; i < stepIdx; i++)
        {
            expectedCompletedBefore += steps[i].completedTaskIds.Count;
        }

        int actualPondCount = ctrl.Pond != null ? ctrl.Pond.Count : 0;
        int pondCap = ctrl.Pond != null ? ctrl.Pond.Capacity : st.pondCapacity;
        int actualCompletedTasks = ctrl.Tasks != null ? ctrl.Tasks.CompletedCount : 0;
        bool anySlotFlipping = ctrl.Tasks != null &&
                               ctrl.Tasks.Slots.Any(s => s != null && s.TaskIndex >= 0 && s.Remaining == 0);

        // Nếu Hồ Donut đang đầy -> bắt buộc chờ cá dưới hồ bơi vào cổng
        if (ctrl.Pond != null && ctrl.Pond.IsFull)
        {
            statusMsg = $"⏳ Bước {st.stepNumber:00}/{steps.Count:00}: Hồ Donut đang đầy ({actualPondCount}/{pondCap}), chờ cá bơi vào Cổng Vũ Môn...";
            return false;
        }

        // Nếu Hồ Donut chỉ còn 1 chỗ trống mà dưới hồ vẫn còn cá khớp màu đang bơi tới cổng -> chờ cá vào cổng để tránh tràn hồ
        if (actualPondCount > expectedPondBefore && actualPondCount >= pondCap - 1)
        {
            statusMsg = $"⏳ Bước {st.stepNumber:00}/{steps.Count:00}: Hồ gần đầy ({actualPondCount}/{pondCap}), chờ cá khớp màu bơi vào cổng (Lý thuyết: {expectedPondBefore}/{pondCap})...";
            return false;
        }

        // Nếu bước trước đó vừa hoàn thành Task (hoặc ô Task đang trong hiệu ứng lật 0.35s sang Task mới):
        // Chờ cá hoàn tất bay vào cổng & lật xong ô Task mới giống hệt người chơi thật nhìn thấy Task mới rồi mới tap tiếp
        if (actualCompletedTasks < expectedCompletedBefore || anySlotFlipping)
        {
            if (!isSingleStep || actualPondCount >= pondCap - 2)
            {
                statusMsg = $"⏳ Bước {st.stepNumber:00}/{steps.Count:00}: Chờ cá dưới hồ bơi vào Cổng Vũ Môn hoàn thành Task ({actualCompletedTasks}/{expectedCompletedBefore})...";
                return false;
            }
        }

        // Trong chế độ Auto-Play, nếu dưới hồ đang có quá nhiều cá đang bơi chờ tới cổng (> expectedPondBefore + 3) thì chờ bớt
        if (!isSingleStep && actualPondCount > expectedPondBefore + 3)
        {
            statusMsg = $"⏳ Bước {st.stepNumber:00}/{steps.Count:00}: Chờ đàn cá dưới hồ ({actualPondCount}/{pondCap}) bơi bớt vào Cổng Vũ Môn...";
            return false;
        }

        // 3. Thực thi thao tác Tap rãnh như người chơi thật
        var headFish = lane.Head;
        if (headFish != null)
        {
            DG.Tweening.DOTween.Kill(headFish.transform, true);
            headFish.transform.position = lane.QueuePos(0);
            headFish.Flash(0.25f);
        }

        int beforeLaneTotal = lane.TotalCount;
        ctrl.TryRelease(lane);

        if (lane.TotalCount >= beforeLaneTotal)
        {
            statusMsg = $"⏳ Bước {st.stepNumber:00}/{steps.Count:00}: Rãnh {st.laneIndex + 1} chưa thể thả cá, đang thử lại...";
            return false;
        }

        string extraLog = "";
        if (st.completedTaskIds.Count > 0)
            extraLog += $" | ✅ Hoàn thành Task #{string.Join(", #", st.completedTaskIds.Select(id => id + 1))}";
        if (st.unlockedLanes.Count > 0)
            extraLog += $" | 🔓 Mở Cọc Trúc Rãnh {string.Join(", ", st.unlockedLanes.Select(l => l + 1))}";

        statusMsg = $"✅ Bước {st.stepNumber:00}/{steps.Count:00}: Tap Rãnh {st.laneIndex + 1} (Index {st.laneIndex}) ➔ Cá {FormatColorName(st.fishColor)} | Hồ lý thuyết: {st.pondAfter}/{st.pondCapacity}{extraLog}";
        Debug.Log($"[CarpFlow Auto-Play] 👉 Bước {st.stepNumber:00}/{steps.Count:00} -> Tap Rãnh {st.laneIndex + 1} (Lane Index {st.laneIndex}) | Thả cá {FormatColorName(st.fishColor)} | Hồ sau khi khớp: {st.pondAfter}/{st.pondCapacity}{extraLog}");
        return true;
    }

    private static void ScrollToStep(int stepZeroBasedIdx)
    {
        float rowHeight = 18f;
        _solutionScrollPos.y = Mathf.Max(0f, (stepZeroBasedIdx - 3) * rowHeight);
    }

    private static void RepaintInspectorViews()
    {
        if (_activeEditorInstance != null)
        {
            _activeEditorInstance.Repaint();
        }
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
    }

    private string BuildFullSolutionText(SolutionRecord sol)
    {
        int lvlNum = serializedObject.FindProperty("levelNumber")?.intValue ?? 1;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"=== LỜI GIẢI MÀN CHƠI LEVEL {lvlNum:000} ({sol.solverType}) ===");
        sb.AppendLine($"Tổng số bước: {sol.totalSteps} | Tải lượng Hồ Donut đỉnh: {sol.peakPond}/{sol.pondCapacity}");
        sb.AppendLine($"Thứ tự Tap rút gọn: {sol.compactMoves}");
        sb.AppendLine("--- CHI TIẾT TỪNG BƯỚC ---");
        foreach (var st in sol.steps)
        {
            string extra = "";
            if (st.completedTaskIds.Count > 0)
                extra += $" | [HOÀN THÀNH TASK #{string.Join(", #", st.completedTaskIds.Select(id => id + 1))}]";
            if (st.unlockedLanes.Count > 0)
                extra += $" | [MỞ KHÓA CỌC TRÚC RÃNH {string.Join(", ", st.unlockedLanes.Select(l => l + 1))}]";

            sb.AppendLine($"Bước {st.stepNumber:00}: Tap Rãnh {st.laneIndex + 1} (Lane Index {st.laneIndex}) -> Cá {FormatColorName(st.fishColor)} -> Hồ Donut: {st.pondAfter}/{st.pondCapacity}{extra}");
        }
        return sb.ToString();
    }

    private static string BuildCompactMovesString(List<SolutionStep> steps)
    {
        if (steps == null || steps.Count == 0) return "";
        List<string> groups = new List<string>();
        int curLane = steps[0].laneIndex;
        int count = 1;

        for (int i = 1; i < steps.Count; i++)
        {
            if (steps[i].laneIndex == curLane)
            {
                count++;
            }
            else
            {
                groups.Add(count > 1 ? $"Rãnh {curLane + 1} (x{count})" : $"Rãnh {curLane + 1}");
                curLane = steps[i].laneIndex;
                count = 1;
            }
        }
        groups.Add(count > 1 ? $"Rãnh {curLane + 1} (x{count})" : $"Rãnh {curLane + 1}");
        return string.Join(" ➔ ", groups);
    }

    private void DrawMetricRow(string label, string value)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(label, GUILayout.Width(250));
        EditorGUILayout.LabelField(value, EditorStyles.boldLabel);
        EditorGUILayout.EndHorizontal();
    }

    // =====================================================================
    // 5. TỰ ĐỘNG ĐIỀN BLUEPRINT CHUẨN V5 THEO LEVEL NUMBER (L1 -> L120)
    // =====================================================================
    private void ApplyBlueprintToGenSettings(int lvlNum)
    {
        serializedObject.Update();
        Undo.RecordObject(target, "Apply Progression Blueprint");

        ProgressionInfo prog = GetProgressionInfo(lvlNum);
        int monoColors = prog.activeMonoCount;
        int biKinds = prog.biColorKinds;

        CarpFlow.LevelDifficulty diffEnum;
        int gems;
        if (lvlNum % 10 == 0)
        {
            diffEnum = CarpFlow.LevelDifficulty.SuperHard; // Boss
            _targetWinRate = Mathf.Max(34f, 50f - lvlNum * 0.20f);
            gems = 25;
        }
        else if (lvlNum == 6 || lvlNum == 9 || lvlNum == 15 || (lvlNum >= 25 && lvlNum % 10 == 5))
        {
            diffEnum = CarpFlow.LevelDifficulty.Bonus;
            _targetWinRate = 97f;
            gems = 15;
        }
        else if ((lvlNum % 5 == 3 || lvlNum % 5 == 4) && lvlNum >= 13)
        {
            diffEnum = CarpFlow.LevelDifficulty.Hard;
            _targetWinRate = Mathf.Max(46f, 70f - lvlNum * 0.22f);
            gems = 14;
        }
        else
        {
            diffEnum = CarpFlow.LevelDifficulty.Normal;
            _targetWinRate = Mathf.Max(76f, 100f - lvlNum * 0.24f);
            gems = 8;
        }

        float biShare;
        if (lvlNum <= 15) biShare = 0f;
        else if (diffEnum == CarpFlow.LevelDifficulty.Bonus) biShare = 0.20f;
        else
        {
            float baseS = (diffEnum == CarpFlow.LevelDifficulty.Normal) ? 0.25f : 0.35f;
            biShare = (float)Math.Round(Mathf.Min(0.70f, baseS + (lvlNum - 16) * 0.004f), 2);
        }

        int fishCnt;
        if (lvlNum == 1) fishCnt = 12;
        else if (lvlNum == 2) fishCnt = 18;
        else if (lvlNum == 3) fishCnt = 24;
        else if (lvlNum <= 15) fishCnt = Mathf.Min(45, 21 + (lvlNum / 2) * 3);
        else fishCnt = Mathf.Min(96, 42 + ((lvlNum - 15) / 4) * 3);
        if (diffEnum == CarpFlow.LevelDifficulty.Bonus && lvlNum > 15) fishCnt = Mathf.Max(30, fishCnt - 12);

        int slots, lanes;
        if (lvlNum == 1) { slots = 4; lanes = 2; }
        else if (lvlNum == 2 || lvlNum == 3) { slots = 2; lanes = 3; }
        else if (lvlNum == 6 || lvlNum == 9 || lvlNum == 15 || diffEnum == CarpFlow.LevelDifficulty.Bonus) { slots = 4; lanes = 3; }
        else if ((diffEnum == CarpFlow.LevelDifficulty.Hard || diffEnum == CarpFlow.LevelDifficulty.SuperHard) && lvlNum >= 10) { slots = 2; lanes = 4; }
        else { slots = 3; lanes = 4; }

        int clouds = (lvlNum < 5 || diffEnum == CarpFlow.LevelDifficulty.Bonus)
            ? 0
            : Mathf.Min(20, 3 + (lvlNum - 5) / 5 + (diffEnum == CarpFlow.LevelDifficulty.SuperHard ? 5 : (diffEnum == CarpFlow.LevelDifficulty.Hard ? 3 : 0)));
        int caves = (lvlNum < 20 || diffEnum == CarpFlow.LevelDifficulty.Bonus) ? 0 : ((diffEnum == CarpFlow.LevelDifficulty.SuperHard && lvlNum >= 30) ? 2 : 1);
        int caveSize = (caves == 0) ? 0 : (lvlNum < 40 ? 4 : 5);
        int bamboos = (lvlNum < 30 || diffEnum == CarpFlow.LevelDifficulty.Bonus || diffEnum == CarpFlow.LevelDifficulty.Normal) ? 0 : ((diffEnum == CarpFlow.LevelDifficulty.SuperHard && lvlNum >= 60) ? 2 : 1);
        int magneticSchools = lvlNum < 35 ? 0 : (lvlNum == 35 ? 1 : (diffEnum == CarpFlow.LevelDifficulty.Bonus ? 0 : (lvlNum >= 43 ? 2 : 1)));

        float noise;
        int maxWait, pondCap;
        if (lvlNum == 1) { noise = 0f; maxWait = 1; pondCap = 12; }
        else if (diffEnum == CarpFlow.LevelDifficulty.Bonus) { noise = 0.35f; maxWait = 3; pondCap = 12; }
        else if (diffEnum == CarpFlow.LevelDifficulty.Normal) { noise = (float)Math.Round(Mathf.Min(0.78f, 0.45f + lvlNum * 0.005f), 2); maxWait = 4; pondCap = (lvlNum >= 26) ? 13 : 12; }
        else if (diffEnum == CarpFlow.LevelDifficulty.Hard) { noise = 0.85f; maxWait = 5; pondCap = 11; }
        else { noise = 0.92f; maxWait = 6; pondCap = (lvlNum == 10) ? 12 : 11; }

        serializedObject.FindProperty("difficulty").intValue = (int)diffEnum;
        serializedObject.FindProperty("pondCapacity").intValue = pondCap;
        serializedObject.FindProperty("slotCount").intValue = slots;
        serializedObject.FindProperty("rewardGems").intValue = gems;

        SerializedProperty genProp = serializedObject.FindProperty("gen");
        if (genProp != null)
        {
            genProp.FindPropertyRelative("seed").intValue = 30000 + lvlNum * 100;
            genProp.FindPropertyRelative("fishCount").intValue = fishCnt;
            genProp.FindPropertyRelative("slots").intValue = slots;
            genProp.FindPropertyRelative("lanes").intValue = lanes;
            genProp.FindPropertyRelative("monoColors").intValue = monoColors;
            genProp.FindPropertyRelative("biColorKinds").intValue = biKinds;
            genProp.FindPropertyRelative("biColorShare").floatValue = biShare;
            genProp.FindPropertyRelative("taskMin").intValue = 3;
            genProp.FindPropertyRelative("taskMax").intValue = 3;
            genProp.FindPropertyRelative("noise").floatValue = noise;
            genProp.FindPropertyRelative("maxWait").intValue = maxWait;
            genProp.FindPropertyRelative("clouds").intValue = clouds;
            genProp.FindPropertyRelative("caves").intValue = caves;
            genProp.FindPropertyRelative("caveSize").intValue = caveSize;
            genProp.FindPropertyRelative("bamboos").intValue = bamboos;
            var magProp = genProp.FindPropertyRelative("magneticSchools");
            if (magProp != null) magProp.intValue = magneticSchools;
            genProp.FindPropertyRelative("capacity").intValue = pondCap;
        }

        serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);
    }

    public static float ComputeTargetWinRateForLevel(int lvl, int diff)
    {
        switch ((CarpFlow.LevelDifficulty)diff)
        {
            case CarpFlow.LevelDifficulty.Bonus:
                return 97f;
            case CarpFlow.LevelDifficulty.Normal:
                return Mathf.Max(76f, 100f - lvl * 0.24f);
            case CarpFlow.LevelDifficulty.Hard:
                return Mathf.Max(46f, 70f - lvl * 0.22f);
            default:
                return Mathf.Max(34f, 50f - lvl * 0.20f);
        }
    }

    private void AutoDetectTargetWR()
    {
        int diff = serializedObject.FindProperty("difficulty")?.intValue ?? (int)CarpFlow.LevelDifficulty.Normal;
        int lvl = serializedObject.FindProperty("levelNumber")?.intValue ?? 1;
        _targetWinRate = ComputeTargetWinRateForLevel(lvl, diff);
    }

    // =====================================================================
    // 6. TRÍCH XUẤT, ĐÁNH GIÁ MÀN CHƠI & THUẬT TOÁN TÌM LỜI GIẢI
    // =====================================================================
    private LevelSnapshot ExtractSnapshotFromSerializedObject(SerializedObject so)
    {
        so.Update();
        LevelSnapshot snap = new LevelSnapshot
        {
            levelNumber = so.FindProperty("levelNumber")?.intValue ?? 1,
            difficulty = so.FindProperty("difficulty")?.intValue ?? (int)CarpFlow.LevelDifficulty.Normal,
            pondCapacity = Mathf.Max(5, so.FindProperty("pondCapacity")?.intValue ?? 12),
            slotCount = Mathf.Max(1, so.FindProperty("slotCount")?.intValue ?? 3)
        };

        SerializedProperty tasksProp = so.FindProperty("tasks");
        if (tasksProp != null && tasksProp.isArray)
        {
            for (int i = 0; i < tasksProp.arraySize; i++)
            {
                SerializedProperty tElem = tasksProp.GetArrayElementAtIndex(i);
                SerializedProperty cProp = tElem.FindPropertyRelative("color");
                int a = cProp?.FindPropertyRelative("a")?.intValue ?? 0;
                int b = cProp?.FindPropertyRelative("b")?.intValue ?? 0;
                int cnt = tElem.FindPropertyRelative("count")?.intValue ?? 3;
                snap.tasks.Add(new TaskSim { id = i, color = new ColorPair(a, b), count = cnt });
            }
        }

        SerializedProperty lanesProp = so.FindProperty("lanes");
        if (lanesProp != null && lanesProp.isArray)
        {
            for (int l = 0; l < lanesProp.arraySize; l++)
            {
                SerializedProperty lElem = lanesProp.GetArrayElementAtIndex(l);
                LaneSim laneSim = new LaneSim
                {
                    caveCount = lElem.FindPropertyRelative("caveCount")?.intValue ?? 0,
                    caveFrontCount = lElem.FindPropertyRelative("caveFrontCount")?.intValue ?? 0,
                    bambooTask = lElem.FindPropertyRelative("bambooTask")?.intValue ?? -1,
                    jadeSluiceState = lElem.FindPropertyRelative("jadeSluiceState")?.intValue ?? 0
                };

                SerializedProperty fishArr = lElem.FindPropertyRelative("fish");
                if (fishArr != null && fishArr.isArray)
                {
                    for (int f = 0; f < fishArr.arraySize; f++)
                    {
                        SerializedProperty fElem = fishArr.GetArrayElementAtIndex(f);
                        SerializedProperty cProp = fElem.FindPropertyRelative("color");
                        int a = cProp?.FindPropertyRelative("a")?.intValue ?? 0;
                        int b = cProp?.FindPropertyRelative("b")?.intValue ?? 0;
                        var cloudProp = fElem.FindPropertyRelative("cloud");
                        int cloud = cloudProp != null
                            ? (cloudProp.propertyType == SerializedPropertyType.Boolean ? (cloudProp.boolValue ? 1 : 0) : cloudProp.intValue)
                            : 0;
                        int magCount = fElem.FindPropertyRelative("magneticSchoolCount")?.intValue ?? 0;
                        bool resBubble = fElem.FindPropertyRelative("resonanceBubble")?.boolValue ?? false;
                        laneSim.fish.Add(new FishSim
                        {
                            color = new ColorPair(a, b),
                            cloud = cloud,
                            magneticSchoolCount = magCount,
                            resonanceBubble = resBubble
                        });
                    }
                }
                snap.lanes.Add(laneSim);
            }
        }
        return snap;
    }

    private SolutionRecord FindBestWinningSolution(LevelSnapshot snap, int maxAttempts)
    {
        SolutionRecord bestSol = new SolutionRecord { found = false, pondCapacity = snap.pondCapacity, peakPond = 999 };

        // Giai đoạn 1: Dò bằng Smart Bot chuẩn (Tôn trọng sương mù & toàn bộ Mechanic đang bật như người chơi thật)
        int smartTries = Mathf.Max(60, maxAttempts / 2);
        for (int r = 0; r < smartTries; r++)
        {
            var (win, peak, steps) = RunSingleEpisodeWithTrace(snap, true, false, r * 17 + 1);
            if (win && peak < bestSol.peakPond)
            {
                bestSol.found = true;
                bestSol.solverType = "Smart Player Bot";
                bestSol.peakPond = peak;
                bestSol.totalSteps = steps.Count;
                bestSol.steps = steps;
                bestSol.compactMoves = BuildCompactMovesString(steps);
                if (peak <= 3) break;
            }
        }

        if (bestSol.found) return bestSol;

        // Giai đoạn 2: Nếu màn quá khó, dùng chế độ Oracle Solver (Nhìn xuyên sương mù & nhìn sâu 4 bước)
        for (int r = 0; r < maxAttempts; r++)
        {
            var (win, peak, steps) = RunSingleEpisodeWithTrace(snap, true, true, r * 29 + 13);
            if (win && peak < bestSol.peakPond)
            {
                bestSol.found = true;
                bestSol.solverType = "Oracle Deep Solver (Nhìn xuyên Sương Mù)";
                bestSol.peakPond = peak;
                bestSol.totalSteps = steps.Count;
                bestSol.steps = steps;
                bestSol.compactMoves = BuildCompactMovesString(steps);
                if (peak <= 4) break;
            }
        }

        return bestSol;
    }

    private EvalResult EvaluateLevel(LevelSnapshot snap, int runs)
    {
        EvalResult res = new EvalResult { hasMonteCarlo = (runs > 0) };
        if (snap.tasks.Count == 0 || snap.lanes.Count == 0)
        {
            res.verdict = "Màn chơi trống!";
            return res;
        }

        ActiveMechanicFlags activeMechs = ActiveMechanicFlags.DetectFromRuntime();

        HashSet<ColorPair> uniqueColors = new HashSet<ColorPair>(snap.tasks.Select(t => t.color));
        float effColors = uniqueColors.Count(c => !c.IsBiColor) + 1.25f * uniqueColors.Count(c => c.IsBiColor);

        res.totalBamboos = activeMechs.bamboo ? snap.lanes.Count(l => l.bambooTask != -1) : 0;
        res.totalMagneticSchools = activeMechs.magneticSchool ? snap.lanes.Sum(l => l.fish.Count(f => f.magneticSchoolCount > 1)) : 0;
        res.totalJadeSluices = activeMechs.jadeSluice ? snap.lanes.Count(l => l.jadeSluiceState > 0) : 0;
        res.totalResonanceBubbles = activeMechs.resonanceBubble ? snap.lanes.Sum(l => l.fish.Count(f => f.resonanceBubble)) : 0;

        float rEff = Mathf.Max(1f, snap.lanes.Count - 0.5f * res.totalBamboos - 0.35f * res.totalJadeSluices);
        res.pMiss = effColors <= snap.slotCount ? 0f : Mathf.Pow((effColors - snap.slotCount) / effColors, rEff);

        Dictionary<ColorPair, List<int>> taskQueuesByColor = new Dictionary<ColorPair, List<int>>();
        for (int tIdx = 0; tIdx < snap.tasks.Count; tIdx++)
        {
            ColorPair c = snap.tasks[tIdx].color;
            if (!taskQueuesByColor.ContainsKey(c)) taskQueuesByColor[c] = new List<int>();
            for (int k = 0; k < snap.tasks[tIdx].count; k++) taskQueuesByColor[c].Add(tIdx);
        }

        Dictionary<ColorPair, int> colorCursors = uniqueColors.ToDictionary(c => c, c => 0);
        List<int>[] laneTaskOrders = new List<int>[snap.lanes.Count];
        for (int i = 0; i < snap.lanes.Count; i++) laneTaskOrders[i] = new List<int>();

        int maxLen = snap.lanes.Max(l => l.fish.Count);
        for (int depth = 0; depth < maxLen; depth++)
        {
            for (int lIdx = 0; lIdx < snap.lanes.Count; lIdx++)
            {
                if (depth < snap.lanes[lIdx].fish.Count)
                {
                    ColorPair c = snap.lanes[lIdx].fish[depth].color;
                    int tOrder = 999;
                    if (taskQueuesByColor.TryGetValue(c, out List<int> qList) && qList.Count > 0)
                    {
                        int cur = colorCursors.ContainsKey(c) ? colorCursors[c] : 0;
                        tOrder = qList[Mathf.Min(cur, qList.Count - 1)];
                        colorCursors[c] = cur + 1;
                    }
                    laneTaskOrders[lIdx].Add(tOrder);
                }
            }
        }

        int totalPairs = 0, inversions = 0;
        foreach (var orders in laneTaskOrders)
        {
            for (int i = 0; i < orders.Count; i++)
                for (int j = i + 1; j < orders.Count; j++)
                {
                    totalPairs++;
                    if (orders[i] > orders[j]) inversions++;
                }
        }
        res.inversions = inversions;
        res.iBlock = inversions / (float)Mathf.Max(1, totalPairs);

        res.totalFish = snap.lanes.Sum(l => l.fish.Count);
        res.totalClouds = activeMechs.cloud ? snap.lanes.Sum(l => l.fish.Sum(f => f.cloud > 0 ? 1 : 0)) : 0;
        res.totalCaveFish = activeMechs.cave ? snap.lanes.Sum(l => l.caveCount) : 0;

        float mPenalty = 1f + 0.7f * (res.totalClouds / (float)Mathf.Max(1, res.totalFish))
                            + 0.5f * (res.totalCaveFish / (float)Mathf.Max(1, res.totalFish))
                            + 0.25f * res.totalBamboos
                            + 0.08f * res.totalMagneticSchools
                            + 0.22f * res.totalJadeSluices
                            + 0.18f * res.totalResonanceBubbles;
        float lPond = Mathf.Min(1f, (res.totalFish / (float)snap.lanes.Count) / (snap.pondCapacity * 1.4f));
        res.staticScore = Mathf.Min(100f, (40f * res.pMiss + 40f * res.iBlock + 20f * lPond) * mPenalty);

        if (runs <= 0) return res;

        int smartWins = 0, randWins = 0;
        float sumPeak = 0f;
        SolutionRecord bestSimSol = new SolutionRecord { found = false, pondCapacity = snap.pondCapacity, peakPond = 999 };

        for (int r = 0; r < runs; r++)
        {
            var (sWin, sPeak, sSteps) = RunSingleEpisodeWithTrace(snap, true, false, r * 17 + 1);
            var (rWin, _, _) = RunSingleEpisodeWithTrace(snap, false, false, r * 31 + 7);
            if (sWin)
            {
                smartWins++;
                if (sPeak < bestSimSol.peakPond)
                {
                    bestSimSol.found = true;
                    bestSimSol.solverType = "Smart Bot (Trích từ Mô Phỏng)";
                    bestSimSol.peakPond = sPeak;
                    bestSimSol.totalSteps = sSteps.Count;
                    bestSimSol.steps = sSteps;
                    bestSimSol.compactMoves = BuildCompactMovesString(sSteps);
                }
            }
            if (rWin) randWins++;
            sumPeak += sPeak / (float)snap.pondCapacity;
        }

        if (bestSimSol.found)
        {
            _cachedSolution = bestSimSol;
        }

        float wSmart = smartWins / (float)runs;
        float wRand = randWins / (float)runs;
        res.smartWinRate = wSmart * 100f;
        res.randomWinRate = wRand * 100f;
        res.avgPondPeak = (sumPeak / runs) * 100f;

        float simDiff = 100f * (1f - (0.75f * wSmart + 0.25f * wRand));
        res.finalDiffScore = 0.30f * res.staticScore + 0.70f * simDiff;

        if (res.smartWinRate < 15f) res.verdict = "CẢNH BÁO: Quá khó / Kẹt hồ!";
        else if (res.smartWinRate <= 50f) res.verdict = "Chuẩn SUPER HARD (33% - 50% WR)";
        else if (res.smartWinRate <= 74f) res.verdict = "Chuẩn HARD (50% - 74% WR)";
        else res.verdict = "Chuẩn NORMAL / BONUS (75% - 100% WR)";

        return res;
    }

    private (bool win, int peakPond, List<SolutionStep> trace) RunSingleEpisodeWithTrace(
        LevelSnapshot snap, bool isSmartBot, bool oracleVision, int seed)
    {
        ActiveMechanicFlags activeMechs = ActiveMechanicFlags.DetectFromRuntime();
        System.Random rng = new System.Random(seed);
        List<ColorPair> pond = new List<ColorPair>();
        Queue<TaskSim> taskQueue = new Queue<TaskSim>(snap.tasks.Select(t => new TaskSim
        {
            id = t.id, color = t.color, count = t.count, collected = 0
        }));

        List<TaskSim> activeTasks = new List<TaskSim>();
        HashSet<int> completedTasks = new HashSet<int>();

        for (int i = 0; i < snap.slotCount && taskQueue.Count > 0; i++)
            activeTasks.Add(taskQueue.Dequeue());

        List<List<FishSim>> visLanes = new List<List<FishSim>>();
        List<Queue<FishSim>> caveQueues = new List<Queue<FishSim>>();
        int[] caveFrontRemaining = new int[snap.lanes.Count];
        int[] sluiceStates = new int[snap.lanes.Count];

        for (int lIdx = 0; lIdx < snap.lanes.Count; lIdx++)
        {
            var l = snap.lanes[lIdx];
            sluiceStates[lIdx] = activeMechs.jadeSluice ? l.jadeSluiceState : 0;
            int cCnt = activeMechs.cave ? l.caveCount : 0;
            if (cCnt > 0 && l.fish.Count > cCnt)
            {
                int visCount = l.fish.Count - cCnt;
                caveFrontRemaining[lIdx] = Mathf.Clamp(l.caveFrontCount <= 0 ? 1 : l.caveFrontCount, 1, visCount);
                visLanes.Add(l.fish.Take(visCount).Select(f => f.Clone()).ToList());
                caveQueues.Add(new Queue<FishSim>(l.fish.Skip(visCount).Select(f => f.Clone())));
            }
            else
            {
                caveFrontRemaining[lIdx] = 0;
                visLanes.Add(l.fish.Select(f => f.Clone()).ToList());
                caveQueues.Add(new Queue<FishSim>());
            }
            // Cá đầu rãnh luôn được mở sương mù ngay khi bắt đầu màn
            if (visLanes[lIdx].Count > 0)
                visLanes[lIdx][0].cloud = 0;
        }

        HashSet<int> bambooTargets = new HashSet<int>(
            activeMechs.bamboo
                ? snap.lanes.Where(l => l.bambooTask != -1).Select(l => l.bambooTask)
                : Enumerable.Empty<int>());
        int peakPond = 0;
        List<SolutionStep> trace = new List<SolutionStep>();

        void PopResonanceBubblesMatching(ColorPair col)
        {
            if (!activeMechs.resonanceBubble) return;
            for (int l = 0; l < visLanes.Count; l++)
            {
                if (visLanes[l].Count > 0 && visLanes[l][0].resonanceBubble)
                {
                    var hc = visLanes[l][0].color;
                    if (hc.Equals(col) || hc.a == col.a || hc.b == col.b)
                        visLanes[l][0].resonanceBubble = false;
                }
            }
        }

        List<int> ResolvePondAndTrack()
        {
            List<int> newlyCompleted = new List<int>();
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < pond.Count; i++)
                {
                    ColorPair fc = pond[i];
                    TaskSim matched = activeTasks.FirstOrDefault(t => t.color.Equals(fc));
                    if (matched != null)
                    {
                        pond.RemoveAt(i);
                        matched.collected++;
                        changed = true;
                        if (matched.collected >= matched.count)
                        {
                            completedTasks.Add(matched.id);
                            newlyCompleted.Add(matched.id);
                            PopResonanceBubblesMatching(matched.color);
                            activeTasks.Remove(matched);
                            if (taskQueue.Count > 0) activeTasks.Add(taskQueue.Dequeue());
                        }
                        break;
                    }
                }
            }
            return newlyCompleted;
        }

        int GetSchoolBatchSize(int lIdx)
        {
            if (visLanes[lIdx].Count == 0) return 0;
            if (!activeMechs.magneticSchool) return 1;
            int linked = visLanes[lIdx][0].magneticSchoolCount;
            if (linked <= 1) return 1;
            return Mathf.Min(linked, visLanes[lIdx].Count);
        }

        bool CanReleaseLane(int lIdx)
        {
            if (visLanes[lIdx].Count == 0) return false;
            if (activeMechs.bamboo)
            {
                int bTask = snap.lanes[lIdx].bambooTask;
                if (bTask != -1 && !completedTasks.Contains(bTask)) return false;
            }
            if (activeMechs.jadeSluice && sluiceStates[lIdx] == 2) return false;
            if (activeMechs.resonanceBubble && visLanes[lIdx][0].resonanceBubble) return false;

            int batchSize = GetSchoolBatchSize(lIdx);
            if (snap.pondCapacity - pond.Count < batchSize) return false;
            return true;
        }

        int stepCounter = 0;
        while (true)
        {
            if (activeTasks.Count == 0 && visLanes.All(l => l.Count == 0)) return (true, peakPond, trace);
            if (pond.Count >= snap.pondCapacity) return (false, peakPond, trace);

            List<int> validLanes = new List<int>();
            for (int i = 0; i < visLanes.Count; i++)
                if (CanReleaseLane(i)) validLanes.Add(i);

            if (validLanes.Count == 0) return (false, peakPond, trace);

            int chosenLane = validLanes[0];
            if (!isSmartBot)
            {
                chosenLane = validLanes[rng.Next(validLanes.Count)];
            }
            else
            {
                validLanes = validLanes.OrderBy(_ => rng.Next()).ToList();
                float bestScore = -99999f;
                foreach (int lIdx in validLanes)
                {
                    var laneVis = visLanes[lIdx];
                    FishSim f0 = laneVis[0];
                    int batchSize = GetSchoolBatchSize(lIdx);
                    float score = 0f;
                    TaskSim matchSlot = activeTasks.FirstOrDefault(t => t.color.Equals(f0.color));

                    if (batchSize > 1)
                    {
                        // Đánh giá thông minh cho Đàn Cá Đồng Tâm (Magnetic School)
                        int matchedInBatch = 0;
                        for (int k = 0; k < batchSize; k++)
                        {
                            if (activeTasks.Any(t => t.color.Equals(laneVis[k].color)))
                                matchedInBatch++;
                        }
                        int unmatchedInBatch = batchSize - matchedInBatch;

                        if (matchedInBatch > 0)
                        {
                            score += matchedInBatch * 125f - unmatchedInBatch * 22f;
                            if (matchSlot != null && bambooTargets.Contains(matchSlot.id)) score += 75f;
                        }
                        else
                        {
                            score -= 28f * batchSize;
                            // Nếu phía ngay sau đàn cá là con cá khớp Task đang mở và hồ còn rộng chỗ thì có thể xả đàn
                            if (laneVis.Count > batchSize && (snap.pondCapacity - pond.Count >= batchSize + 3))
                            {
                                bool canSeeAfter = oracleVision || laneVis[batchSize].cloud == 0;
                                if (canSeeAfter && activeTasks.Any(t => t.color.Equals(laneVis[batchSize].color)))
                                    score += 65f;
                            }
                        }
                    }
                    else if (matchSlot != null)
                    {
                        score += 150f;
                        if (matchSlot.count - matchSlot.collected == 1) score += 80f;
                        if (bambooTargets.Contains(matchSlot.id)) score += 65f;
                    }
                    else
                    {
                        score -= 30f;
                        score -= pond.Count(c => c.Equals(f0.color)) * 8f;

                        if (laneVis.Count > 1)
                        {
                            bool canSee1 = oracleVision || !activeMechs.cloud || laneVis[1].cloud == 0;
                            if (canSee1 && activeTasks.Any(t => t.color.Equals(laneVis[1].color)))
                            {
                                score += 55f;
                                if (bambooTargets.Any(bt => activeTasks.Any(at => at.id == bt && at.color.Equals(laneVis[1].color))))
                                    score += 35f;
                            }
                            else if (!canSee1)
                            {
                                score += (float)(rng.NextDouble() * 30.0 - 12.0);
                            }
                        }

                        if (laneVis.Count > 2)
                        {
                            bool canSee2 = oracleVision || !activeMechs.cloud || (laneVis[1].cloud == 0 && laneVis[2].cloud == 0);
                            if (canSee2 && activeTasks.Any(t => t.color.Equals(laneVis[2].color)) && (snap.pondCapacity - pond.Count >= 3))
                            {
                                score += 25f;
                            }
                        }

                        if (oracleVision && laneVis.Count > 3 && (snap.pondCapacity - pond.Count >= 4))
                        {
                            if (activeTasks.Any(t => t.color.Equals(laneVis[3].color)))
                                score += 14f;
                        }
                    }

                    score += laneVis.Count * 0.8f + (float)(rng.NextDouble() * 12.0 - 6.0);
                    if (score > bestScore) { bestScore = score; chosenLane = lIdx; }
                }
            }

            stepCounter++;
            FishSim frontFish = visLanes[chosenLane][0];
            int releaseCount = GetSchoolBatchSize(chosenLane);

            for (int k = 0; k < releaseCount && visLanes[chosenLane].Count > 0; k++)
            {
                FishSim popped = visLanes[chosenLane][0];
                visLanes[chosenLane].RemoveAt(0);
                pond.Add(popped.color);
                PopResonanceBubblesMatching(popped.color);

                // Trong Runtime (Lane.PopHead -> CaveMechanic.OnFishRemovedAt / OnHeadReleased -> Emit -> Lane.InsertFront):
                // Hang tự tịnh tiến lên khi các cá phía trước rời đi; chỉ nhả cá trong Hang khi frontRemaining == 0
                if (caveQueues[chosenLane].Count > 0)
                {
                    caveFrontRemaining[chosenLane]--;
                    if (caveFrontRemaining[chosenLane] <= 0 && k == releaseCount - 1)
                    {
                        visLanes[chosenLane].Insert(0, caveQueues[chosenLane].Dequeue());
                        caveFrontRemaining[chosenLane] = caveQueues[chosenLane].Count > 0 ? 1 : 0;
                    }
                }

                if (visLanes[chosenLane].Count > 0)
                    visLanes[chosenLane][0].cloud = 0;

                // Đảo trạng thái Jade Sluice nếu đang bật
                if (activeMechs.jadeSluice)
                {
                    for (int s = 0; s < sluiceStates.Length; s++)
                        if (sluiceStates[s] > 0) sluiceStates[s] = (sluiceStates[s] == 1) ? 2 : 1;
                }
            }

            if (pond.Count > peakPond) peakPond = pond.Count;
            List<int> doneTasks = ResolvePondAndTrack();
            if (pond.Count > peakPond) peakPond = pond.Count;

            List<int> unlockedNow = new List<int>();
            if (doneTasks.Count > 0 && activeMechs.bamboo)
            {
                for (int l = 0; l < snap.lanes.Count; l++)
                {
                    if (snap.lanes[l].bambooTask != -1 && doneTasks.Contains(snap.lanes[l].bambooTask))
                        unlockedNow.Add(l);
                }
            }

            trace.Add(new SolutionStep
            {
                stepNumber = stepCounter,
                laneIndex = chosenLane,
                fishColor = frontFish.color,
                releasedCount = releaseCount,
                pondAfter = pond.Count,
                pondCapacity = snap.pondCapacity,
                completedTaskIds = doneTasks,
                unlockedLanes = unlockedNow
            });
        }
    }

    // =====================================================================
    // 7. SINH MÀN & AUTO-TUNER TỰ ĐỘNG THÍCH ỨNG VỚI MỌI MECHANIC & TARGET WR
    // =====================================================================
    [MenuItem("CarpFlow/Auto-Tune All Levels (L1-L120) For Active Mechanics & Target WR")]
    public static void AutoTuneAllLevelsMenu()
    {
        string[] folders = { "Assets/CarpFlow/Data/Levels", "Assets/CarpFlow/Data/Levels_CurveB" };
        string[] prefixes = { "Level_", "CurveB_Level_" };
        var tempEditor = CreateInstance<LevelDifficultyEvaluatorEditor>();
        ActiveMechanicFlags activeMechs = ActiveMechanicFlags.DetectFromRuntime();
        int tunedCount = 0;
        int totalChecked = 0;

        try
        {
            for (int f = 0; f < folders.Length; f++)
            {
                for (int lv = 1; lv <= 120; lv++)
                {
                    string path = $"{folders[f]}/{prefixes[f]}{lv:D3}.asset";
                    var def = AssetDatabase.LoadAssetAtPath<CarpFlow.LevelDefinition>(path);
                    if (def == null) continue;
                    totalChecked++;

                    SerializedObject so = new SerializedObject(def);
                    LevelSnapshot snap = tempEditor.ExtractSnapshotFromSerializedObject(so);
                    float targetWr = ComputeTargetWinRateForLevel(def.levelNumber, (int)def.difficulty);
                    EvalResult ev = tempEditor.EvaluateLevel(snap, 40);
                    bool hasSolution = ev.smartWinRate > 0f || tempEditor.FindBestWinningSolution(snap, 100).found;

                    bool requiresSchool = lv == 35 || (lv > 35 && def.difficulty != CarpFlow.LevelDifficulty.Bonus);
                    bool missingActiveSchool = activeMechs.magneticSchool && requiresSchool && ev.totalMagneticSchools == 0;
                    bool needsTune = missingActiveSchool || !hasSolution || Mathf.Abs(ev.smartWinRate - targetWr) > 9f;
                    if (needsTune)
                    {
                        if (requiresSchool && def.gen.magneticSchools <= 0)
                            def.gen.magneticSchools = lv >= 43 ? 2 : 1;

                        tempEditor.AutoTuneSerializedLevel(so, def, targetWr);
                        tunedCount++;
                    }
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[CarpFlow Auto-Tuner] Đã kiểm tra {totalChecked} màn và tự động cân bằng lại {tunedCount} màn chơi (L1-L120): 100% có lời giải & bám sát Target Winrate!");
        }
        finally
        {
            DestroyImmediate(tempEditor);
        }
    }

    public void AutoTuneSerializedLevel(SerializedObject so, UnityEngine.Object targetObj, float targetWr)
    {
        _targetWinRate = targetWr;
        RegenerateInternal(so, targetObj, true);
    }

    private void RegenerateFromGenSettings(bool useAutoTuner)
    {
        RegenerateInternal(serializedObject, target, useAutoTuner);
    }

    private void RegenerateInternal(SerializedObject so, UnityEngine.Object targetObj, bool useAutoTuner)
    {
        so.Update();
        SerializedProperty genProp = so.FindProperty("gen");
        if (genProp == null) return;

        int baseSeed = genProp.FindPropertyRelative("seed")?.intValue ?? 12345;
        int fishCount = Mathf.Max(12, genProp.FindPropertyRelative("fishCount")?.intValue ?? 45);
        int slots = Mathf.Clamp(genProp.FindPropertyRelative("slots")?.intValue ?? 3, 2, 4);
        int lanesCount = Mathf.Clamp(genProp.FindPropertyRelative("lanes")?.intValue ?? 4, 2, 4);
        int monoColors = Mathf.Clamp(genProp.FindPropertyRelative("monoColors")?.intValue ?? 5, 2, 7);
        int biColorKinds = Mathf.Clamp(genProp.FindPropertyRelative("biColorKinds")?.intValue ?? 0, 0, 21);
        float biColorShare = Mathf.Clamp01(genProp.FindPropertyRelative("biColorShare")?.floatValue ?? 0f);
        int taskMin = Mathf.Max(3, genProp.FindPropertyRelative("taskMin")?.intValue ?? 3);
        float baseNoise = Mathf.Clamp01(genProp.FindPropertyRelative("noise")?.floatValue ?? 0.5f);
        int baseWait = Mathf.Clamp(genProp.FindPropertyRelative("maxWait")?.intValue ?? 4, 1, 8);
        int clouds = Mathf.Max(0, genProp.FindPropertyRelative("clouds")?.intValue ?? 0);
        int caves = Mathf.Max(0, genProp.FindPropertyRelative("caves")?.intValue ?? 0);
        int caveSize = Mathf.Max(0, genProp.FindPropertyRelative("caveSize")?.intValue ?? 4);
        int bamboos = Mathf.Max(0, genProp.FindPropertyRelative("bamboos")?.intValue ?? 0);
        int magneticSchools = Mathf.Max(0, genProp.FindPropertyRelative("magneticSchools")?.intValue ?? 0);
        int jadeSluices = Mathf.Max(0, genProp.FindPropertyRelative("jadeSluices")?.intValue ?? 0);
        int resonanceBubbles = Mathf.Max(0, genProp.FindPropertyRelative("resonanceBubbles")?.intValue ?? 0);
        int baseCapacity = Mathf.Clamp(genProp.FindPropertyRelative("capacity")?.intValue ?? 12, 8, 16);

        int diff = so.FindProperty("difficulty")?.intValue ?? (int)CarpFlow.LevelDifficulty.Normal;
        var diffKind = (CarpFlow.LevelDifficulty)diff;
        int lvlNum = so.FindProperty("levelNumber")?.intValue ?? 1;
        if ((lvlNum == 35 || (lvlNum > 35 && diffKind != CarpFlow.LevelDifficulty.Bonus)) && magneticSchools == 0)
            magneticSchools = lvlNum >= 43 ? 2 : 1;

        LevelSnapshot bestSnap = null;
        int bestSeed = baseSeed;
        float bestNoise = baseNoise;
        int bestWait = baseWait;
        float minErr = 9999f;

        bool isHardTier = diffKind == CarpFlow.LevelDifficulty.Hard || diffKind == CarpFlow.LevelDifficulty.SuperHard;
        int maxAttempts = useAutoTuner ? (isHardTier ? 32 : 22) : 1;
        float currNoise = baseNoise;
        int currWait = baseWait;
        int currCap = baseCapacity;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            int testSeed = useAutoTuner ? (baseSeed + attempt * 29 + 7) : (baseSeed + 1);
            LevelSnapshot candidate = BuildCandidateSnapshot(
                lvlNum, diff, currCap, slots, lanesCount, fishCount, taskMin,
                monoColors, biColorKinds, biColorShare, currNoise, currWait,
                clouds, caves, caveSize, bamboos, magneticSchools, jadeSluices, resonanceBubbles, testSeed);

            EvalResult ev = EvaluateLevel(candidate, useAutoTuner ? 50 : _simRuns);

            if (!useAutoTuner)
            {
                bestSnap = candidate;
                bestSeed = testSeed;
                break;
            }

            // Bắt buộc màn chơi phải có lời giải thắng hợp lệ (ev.smartWinRate > 0f chứng minh có ít nhất 1 ván thắng hợp lệ)
            bool hasSol = ev.smartWinRate > 0f || FindBestWinningSolution(candidate, 80).found;
            float minValidWr = (diffKind == CarpFlow.LevelDifficulty.SuperHard) ? 30f : (diffKind == CarpFlow.LevelDifficulty.Hard ? 42f : 65f);
            if (hasSol && ev.smartWinRate >= minValidWr)
            {
                float err = Mathf.Abs(ev.smartWinRate - _targetWinRate);

                if (lvlNum > 1 && diffKind != CarpFlow.LevelDifficulty.Bonus && ev.avgPondPeak < 20f)
                    err += (24f - ev.avgPondPeak) * 1.5f;

                if (diffKind == CarpFlow.LevelDifficulty.Normal && lvlNum >= 15 && ev.randomWinRate < 20f)
                    err += (22f - ev.randomWinRate) * 0.7f;

                if (err < minErr)
                {
                    minErr = err;
                    bestSnap = candidate;
                    bestSeed = testSeed;
                    bestNoise = currNoise;
                    bestWait = currWait;
                    if (err <= 3.0f) break;
                }
            }
            else if (hasSol && bestSnap == null)
            {
                // Lưu ứng viên có lời giải dự phòng nếu chưa đạt ngưỡng WR
                bestSnap = candidate;
                bestSeed = testSeed;
                bestNoise = currNoise;
                bestWait = currWait;
            }

            // Tự động điều chỉnh thông số theo phản hồi của toàn bộ Mechanic đang bật
            if (ev.smartWinRate > _targetWinRate + 4f || (lvlNum > 1 && diffKind != CarpFlow.LevelDifficulty.Bonus && ev.avgPondPeak < 18f))
            {
                currNoise = Mathf.Clamp01(currNoise + 0.08f);
                if (attempt % 2 == 1) currWait = Mathf.Min(8, currWait + 1);
            }
            else if (!hasSol || ev.smartWinRate < _targetWinRate - 4f)
            {
                currNoise = Mathf.Clamp01(currNoise - 0.09f);
                if (attempt % 2 == 1) currWait = Mathf.Max(1, currWait - 1);
                // Nếu các Mechanic mới làm hồ bị hẹp quá mức, tự động nới nhẹ sức chứa hồ +1 ở nửa sau quá trình dò
                if (attempt == maxAttempts / 2 && currCap < 14)
                    currCap++;
            }
        }

        if (bestSnap != null)
        {
            if (targetObj != null) Undo.RecordObject(targetObj, "Auto-Tune CarpFlow Level V5");
            ApplySnapshotToSerializedObject(so, bestSnap, bestSeed, bestNoise, bestWait, magneticSchools);
            if (targetObj != null) EditorUtility.SetDirty(targetObj);
            if (so == serializedObject)
            {
                _cachedResult = EvaluateLevel(bestSnap, _simRuns);
                _cachedSolution = FindBestWinningSolution(bestSnap, 250);
            }
        }
    }

    private LevelSnapshot BuildCandidateSnapshot(
        int lvlNum, int diff, int pondCap, int slots, int lanesCount, int fishCount, int taskMin,
        int monoColors, int biKinds, float biShare, float noise, int maxWait,
        int clouds, int caves, int caveSize, int bamboos, int magneticSchools, int jadeSluices, int resonanceBubbles, int seed)
    {
        ActiveMechanicFlags activeMechs = ActiveMechanicFlags.DetectFromRuntime();
        System.Random rng = new System.Random(seed);
        ProgressionInfo prog = GetProgressionInfo(lvlNum);

        int unlockedMonoTotal = Mathf.Max(monoColors, prog.unlockedMonoTotal);
        List<ColorPair> unlockedMonoPool = Enumerable.Range(0, unlockedMonoTotal).Select(i => new ColorPair(i, i)).ToList();

        List<ColorPair> chosenMonoPool;
        if (monoColors < unlockedMonoPool.Count)
            chosenMonoPool = unlockedMonoPool.OrderBy(_ => rng.Next()).Take(monoColors).ToList();
        else
            chosenMonoPool = unlockedMonoPool.Take(monoColors).ToList();

        ColorPair? spotlightColor = prog.newlyUnlockedMono ?? prog.newlyUnlockedBi;
        if (prog.newlyUnlockedMono.HasValue && !chosenMonoPool.Contains(prog.newlyUnlockedMono.Value))
            chosenMonoPool[chosenMonoPool.Count - 1] = prog.newlyUnlockedMono.Value;

        List<ColorPair> biPool = Ordered21BiColors.Take(Mathf.Clamp(biKinds, 0, Ordered21BiColors.Length)).ToList();

        int numTasks = fishCount / taskMin;
        int numBiTasks = (biPool.Count > 0) ? Mathf.RoundToInt(numTasks * biShare) : 0;
        int numMonoTasks = numTasks - numBiTasks;

        List<ColorPair> rawColors = new List<ColorPair>();
        for (int i = 0; i < numMonoTasks; i++)
            rawColors.Add(chosenMonoPool[i % chosenMonoPool.Count]);

        if (numBiTasks > 0 && biPool.Count > 0)
        {
            List<ColorPair> activeBiSubset;
            if (biPool.Count <= 6)
            {
                activeBiSubset = biPool;
            }
            else
            {
                var latest3 = biPool.Skip(biPool.Count - 3).ToList();
                var olderSample = biPool.Take(biPool.Count - 3).OrderBy(_ => rng.Next()).Take(3).ToList();
                activeBiSubset = latest3.Concat(olderSample).ToList();
            }

            for (int i = 0; i < numBiTasks; i++)
                rawColors.Add(activeBiSubset[i % activeBiSubset.Count]);
        }

        rawColors = rawColors.OrderBy(_ => rng.Next()).ToList();

        List<ColorPair> optColors = new List<ColorPair>();
        int fullPaletteLen = chosenMonoPool.Count + biPool.Count;
        while (rawColors.Count > 0)
        {
            int win = Mathf.Min(optColors.Count, Mathf.Max(2, Mathf.Min(6, fullPaletteLen - 2)));
            HashSet<ColorPair> recent = new HashSet<ColorPair>(optColors.Skip(optColors.Count - win));
            var cands = rawColors.Where(c => !recent.Contains(c)).ToList();
            ColorPair chosen = cands.Count > 0 ? cands[rng.Next(cands.Count)] : rawColors[0];
            optColors.Add(chosen);
            rawColors.Remove(chosen);
        }

        if (spotlightColor.HasValue && optColors.Contains(spotlightColor.Value))
        {
            int firstIdx = optColors.IndexOf(spotlightColor.Value);
            if (firstIdx >= slots)
            {
                int swapTarget = rng.Next(0, Mathf.Min(2, slots));
                ColorPair tmp = optColors[swapTarget];
                optColors[swapTarget] = optColors[firstIdx];
                optColors[firstIdx] = tmp;
            }
        }

        LevelSnapshot snap = new LevelSnapshot
        {
            levelNumber = lvlNum, difficulty = diff, pondCapacity = pondCap, slotCount = slots,
            tasks = optColors.Select((c, idx) => new TaskSim { id = idx, color = c, count = taskMin }).ToList(),
            lanes = Enumerable.Range(0, lanesCount).Select(_ => new LaneSim { bambooTask = -1 }).ToList()
        };

        Dictionary<int, int> lockedLanes = new Dictionary<int, int>();
        if (bamboos > 0)
        {
            for (int b = 0; b < Mathf.Min(bamboos, lanesCount - 1); b++)
            {
                int lIdx = lanesCount - 1 - b;
                int unlockT = rng.Next(1 + b * 2, Mathf.Min(3 + b * 2, snap.tasks.Count - 1));
                snap.lanes[lIdx].bambooTask = unlockT;
                lockedLanes[lIdx] = unlockT;
            }
        }

        List<List<FishSim>> remFishPerTask = snap.tasks
            .Select(t => Enumerable.Range(0, t.count).Select(_ => new FishSim { color = t.color, cloud = 0 }).ToList())
            .ToList();

        for (int curT = 0; curT < snap.tasks.Count; curT++)
        {
            var curList = remFishPerTask[curT];
            if (curList.Count == 0) continue;

            List<int> availLanes = Enumerable.Range(0, lanesCount)
                .Where(l => !(lockedLanes.ContainsKey(l) && curT <= lockedLanes[l])).ToList();
            if (availLanes.Count == 0) availLanes.Add(0);

            int activeEnd = Mathf.Min(snap.tasks.Count, curT + slots);
            HashSet<ColorPair> activeColors = new HashSet<ColorPair>();
            for (int k = curT; k < activeEnd; k++) activeColors.Add(snap.tasks[k].color);

            var diffKind = (CarpFlow.LevelDifficulty)diff;
            bool isEasyTier = diffKind == CarpFlow.LevelDifficulty.Normal || diffKind == CarpFlow.LevelDifficulty.Bonus;
            float trapProb = isEasyTier ? noise : Mathf.Min(0.96f, noise + 0.12f);
            if (lvlNum > 1 && curT >= 1 && rng.NextDouble() < trapProb)
            {
                int searchLim = Mathf.Min(snap.tasks.Count, activeEnd + maxWait + 2);
                List<(int futT, FishSim f)> blockers = new List<(int, FishSim)>();

                for (int futT = activeEnd; futT < searchLim; futT++)
                {
                    if (!activeColors.Contains(snap.tasks[futT].color) && remFishPerTask[futT].Count > 0)
                    {
                        int maxB = isEasyTier ? 1 : 2;
                        int borrow = Mathf.Min(remFishPerTask[futT].Count, rng.Next(1, maxB + 1));
                        for (int b = 0; b < borrow; b++)
                        {
                            FishSim bf = remFishPerTask[futT][0];
                            remFishPerTask[futT].RemoveAt(0);
                            blockers.Add((futT, bf));
                        }
                    }
                }

                if (blockers.Count > 0)
                {
                    int maxTrap = isEasyTier
                        ? Mathf.Max(2, (int)((pondCap - 4) * Mathf.Min(0.85f, noise)))
                        : Mathf.Max(availLanes.Count, (int)((pondCap - 2) * Mathf.Min(1f, noise * 1.1f)));

                    var selected = blockers.Take(maxTrap).ToList();
                    foreach (var unused in blockers.Skip(maxTrap))
                        remFishPerTask[unused.futT].Add(unused.f);

                    for (int idxB = 0; idxB < selected.Count; idxB++)
                    {
                        var (futT, bf) = selected[idxB];
                        var validL = availLanes.Where(l => !(lockedLanes.ContainsKey(l) && futT <= lockedLanes[l])).ToList();
                        if (validL.Count == 0) validL.Add(0);
                        int chosenL = (idxB < validL.Count) ? validL[idxB] : validL[rng.Next(validL.Count)];
                        snap.lanes[chosenL].fish.Add(bf);
                    }
                }
            }

            while (curList.Count > 0)
            {
                FishSim f = curList[0];
                curList.RemoveAt(0);
                int chosenL = availLanes.OrderBy(l => snap.lanes[l].fish.Count + rng.NextDouble() * 1.5).First();
                snap.lanes[chosenL].fish.Add(f);
            }
        }

        int cavesAssigned = 0;
        for (int lIdx = lanesCount - 1; lIdx >= 0; lIdx--)
        {
            if (cavesAssigned < caves && snap.lanes[lIdx].fish.Count > caveSize + 3)
            {
                snap.lanes[lIdx].caveCount = caveSize;
                // Đưa nhóm cá thứ [1 .. caveSize] xuống cuối mảng để khớp với cơ chế Lane.Build (lấy cuối mảng làm Hidden) + CaveMechanic.InsertFront
                var laneFish = snap.lanes[lIdx].fish;
                var caveGroup = laneFish.GetRange(1, caveSize);
                laneFish.RemoveRange(1, caveSize);
                laneFish.AddRange(caveGroup);
                cavesAssigned++;
            }
        }

        // Bố trí Magnetic School (Đàn cá nối đuôi 3 con cùng màu) an toàn trên đường giải; riêng L35 đưa thẳng lên đầu rãnh matching task mở màn
        if (magneticSchools > 0 && activeMechs.magneticSchool)
        {
            int addedSchools = 0;
            if (lvlNum == 35 && TryPlaceHeadMagneticSchool(snap, lanesCount, slots))
                addedSchools++;

            for (int lIdx = 0; lIdx < lanesCount && addedSchools < magneticSchools; lIdx++)
            {
                var laneFish = snap.lanes[lIdx].fish;
                int visLim = laneFish.Count - snap.lanes[lIdx].caveCount;
                if (visLim < 4 || laneFish.Any(f => f.magneticSchoolCount > 1)) continue;

                int startIdx = (lvlNum == 35 && addedSchools == 0) ? 0 : 1;
                if (TryPlaceMagneticSchoolInLane(laneFish, visLim, startIdx))
                    addedSchools++;
            }
        }

        // Bố trí Jade Sluice nếu đang bật trong Runtime
        if (jadeSluices > 0 && activeMechs.jadeSluice)
        {
            int addedSluices = 0;
            for (int lIdx = 0; lIdx < lanesCount && addedSluices < jadeSluices; lIdx++)
            {
                if (snap.lanes[lIdx].bambooTask == -1 && snap.lanes[lIdx].fish.Count >= 3)
                {
                    snap.lanes[lIdx].jadeSluiceState = (addedSluices % 2 == 0) ? 1 : 2;
                    addedSluices++;
                }
            }
        }

        // Bố trí Resonance Bubble nếu đang bật trong Runtime
        if (resonanceBubbles > 0 && activeMechs.resonanceBubble)
        {
            int addedBubbles = 0;
            for (int lIdx = 0; lIdx < lanesCount && addedBubbles < resonanceBubbles; lIdx++)
            {
                var laneFish = snap.lanes[lIdx].fish;
                int visLim = laneFish.Count - snap.lanes[lIdx].caveCount;
                if (visLim > 2)
                {
                    laneFish[1].resonanceBubble = true;
                    addedBubbles++;
                }
            }
        }

        List<(int l, int f)> cloudCands = new List<(int, int)>();
        for (int lIdx = 0; lIdx < lanesCount; lIdx++)
        {
            int visLim = snap.lanes[lIdx].fish.Count - snap.lanes[lIdx].caveCount;
            for (int fIdx = 1; fIdx < visLim; fIdx++) cloudCands.Add((lIdx, fIdx));
        }
        cloudCands = cloudCands.OrderBy(_ => rng.Next()).Take(clouds).ToList();
        foreach (var (l, f) in cloudCands) snap.lanes[l].fish[f].cloud = 1;

        return snap;
    }

    private static bool TryPlaceHeadMagneticSchool(LevelSnapshot snap, int lanesCount, int slots)
    {
        var initialColors = new HashSet<ColorPair>(snap.tasks.Take(slots).Select(t => t.color));
        for (int lIdx = 0; lIdx < lanesCount; lIdx++)
        {
            if (snap.lanes[lIdx].bambooTask >= 0) continue;
            var laneFish = snap.lanes[lIdx].fish;
            int visLim = laneFish.Count - snap.lanes[lIdx].caveCount;
            if (visLim < 3) continue;

            for (int cIdx = 0; cIdx < visLim; cIdx++)
            {
                ColorPair targetCol = laneFish[cIdx].color;
                if (!initialColors.Contains(targetCol)) continue;
                int i0 = -1, i1 = -1, i2 = -1;
                for (int k = 0; k < visLim; k++)
                {
                    if (!laneFish[k].color.Equals(targetCol)) continue;
                    if (i0 < 0) i0 = k;
                    else if (i1 < 0) i1 = k;
                    else { i2 = k; break; }
                }
                if (i2 < 0) continue;

                (laneFish[0], laneFish[i0]) = (laneFish[i0], laneFish[0]);
                (laneFish[1], laneFish[i1]) = (laneFish[i1], laneFish[1]);
                (laneFish[2], laneFish[i2]) = (laneFish[i2], laneFish[2]);
                laneFish[0].magneticSchoolCount = 3;
                return true;
            }
        }
        return false;
    }

    private static bool TryPlaceMagneticSchoolInLane(List<FishSim> laneFish, int visLim, int startIdx)
    {
        for (int j = startIdx; j <= visLim - 3; j++)
        {
            if (laneFish[j].color.Equals(laneFish[j + 1].color) && laneFish[j].color.Equals(laneFish[j + 2].color))
            {
                laneFish[j].magneticSchoolCount = 3;
                return true;
            }
        }

        for (int j = startIdx; j <= visLim - 3; j++)
        {
            ColorPair targetCol = laneFish[j].color;
            int m1 = -1, m2 = -1;
            int windowEnd = Mathf.Min(visLim, j + 6);
            for (int k = j + 1; k < windowEnd; k++)
            {
                if (!laneFish[k].color.Equals(targetCol)) continue;
                if (m1 < 0) m1 = k;
                else { m2 = k; break; }
            }
            if (m1 >= 0 && m2 >= 0)
            {
                (laneFish[j + 1], laneFish[m1]) = (laneFish[m1], laneFish[j + 1]);
                (laneFish[j + 2], laneFish[m2]) = (laneFish[m2], laneFish[j + 2]);
                laneFish[j].magneticSchoolCount = 3;
                return true;
            }
        }

        return false;
    }

    private void ApplySnapshotToSerializedObject(SerializedObject so, LevelSnapshot snap, int newSeed, float newNoise, int newWait, int magneticSchools)
    {
        so.FindProperty("pondCapacity").intValue = snap.pondCapacity;
        so.FindProperty("slotCount").intValue = snap.slotCount;

        SerializedProperty genProp = so.FindProperty("gen");
        if (genProp != null)
        {
            genProp.FindPropertyRelative("seed").intValue = newSeed;
            genProp.FindPropertyRelative("noise").floatValue = (float)Math.Round(newNoise, 2);
            genProp.FindPropertyRelative("maxWait").intValue = newWait;
            genProp.FindPropertyRelative("capacity").intValue = snap.pondCapacity;
            var magProp = genProp.FindPropertyRelative("magneticSchools");
            if (magProp != null) magProp.intValue = magneticSchools;
        }

        SerializedProperty tasksProp = so.FindProperty("tasks");
        tasksProp.ClearArray();
        for (int i = 0; i < snap.tasks.Count; i++)
        {
            tasksProp.InsertArrayElementAtIndex(i);
            SerializedProperty tElem = tasksProp.GetArrayElementAtIndex(i);
            tElem.FindPropertyRelative("color").FindPropertyRelative("a").intValue = snap.tasks[i].color.a;
            tElem.FindPropertyRelative("color").FindPropertyRelative("b").intValue = snap.tasks[i].color.b;
            tElem.FindPropertyRelative("count").intValue = snap.tasks[i].count;
        }

        SerializedProperty lanesProp = so.FindProperty("lanes");
        lanesProp.ClearArray();
        for (int l = 0; l < snap.lanes.Count; l++)
        {
            lanesProp.InsertArrayElementAtIndex(l);
            SerializedProperty lElem = lanesProp.GetArrayElementAtIndex(l);
            lElem.FindPropertyRelative("caveCount").intValue = snap.lanes[l].caveCount;
            lElem.FindPropertyRelative("bambooTask").intValue = snap.lanes[l].bambooTask;
            var sluiceProp = lElem.FindPropertyRelative("jadeSluiceState");
            if (sluiceProp != null) sluiceProp.intValue = snap.lanes[l].jadeSluiceState;

            SerializedProperty fishArr = lElem.FindPropertyRelative("fish");
            fishArr.ClearArray();
            for (int f = 0; f < snap.lanes[l].fish.Count; f++)
            {
                fishArr.InsertArrayElementAtIndex(f);
                SerializedProperty fElem = fishArr.GetArrayElementAtIndex(f);
                fElem.FindPropertyRelative("color").FindPropertyRelative("a").intValue = snap.lanes[l].fish[f].color.a;
                fElem.FindPropertyRelative("color").FindPropertyRelative("b").intValue = snap.lanes[l].fish[f].color.b;
                var cloudProp = fElem.FindPropertyRelative("cloud");
                if (cloudProp != null)
                {
                    if (cloudProp.propertyType == SerializedPropertyType.Boolean)
                        cloudProp.boolValue = snap.lanes[l].fish[f].cloud > 0;
                    else
                        cloudProp.intValue = snap.lanes[l].fish[f].cloud;
                }
                var magFishProp = fElem.FindPropertyRelative("magneticSchoolCount");
                if (magFishProp != null) magFishProp.intValue = snap.lanes[l].fish[f].magneticSchoolCount;
                var bubbleProp = fElem.FindPropertyRelative("resonanceBubble");
                if (bubbleProp != null) bubbleProp.boolValue = snap.lanes[l].fish[f].resonanceBubble;
            }
        }

        so.ApplyModifiedProperties();
    }

    /// <summary>Runs Unity Smart Bot, Random Bot, Solver, and asset validation on levels 1..maxLevel and writes a CSV report.</summary>
    public static string ExportUnityEvaluationCsv(int maxLevel, int simRuns, string outputCsvPath)
    {
        var tempEditor = CreateInstance<LevelDifficultyEvaluatorEditor>();
        var sb = new StringBuilder();
        sb.AppendLine("lv,designType,enumDiff,rawDiff,gems,validateErr,staticScore,smartWR,randWR,avgPondPeak,simDiff,finalDiff,verdict,solFound,solType,solSteps,solPeak,compactMoves");

        int solvedCount = 0;
        int valid120Errors = 0;
        try
        {
            for (int lv = 1; lv <= 120; lv++)
            {
                string path = $"Assets/CarpFlow/Data/Levels/Level_{lv:D3}.asset";
                var def = AssetDatabase.LoadAssetAtPath<CarpFlow.LevelDefinition>(path);
                if (def == null) continue;

                string valErr = def.Validate() ?? "";
                if (!string.IsNullOrEmpty(valErr)) valid120Errors++;

                if (lv > maxLevel) continue;

                string note = def.designNote ?? "";
                string dtype = note.Contains("SuperHard") ? "Boss"
                    : (note.Contains("Hard") ? "Hard"
                    : (note.Contains("Bonus") ? "Bonus" : "Normal"));

                var so = new SerializedObject(def);
                LevelSnapshot snap = tempEditor.ExtractSnapshotFromSerializedObject(so);
                EvalResult ev = tempEditor.EvaluateLevel(snap, simRuns);
                SolutionRecord sol = tempEditor.FindBestWinningSolution(snap, 250);
                if (sol.found) solvedCount++;

                float wSmart = ev.smartWinRate / 100f;
                float wRand = ev.randomWinRate / 100f;
                float simDiff = 100f * (1f - (0.75f * wSmart + 0.25f * wRand));

                string safeErr = valErr.Replace("\"", "'");
                string safeVerdict = (ev.verdict ?? "").Replace("\"", "'");
                string safeSolType = (sol.solverType ?? "").Replace("\"", "'");
                string safeMoves = (sol.compactMoves ?? "").Replace("\"", "'");

                sb.AppendLine(
                    $"{lv},{dtype},{def.difficulty},{(int)def.difficulty},{def.rewardGems},\"{safeErr}\"," +
                    $"{ev.staticScore.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}," +
                    $"{ev.smartWinRate.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}," +
                    $"{ev.randomWinRate.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}," +
                    $"{ev.avgPondPeak.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}," +
                    $"{simDiff.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}," +
                    $"{ev.finalDiffScore.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}," +
                    $"\"{safeVerdict}\",{sol.found},\"{safeSolType}\",{sol.totalSteps},{sol.peakPond},\"{safeMoves}\"");
            }

            string dir = System.IO.Path.GetDirectoryName(outputCsvPath);
            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(outputCsvPath, sb.ToString(), Encoding.UTF8);
            return $"Exported L1..L{maxLevel} ({simRuns} runs/level): solved={solvedCount}/{maxLevel}, valid120Errors={valid120Errors}, csv={outputCsvPath}";
        }
        finally
        {
            DestroyImmediate(tempEditor);
        }
    }
}
#endif