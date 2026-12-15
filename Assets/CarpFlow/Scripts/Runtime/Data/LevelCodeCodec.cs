using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace CarpFlow
{
    /// <summary>
    /// Compact deterministic snapshot codec ("CF1...") encoding a complete CarpFlow level
    /// (generated, hand-authored, or hybrid-edited) into a single short Base64Url string with CRC16.
    /// </summary>
    public static class LevelCodeCodec
    {
        public const string Prefix = "CF1";
        private const byte FormatVersion = 1;
        private const byte FlagCompressed = 0x01;
        private const int MaxCompressedOutputBytes = 8192;

        public sealed class DecodedLevel
        {
            public int levelNumber;
            public LevelDifficulty difficulty;
            public int pondCapacity;
            public int slotCount;
            public int rewardGems;
            public readonly List<TaskSpec> tasks = new();
            public readonly List<LaneSpec> lanes = new();

            public void ApplyTo(LevelDefinition target, int? levelNumberOverride = null)
            {
                if (target == null) return;
                target.levelNumber = levelNumberOverride ?? levelNumber;
                target.difficulty = difficulty;
                target.pondCapacity = Mathf.Clamp(pondCapacity, 6, 20);
                target.slotCount = Mathf.Clamp(slotCount, 2, 4);
                target.rewardGems = Mathf.Max(0, rewardGems);

                target.tasks = new List<TaskSpec>(tasks.Count);
                for (int i = 0; i < tasks.Count; i++)
                {
                    target.tasks.Add(new TaskSpec
                    {
                        color = tasks[i].color.Normalized(),
                        count = Mathf.Max(1, tasks[i].count)
                    });
                }

                target.lanes = new List<LaneSpec>(lanes.Count);
                for (int i = 0; i < lanes.Count; i++)
                {
                    var src = lanes[i];
                    var dst = new LaneSpec
                    {
                        caveCount = src.caveCount,
                        caveFrontCount = src.caveFrontCount,
                        bambooTask = src.bambooTask,
                        jadeSluiceState = src.jadeSluiceState,
                        fish = new List<FishSpec>(src.fish.Count)
                    };
                    for (int f = 0; f < src.fish.Count; f++)
                        dst.fish.Add(src.fish[f].Clone());
                    target.lanes.Add(dst);
                }
            }
        }

        public static string Encode(LevelDefinition def)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));
            return Encode(def.levelNumber, def.difficulty, def.pondCapacity, def.slotCount, def.rewardGems, def.tasks, def.lanes);
        }

        public static string Encode(
            int levelNumber,
            LevelDifficulty difficulty,
            int pondCapacity,
            int slotCount,
            int rewardGems,
            IList<TaskSpec> tasks,
            IList<LaneSpec> lanes)
        {
            int safeTasks = tasks != null ? Math.Min(tasks.Count, 255) : 0;
            int safeLanes = lanes != null ? Math.Clamp(lanes.Count, 1, 4) : 1;

            byte[] rawPayload;
            using (var ms = new MemoryStream(256))
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write((ushort)Math.Clamp(levelNumber, 1, ushort.MaxValue));

                int diffVal = Math.Clamp((int)difficulty, 0, 3);
                int slotBits = Math.Clamp(slotCount - 2, 0, 2);
                int laneBits = Math.Clamp(safeLanes - 1, 0, 3);
                byte header = (byte)(diffVal | (slotBits << 2) | (laneBits << 4));
                bw.Write(header);

                bw.Write((byte)Math.Clamp(pondCapacity, 6, 20));
                bw.Write((ushort)Math.Clamp(rewardGems, 0, ushort.MaxValue));
                bw.Write((byte)safeTasks);

                for (int i = 0; i < safeTasks; i++)
                {
                    var t = tasks[i];
                    int cIdx = ColorToIndex(t != null ? t.color : KoiColor.Mono(0));
                    int cnt = t != null ? Math.Clamp(t.count, 1, 255) : 3;
                    if (cnt <= 7)
                    {
                        bw.Write((byte)(cIdx | (cnt << 5)));
                    }
                    else
                    {
                        bw.Write((byte)cIdx);
                        bw.Write((byte)cnt);
                    }
                }

                for (int l = 0; l < safeLanes; l++)
                {
                    var lane = (lanes != null && l < lanes.Count) ? lanes[l] : null;
                    int fishCount = lane != null && lane.fish != null ? Math.Min(lane.fish.Count, 255) : 0;
                    int caveCount = lane != null ? Math.Clamp(lane.caveCount, 0, fishCount) : 0;

                    bw.Write((byte)fishCount);
                    bw.Write((byte)caveCount);
                    if (caveCount > 0)
                        bw.Write((byte)Math.Clamp(lane.ResolvedCaveFrontCount, 0, fishCount));

                    int bamboo = lane != null ? lane.bambooTask : -1;
                    bw.Write((sbyte)Math.Clamp(bamboo, -1, 127));
                    bw.Write((byte)Math.Clamp(lane != null ? lane.jadeSluiceState : 0, 0, 2));

                    for (int f = 0; f < fishCount; f++)
                    {
                        var fs = lane.fish[f];
                        int cIdx = ColorToIndex(fs != null ? fs.color : KoiColor.Mono(0));
                        int mag = fs != null && fs.magneticSchoolCount > 1 ? Math.Clamp(fs.magneticSchoolCount, 2, 255) : 0;

                        byte packed = (byte)cIdx;
                        if (fs != null && fs.cloud) packed |= 0x20;
                        if (fs != null && fs.resonanceBubble) packed |= 0x40;
                        if (mag > 1) packed |= 0x80;
                        bw.Write(packed);

                        if (mag > 1)
                            bw.Write((byte)mag);
                    }
                }

                bw.Flush();
                rawPayload = ms.ToArray();
            }

            byte[] compressed = TryDeflate(rawPayload);
            bool useCompressed = compressed != null && compressed.Length < rawPayload.Length;
            byte[] body = useCompressed ? compressed : rawPayload;
            byte flags = useCompressed ? FlagCompressed : (byte)0;

            var packet = new byte[1 + body.Length + 2];
            packet[0] = flags;
            Buffer.BlockCopy(body, 0, packet, 1, body.Length);

            ushort crc = ComputePacketCrc(FormatVersion, flags, body);
            packet[packet.Length - 2] = (byte)(crc >> 8);
            packet[packet.Length - 1] = (byte)(crc & 0xFF);

            return Prefix + ToBase64Url(packet);
        }

        public static bool TryDecode(string code, out DecodedLevel decoded, out string error)
        {
            decoded = null;
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(code))
            {
                error = "Mã level trống.";
                return false;
            }

            string clean = StripWhitespace(code);
            if (!clean.StartsWith(Prefix, StringComparison.Ordinal))
            {
                error = $"Mã phải bắt đầu bằng \"{Prefix}\".";
                return false;
            }

            if (!TryFromBase64Url(clean.Substring(Prefix.Length), out byte[] packet))
            {
                error = "Chuỗi Base64Url không hợp lệ.";
                return false;
            }

            if (packet.Length < 10)
            {
                error = "Mã level quá ngắn hoặc bị cắt cụt.";
                return false;
            }

            byte flags = packet[0];
            if ((flags & ~FlagCompressed) != 0)
            {
                error = "Phiên bản/cờ mã không được hỗ trợ.";
                return false;
            }

            int bodyLen = packet.Length - 3;
            var body = new byte[bodyLen];
            Buffer.BlockCopy(packet, 1, body, 0, bodyLen);

            ushort expectedCrc = (ushort)((packet[packet.Length - 2] << 8) | packet[packet.Length - 1]);
            ushort actualCrc = ComputePacketCrc(FormatVersion, flags, body);
            if (expectedCrc != actualCrc)
            {
                error = "Sai mã kiểm tra CRC16 (chuỗi bị thiếu hoặc nhầm ký tự).";
                return false;
            }

            byte[] payload;
            if ((flags & FlagCompressed) != 0)
            {
                if (!TryInflate(body, out payload))
                {
                    error = "Giải nén dữ liệu mã level thất bại.";
                    return false;
                }
            }
            else
            {
                payload = body;
            }

            try
            {
                using var ms = new MemoryStream(payload);
                using var br = new BinaryReader(ms);

                int levelNum = br.ReadUInt16();
                byte header = br.ReadByte();
                int diffVal = header & 0x03;
                int slotCount = ((header >> 2) & 0x03) + 2;
                int laneCount = ((header >> 4) & 0x03) + 1;
                int pondCap = br.ReadByte();
                int rewardGems = br.ReadUInt16();
                int taskCount = br.ReadByte();

                if (laneCount < 1 || laneCount > 4 || slotCount < 2 || slotCount > 4 || pondCap < 6 || pondCap > 20 || taskCount == 0)
                {
                    error = "Thông số đầu trang của mã vượt ngưỡng hợp lệ.";
                    return false;
                }

                var result = new DecodedLevel
                {
                    levelNumber = Math.Max(1, levelNum),
                    difficulty = Enum.IsDefined(typeof(LevelDifficulty), diffVal) ? (LevelDifficulty)diffVal : LevelDifficulty.Normal,
                    pondCapacity = pondCap,
                    slotCount = slotCount,
                    rewardGems = rewardGems
                };

                for (int i = 0; i < taskCount; i++)
                {
                    byte b = br.ReadByte();
                    int cIdx = b & 0x1F;
                    int cnt = (b >> 5) & 0x07;
                    if (cnt == 0) cnt = br.ReadByte();
                    if (!TryIndexToColor(cIdx, out KoiColor kc) || cnt < 1)
                    {
                        error = "Dữ liệu Task trong mã không hợp lệ.";
                        return false;
                    }
                    result.tasks.Add(new TaskSpec { color = kc, count = cnt });
                }

                for (int l = 0; l < laneCount; l++)
                {
                    int fishCount = br.ReadByte();
                    int caveCount = br.ReadByte();
                    int caveFront = caveCount > 0 ? br.ReadByte() : 0;
                    int bamboo = br.ReadSByte();
                    int jade = br.ReadByte();

                    if (caveCount > fishCount || bamboo >= taskCount)
                    {
                        error = $"Dữ liệu Rãnh {l + 1} không hợp lệ (Hang hoặc Khóa Tre vượt giới hạn).";
                        return false;
                    }

                    int vis = fishCount - caveCount;
                    var lane = new LaneSpec
                    {
                        caveCount = caveCount,
                        caveFrontCount = (caveCount > 0 && vis > 0) ? Math.Clamp(caveFront <= 0 ? 1 : caveFront, 1, vis) : 0,
                        bambooTask = bamboo,
                        jadeSluiceState = Math.Clamp(jade, 0, 2),
                        fish = new List<FishSpec>(fishCount)
                    };

                    for (int f = 0; f < fishCount; f++)
                    {
                        byte packed = br.ReadByte();
                        int cIdx = packed & 0x1F;
                        if (!TryIndexToColor(cIdx, out KoiColor kc))
                        {
                            error = "Màu cá trong mã không hợp lệ.";
                            return false;
                        }

                        bool cloud = (packed & 0x20) != 0;
                        bool bubble = (packed & 0x40) != 0;
                        bool hasMag = (packed & 0x80) != 0;
                        int mag = hasMag ? br.ReadByte() : 0;

                        lane.fish.Add(new FishSpec
                        {
                            color = kc,
                            cloud = cloud,
                            resonanceBubble = bubble,
                            magneticSchoolCount = mag
                        });
                    }

                    result.lanes.Add(lane);
                }

                if (ms.Position != payload.Length)
                {
                    error = "Dữ liệu thừa sau khi đọc hết mã level.";
                    return false;
                }

                decoded = result;
                return true;
            }
            catch (Exception ex)
            {
                error = $"Lỗi giải mã nhị phân: {ex.Message}";
                return false;
            }
        }

        public static bool TryDecodeToDefinition(string code, out LevelDefinition def, out string error, int? levelNumberOverride = null)
        {
            def = null;
            if (!TryDecode(code, out DecodedLevel decoded, out error))
                return false;

            var instance = ScriptableObject.CreateInstance<LevelDefinition>();
            decoded.ApplyTo(instance, levelNumberOverride);
            int num = levelNumberOverride ?? decoded.levelNumber;
            instance.name = $"Level_{num:000}_code";
            instance.designNote = $"CF1 Remote Code ({code.Length} chars)";

            string validateErr = instance.Validate();
            if (!string.IsNullOrEmpty(validateErr))
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(instance);
                else UnityEngine.Object.DestroyImmediate(instance);
                error = validateErr;
                return false;
            }

            def = instance;
            return true;
        }

        public static int ColorToIndex(KoiColor raw)
        {
            var c = raw.Normalized();
            if (c.a == c.b) return Math.Clamp((int)c.a, 0, 6);
            int idx = 7;
            for (int a = 0; a < 7; a++)
            {
                for (int b = a + 1; b < 7; b++)
                {
                    if (c.a == a && c.b == b) return idx;
                    idx++;
                }
            }
            return 0;
        }

        public static bool TryIndexToColor(int idx, out KoiColor color)
        {
            if (idx >= 0 && idx < 7)
            {
                color = KoiColor.Mono(idx);
                return true;
            }
            if (idx >= 7 && idx < 28)
            {
                int k = 7;
                for (int a = 0; a < 7; a++)
                {
                    for (int b = a + 1; b < 7; b++)
                    {
                        if (k == idx)
                        {
                            color = KoiColor.Bi(a, b);
                            return true;
                        }
                        k++;
                    }
                }
            }
            color = default;
            return false;
        }

        private static byte[] TryDeflate(byte[] raw)
        {
            using var ms = new MemoryStream();
            using (var ds = new DeflateStream(ms, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
            {
                ds.Write(raw, 0, raw.Length);
            }
            return ms.ToArray();
        }

        private static bool TryInflate(byte[] compressed, out byte[] raw)
        {
            raw = null;
            try
            {
                using var src = new MemoryStream(compressed);
                using var ds = new DeflateStream(src, CompressionMode.Decompress);
                using var dst = new MemoryStream();
                var buf = new byte[512];
                int total = 0;
                int read;
                while ((read = ds.Read(buf, 0, buf.Length)) > 0)
                {
                    total += read;
                    if (total > MaxCompressedOutputBytes) return false;
                    dst.Write(buf, 0, read);
                }
                raw = dst.ToArray();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static ushort ComputePacketCrc(byte version, byte flags, byte[] body)
        {
            ushort crc = 0xFFFF;
            crc = Crc16Step(crc, version);
            crc = Crc16Step(crc, flags);
            for (int i = 0; i < body.Length; i++)
                crc = Crc16Step(crc, body[i]);
            return crc;
        }

        private static ushort Crc16Step(ushort crc, byte b)
        {
            crc ^= (ushort)(b << 8);
            for (int i = 0; i < 8; i++)
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
            return crc;
        }

        private static string StripWhitespace(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (!char.IsWhiteSpace(s[i])) sb.Append(s[i]);
            }
            return sb.ToString();
        }

        private static string ToBase64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static bool TryFromBase64Url(string s, out byte[] bytes)
        {
            bytes = null;
            if (string.IsNullOrEmpty(s)) return false;
            try
            {
                string b64 = s.Replace('-', '+').Replace('_', '/');
                int mod = b64.Length % 4;
                if (mod == 2) b64 += "==";
                else if (mod == 3) b64 += "=";
                else if (mod == 1) return false;
                bytes = Convert.FromBase64String(b64);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
