using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace FantasyExploration.Tools;

// 把一張格子圖存成 PNG：一格是 8×12 像素的色塊，跟遊戲裡世界地圖一格的比例一樣
internal static class MapImage
{
    private const int CellWidth = 8, CellHeight = 12;

    // edge 問兩格（後一格在右邊或下面）中間要不要畫黑線
    public static void Save(string path, int width, int height, Func<int, int, (byte R, byte G, byte B)> color, Func<int, int, int, int, bool>? edge = null)
    {
        int w = width * CellWidth, h = height * CellHeight, line = w * 3 + 1;
        var rows = new byte[line * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                (rows[y * line + 1 + x * 3], rows[y * line + 2 + x * 3], rows[y * line + 3 + x * 3]) = Edge(x, y) ? default : color(x / CellWidth, y / CellHeight);
        bool Edge(int x, int y)
        {
            if (edge == null) return false;
            var (cx, cy) = (x / CellWidth, y / CellHeight);
            return x % CellWidth == CellWidth - 1 && edge(cx, cy, cx + 1, cy) || y % CellHeight == CellHeight - 1 && edge(cx, cy, cx, cy + 1);
        }

        using var packed = new MemoryStream();
        using (var zip = new ZLibStream(packed, CompressionLevel.Optimal, true)) zip.Write(rows);
        var head = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(head, w);
        BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4), h);
        (head[8], head[9]) = (8, 2); // 8 位元 RGB
        using var file = File.Create(path);
        file.Write(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a });
        Chunk(file, "IHDR", head);
        Chunk(file, "IDAT", packed.ToArray());
        Chunk(file, "IEND", Array.Empty<byte>());
    }

    private static void Chunk(Stream file, string type, byte[] body)
    {
        var data = Encoding.ASCII.GetBytes(type).Concat(body).ToArray();
        var number = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, body.Length);
        file.Write(number);
        file.Write(data);
        var crc = uint.MaxValue;
        foreach (var b in data)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? 0xedb88320 ^ (crc >> 1) : crc >> 1;
        }
        BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
        file.Write(number);
    }
}
