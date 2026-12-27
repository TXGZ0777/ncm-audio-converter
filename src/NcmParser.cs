using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace NcmAudioConverter
{
    internal static class NcmParser
    {
        private static readonly byte[] CoreKey = Encoding.ASCII.GetBytes("hzHRAmso5kInbaxW");
        private static readonly byte[] MetaKey = Encoding.ASCII.GetBytes(@"#14ljk_!\]&0U<'(");
        private const int MaximumKeyBlob = 16 * 1024 * 1024;
        private const int MaximumMetadataBlob = 16 * 1024 * 1024;
        private const long MaximumCoverBlob = 128L * 1024L * 1024L;

        public static NcmContainer Parse(FileStream stream)
        {
            if (stream.Length < 64)
                throw new InvalidDataException("文件过小，不是完整的 NCM 音频");

            stream.Position = 0;
            byte[] magic = ReadExact(stream, 8);
            if (!AsciiEquals(magic, 0, "CTENFDAM"))
                throw new InvalidDataException("不是有效的 NCM 文件（文件头不是 CTENFDAM）");

            stream.Position = 10;
            uint keyLength = ReadUInt32(stream);
            if (keyLength == 0 || keyLength > MaximumKeyBlob)
                throw new InvalidDataException("NCM 密钥区长度异常");

            byte[] keyBlob = ReadExact(stream, (int)keyLength);
            XorInPlace(keyBlob, 0x64);

            byte[] rc4Key;
            bool usedBase64;
            if (!TryDecodeCoreKey(keyBlob, out rc4Key, out usedBase64))
                throw new InvalidDataException("无法识别该 NCM 文件的密钥格式（文件可能已损坏或采用了不受支持的加密）");

            byte[] keyBox = BuildKeyBox(rc4Key);
            long afterKey = stream.Position;
            Exception firstError = null;

            // 兼容旧版（Base64 包裹核心密钥）与新版（直接 AES 密文）NCM 布局：
            // - 旧版元数据 XOR 0x64；新版元数据 XOR 0x63
            // - 部分变体在密钥区后保存 256 字节密钥盒块
            // - 部分变体在封面后另有 4 字节间隔，新版直接紧接音频数据
            bool[] boxCandidates = usedBase64 ? new bool[] { true, false } : new bool[] { false, true };
            byte[] metadataXorCandidates = usedBase64 ? new byte[] { 0x64, 0x63 } : new byte[] { 0x63, 0x64 };
            int[] trailingGapCandidates = usedBase64 ? new int[] { 4, 0 } : new int[] { 0, 4 };

            for (int boxIndex = 0; boxIndex < boxCandidates.Length; boxIndex++)
            {
                for (int xorIndex = 0; xorIndex < metadataXorCandidates.Length; xorIndex++)
                {
                    for (int gapIndex = 0; gapIndex < trailingGapCandidates.Length; gapIndex++)
                    {
                        try
                        {
                            stream.Position = afterKey;
                            NcmContainer candidate = ParseBody(
                                stream,
                                keyBox,
                                boxCandidates[boxIndex],
                                metadataXorCandidates[xorIndex],
                                trailingGapCandidates[gapIndex]);

                            if (PreviewLooksLikeAudio(stream, candidate))
                                return candidate;
                        }
                        catch (Exception ex)
                        {
                            if (firstError == null)
                                firstError = ex;
                        }
                    }
                }
            }

            throw new InvalidDataException("NCM 结构无法解析，文件可能已损坏或采用了不受支持的新版格式", firstError);
        }

        private static bool TryDecodeCoreKey(byte[] keyBlob, out byte[] rc4Key, out bool usedBase64)
        {
            rc4Key = null;
            usedBase64 = false;

            // 旧版：XOR 后的内容是 Base64 文本，解码后再做 AES-128-ECB。
            try
            {
                byte[] encrypted = Convert.FromBase64String(Encoding.ASCII.GetString(keyBlob));
                byte[] plain = AesDecrypt(encrypted, CoreKey);
                if (ExtractRc4Key(plain, out rc4Key))
                {
                    usedBase64 = true;
                    return true;
                }
            }
            catch
            {
            }

            // 新版（NCM v2）：XOR 后的内容直接就是 AES-128-ECB 密文，没有 Base64 层。
            try
            {
                byte[] plain = AesDecrypt(keyBlob, CoreKey);
                if (ExtractRc4Key(plain, out rc4Key))
                {
                    usedBase64 = false;
                    return true;
                }
            }
            catch
            {
            }

            rc4Key = null;
            return false;
        }

        private static bool ExtractRc4Key(byte[] keyPlain, out byte[] rc4Key)
        {
            rc4Key = null;
            if (keyPlain == null || keyPlain.Length <= 17 || !AsciiEquals(keyPlain, 0, "neteasecloudmusic"))
                return false;

            byte[] data = new byte[keyPlain.Length - 17];
            Buffer.BlockCopy(keyPlain, 17, data, 0, data.Length);
            if (data.Length == 0)
                return false;

            rc4Key = data;
            return true;
        }

        private static NcmContainer ParseBody(FileStream stream, byte[] keyBox, bool hasKeyBoxBlock, byte metadataXor, int trailingGap)
        {
            if (hasKeyBoxBlock)
            {
                uint storedBoxLength = ReadUInt32(stream);
                if (storedBoxLength > MaximumKeyBlob)
                    throw new InvalidDataException("NCM 密钥盒长度异常");
                Skip(stream, storedBoxLength);
            }

            uint metadataLength = ReadUInt32(stream);
            if (metadataLength > MaximumMetadataBlob)
                throw new InvalidDataException("NCM 元数据区长度异常");
            byte[] metadataRaw = ReadExact(stream, (int)metadataLength);
            string metadata = metadataRaw.Length > 0 ? TryDecodeMetadata(metadataRaw, metadataXor) : null;

            ReadUInt32(stream); // CRC32
            Skip(stream, 5);
            uint coverLength = ReadUInt32(stream);
            if (coverLength > MaximumCoverBlob)
                throw new InvalidDataException("NCM 封面区长度异常");
            Skip(stream, coverLength);
            if (trailingGap > 0)
                Skip(stream, trailingGap);

            long offset = stream.Position;
            long audioLength = stream.Length - offset;
            if (audioLength < 256)
                throw new InvalidDataException("NCM 中没有有效的音频数据");

            NcmContainer container = new NcmContainer();
            container.AudioOffset = offset;
            container.AudioLength = audioLength;
            container.KeyBox = keyBox;
            container.MetadataJson = metadata;
            return container;
        }

        private static string TryDecodeMetadata(byte[] raw, byte xorValue)
        {
            try
            {
                byte[] decodedInput = (byte[])raw.Clone();
                XorInPlace(decodedInput, xorValue);
                int prefixLength = 0;
                if (decodedInput.Length >= 22 && AsciiEquals(decodedInput, 0, "163 key(Don't modify):"))
                    prefixLength = 22;

                string base64 = Encoding.ASCII.GetString(decodedInput, prefixLength, decodedInput.Length - prefixLength).Trim();
                if (base64.Length == 0) return null;

                byte[] encrypted = Convert.FromBase64String(base64);
                byte[] plain = AesDecrypt(encrypted, MetaKey);
                if (plain.Length > 6 && AsciiEquals(plain, 0, "music:"))
                    return Encoding.UTF8.GetString(plain, 6, plain.Length - 6).TrimEnd('\0');
                return Encoding.UTF8.GetString(plain).TrimEnd('\0');
            }
            catch { return null; }
        }

        private static bool PreviewLooksLikeAudio(FileStream stream, NcmContainer container)
        {
            if (container.AudioLength < 4) return false;
            long saved = stream.Position;
            try
            {
                stream.Position = container.AudioOffset;
                int length = (int)Math.Min(64L, container.AudioLength);
                byte[] sample = ReadExact(stream, length);
                DecryptBuffer(sample, 0, sample.Length, 0L, container.KeyBox);
                return IsKnownAudioHeader(sample);
            }
            catch { return false; }
            finally { stream.Position = saved; }
        }

        private static bool IsKnownAudioHeader(byte[] data)
        {
            if (data.Length >= 4 && data[0] == (byte)'f' && data[1] == (byte)'L' && data[2] == (byte)'a' && data[3] == (byte)'C') return true;
            if (data.Length >= 3 && data[0] == (byte)'I' && data[1] == (byte)'D' && data[2] == (byte)'3') return true;
            if (data.Length >= 4 && data[0] == (byte)'O' && data[1] == (byte)'g' && data[2] == (byte)'g' && data[3] == (byte)'S') return true;
            if (data.Length >= 4 && data[0] == (byte)'R' && data[1] == (byte)'I' && data[2] == (byte)'F' && data[3] == (byte)'F') return true;
            if (data.Length >= 2 && data[0] == 0xFF && (data[1] & 0xE0) == 0xE0) return true;
            return false;
        }

        public static AudioKind DecryptAudio(
            FileStream stream,
            NcmContainer container,
            string outputPath,
            Action<int> progress,
            Func<bool> isCancelled)
        {
            stream.Position = container.AudioOffset;
            long total = container.AudioLength;
            long processed = 0L;
            int lastPercent = -1;
            byte[] buffer = new byte[128 * 1024];
            byte[] header = new byte[16];
            int headerLength = 0;

            using (FileStream output = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None, 256 * 1024, FileOptions.SequentialScan))
            {
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (processed + read > total) read = (int)(total - processed);
                    if (read <= 0) break;

                    DecryptBuffer(buffer, 0, read, processed, container.KeyBox);
                    if (headerLength < header.Length)
                    {
                        int copy = Math.Min(header.Length - headerLength, read);
                        Buffer.BlockCopy(buffer, 0, header, headerLength, copy);
                        headerLength += copy;
                    }

                    output.Write(buffer, 0, read);
                    processed += read;

                    if (isCancelled != null && isCancelled()) throw new OperationCanceledException();
                    if (progress != null)
                    {
                        int percent = total > 0 ? (int)(processed * 100L / total) : 100;
                        if (percent != lastPercent) { lastPercent = percent; progress(percent); }
                    }
                }
                output.Flush(true);
            }

            if (processed != total) throw new InvalidDataException("NCM 音频数据长度不完整");
            return DetectAudioKind(header, headerLength);
        }

        private static AudioKind DetectAudioKind(byte[] data, int length)
        {
            if (length >= 4 && data[0] == (byte)'f' && data[1] == (byte)'L' && data[2] == (byte)'a' && data[3] == (byte)'C') return AudioKind.Flac;
            if (length >= 3 && data[0] == (byte)'I' && data[1] == (byte)'D' && data[2] == (byte)'3') return AudioKind.Mp3;
            if (length >= 4 && data[0] == (byte)'O' && data[1] == (byte)'g' && data[2] == (byte)'g' && data[3] == (byte)'S') return AudioKind.Ogg;
            if (length >= 4 && data[0] == (byte)'R' && data[1] == (byte)'I' && data[2] == (byte)'F' && data[3] == (byte)'F') return AudioKind.Wav;
            if (length >= 2 && data[0] == 0xFF && (data[1] & 0xF6) == 0xF0) return AudioKind.Aac;
            if (length >= 2 && data[0] == 0xFF && (data[1] & 0xE0) == 0xE0 && (data[1] & 0x06) != 0) return AudioKind.Mp3;
            return AudioKind.Unknown;
        }

        private static void DecryptBuffer(byte[] buffer, int offset, int count, long audioIndex, byte[] keyBox)
        {
            for (int i = 0; i < count; i++)
            {
                long position = audioIndex + i;
                int j = (int)((position + 1L) & 0xFFL);
                int index = (keyBox[j] + keyBox[(keyBox[j] + j) & 0xFF]) & 0xFF;
                buffer[offset + i] = (byte)(buffer[offset + i] ^ keyBox[index]);
            }
        }

        private static byte[] BuildKeyBox(byte[] key)
        {
            byte[] box = new byte[256];
            for (int i = 0; i < box.Length; i++) box[i] = (byte)i;
            int lastByte = 0;
            int keyOffset = 0;
            for (int i = 0; i < 256; i++)
            {
                int swap = box[i];
                int c = (swap + lastByte + key[keyOffset]) & 0xFF;
                keyOffset++;
                if (keyOffset >= key.Length) keyOffset = 0;
                box[i] = box[c];
                box[c] = (byte)swap;
                lastByte = c;
            }
            return box;
        }

        private static byte[] AesDecrypt(byte[] cipher, byte[] key)
        {
            if (cipher.Length == 0 || (cipher.Length % 16) != 0)
                throw new InvalidDataException("加密数据长度无效");
            using (Aes aes = Aes.Create())
            {
                aes.KeySize = 128;
                aes.BlockSize = 128;
                aes.Mode = CipherMode.ECB;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = key;
                using (ICryptoTransform transform = aes.CreateDecryptor())
                    return transform.TransformFinalBlock(cipher, 0, cipher.Length);
            }
        }

        private static byte[] ReadExact(Stream stream, int count)
        {
            byte[] data = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(data, offset, count - offset);
                if (read <= 0) throw new EndOfStreamException("NCM 文件提前结束");
                offset += read;
            }
            return data;
        }

        private static uint ReadUInt32(Stream stream)
        {
            byte[] b = ReadExact(stream, 4);
            return (uint)(b[0] | (b[1] << 8) | (b[2] << 16) | (b[3] << 24));
        }

        private static void Skip(Stream stream, long count)
        {
            if (count < 0 || stream.Position + count > stream.Length)
                throw new EndOfStreamException("NCM 文件提前结束");
            stream.Position += count;
        }

        private static void XorInPlace(byte[] data, byte value)
        {
            for (int i = 0; i < data.Length; i++) data[i] = (byte)(data[i] ^ value);
        }

        private static byte[] Slice(byte[] source, int start, int length)
        {
            byte[] result = new byte[length];
            Buffer.BlockCopy(source, start, result, 0, length);
            return result;
        }

        private static bool AsciiEquals(byte[] data, int offset, string text)
        {
            if (data == null || offset < 0 || offset + text.Length > data.Length) return false;
            for (int i = 0; i < text.Length; i++)
                if (data[offset + i] != (byte)text[i]) return false;
            return true;
        }
    }
}
