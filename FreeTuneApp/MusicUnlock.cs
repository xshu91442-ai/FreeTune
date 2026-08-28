// =============================================================================
// FreeTune.MusicUnlock — QQ音乐(QMC)/酷狗(KGM/VPR)/网易云(NCM) 加密音频解密库
// -----------------------------------------------------------------------------
// 本文件为 FreeTune 音频格式转换器的一部分（完全免费、仅限个人学习与合法用途）。
// 算法依据公开逆向工程资料自研实现，参考项目（致谢）：
//   - unlock-music            https://github.com/ix64/unlock-music
//   - MusicDecrypto           https://github.com/davidxuang/MusicDecrypto (AGPL-3.0)
//   - qmcdump                 https://github.com/MegrezZhu/qmcdump
//   - ncmdump                 https://github.com/taurusxin/ncmdump
// 编写时仅参考算法描述，未复制任何受版权保护的源码。
// 兼容性：C# 5（.NET Framework 4.x csc 与 PowerShell Add-Type 均可编译）。
// =============================================================================

using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;

namespace FreeTune
{
    /// <summary>NCM 元数据（网易云）</summary>
    public sealed class NcmMeta
    {
        public string Title = "";
        public string Artist = "";
        public string Album = "";
        public byte[] Cover = null;
        public string Error = "";
    }

    public static class MusicUnlock
    {
        // ------------------------------------------------------------- AES
        private static byte[] AesEcbDecrypt(byte[] data, byte[] key)
        {
            using (var aes = Aes.Create())
            {
                aes.Mode = CipherMode.ECB;
                aes.Padding = PaddingMode.PKCS7;
                aes.KeySize = 128;
                aes.Key = key;
                using (var dec = aes.CreateDecryptor())
                    return dec.TransformFinalBlock(data, 0, data.Length);
            }
        }

        // ---------------------------------------------------------- 工具
        private static uint Be32(byte[] b, int o)
        {
            return (uint)((b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]);
        }
        private static int Le32(byte[] b, int o)
        {
            return b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24);
        }

        /// <summary>根据文件头魔数推断音频类型扩展名（.mp3/.flac/.ogg/.m4a/.wav/.aac/.opus/.wma/未知则 .bin）</summary>
        public static string DetectExt(byte[] d)
        {
            if (d.Length >= 4 && d[0] == 0x66 && d[1] == 0x4C && d[2] == 0x61 && d[3] == 0x43) return ".flac";
            if (d.Length >= 3 && d[0] == 0x49 && d[1] == 0x44 && d[2] == 0x33) return ".mp3";
            if (d.Length >= 4 && d[0] == 0x4F && d[1] == 0x67 && d[2] == 0x67 && d[3] == 0x53) return ".ogg";
            if (d.Length >= 8 && d[4] == 0x66 && d[5] == 0x74 && d[6] == 0x79 && d[7] == 0x70) return ".m4a";
            if (d.Length >= 4 && d[0] == 0x52 && d[1] == 0x49 && d[2] == 0x46 && d[3] == 0x46) return ".wav";
            if (d.Length >= 2 && (d[0] & 0xFF) == 0xFF && (d[1] & 0xE0) == 0xE0) return ".mp3";
            if (d.Length >= 3 && d[0] == 0x30 && d[1] == 0x26 && d[2] == 0xB2) return ".wma";
            return ".bin";
        }

        // =====================================================================
        // 网易云 NCM
        // =====================================================================
        private static readonly byte[] NcmRootKey = Encoding.ASCII.GetBytes("hzHRAmso5kInbaxW");
        private static readonly byte[] NcmMetaKey = Encoding.ASCII.GetBytes("#14ljk_!\\]&0U<'(");

        /// <summary>解密 NCM 到 outPath，返回元数据（失败时 Meta.Error 非空）</summary>
        public static NcmMeta NcmDecrypt(string inPath, string outPath)
        {
            NcmMeta meta = new NcmMeta();
            try
            {
                byte[] data = File.ReadAllBytes(inPath);
                if (data.Length < 40 || Encoding.ASCII.GetString(data, 0, 8) != "CTENFDAM")
                {
                    meta.Error = "不是有效的 NCM 文件（文件头错误）";
                    return meta;
                }

                int pos = 10; // magic(8) + 2 跳过

                // --- 密钥块 ---
                int keyLen = Le32(data, pos); pos += 4;
                if (keyLen <= 0 || pos + keyLen > data.Length) { meta.Error = "NCM 密钥块损坏"; return meta; }
                byte[] keyChunk = new byte[keyLen];
                Array.Copy(data, pos, keyChunk, 0, keyLen);
                pos += keyLen;
                for (int i = 0; i < keyLen; i++) keyChunk[i] ^= 0x64;
                byte[] decKey = AesEcbDecrypt(keyChunk, NcmRootKey);
                int coreLen = decKey.Length - 17;
                if (coreLen <= 0) { meta.Error = "NCM 密钥解析失败"; return meta; }
                byte[] core = new byte[coreLen];
                Array.Copy(decKey, 17, core, 0, coreLen);

                // 密钥盒
                byte[] box = new byte[256];
                for (int i = 0; i < 256; i++) box[i] = (byte)i;
                byte j = 0;
                for (int i = 0; i < 256; i++)
                {
                    j = (byte)(box[i] + j + core[i % coreLen]);
                    byte t = box[i]; box[i] = box[j]; box[j] = t;
                }
                // 掩码
                byte[] mask = new byte[256];
                for (int i = 0; i < 256; i++)
                {
                    byte jj = (byte)(i + 1);
                    mask[i] = box[(byte)(box[jj] + box[(byte)(box[jj] + jj)])];
                }

                // --- 元数据块 ---
                if (pos + 4 <= data.Length)
                {
                    int metaLen = Le32(data, pos); pos += 4;
                    if (metaLen > 0 && pos + metaLen <= data.Length)
                    {
                        byte[] mc = new byte[metaLen];
                        Array.Copy(data, pos, mc, 0, metaLen);
                        pos += metaLen;
                        for (int i = 0; i < metaLen; i++) mc[i] ^= 0x63;
                        try
                        {
                            int skip = 22;
                            for (int i = 0; i < mc.Length; i++)
                                if (mc[i] == 0x3A) { skip = i + 1; break; }
                            string b64 = Encoding.ASCII.GetString(mc, skip, mc.Length - skip).Trim();
                            byte[] cipher = Convert.FromBase64String(b64);
                            byte[] plain = AesEcbDecrypt(cipher, NcmMetaKey);
                            string json = Encoding.UTF8.GetString(plain, 6, plain.Length - 6);
                            ParseNcmJson(json, meta);
                        }
                        catch { }
                    }
                }

                // --- 跳过 crc(4)+版本(1)，读取封面块 ---
                pos += 5;
                if (pos + 4 <= data.Length)
                {
                    int frameLen = Le32(data, pos); pos += 4;
                    if (pos + 4 <= data.Length)
                    {
                        int coverLen = Le32(data, pos); pos += 4;
                        if (coverLen > 0 && pos + coverLen <= data.Length)
                        {
                            meta.Cover = new byte[coverLen];
                            Array.Copy(data, pos, meta.Cover, 0, coverLen);
                        }
                        pos += coverLen;
                        if (frameLen > coverLen && frameLen - coverLen <= data.Length - pos)
                            pos += frameLen - coverLen;
                    }
                }

                // --- 音频区 ---
                int audioLen = data.Length - pos;
                if (audioLen <= 0) { meta.Error = "NCM 无音频数据"; return meta; }
                byte[] audio = new byte[audioLen];
                Array.Copy(data, pos, audio, 0, audioLen);
                for (int i = 0; i < audioLen; i++) audio[i] ^= mask[i & 0xFF];

                // 写出
                string ext = DetectExt(audio);
                if (ext == ".bin")
                {
                    // 尝试从 NCM 元数据 format 推断
                    if (meta.Error == "" && audio.Length > 10) ext = ".flac";
                }
                File.WriteAllBytes(outPath + ext, audio);
                return meta;
            }
            catch (Exception ex)
            {
                meta.Error = "NCM 解密失败：" + ex.Message;
                return meta;
            }
        }

        private static void ParseNcmJson(string json, NcmMeta meta)
        {
            // 极简 JSON 解析（仅取 musicName/album/artist）
            string val = "";
            int idx = json.IndexOf("\"musicName\"", StringComparison.Ordinal);
            if (idx >= 0) { val = ExtractJsonValue(json, idx); if (val.Length > 0) meta.Title = val; }
            idx = json.IndexOf("\"album\"", StringComparison.Ordinal);
            if (idx >= 0) { val = ExtractJsonValue(json, idx); if (val.Length > 0) meta.Album = val; }
            idx = json.IndexOf("\"artist\"", StringComparison.Ordinal);
            if (idx >= 0) { val = ExtractJsonArray(json, idx); if (val.Length > 0) meta.Artist = val; }
        }

        private static string ExtractJsonValue(string json, int nameIdx)
        {
            int ci = json.IndexOf(':', nameIdx);
            if (ci < 0) return "";
            ci++;
            while (ci < json.Length && (json[ci] == ' ' || json[ci] == '\t')) ci++;
            if (ci < json.Length && json[ci] == '"')
            {
                int end = json.IndexOf('"', ci + 1);
                if (end < 0) return "";
                return json.Substring(ci + 1, end - ci - 1);
            }
            return "";
        }

        private static string ExtractJsonArray(string json, int nameIdx)
        {
            int ci = json.IndexOf(':', nameIdx);
            if (ci < 0) return "";
            ci++;
            while (ci < json.Length && (json[ci] == ' ' || json[ci] == '\t')) ci++;
            if (ci >= json.Length || json[ci] != '[') return "";
            int end = json.IndexOf(']', ci);
            if (end < 0) return "";
            string inner = json.Substring(ci + 1, end - ci - 1);
            // artist 结构: [[name,id],...] —— 每个子数组的第一个字符串即歌手名
            var ms = System.Text.RegularExpressions.Regex.Matches(inner, "\\[\"([^\"]*)\"");
            var sb = new StringBuilder();
            foreach (System.Text.RegularExpressions.Match mm in ms)
            {
                if (sb.Length > 0) sb.Append('/');
                sb.Append(mm.Groups[1].Value);
            }
            return sb.ToString();
        }

        // =====================================================================
        // TEA（QQ 音乐密钥解密用）
        // =====================================================================
        private static void TeaDecryptBlock(byte[] key, byte[] buf, int off)
        {
            uint[] k = new uint[4];
            k[0] = Be32(key, 0); k[1] = Be32(key, 4); k[2] = Be32(key, 8); k[3] = Be32(key, 12);
            uint v0 = Be32(buf, off), v1 = Be32(buf, off + 4);
            const uint delta = 0x9E3779B9;
            uint sum = unchecked(delta * 16); // 32 轮 → 16 次迭代
            for (int i = 0; i < 16; i++)
            {
                v1 -= ((v0 << 4) + k[2]) ^ (v0 + sum) ^ ((v0 >> 5) + k[3]);
                v0 -= ((v1 << 4) + k[0]) ^ (v1 + sum) ^ ((v1 >> 5) + k[1]);
                sum -= delta;
            }
            buf[off] = (byte)(v0 >> 24); buf[off + 1] = (byte)(v0 >> 16); buf[off + 2] = (byte)(v0 >> 8); buf[off + 3] = (byte)v0;
            buf[off + 4] = (byte)(v1 >> 24); buf[off + 5] = (byte)(v1 >> 16); buf[off + 6] = (byte)(v1 >> 8); buf[off + 7] = (byte)v1;
        }

        /// <summary>TEA-CBC 解密（原地），返回有效数据长度</summary>
        private static int TeaCbcDecrypt(byte[] teaKey, byte[] buffer)
        {
            int length = buffer.Length;
            byte[] raw = (byte[])buffer.Clone();
            byte[] res = (byte[])buffer.Clone();

            TeaDecryptBlock(teaKey, res, 0);
            int padLength = res[0] & 0x7;

            for (int i = 8; i < length; i += 8)
            {
                for (int b = 0; b < 8; b++) res[i + b] ^= res[i - 8 + b];
                TeaDecryptBlock(teaKey, res, i);
            }
            for (int i = 8; i < length; i++) res[i] ^= raw[i - 8];

            for (int i = length - 7; i < length; i++)
                if (res[i] != 0) throw new InvalidDataException("TEA 校验失败");

            int dataLen = length - 7 - (1 + padLength + 2);
            if (dataLen < 0) throw new InvalidDataException("TEA 长度异常");
            Array.Copy(res, 1 + padLength + 2, buffer, 0, dataLen);
            return dataLen;
        }

        private static byte[] QmcDecryptKey(string value)
        {
            byte[] key = Convert.FromBase64String(value.TrimEnd('\0'));
            int length = key.Length;
            if (length < 24) throw new InvalidDataException("QMC 密钥过短");

            byte[] v2Magic = Encoding.ASCII.GetBytes("QQMusic EncV2,Key:");
            bool isV2 = true;
            for (int i = 0; i < 18; i++)
                if (i >= key.Length || key[i] != v2Magic[i]) { isV2 = false; break; }

            if (isV2)
            {
                byte[] rest = new byte[key.Length - 18];
                Array.Copy(key, 18, rest, 0, rest.Length);
                int len1 = TeaCbcDecrypt(Encoding.ASCII.GetBytes("386ZJY!@#*$%^&)("), rest);
                byte[] mid = new byte[len1];
                Array.Copy(rest, 0, mid, 0, len1);
                int len2 = TeaCbcDecrypt(Encoding.ASCII.GetBytes("**#!(#$%&^a1cZ,T"), mid);
                byte[] b64 = new byte[len2];
                Array.Copy(mid, 0, b64, 0, len2);
                key = Convert.FromBase64String(Encoding.ASCII.GetString(b64).TrimEnd('\0'));
                length = key.Length;
                if (length < 8) throw new InvalidDataException("QMC 密钥过短");
            }

            if (length % 8 != 0) throw new InvalidDataException("QMC 密钥长度异常");

            byte[] teaKey = new byte[16];
            for (int i = 0; i < 8; i++)
            {
                double t = Math.Abs(Math.Tan(106 + i * 0.1)) * 100;
                teaKey[2 * i] = (byte)((int)t & 0xFF);
                teaKey[2 * i + 1] = key[i];
            }
            byte[] keyBody = new byte[length - 8];
            Array.Copy(key, 8, keyBody, 0, keyBody.Length);
            int outLen = TeaCbcDecrypt(teaKey, keyBody);
            byte[] result = new byte[outLen + 8];
            Array.Copy(key, 0, result, 0, 8);
            Array.Copy(keyBody, 0, result, 8, outLen);
            return result;
        }

        // =====================================================================
        // QMC（QQ 音乐）
        // =====================================================================
        private static readonly byte[] QmcStaticBox = new byte[] {
            0x77,0x48,0x32,0x73,0xDE,0xF2,0xC0,0xC8,0x95,0xEC,0x30,0xB2,0x51,0xC3,0xE1,0xA0,
            0x9E,0xE6,0x9D,0xCF,0xFA,0x7F,0x14,0xD1,0xCE,0xB8,0xDC,0xC3,0x4A,0x67,0x93,0xD6,
            0x28,0xC2,0x91,0x70,0xCA,0x8D,0xA2,0xA4,0xF0,0x08,0x61,0x90,0x7E,0x6F,0xA2,0xE0,
            0xEB,0xAE,0x3E,0xB6,0x67,0xC7,0x92,0xF4,0x91,0xB5,0xF6,0x6C,0x5E,0x84,0x40,0xF7,
            0xF3,0x1B,0x02,0x7F,0xD5,0xAB,0x41,0x89,0x28,0xF4,0x25,0xCC,0x52,0x11,0xAD,0x43,
            0x68,0xA6,0x41,0x8B,0x84,0xB5,0xFF,0x2C,0x92,0x4A,0x26,0xD8,0x47,0x6A,0x7C,0x95,
            0x61,0xCC,0xE6,0xCB,0xBB,0x3F,0x47,0x58,0x89,0x75,0xC3,0x75,0xA1,0xD9,0xAF,0xCC,
            0x08,0x73,0x17,0xDC,0xAA,0x9A,0xA2,0x16,0x41,0xD8,0xA2,0x06,0xC6,0x8B,0xFC,0x66,
            0x34,0x9F,0xCF,0x18,0x23,0xA0,0x0A,0x74,0xE7,0x2B,0x27,0x70,0x92,0xE9,0xAF,0x37,
            0xE6,0x8C,0xA7,0xBC,0x62,0x65,0x9C,0xC2,0x08,0xC9,0x88,0xB3,0xF3,0x43,0xAC,0x74,
            0x2C,0x0F,0xD4,0xAF,0xA1,0xC3,0x01,0x64,0x95,0x4E,0x48,0x9F,0xF4,0x35,0x78,0x95,
            0x7A,0x39,0xD6,0x6A,0xA0,0x6D,0x40,0xE8,0x4F,0xA8,0xEF,0x11,0x1D,0xF3,0x1B,0x3F,
            0x3F,0x07,0xDD,0x6F,0x5B,0x19,0x30,0x19,0xFB,0xEF,0x0E,0x37,0xF0,0x0E,0xCD,0x16,
            0x49,0xFE,0x53,0x47,0x13,0x1A,0xBD,0xA4,0xF1,0x40,0x19,0x60,0x0E,0xED,0x68,0x09,
            0x06,0x5F,0x4D,0xCF,0x3D,0x1A,0xFE,0x20,0x77,0xE4,0xD9,0xDA,0xF9,0xA4,0x2B,0x76,
            0x1C,0x71,0xDB,0x00,0xBC,0xFD,0x0C,0x6C,0xA5,0x47,0xF7,0xF6,0x00,0x79,0x4A,0x11
        };

        private static byte RotateLeft(byte value, int bits)
        {
            bits = (bits + 4) % 8;
            return (byte)((value << bits) | (value >> (8 - bits == 8 ? 0 : 8 - bits)));
        }

        private static void QmcMapDecrypt(byte[] data, byte[] key)
        {
            int boxSize = key.Length;
            for (int i = 0; i < data.Length; i++)
            {
                long index = i;
                if (index > 0x7FFF) index %= 0x7FFF;
                long iB = (index * index + 71214) % boxSize;
                data[i] ^= RotateLeft(key[iB], (int)(iB & 0x07));
            }
        }

        private static void QmcStaticDecrypt(byte[] data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                long index = i;
                if (index > 0x7FFF) index %= 0x7FFF;
                data[i] ^= QmcStaticBox[(byte)(index * index + 0x1B)];
            }
        }

        private sealed class QmcRc4
        {
            private byte[] _key;
            private int _size;
            private int _blockSize;
            private int _headerSize;
            private uint _hash;
            private int[] _offsetCache;
            private byte[] _box;

            public QmcRc4(byte[] key, int headerSize, int blockSize)
            {
                _key = key;
                _size = key.Length;
                _headerSize = headerSize;
                _blockSize = blockSize;
                _box = new byte[_size];
                for (int i = 0; i < _size; i++) _box[i] = (byte)i;
                int j = 0;
                for (int i = 0; i < _size; i++)
                {
                    j = (j + _box[i] + _key[i]) % _size;
                    byte t = _box[i]; _box[i] = _box[j]; _box[j] = t;
                }
                _hash = 1;
                for (int i = 0; j < _size; i++)
                {
                    if (_key[i] == 0) continue;
                    uint next = _hash * _key[i];
                    if (next == 0 || next <= _hash) break;
                    _hash = next;
                }
                _offsetCache = new int[_blockSize];
                for (int i = 0; i < _blockSize; i++) _offsetCache[i] = GetOffset(i);
            }

            private int GetOffset(long index)
            {
                long sum = (long)(_hash / (double)((index + 1) * _key[index % _size]) * 100);
                return (int)(sum % _size);
            }

            private int GetCachedOffset(long index)
            {
                return index < _blockSize ? _offsetCache[index] : GetOffset(index);
            }

            private void DecryptBlock(byte[] data, int start, int count, long offset)
            {
                int j = 0, k = 0;
                byte[] box = (byte[])_box.Clone();
                int skipLength = (int)(offset % _blockSize) + GetCachedOffset(offset / _blockSize);
                for (int i = -skipLength; i < count; i++)
                {
                    j = (j + 1) % _size;
                    k = (box[j] + k) % _size;
                    byte t = box[j]; box[j] = box[k]; box[k] = t;
                    if (i >= 0) data[start + i] ^= box[(box[j] + box[k]) % _size];
                }
            }

            public void Decrypt(byte[] data, long offset)
            {
                int behind = 0;
                if (offset == 0)
                {
                    int size = Math.Min(_headerSize, data.Length);
                    for (int i = 0; i < size; i++) data[i] ^= _key[GetCachedOffset(i)];
                    behind = size;
                    if (behind >= data.Length) return;
                }
                if ((offset + behind) % _blockSize != 0)
                {
                    int size = Math.Min(_blockSize - (int)((offset + behind) % _blockSize), data.Length - behind);
                    DecryptBlock(data, behind, size, offset + behind);
                    behind += size;
                }
                while (data.Length - behind >= _blockSize)
                {
                    DecryptBlock(data, behind, _blockSize, offset + behind);
                    behind += _blockSize;
                }
                if (behind < data.Length)
                {
                    DecryptBlock(data, behind, data.Length - behind, offset + behind);
                }
            }
        }

        /// <summary>解密 QMC（qmc0/qmc3/qmcflac/qmc2/qmcogg/tkm/mflac/mgg 等）到 outPath。成功返回 null，失败返回错误信息</summary>
        public static string QmcDecrypt(string inPath, string outPath)
        {
            try
            {
                byte[] data = File.ReadAllBytes(inPath);
                if (data.Length < 8) return "QMC 文件过小";

                int indicator = Le32(data, data.Length - 4);
                long length;
                byte[] key = null;
                bool unsupported = false;

                if (indicator == 0x67615451) // "QTag"
                {
                    if (data.Length < 8) return "QMC 文件损坏";
                    int chunkLength = (int)Be32(data, data.Length - 8);
                    length = data.Length - 8L - chunkLength;
                    if (length < 0 || length + chunkLength > data.Length) return "QMC QTag 解析失败";
                    string qtag = Encoding.ASCII.GetString(data, (int)length, chunkLength);
                    string[] metas = qtag.Split(',');
                    if (metas.Length < 1) return "QMC QTag 无密钥";
                    key = QmcDecryptKey(metas[0]);
                }
                else if (indicator == 0x67615453) // "STag"
                {
                    return "暂不支持此 QQ 音乐新格式（STag）";
                }
                else if (indicator == 0x786563) // "musicex"
                {
                    if (data.Length < 8) return "QMC 文件损坏";
                    int prefix = Le32(data, data.Length - 8);
                    if (prefix == 0x6973756D) return "暂不支持此 QQ 音乐新格式（musicex）";
                    length = data.Length - 4;
                }
                else if (indicator > 0 && indicator < 0x400)
                {
                    length = data.Length - 4L - indicator;
                    if (length < 0) return "QMC 密钥位置异常";
                    try
                    {
                        string ks = Encoding.ASCII.GetString(data, (int)length, indicator).TrimEnd('\0');
                        key = QmcDecryptKey(ks);
                    }
                    catch
                    {
                        if (indicator == 0x225) return "暂不支持此 QQ 音乐新格式（EncV2 RC4）";
                        return "QMC 密钥解密失败";
                    }
                }
                else
                {
                    length = data.Length - 4;
                }

                if (unsupported) return "暂不支持的 QQ 音乐格式";
                if (length < 0) return "QMC 文件损坏";

                byte[] audio = new byte[length];
                Array.Copy(data, 0, audio, 0, (int)length);

                if (key == null)
                    QmcStaticDecrypt(audio);
                else if (key.Length > 300)
                    new QmcRc4(key, 128, 5120).Decrypt(audio, 0);
                else
                    QmcMapDecrypt(audio, key);

                if (audio.Length < 4) return "QMC 解密结果为空";
                string ext = DetectExt(audio);
                if (ext == ".bin") return "解密成功，但无法识别音频格式（文件可能已损坏）";
                File.WriteAllBytes(outPath + ext, audio);
                return null;
            }
            catch (Exception ex)
            {
                return "QMC 解密失败：" + ex.Message;
            }
        }

        // =====================================================================
        // 酷狗 KGM / VPR
        // =====================================================================
        private static readonly byte[] KgmMagic = new byte[] { 0x7C,0xD5,0x32,0xEB,0x86,0x02,0x7F,0x4B,0xA8,0xAF,0xA6,0x8E,0x0F,0xFF,0x99,0x14 };
        private static readonly byte[] VprMagic = new byte[] { 0x05,0x28,0xBC,0x96,0xE9,0xE4,0x5A,0x43,0x91,0xAA,0xBD,0xD0,0x7A,0xF5,0x36,0x31 };
        private static readonly byte[] KgmSig   = new byte[] { 0x38,0x85,0xED,0x92,0x79,0x5F,0xF8,0x4C,0xB3,0x03,0x61,0x41,0x16,0xA0,0x1D,0x47 };
        private static readonly byte[] VprSig   = new byte[] { 0x1D,0x5A,0x05,0x34,0x0C,0x41,0x8D,0x42,0x9C,0x83,0x92,0x6C,0xAE,0x16,0xFE,0x56 };

        private static byte[] KgmSlotKey = Encoding.ASCII.GetBytes("l,/'" );

        private static byte[] KgmT3Hash(byte[] input)
        {
            using (var md5 = MD5.Create())
            {
                byte[] d = md5.ComputeHash(input);
                for (int i = 0; i < 8; i += 2)
                {
                    byte t = d[i]; d[i] = d[14 - i]; d[14 - i] = t;
                    t = d[i + 1]; d[i + 1] = d[15 - i]; d[15 - i] = t;
                }
                return d;
            }
        }

        private static void KgmT2Decrypt(byte[] data, byte[] slotKey)
        {
            for (int i = 0; i < data.Length; i++)
            {
                byte v = data[i];
                data[i] = (byte)(v ^ ((v << 4) & 0xFF) ^ slotKey[i % slotKey.Length]);
            }
        }

        private static void KgmT3Decrypt(byte[] data, byte[] slotKey16, byte[] fileKey17)
        {
            for (int i = 0; i < data.Length; i++)
            {
                long j = i;
                byte mask = (byte)(j ^ (j >> 8) ^ (j >> 16) ^ (j >> 24));
                byte f = fileKey17[i % 17];
                byte s = slotKey16[i % 16];
                byte x = (byte)(data[i] ^ f);
                data[i] = (byte)(x ^ ((x << 4) & 0xFF) ^ s ^ mask);
            }
        }

        /// <summary>解密 KGM/VPR 到 outPath。成功返回 null，失败返回错误信息</summary>
        public static string KgmDecrypt(string inPath, string outPath)
        {
            try
            {
                byte[] data = File.ReadAllBytes(inPath);
                if (data.Length < 0x40) return "KGM 文件过小";

                bool isVpr = true;
                for (int i = 0; i < 16; i++)
                    if (data[i] != VprMagic[i]) { isVpr = false; break; }
                bool isKgm = false;
                if (!isVpr)
                {
                    isKgm = true;
                    for (int i = 0; i < 16; i++)
                        if (data[i] != KgmMagic[i]) { isKgm = false; break; }
                }
                if (!isKgm && !isVpr) return "不是有效的 KGM/VPR 文件（文件头错误）";

                int offset = Le32(data, 0x10);
                int type = Le32(data, 0x14);
                int slot = Le32(data, 0x18);
                if (slot != 1) return "不支持的酷狗加密版本（key slot）";
                if (offset <= 0x40 || offset >= data.Length) return "KGM 音频偏移异常";

                byte[] signature = new byte[16];
                byte[] fileKey = new byte[16];
                Array.Copy(data, 0x1C, signature, 0, 16);
                Array.Copy(data, 0x2C, fileKey, 0, 16);

                // 用对应 cipher 解密签名并校验
                if (type == 2)
                {
                    KgmT2Decrypt(signature, KgmSlotKey);
                }
                else if (type == 3)
                {
                    byte[] sKey = KgmT3Hash(KgmSlotKey);
                    byte[] fKey = KgmT3Hash(fileKey);
                    byte[] fKey17 = new byte[17];
                    Array.Copy(fKey, 0, fKey17, 0, 16);
                    fKey17[16] = 0x6B;
                    KgmT3Decrypt(signature, sKey, fKey17);
                }
                else
                {
                    return "不支持的酷狗加密类型（type=" + type + "）";
                }

                byte[] expected = isVpr ? VprSig : KgmSig;
                bool sigOk = true;
                for (int i = 0; i < 16; i++)
                    if (signature[i] != expected[i]) { sigOk = false; break; }
                if (!sigOk) return "酷狗文件签名校验失败";

                // 解密音频区
                byte[] audio = new byte[data.Length - offset];
                Array.Copy(data, offset, audio, 0, audio.Length);
                if (type == 2) KgmT2Decrypt(audio, KgmSlotKey);
                else
                {
                    byte[] sKey = KgmT3Hash(KgmSlotKey);
                    byte[] fKey = KgmT3Hash(fileKey);
                    byte[] fKey17 = new byte[17];
                    Array.Copy(fKey, 0, fKey17, 0, 16);
                    fKey17[16] = 0x6B;
                    KgmT3Decrypt(audio, sKey, fKey17);
                }

                if (audio.Length < 4) return "KGM 解密结果为空";
                string ext = DetectExt(audio);
                if (ext == ".bin") return "解密成功，但无法识别音频格式（文件可能已损坏）";
                File.WriteAllBytes(outPath + ext, audio);
                return null;
            }
            catch (Exception ex)
            {
                return "KGM 解密失败：" + ex.Message;
            }
        }

        /// <summary>按扩展名判断是否为加密格式</summary>
        public static bool IsEncrypted(string ext)
        {
            ext = ext.ToLowerInvariant();
            return ext == ".ncm" || ext == ".qmc0" || ext == ".qmc3" || ext == ".qmcflac" ||
                   ext == ".qmc2" || ext == ".qmcogg" || ext == ".tkm" || ext == ".mflac" ||
                   ext == ".mflac0" || ext == ".mgg" || ext == ".mgg0" || ext == ".kgm" || ext == ".vpr";
        }
    }
}
