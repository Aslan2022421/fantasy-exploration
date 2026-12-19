"""把專案裡的字型轉成 SadConsole 用的字型圖（.png）與設定檔（.font）。

輸出到 assets/fonts/sadconsole/：
- cp437_8x8：地圖用。照 assets/glyphs/cp437/cp437.txt 的 8×8 點陣，16×16 格，字碼就是 CP437 字碼。
- cp437_20x30：同一套點陣放大成 20×30，邊緣補半透明，筆畫粗細才一致；主地圖用這個大小畫時不會歪。
- ui_zh_6x12：介面文字用。從 Fusion Pixel 12px 轉出，一格 6×12（半形寬）。
  字碼 0 空白、1 實心、2 淡網點（長條用）、3～8 框線 ─│┌┐└┘，32～126 是英數（一格），
  全形字（中文、全形標點）與比半格寬的英數從 256 起每字佔兩格（左半、右半），
  順序照 ui_zh_wide.txt 裡的字，第 i 個字的左半在 256 + 2i。

執行：python -I tools/fonts/make_fonts.py <專案根目錄>
"""
import json
import os
import sys

from fontTools.ttLib import TTFont
from PIL import Image, ImageDraw, ImageFont

root = sys.argv[1]
out_dir = os.path.join(root, 'assets', 'fonts', 'sadconsole')
os.makedirs(out_dir, exist_ok=True)


def write_font(name, png, gw, gh, cols, solid):
    with open(os.path.join(out_dir, name + '.font'), 'w', encoding='utf-8') as f:
        json.dump({'$type': 'SadConsole.SadFont, SadConsole', 'Name': name, 'FilePath': png, 'GlyphHeight': gh, 'GlyphWidth': gw,
                   'GlyphPadding': 0, 'SolidGlyphIndex': solid, 'Columns': cols}, f, indent=2)


# ---- CP437 8×8 ----
glyphs = {}
cur = None
rows = []
with open(os.path.join(root, 'assets', 'glyphs', 'cp437', 'cp437.txt'), encoding='utf-8') as f:
    for line in f:
        line = line.rstrip('\n')
        if ' CP437 ' in line and not line.startswith('//'):
            cur = int(line.split(' CP437 ')[1], 16)
            rows = []
        elif cur is not None and len(line) == 8 and set(line) <= {'.', '#'}:
            rows.append(line)
            if len(rows) == 8:
                glyphs[cur] = rows
                cur = None
img = Image.new('RGBA', (16 * 8, 16 * 8), (0, 0, 0, 0))
px = img.load()
for code, g in glyphs.items():
    ox, oy = (code % 16) * 8, (code // 16) * 8
    for y, r in enumerate(g):
        for x, c in enumerate(r):
            if c == '#':
                px[ox + x, oy + y] = (255, 255, 255, 255)
img.save(os.path.join(out_dir, 'cp437_8x8.png'))
write_font('cp437_8x8', 'cp437_8x8.png', 8, 8, 16, 219)
print('cp437 glyphs', len(glyphs))

# ---- CP437 20×30：先整數放大再平均縮小，一格一格做，字才不會滲到隔壁格 ----
big = Image.new('RGBA', (16 * 20, 16 * 30), (0, 0, 0, 0))
for code in range(256):
    ox, oy = (code % 16) * 8, (code // 16) * 8
    alpha = img.crop((ox, oy, ox + 8, oy + 8)).getchannel('A').resize((160, 240), Image.NEAREST).resize((20, 30), Image.BOX)
    big.paste(Image.merge('RGBA', (alpha,) * 4), ((code % 16) * 20, (code // 16) * 30))
big.save(os.path.join(out_dir, 'cp437_20x30.png'))
write_font('cp437_20x30', 'cp437_20x30.png', 20, 30, 16, 219)

# ---- 介面中文 6×12 ----
ttf = os.path.join(root, 'assets', 'fonts', 'fusion-pixel-12px-proportional-zh_tw.ttf')
tt = TTFont(ttf)
cmap = tt.getBestCmap()
hmtx = tt['hmtx']
upm = tt['head'].unitsPerEm
def advance(cp):
    return hmtx[cmap[cp]][0] * 12 // upm


# 比半格（6 像素）寬的英數字（W、M、大寫字母等）也佔兩格，置中畫，才不會被裁掉
ascii_wide = [cp for cp in range(33, 127) if cp in cmap and advance(cp) > 6]
wide = ascii_wide + [cp for cp in sorted(cmap) if cp > 126 and advance(cp) == 12]
font = ImageFont.truetype(ttf, 12)
TOP = 2  # 字型的字身從 y=3 到 13，往上移 2 讓它落在 12 高的格子裡（第 1～11 列）

COLS = 256
total = 256 + 2 * len(wide)
nrows = (total + COLS - 1) // COLS
ui = Image.new('L', (COLS * 6, nrows * 12), 0)


def cell_origin(index):
    return (index % COLS) * 6, (index // COLS) * 12


def draw_char(ch, x, y):
    # 用點陣字身畫，不要反鋸齒
    mask = font.getmask(ch, mode='1')
    bx0, by0, _, _ = font.getbbox(ch)
    w, h = mask.size
    for yy in range(h):
        for xx in range(w):
            if mask.getpixel((xx, yy)):
                tx, ty = x + bx0 + xx, y + by0 + yy - TOP
                if 0 <= ty - y < 12:
                    yield tx, ty


uipx = ui.load()
# 1 實心、2 淡網點
for idx, pattern in ((1, lambda xx, yy: True), (2, lambda xx, yy: (xx + yy) % 2 == 0)):
    ox, oy = cell_origin(idx)
    for yy in range(12):
        for xx in range(6):
            if pattern(xx, yy):
                uipx[ox + xx, oy + yy] = 255

# 3～8 框線：─ │ ┌ ┐ └ ┘（線在格子正中，視窗的邊框用）
MX, MY = 3, 6
for idx, (h0, h1, v0, v1) in {3: (0, 6, None, None), 4: (None, None, 0, 12), 5: (MX, 6, MY, 12),
                              6: (0, MX + 1, MY, 12), 7: (MX, 6, 0, MY + 1), 8: (0, MX + 1, 0, MY + 1)}.items():
    ox, oy = cell_origin(idx)
    if h0 is not None:
        for xx in range(h0, h1):
            uipx[ox + xx, oy + MY] = 255
    if v0 is not None:
        for yy in range(v0, v1):
            uipx[ox + MX, oy + yy] = 255

for cp in range(32, 127):
    if cp not in cmap:
        continue
    ch = chr(cp)
    ox, oy = cell_origin(cp)
    bx0, _, bx1, _ = font.getbbox(ch)
    shift = (6 - (bx1 - bx0)) // 2 - bx0  # 字身置中，太寬的左右各裁一點
    for tx, ty in draw_char(ch, ox + shift, oy):
        if ox <= tx < ox + 6:
            uipx[tx, ty] = 255

for i, cp in enumerate(wide):
    lx, ly = cell_origin(256 + 2 * i)
    rx, ry = cell_origin(256 + 2 * i + 1)
    offset = 0
    if cp < 127:
        bx0, _, bx1, _ = font.getbbox(chr(cp))
        offset = (12 - (bx1 - bx0)) // 2 - bx0
    for tx, ty in draw_char(chr(cp), offset, 0):
        if 0 <= tx < 6:
            uipx[lx + tx, ly + ty] = 255
        elif 6 <= tx < 12:
            uipx[rx + tx - 6, ry + ty] = 255

rgba = Image.merge('RGBA', (ui, ui, ui, ui))
rgba.save(os.path.join(out_dir, 'ui_zh_6x12.png'), optimize=True)
write_font('ui_zh_6x12', 'ui_zh_6x12.png', 6, 12, COLS, 1)
with open(os.path.join(out_dir, 'ui_zh_wide.txt'), 'w', encoding='utf-8') as f:
    f.write(''.join(chr(c) for c in wide))
print('wide chars', len(wide), 'image', ui.size)
