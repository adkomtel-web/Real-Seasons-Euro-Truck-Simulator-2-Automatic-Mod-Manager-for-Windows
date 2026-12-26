// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// https://mozilla.org/MPL/2.0/
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// ---------- zapisy gry (tylko odczyt) ----------
static class SaveFile
{
    // opis formatu i klucz: otwarty projekt TheLazyTomcat/SII_Decrypt
    static readonly byte[] Key = Hex("2a5fcb1791d22fb60245b3d8369ed0b2c27371563fbf1f3c9edf6b11825a5d0a");
    static byte[] Hex(string h) { var b = new byte[h.Length / 2]; for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(h.Substring(i * 2, 2), 16); return b; }

    static byte[] Decrypt(byte[] d)
    {
        using (var aes = new AesManaged { Mode = CipherMode.CBC, Padding = PaddingMode.None })
        {
            var iv = new byte[16]; Array.Copy(d, 36, iv, 0, 16);
            using (var dec = aes.CreateDecryptor(Key, iv))
            {
                var plain = dec.TransformFinalBlock(d, 56, (d.Length - 56) / 16 * 16);
                using (var z = new DeflateStream(new MemoryStream(plain, 2, plain.Length - 2), CompressionMode.Decompress))
                using (var o = new MemoryStream()) { z.CopyTo(o); return o.ToArray(); }
            }
        }
    }

    public static long? Minutes(byte[] d)
    {
        if (d.Length > 56 && Magic(d, "ScsC")) d = Decrypt(d);
        if (Magic(d, "BSII")) return new Bsii(d).GameTime();
        if (Magic(d, "SiiN"))
        {
            var m = Regex.Match(Encoding.ASCII.GetString(d), @"\bgame_time: (\d+)");
            if (m.Success) return long.Parse(m.Groups[1].Value);
        }
        return null;
    }
    static bool Magic(byte[] d, string s) { return d.Length > 8 && Encoding.ASCII.GetString(d, 0, 4) == s; }

    class Bsii
    {
        readonly byte[] d; int pos = 8;
        public Bsii(byte[] data) { d = data; }
        byte U8() { return d[pos++]; }
        uint U32() { var v = BitConverter.ToUInt32(d, pos); pos += 4; return v; }
        string Str() { int n = (int)U32(); var s = Encoding.UTF8.GetString(d, pos, n); pos += n; return s; }
        void Ident() { int n = U8(); pos += 8 * (n == 0xFF ? 1 : n); }
        static int Fixed(uint k)
        {
            switch (k)
            {
                case 0x35: return 1; case 0x29: case 0x2B: return 2;
                case 0x05: case 0x25: case 0x27: case 0x2F: case 0x37: return 4;
                case 0x03: case 0x07: case 0x31: case 0x33: return 8;
                case 0x09: case 0x11: return 12; case 0x17: return 16; default: return 0;
            }
        }
        public long? GameTime()
        {
            uint version = BitConverter.ToUInt32(d, 4);
            if (version < 1 || version > 3) return null;
            var types = new Dictionary<uint, List<KeyValuePair<uint, string>>>();
            while (pos < d.Length)
            {
                uint block = U32();
                if (block == 0)
                {
                    if (U8() == 0) break;
                    uint id = U32(); Str();
                    var fields = new List<KeyValuePair<uint, string>>();
                    for (uint kind = U32(); kind != 0; kind = U32())
                    {
                        var name = Str();
                        if (kind == 0x37) for (uint n = U32(); n > 0; n--) { U32(); Str(); }
                        fields.Add(new KeyValuePair<uint, string>(kind, name));
                    }
                    if (!types.ContainsKey(id)) types[id] = fields;
                    continue;
                }
                Ident();
                foreach (var f in types[block])
                {
                    uint k = f.Key;
                    if (f.Value == "game_time" && (k == 0x27 || k == 0x2F || k == 0x25)) return U32();
                    if (k == 0x01) Str();
                    else if (k == 0x02) for (uint n = U32(); n > 0; n--) Str();
                    else if (k == 0x39) Ident();
                    else if (k == 0x3A) for (uint n = U32(); n > 0; n--) Ident();
                    else if (k == 0x19 || k == 0x1A) pos += (version == 1 ? 28 : 32) * (k == 0x1A ? (int)U32() : 1);
                    else if (Fixed(k) > 0) pos += Fixed(k);
                    else if (Fixed(k - 1) > 0) { int n = (int)U32(); pos += Fixed(k - 1) * n; }
                    else throw new InvalidDataException("BSII 0x" + k.ToString("x"));
                }
            }
            return null;
        }
    }
}

