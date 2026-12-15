using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Handles clean JSON export/import and Unity YAML (.asset) parsing for LevelDocument.
    /// </summary>
    public static class LevelJsonSerializer
    {
        public const string LevelDefinitionScriptGuid = "65a6acc7f60dfe346b9e80f48c32b8e7";

        [Serializable]
        private class FishDto
        {
            public int colorA;
            public int colorB;
            public bool cloud;
            public int magneticSchoolCount;
            public bool resonanceBubble;
        }

        [Serializable]
        private class LaneDto
        {
            public List<FishDto> fish = new();
            public int caveCount;
            public int caveFrontCount;
            public int bambooTask = -1;
            public int jadeSluiceState;
        }

        [Serializable]
        private class TaskDto
        {
            public int colorA;
            public int colorB;
            public int count = 3;
        }

        [Serializable]
        private class LevelFileDto
        {
            public int schemaVersion = 1;
            public string displayName;
            public int levelNumber = 1;
            public int difficulty;
            public int pondCapacity = 12;
            public int slotCount = 4;
            public int rewardGems = 50;
            public string designNote;
            public List<TaskDto> tasks = new();
            public List<LaneDto> lanes = new();
            public LevelGenParams gen = new();
        }

        public static string ToJson(LevelDocument doc, bool prettyPrint = true)
        {
            if (doc == null) return "{}";

            var dto = new LevelFileDto
            {
                schemaVersion = 1,
                displayName = doc.displayName,
                levelNumber = doc.levelNumber,
                difficulty = (int)doc.difficulty,
                pondCapacity = doc.pondCapacity,
                slotCount = doc.slotCount,
                rewardGems = doc.rewardGems,
                designNote = doc.designNote ?? string.Empty,
                gen = doc.gen != null
                    ? JsonUtility.FromJson<LevelGenParams>(JsonUtility.ToJson(doc.gen))
                    : new LevelGenParams()
            };

            for (int i = 0; i < doc.tasks.Count; i++)
            {
                var t = doc.tasks[i];
                dto.tasks.Add(new TaskDto
                {
                    colorA = t.color.a,
                    colorB = t.color.b,
                    count = t.count
                });
            }

            for (int i = 0; i < doc.lanes.Count; i++)
            {
                var l = doc.lanes[i];
                var lDto = new LaneDto
                {
                    caveCount = l.caveCount,
                    caveFrontCount = l.caveFrontCount,
                    bambooTask = l.bambooTask,
                    jadeSluiceState = l.jadeSluiceState
                };
                for (int f = 0; f < l.fish.Count; f++)
                {
                    var fish = l.fish[f];
                    lDto.fish.Add(new FishDto
                    {
                        colorA = fish.color.a,
                        colorB = fish.color.b,
                        cloud = fish.cloud,
                        magneticSchoolCount = fish.magneticSchoolCount,
                        resonanceBubble = fish.resonanceBubble
                    });
                }
                dto.lanes.Add(lDto);
            }

            return JsonUtility.ToJson(dto, prettyPrint);
        }

        /// <summary>
        /// Serializes a LevelDocument into a native Unity YAML .asset (LevelDefinition ScriptableObject)
        /// matching Assets/CarpFlow/Data/Levels/Level_XXX.asset so Unity loads it directly.
        /// </summary>
        public static string ToUnityAssetYaml(LevelDocument doc, string assetName = null)
        {
            if (doc == null) doc = LevelDocument.CreateDefault(1);
            string resolvedName = !string.IsNullOrWhiteSpace(assetName)
                ? assetName
                : (!string.IsNullOrWhiteSpace(doc.displayName) ? doc.displayName : $"Level_{doc.levelNumber:000}");

            var sb = new StringBuilder(2048);
            sb.AppendLine("%YAML 1.1");
            sb.AppendLine("%TAG !u! tag:unity3d.com,2011:");
            sb.AppendLine("--- !u!114 &11400000");
            sb.AppendLine("MonoBehaviour:");
            sb.AppendLine("  m_ObjectHideFlags: 0");
            sb.AppendLine("  m_CorrespondingSourceObject: {fileID: 0}");
            sb.AppendLine("  m_PrefabInstance: {fileID: 0}");
            sb.AppendLine("  m_PrefabAsset: {fileID: 0}");
            sb.AppendLine("  m_GameObject: {fileID: 0}");
            sb.AppendLine("  m_Enabled: 1");
            sb.AppendLine("  m_EditorHideFlags: 0");
            sb.AppendLine($"  m_Script: {{fileID: 11500000, guid: {LevelDefinitionScriptGuid}, type: 3}}");
            sb.AppendLine($"  m_Name: {FormatYamlScalar(resolvedName)}");
            sb.AppendLine("  m_EditorClassIdentifier: CarpFlow.Runtime::CarpFlow.LevelDefinition");
            sb.AppendLine($"  levelNumber: {doc.levelNumber}");
            sb.AppendLine($"  difficulty: {(int)doc.difficulty}");
            sb.AppendLine($"  pondCapacity: {doc.pondCapacity}");
            sb.AppendLine($"  slotCount: {doc.slotCount}");

            if (doc.tasks == null || doc.tasks.Count == 0)
            {
                sb.AppendLine("  tasks: []");
            }
            else
            {
                sb.AppendLine("  tasks:");
                for (int i = 0; i < doc.tasks.Count; i++)
                {
                    var t = doc.tasks[i];
                    var c = t.color.Normalized();
                    sb.AppendLine("  - color:");
                    sb.AppendLine($"      a: {c.a}");
                    sb.AppendLine($"      b: {c.b}");
                    sb.AppendLine($"    count: {t.count}");
                }
            }

            if (doc.lanes == null || doc.lanes.Count == 0)
            {
                sb.AppendLine("  lanes: []");
            }
            else
            {
                sb.AppendLine("  lanes:");
                for (int l = 0; l < doc.lanes.Count; l++)
                {
                    var lane = doc.lanes[l];
                    if (lane.fish == null || lane.fish.Count == 0)
                    {
                        sb.AppendLine("  - fish: []");
                    }
                    else
                    {
                        sb.AppendLine("  - fish:");
                        for (int f = 0; f < lane.fish.Count; f++)
                        {
                            var fish = lane.fish[f];
                            var c = fish.color.Normalized();
                            sb.AppendLine("    - color:");
                            sb.AppendLine($"        a: {c.a}");
                            sb.AppendLine($"        b: {c.b}");
                            sb.AppendLine($"      cloud: {(fish.cloud ? 1 : 0)}");
                            sb.AppendLine($"      magneticSchoolCount: {fish.magneticSchoolCount}");
                            sb.AppendLine($"      resonanceBubble: {(fish.resonanceBubble ? 1 : 0)}");
                        }
                    }
                    sb.AppendLine($"    caveCount: {lane.caveCount}");
                    sb.AppendLine($"    caveFrontCount: {lane.caveFrontCount}");
                    sb.AppendLine($"    bambooTask: {lane.bambooTask}");
                    sb.AppendLine($"    jadeSluiceState: {lane.jadeSluiceState}");
                }
            }

            sb.AppendLine($"  rewardGems: {doc.rewardGems}");
            sb.AppendLine($"  designNote: {FormatYamlScalar(doc.designNote ?? string.Empty)}");

            var g = doc.gen ?? new LevelGenParams();
            sb.AppendLine("  gen:");
            sb.AppendLine($"    seed: {g.seed}");
            sb.AppendLine($"    fishCount: {g.fishCount}");
            sb.AppendLine($"    slots: {g.slots}");
            sb.AppendLine($"    lanes: {g.lanes}");
            sb.AppendLine($"    monoColors: {g.monoColors}");
            sb.AppendLine($"    biColorKinds: {g.biColorKinds}");
            sb.AppendLine($"    biColorShare: {g.biColorShare.ToString("0.###", CultureInfo.InvariantCulture)}");
            sb.AppendLine($"    taskMin: {g.taskMin}");
            sb.AppendLine($"    taskMax: {g.taskMax}");
            sb.AppendLine($"    noise: {g.noise.ToString("0.###", CultureInfo.InvariantCulture)}");
            sb.AppendLine($"    maxWait: {g.maxWait}");
            sb.AppendLine($"    clouds: {g.clouds}");
            sb.AppendLine($"    caves: {g.caves}");
            sb.AppendLine($"    caveSize: {g.caveSize}");
            sb.AppendLine($"    bamboos: {g.bamboos}");
            sb.AppendLine($"    magneticSchools: {g.magneticSchools}");
            sb.AppendLine($"    jadeSluices: {g.jadeSluices}");
            sb.AppendLine($"    resonanceBubbles: {g.resonanceBubbles}");
            sb.AppendLine($"    capacity: {g.capacity}");

            return sb.ToString();
        }

        public static LevelDocument FromJson(string json, string fallbackName = "ImportedLevel")
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new FormatException("File JSON rỗng.");

            var dto = JsonUtility.FromJson<LevelFileDto>(json);
            if (dto == null || dto.lanes == null)
                throw new FormatException("Cấu trúc JSON không hợp lệ cho CarpFlow Level.");

            var doc = new LevelDocument
            {
                levelNumber = Mathf.Max(1, dto.levelNumber),
                difficulty = Enum.IsDefined(typeof(LevelDifficulty), dto.difficulty)
                    ? (LevelDifficulty)dto.difficulty
                    : LevelDifficulty.Normal,
                pondCapacity = Mathf.Clamp(dto.pondCapacity <= 0 ? 12 : dto.pondCapacity, 6, 20),
                slotCount = Mathf.Clamp(dto.slotCount <= 0 ? 4 : dto.slotCount, 2, 4),
                rewardGems = Mathf.Max(0, dto.rewardGems),
                designNote = dto.designNote ?? string.Empty,
                displayName = string.IsNullOrWhiteSpace(dto.displayName) ? fallbackName : dto.displayName,
                gen = dto.gen ?? new LevelGenParams()
            };

            if (dto.tasks != null)
            {
                for (int i = 0; i < dto.tasks.Count; i++)
                {
                    var t = dto.tasks[i];
                    doc.tasks.Add(new TaskSpec
                    {
                        color = KoiColor.Bi(Mathf.Clamp(t.colorA, 0, 6), Mathf.Clamp(t.colorB, 0, 6)),
                        count = Mathf.Max(1, t.count)
                    });
                }
            }

            for (int i = 0; i < dto.lanes.Count; i++)
            {
                var lDto = dto.lanes[i];
                var lane = new LaneSpec
                {
                    caveCount = Mathf.Max(0, lDto.caveCount),
                    caveFrontCount = Mathf.Max(0, lDto.caveFrontCount),
                    bambooTask = lDto.bambooTask,
                    jadeSluiceState = lDto.jadeSluiceState
                };
                if (lDto.fish != null)
                {
                    for (int f = 0; f < lDto.fish.Count; f++)
                    {
                        var fDto = lDto.fish[f];
                        lane.fish.Add(new FishSpec
                        {
                            color = KoiColor.Bi(Mathf.Clamp(fDto.colorA, 0, 6), Mathf.Clamp(fDto.colorB, 0, 6)),
                            cloud = fDto.cloud,
                            magneticSchoolCount = fDto.magneticSchoolCount,
                            resonanceBubble = fDto.resonanceBubble
                        });
                    }
                }
                doc.lanes.Add(lane);
            }

            if (doc.lanes.Count == 0)
                doc.lanes.Add(new LaneSpec());

            doc.ClampMechanics();
            return doc;
        }

        /// <summary>
        /// Parses a Unity YAML .asset LevelDefinition file directly (works for external .asset files or standalone builds).
        /// </summary>
        public static LevelDocument FromUnityAssetYaml(string yaml, string fallbackName = "ImportedAsset")
        {
            if (string.IsNullOrWhiteSpace(yaml) || !yaml.Contains("MonoBehaviour:"))
                throw new FormatException("File .asset không đúng định dạng Unity YAML LevelDefinition.");

            var doc = new LevelDocument
            {
                displayName = fallbackName,
                gen = new LevelGenParams()
            };

            var lines = yaml.Replace("\r\n", "\n").Split('\n');
            string section = string.Empty;
            TaskSpec currentTask = null;
            LaneSpec currentLane = null;
            FishSpec currentFish = null;
            bool readingColor = false;
            int colorA = 0;
            int colorB = 0;

            void FlushColor()
            {
                if (!readingColor) return;
                var kc = KoiColor.Bi(Mathf.Clamp(colorA, 0, 6), Mathf.Clamp(colorB, 0, 6));
                if (section == "tasks" && currentTask != null) currentTask.color = kc;
                else if (section == "lanes" && currentFish != null) currentFish.color = kc;
                readingColor = false;
            }

            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                if (string.IsNullOrWhiteSpace(raw)) continue;

                int indent = CountLeadingSpaces(raw);
                string trimmed = raw.Trim();

                if (indent == 2 && !trimmed.StartsWith("- "))
                {
                    FlushColor();
                    if (trimmed.StartsWith("m_Name:"))
                    {
                        string n = ReadValue(trimmed);
                        if (!string.IsNullOrEmpty(n)) doc.displayName = n;
                        section = string.Empty;
                    }
                    else if (trimmed.StartsWith("levelNumber:"))
                    {
                        doc.levelNumber = ParseInt(ReadValue(trimmed), 1);
                        section = string.Empty;
                    }
                    else if (trimmed.StartsWith("difficulty:"))
                    {
                        int d = ParseInt(ReadValue(trimmed), 0);
                        doc.difficulty = Enum.IsDefined(typeof(LevelDifficulty), d) ? (LevelDifficulty)d : LevelDifficulty.Normal;
                        section = string.Empty;
                    }
                    else if (trimmed.StartsWith("pondCapacity:"))
                    {
                        doc.pondCapacity = ParseInt(ReadValue(trimmed), 12);
                        section = string.Empty;
                    }
                    else if (trimmed.StartsWith("slotCount:"))
                    {
                        doc.slotCount = ParseInt(ReadValue(trimmed), 4);
                        section = string.Empty;
                    }
                    else if (trimmed.StartsWith("rewardGems:"))
                    {
                        doc.rewardGems = ParseInt(ReadValue(trimmed), 50);
                        section = string.Empty;
                    }
                    else if (trimmed.StartsWith("designNote:"))
                    {
                        doc.designNote = UnquoteYaml(ReadValue(trimmed));
                        section = string.Empty;
                    }
                    else if (trimmed == "tasks:" || trimmed == "tasks: []")
                    {
                        section = trimmed.EndsWith("[]") ? string.Empty : "tasks";
                    }
                    else if (trimmed == "lanes:" || trimmed == "lanes: []")
                    {
                        section = trimmed.EndsWith("[]") ? string.Empty : "lanes";
                    }
                    else if (trimmed == "gen:")
                    {
                        section = "gen";
                    }
                    else
                    {
                        section = string.Empty;
                    }
                    continue;
                }

                if (section == "tasks")
                {
                    if (indent == 2 && trimmed.StartsWith("- "))
                    {
                        FlushColor();
                        currentTask = new TaskSpec();
                        doc.tasks.Add(currentTask);
                        if (trimmed.Contains("color:"))
                        {
                            readingColor = true;
                            colorA = 0;
                            colorB = 0;
                        }
                    }
                    else if (trimmed.StartsWith("- color:") || trimmed.StartsWith("- "))
                    {
                        FlushColor();
                        currentTask = new TaskSpec();
                        doc.tasks.Add(currentTask);
                        if (trimmed.Contains("color:"))
                        {
                            readingColor = true;
                            colorA = 0;
                            colorB = 0;
                        }
                    }
                    else if (trimmed == "color:")
                    {
                        readingColor = true;
                        colorA = 0;
                        colorB = 0;
                    }
                    else if (readingColor && trimmed.StartsWith("a:"))
                    {
                        colorA = ParseInt(ReadValue(trimmed), 0);
                    }
                    else if (readingColor && trimmed.StartsWith("b:"))
                    {
                        colorB = ParseInt(ReadValue(trimmed), 0);
                    }
                    else if (trimmed.StartsWith("count:") && currentTask != null)
                    {
                        FlushColor();
                        currentTask.count = ParseInt(ReadValue(trimmed), 3);
                    }
                }
                else if (section == "lanes")
                {
                    if (indent == 2 && trimmed.StartsWith("- "))
                    {
                        FlushColor();
                        currentLane = new LaneSpec();
                        doc.lanes.Add(currentLane);
                        currentFish = null;
                    }
                    else if (indent == 4 && trimmed.StartsWith("- ") && currentLane != null)
                    {
                        FlushColor();
                        currentFish = new FishSpec();
                        currentLane.fish.Add(currentFish);
                        if (trimmed.Contains("color:"))
                        {
                            readingColor = true;
                            colorA = 0;
                            colorB = 0;
                        }
                    }
                    else if (indent == 4 && trimmed.StartsWith("caveCount:") && currentLane != null)
                    {
                        FlushColor();
                        currentLane.caveCount = ParseInt(ReadValue(trimmed), 0);
                    }
                    else if (indent == 4 && trimmed.StartsWith("caveFrontCount:") && currentLane != null)
                    {
                        FlushColor();
                        currentLane.caveFrontCount = ParseInt(ReadValue(trimmed), 0);
                    }
                    else if (indent == 4 && trimmed.StartsWith("bambooTask:") && currentLane != null)
                    {
                        FlushColor();
                        currentLane.bambooTask = ParseInt(ReadValue(trimmed), -1);
                    }
                    else if (indent == 4 && trimmed.StartsWith("jadeSluiceState:") && currentLane != null)
                    {
                        FlushColor();
                        currentLane.jadeSluiceState = ParseInt(ReadValue(trimmed), 0);
                    }
                    else if (trimmed == "color:")
                    {
                        readingColor = true;
                        colorA = 0;
                        colorB = 0;
                    }
                    else if (readingColor && trimmed.StartsWith("a:"))
                    {
                        colorA = ParseInt(ReadValue(trimmed), 0);
                    }
                    else if (readingColor && trimmed.StartsWith("b:"))
                    {
                        colorB = ParseInt(ReadValue(trimmed), 0);
                    }
                    else if (trimmed.StartsWith("cloud:") && currentFish != null)
                    {
                        FlushColor();
                        currentFish.cloud = ParseInt(ReadValue(trimmed), 0) != 0;
                    }
                    else if (trimmed.StartsWith("magneticSchoolCount:") && currentFish != null)
                    {
                        FlushColor();
                        currentFish.magneticSchoolCount = ParseInt(ReadValue(trimmed), 0);
                    }
                    else if (trimmed.StartsWith("resonanceBubble:") && currentFish != null)
                    {
                        FlushColor();
                        currentFish.resonanceBubble = ParseInt(ReadValue(trimmed), 0) != 0;
                    }
                }
                else if (section == "gen" && indent >= 4)
                {
                    ApplyGenField(doc.gen, trimmed);
                }
            }

            FlushColor();
            if (doc.lanes.Count == 0)
                throw new FormatException("File .asset không chứa dữ liệu rãnh cá (lanes).");

            doc.ClampMechanics();
            return doc;
        }

        private static void ApplyGenField(LevelGenParams g, string trimmed)
        {
            int colon = trimmed.IndexOf(':');
            if (colon <= 0) return;
            string key = trimmed.Substring(0, colon).Trim();
            string val = trimmed.Substring(colon + 1).Trim();

            switch (key)
            {
                case "seed": g.seed = ParseInt(val, g.seed); break;
                case "fishCount": g.fishCount = ParseInt(val, g.fishCount); break;
                case "slots": g.slots = ParseInt(val, g.slots); break;
                case "lanes": g.lanes = ParseInt(val, g.lanes); break;
                case "monoColors": g.monoColors = ParseInt(val, g.monoColors); break;
                case "biColorKinds": g.biColorKinds = ParseInt(val, g.biColorKinds); break;
                case "biColorShare": g.biColorShare = ParseFloat(val, g.biColorShare); break;
                case "taskMin": g.taskMin = ParseInt(val, g.taskMin); break;
                case "taskMax": g.taskMax = ParseInt(val, g.taskMax); break;
                case "noise": g.noise = ParseFloat(val, g.noise); break;
                case "maxWait": g.maxWait = ParseInt(val, g.maxWait); break;
                case "clouds": g.clouds = ParseInt(val, g.clouds); break;
                case "caves": g.caves = ParseInt(val, g.caves); break;
                case "caveSize": g.caveSize = ParseInt(val, g.caveSize); break;
                case "bamboos": g.bamboos = ParseInt(val, g.bamboos); break;
                case "magneticSchools": g.magneticSchools = ParseInt(val, g.magneticSchools); break;
                case "jadeSluices": g.jadeSluices = ParseInt(val, g.jadeSluices); break;
                case "resonanceBubbles": g.resonanceBubbles = ParseInt(val, g.resonanceBubbles); break;
                case "capacity": g.capacity = ParseInt(val, g.capacity); break;
            }
        }

        private static int CountLeadingSpaces(string s)
        {
            int c = 0;
            while (c < s.Length && s[c] == ' ') c++;
            return c;
        }

        private static string ReadValue(string line)
        {
            int idx = line.IndexOf(':');
            if (idx < 0) return string.Empty;
            return line.Substring(idx + 1).Trim();
        }

        private static string FormatYamlScalar(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            bool needsQuotes = s.IndexOfAny(new[] { ':', '#', '\n', '\r', '"', '\'', '{', '}', '[', ']' }) >= 0
                || char.IsWhiteSpace(s[0])
                || char.IsWhiteSpace(s[s.Length - 1]);
            if (!needsQuotes) return s;

            var escaped = s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n");
            return $"\"{escaped}\"";
        }

        private static string UnquoteYaml(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            if (s.StartsWith("'") && s.EndsWith("'") && s.Length >= 2)
                return s.Substring(1, s.Length - 2).Replace("''", "'");
            if (s.StartsWith("\"") && s.EndsWith("\"") && s.Length >= 2)
                return s.Substring(1, s.Length - 2).Replace("\\n", "\n").Replace("\\\"", "\"").Replace("\\\\", "\\");
            return s;
        }

        private static int ParseInt(string s, int fallback) =>
            int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

        private static float ParseFloat(string s, float fallback) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
    }
}
