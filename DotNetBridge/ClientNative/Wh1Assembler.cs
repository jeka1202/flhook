// Warehouse WH1 client-side frame assembler. C# 5 / .NET Framework 4.x.
// Feed only private messages whose origin was authenticated by the game transport.
// This class does not hook Freelancer or create UI controls.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace WarehouseNative {
    public sealed class WarehouseRow {
        public int Index;
        public uint BaseId, SystemId, ArchetypeId;
        public long Quantity;
        public string BaseName, Nickname;
    }
    public sealed class WarehousePage {
        public string RequestId, Mode, Ticket;
        public int Page, RowCount, More, Pending, MaxTransfer;
        public uint BaseId, SystemId;
        public readonly List<WarehouseRow> Rows = new List<WarehouseRow>();
    }
    public sealed class Wh1Assembler {
        private string expected;
        private WarehousePage staging;
        private readonly HashSet<int> indices = new HashSet<int>();
        public void Expect(string requestId) {
            if (!ValidRequest(requestId)) throw new ArgumentException("Expected 32 lowercase hex digits.");
            expected = requestId;
            staging = null;
            indices.Clear();
        }
        public void Reset() { expected = null; staging = null; indices.Clear(); }
        private static bool ValidRequest(string s) {
            if (s == null || s.Length != 32) return false;
            foreach (char c in s) if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            return true;
        }
        private static bool UInt(string s, out uint v) { return uint.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out v); }
        private static bool Int(string s, out int v) { return int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out v); }
        private static bool Long(string s, out long v) { return long.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v); }
        private static string Decode(string s) {
            byte[] b = Convert.FromBase64String(s);
            string decoded = new UTF8Encoding(false, true).GetString(b);
            if (decoded.Length > 4096) throw new FormatException("Oversized WH1 string.");
            return decoded;
        }
        // Returns true only after a complete, valid page. Other frames never change committed UI state.
        public bool Feed(string line, out WarehousePage complete) {
            complete = null;
            if (expected == null || line == null || line.Length > 16384) return false;
            string[] p = line.Split('|');
            if (p.Length < 4 || p[0] != "WH1" || p[1] != expected) return false;
            if (p[2] == "BEGIN") {
                staging = null; indices.Clear();
                if (p.Length != 12) return false;
                int page, count, more, pending, max; uint baseId, systemId;
                if ((p[3] != "cargo" && p[3] != "local" && p[3] != "assets") ||
                    !Int(p[4], out page) || page < 1 || page > 100000 ||
                    !UInt(p[5], out baseId) || !UInt(p[6], out systemId) ||
                    !Int(p[8], out count) || count < 0 || count > 20 ||
                    !Int(p[9], out more) || (more != 0 && more != 1) ||
                    !Int(p[10], out pending) || pending < 0 ||
                    !Int(p[11], out max) || max < 0) return false;
                if (p[7].Length > 256) return false;
                staging = new WarehousePage { RequestId = expected, Mode = p[3], Page = page,
                    BaseId = baseId, SystemId = systemId, Ticket = p[7],
                    RowCount = count, More = more, Pending = pending, MaxTransfer = max };
                return false;
            }
            if (p[2] == "ROW") {
                if (staging == null || p.Length != 10) { staging = null; return false; }
                int index; uint baseId, systemId, archetype; long quantity;
                if (!Int(p[3], out index) || index < 0 || index >= staging.RowCount ||
                    !UInt(p[4], out baseId) || !UInt(p[5], out systemId) ||
                    !UInt(p[6], out archetype) || !Long(p[7], out quantity) ||
                    quantity < 0 || !indices.Add(index)) { staging = null; return false; }
                try {
                    staging.Rows.Add(new WarehouseRow { Index = index, BaseId = baseId,
                        SystemId = systemId, ArchetypeId = archetype, Quantity = quantity,
                        BaseName = Decode(p[8]), Nickname = Decode(p[9]) });
                } catch (FormatException) { staging = null; }
                catch (DecoderFallbackException) { staging = null; }
                return false;
            }
            if (p[2] == "END") {
                if (staging == null || p.Length != 4) { staging = null; return false; }
                int count;
                if (!Int(p[3], out count) || count != staging.RowCount ||
                    staging.Rows.Count != count) { staging = null; return false; }
                staging.Rows.Sort(delegate(WarehouseRow a, WarehouseRow b) { return a.Index.CompareTo(b.Index); });
                complete = staging;
                Reset();
                return true;
            }
            return false;
        }
    }
}
