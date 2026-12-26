using System.IO;
using System.Text;

namespace MoeMediaPlayer;

/// <summary>音频标签内嵌封面解析：ID3v2 APIC / PIC、FLAC PICTURE、MP4 covr、OGG METADATA_BLOCK_PICTURE。</summary>
internal static class CoverArtTags
{
    private const int MaxTagBytes = 32 * 1024 * 1024;

    private static byte[] ReadExact(Stream s, int len)
    {
        if (len <= 0 || len > MaxTagBytes) return null;
        var buf = new byte[len];
        int read = 0;
        while (read < len)
        {
            int n = s.Read(buf, read, len - read);
            if (n <= 0) return null;
            read += n;
        }
        return buf;
    }

    private static int Be32(byte[] b, int o) => (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];
    private static int Le32(byte[] b, int o) => b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24);
    private static int SyncSafe(byte[] b, int o) => ((b[o] & 0x7F) << 21) | ((b[o + 1] & 0x7F) << 14) | ((b[o + 2] & 0x7F) << 7) | (b[o + 3] & 0x7F);

    private static bool LooksLikeImage(byte[] b, int o, int len)
    {
        if (b == null || len < 8 || o < 0 || o + len > b.Length) return false;
        if (b[o] == 0xFF && b[o + 1] == 0xD8 && b[o + 2] == 0xFF) return true; // JPEG
        if (b[o] == 0x89 && b[o + 1] == 'P' && b[o + 2] == 'N' && b[o + 3] == 'G') return true; // PNG
        if (b[o] == 'G' && b[o + 1] == 'I' && b[o + 2] == 'F') return true; // GIF
        if (b[o] == 'B' && b[o + 1] == 'M') return true; // BMP
        if (b[o] == 'R' && b[o + 1] == 'I' && b[o + 2] == 'F' && b[o + 3] == 'F') return true; // WEBP
        return false;
    }

    private static byte[] SliceImage(byte[] data, int offset, int length)
    {
        if (data == null || offset < 0 || length <= 8 || offset + length > data.Length) return null;
        if (!LooksLikeImage(data, offset, length)) return null;
        var result = new byte[length];
        Buffer.BlockCopy(data, offset, result, 0, length);
        return result;
    }

    // ---------------- ID3v2 (MP3 / WAV / AIFF) ----------------

    public static byte[] ReadId3(Stream fs)
    {
        fs.Position = 0;
        var head = ReadExact(fs, 10);
        if (head == null || head[0] != 'I' || head[1] != 'D' || head[2] != '3') return null;
        int ver = head[3];
        int flags = head[5];
        int size = ((head[6] & 0x7F) << 21) | ((head[7] & 0x7F) << 14) | ((head[8] & 0x7F) << 7) | (head[9] & 0x7F);
        if (size <= 0 || size > MaxTagBytes) return null;
        var buf = ReadExact(fs, size);
        if (buf == null) return null;

        int pos = 0;
        if ((flags & 0x40) != 0) // extended header
        {
            if (buf.Length < 6) return null;
            int ext = ver >= 4 ? SyncSafe(buf, 0) : Be32(buf, 0) + 4;
            if (ext > 0 && ext < buf.Length) pos = ext;
        }

        var result = ver == 2 ? ParseId3v22(buf, pos) : ParseId3v23(buf, pos, ver >= 4);
        fs.Position = 0;
        return result;
    }

    private static byte[] ParseId3v22(byte[] buf, int pos)
    {
        while (pos + 6 <= buf.Length)
        {
            if (buf[pos] == 0) break;
            string id = Encoding.ASCII.GetString(buf, pos, 3);
            int sz = (buf[pos + 3] << 16) | (buf[pos + 4] << 8) | buf[pos + 5];
            pos += 6;
            if (sz <= 0 || pos + sz > buf.Length) break;
            if (id == "PIC")
            {
                int p = pos + 1 + 3 + 1; // encoding + 3-char format + picture type
                if (p < pos + sz)
                {
                    int start = SkipDescription(buf, p, pos + sz, buf[pos]);
                    var img = SliceImage(buf, start, pos + sz - start);
                    if (img != null) return img;
                }
            }
            pos += sz;
        }
        return null;
    }

    private static byte[] ParseId3v23(byte[] buf, int pos, bool syncSafeSizes)
    {
        while (pos + 10 <= buf.Length)
        {
            if (buf[pos] == 0) break;
            string id = Encoding.ASCII.GetString(buf, pos, 4);
            int sz = syncSafeSizes ? SyncSafe(buf, pos + 4) : Be32(buf, pos + 4);
            pos += 10;
            if (sz <= 0 || pos + sz > buf.Length) break;
            if (id == "APIC")
            {
                int end = pos + sz;
                int enc = buf[pos];
                int p = pos + 1;
                // MIME 以 0 结尾（ISO-8859-1）
                while (p < end && buf[p] != 0) p++;
                p++; // picture type
                p++;
                if (p < end)
                {
                    int start = SkipDescription(buf, p, end, enc);
                    var img = SliceImage(buf, start, end - start);
                    if (img != null) return img;
                }
            }
            pos += sz;
        }
        return null;
    }

    private static int SkipDescription(byte[] buf, int p, int end, int encoding)
    {
        if (encoding is 1 or 2)
        {
            while (p + 1 < end)
            {
                if (buf[p] == 0 && buf[p + 1] == 0) return p + 2;
                p += 2;
            }
            return end;
        }
        while (p < end && buf[p] != 0) p++;
        return Math.Min(end, p + 1);
    }

    // ---------------- FLAC ----------------

    public static byte[] ReadFlac(Stream fs)
    {
        fs.Position = 0;
        var magic = ReadExact(fs, 4);
        if (magic == null || magic[0] != 'f' || magic[1] != 'L' || magic[2] != 'a' || magic[3] != 'C') return null;
        while (true)
        {
            var h = ReadExact(fs, 4);
            if (h == null) return null;
            bool last = (h[0] & 0x80) != 0;
            int type = h[0] & 0x7F;
            int len = (h[1] << 16) | (h[2] << 8) | h[3];
            if (len < 0 || len > MaxTagBytes) return null;
            if (type == 6)
            {
                var data = ReadExact(fs, len);
                return data == null ? null : ParseFlacPicture(data);
            }
            if (type == 4)
            {
                var data = ReadExact(fs, len);
                if (data != null)
                {
                    var fromComment = ParseVorbisComment(data, 0);
                    if (fromComment != null) return fromComment;
                }
            }
            else
            {
                fs.Position += len;
            }
            if (last) break;
        }
        return null;
    }

    private static byte[] ParseFlacPicture(byte[] b)
    {
        if (b == null || b.Length < 32) return null;
        int p = 4; // picture type
        int mimeLen = Be32(b, p); p += 4;
        if (mimeLen < 0 || p + mimeLen + 4 > b.Length) return null;
        p += mimeLen;
        int descLen = Be32(b, p); p += 4;
        if (descLen < 0 || p + descLen + 20 > b.Length) return null;
        p += descLen + 16; // width/height/depth/colors
        int dataLen = Be32(b, p); p += 4;
        return SliceImage(b, p, dataLen);
    }

    private static byte[] ParseVorbisComment(byte[] data, int p)
    {
        if (p + 4 > data.Length) return null;
        int vendorLen = Le32(data, p); p += 4;
        if (vendorLen < 0 || p + vendorLen + 4 > data.Length) return null;
        p += vendorLen;
        int count = Le32(data, p); p += 4;
        if (count < 0 || count > 2048) return null;
        for (int i = 0; i < count; i++)
        {
            if (p + 4 > data.Length) return null;
            int len = Le32(data, p); p += 4;
            if (len < 0 || p + len > data.Length) return null;
            var s = Encoding.UTF8.GetString(data, p, len);
            p += len;
            if (s.StartsWith("METADATA_BLOCK_PICTURE=", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var img = ParseFlacPicture(Convert.FromBase64String(s.Substring(23)));
                    if (img != null) return img;
                }
                catch { }
            }
            else if (s.StartsWith("COVERART=", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var bytes = Convert.FromBase64String(s.Substring(9));
                    if (LooksLikeImage(bytes, 0, bytes.Length)) return bytes;
                }
                catch { }
            }
        }
        return null;
    }

    // ---------------- OGG / OPUS ----------------

    public static byte[] ReadOggPicture(Stream fs)
    {
        fs.Position = 0;
        long limit = Math.Min(fs.Length, 8L * 1024 * 1024);
        using var packet = new MemoryStream();
        int packetsSeen = 0;
        while (fs.Position + 27 <= limit)
        {
            var page = ReadExact(fs, 27);
            if (page == null || page[0] != 'O' || page[1] != 'g' || page[2] != 'g' || page[3] != 'S') break;
            int segs = page[26];
            var table = ReadExact(fs, segs);
            if (table == null) break;
            for (int i = 0; i < segs; i++)
            {
                int len = table[i];
                if (len > 0)
                {
                    var chunk = ReadExact(fs, len);
                    if (chunk == null) return null;
                    if (packet.Length + len > 4 * 1024 * 1024) return null;
                    packet.Write(chunk, 0, len);
                }
                if (len < 255)
                {
                    var data = packet.ToArray();
                    packet.SetLength(0);
                    if (data.Length > 16)
                    {
                        bool vorbis = data[0] == 3 && StartsWith(data, 1, "vorbis");
                        bool opus = StartsWith(data, 0, "OpusTags");
                        if (vorbis || opus)
                        {
                            var img = ParseVorbisComment(data, vorbis ? 7 : 8);
                            if (img != null) return img;
                        }
                    }
                    packetsSeen++;
                    if (packetsSeen >= 2) return null;
                }
            }
        }
        return null;
    }

    private static bool StartsWith(byte[] data, int offset, string ascii)
    {
        if (offset < 0 || offset + ascii.Length > data.Length) return false;
        for (int i = 0; i < ascii.Length; i++)
            if (data[offset + i] != (byte)ascii[i]) return false;
        return true;
    }

    // ---------------- MP4 / M4A ----------------

    public static byte[] ReadMp4(Stream fs)
    {
        long len = fs.Length;
        long pos = 0;
        while (pos + 8 <= len)
        {
            fs.Position = pos;
            var h = ReadExact(fs, 8);
            if (h == null) return null;
            long size = ((long)h[0] << 24) | ((long)h[1] << 16) | ((long)h[2] << 8) | h[3];
            string type = Encoding.ASCII.GetString(h, 4, 4);
            int header = 8;
            if (size == 1)
            {
                var ext = ReadExact(fs, 8);
                if (ext == null) return null;
                size = 0;
                for (int i = 0; i < 8; i++) size = (size << 8) | ext[i];
                header = 16;
            }
            else if (size == 0)
            {
                size = len - pos;
            }
            if (size < header || pos + size > len) break;
            if (type == "moov")
            {
                long bodyLen = size - header;
                if (bodyLen > MaxTagBytes) return null;
                var moov = ReadExact(fs, (int)bodyLen);
                if (moov == null) return null;
                var img = FindBox(moov, 0, moov.Length, 0);
                if (img != null) return img;
            }
            pos += size;
        }
        return null;
    }

    private static byte[] FindBox(byte[] buf, int start, int end, int depth)
    {
        if (depth > 6) return null;
        int p = start;
        while (p + 8 <= end)
        {
            long size = ((long)buf[p] << 24) | ((long)buf[p + 1] << 16) | ((long)buf[p + 2] << 8) | buf[p + 3];
            string type = Encoding.ASCII.GetString(buf, p + 4, 4);
            int hdr = 8;
            if (size == 1)
            {
                if (p + 16 > end) return null;
                size = 0;
                for (int i = 0; i < 8; i++) size = (size << 8) | buf[p + 8 + i];
                hdr = 16;
            }
            else if (size == 0)
            {
                size = end - p;
            }
            if (size < hdr || p + size > end) return null;
            int body = p + hdr;
            int bodyEnd = (int)(p + size);
            if (type == "covr")
            {
                var img = ReadCovr(buf, body, bodyEnd);
                if (img != null) return img;
            }
            else if (type is "udta" or "meta" or "ilst" or "moov" or "trak" or "mdia")
            {
                int childStart = type == "meta" ? body + 4 : body;
                if (childStart < bodyEnd)
                {
                    var img = FindBox(buf, childStart, bodyEnd, depth + 1);
                    if (img != null) return img;
                }
            }
            p = bodyEnd;
        }
        return null;
    }

    private static byte[] ReadCovr(byte[] buf, int start, int end)
    {
        int p = start;
        while (p + 16 <= end)
        {
            long size = ((long)buf[p] << 24) | ((long)buf[p + 1] << 16) | ((long)buf[p + 2] << 8) | buf[p + 3];
            int hdr = 8;
            if (size == 1)
            {
                if (p + 16 > end) break;
                size = 0;
                for (int i = 0; i < 8; i++) size = (size << 8) | buf[p + 8 + i];
                hdr = 16;
            }
            else if (size == 0)
            {
                size = end - p;
            }
            if (size < hdr || p + size > end) break;
            string type = Encoding.ASCII.GetString(buf, p + 4, 4);
            if (type == "data")
            {
                int dataStart = p + hdr + 8; // 4 字节类型 + 4 字节 locale
                int dataLen = (int)(p + size - dataStart);
                var img = SliceImage(buf, dataStart, dataLen);
                if (img != null) return img;
            }
            p += (int)size;
        }
        return null;
    }
}
