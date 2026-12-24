"""把專案裡的字型轉成 SadConsole 用的字型圖（.png）與設定檔（.font）。

輸出到 assets/fonts/sadconsole/：
- cp437_8x8：地圖用。照 assets/glyphs/cp437/cp437.txt 的 8×8 點陣，16×16 格，字碼就是 CP437 字碼。
- cp437_20x30：同一套點陣放大成 20×30，邊緣補半透明，筆畫粗細才一致；主地圖用這個大小畫時不會歪。
- cp437_18x22：同一套點陣放大兩倍，放在 18×22 的正中間（219 實心填滿）；介面裡的小圖示用，跟介面字一格兩個半形同寬。
- ui_zh_9x22：介面文字用。從 Noto Sans TC 轉出（有反鋸齒），一格 9×22（半形寬）。
  字碼 0 空白、1 實心、2 淡網點（長條用）、3～8 框線 ─│┌┐└┘，32～126 是英數（一格，太寬的字橫向縮窄），
  全形字（中文、全形標點）從 256 起每字佔兩格（左半、右半），順序照 ui_zh_wide.txt 裡的字，第 i 個字的左半在 256 + 2i。
  收 Big5（cp950）的字，加上 src、data 裡用到的字。
- buttons_36x44：右上那排按鈕的圖示，順序見 TopBar.cs 的 ButtonIcon。

執行：python -I -X utf8 tools/fonts/make_fonts.py <專案根目錄> [Noto Sans TC 可變字型，預設 C:/Windows/Fonts/NotoSansTC-VF.ttf]
"""
import json
import os
import sys

from fontTools.ttLib import TTFont
from PIL import Image, ImageDraw, ImageFont

root = sys.argv[1]
out_dir = os.path.join(root, 'assets', 'fonts', 'sadconsole')
os.makedirs(out_dir, exist_ok=True)


# 白字，深淺只放在透明度；顏色也跟著變暗的話，畫的時候會再乘一次，邊緣就虛掉
def white(alpha):
    im = Image.new('RGBA', alpha.size, (255, 255, 255, 0))
    im.putalpha(alpha)
    return im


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
    big.paste(white(alpha), ((code % 16) * 20, (code // 16) * 30))
big.save(os.path.join(out_dir, 'cp437_20x30.png'))
write_font('cp437_20x30', 'cp437_20x30.png', 20, 30, 16, 219)

# ---- 圖示用的 CP437 18×22 ----
icon = Image.new('RGBA', (16 * 18, 16 * 22), (0, 0, 0, 0))
for code in range(256):
    ox, oy = (code % 16) * 8, (code // 16) * 8
    g = img.crop((ox, oy, ox + 8, oy + 8)).resize((16, 16), Image.NEAREST)
    icon.paste(g, ((code % 16) * 18 + 1, (code // 16) * 22 + 3))
icon.paste((255, 255, 255, 255), ((219 % 16) * 18, (219 // 16) * 22, (219 % 16) * 18 + 18, (219 // 16) * 22 + 22))
icon.save(os.path.join(out_dir, 'cp437_18x22.png'))
write_font('cp437_18x22', 'cp437_18x22.png', 18, 22, 16, 219)

# ---- 介面中文 9×22 ----
CW, CH, BASE = 9, 22, 17
ttf = sys.argv[2] if len(sys.argv) > 2 else 'C:/Windows/Fonts/NotoSansTC-VF.ttf'
cmap = TTFont(ttf).getBestCmap()


def in_big5(cp):
    try:
        chr(cp).encode('cp950')
        return True
    except UnicodeEncodeError:
        return False


used = set()
for folder, exts in (('src', ('.cs',)), ('data', ('.xml',))):
    for d, dirs, files in os.walk(os.path.join(root, folder)):
        dirs[:] = [x for x in dirs if x not in ('bin', 'obj')]
        for name in files:
            if name.endswith(exts):
                with open(os.path.join(d, name), encoding='utf-8-sig') as f:
                    used |= {ord(c) for c in f.read() if ord(c) > 126 and c.isprintable()}
wide = sorted(cp for cp in cmap if 0xA0 < cp <= 0xFFFF and (in_big5(cp) or cp in used))
print('used but missing', ''.join(chr(c) for c in sorted(used - set(wide))))


def load(size, weight):
    f = ImageFont.truetype(ttf, size)
    f.set_variation_by_axes([weight])
    return f


zh = load(18, 420)
SCALE = 4
latin = load(16 * SCALE, 480)
COLS = 256
total = 256 + 2 * len(wide)
nrows = (total + COLS - 1) // COLS
ui = Image.new('L', (COLS * CW, nrows * CH), 0)


def cell_origin(index):
    return (index % COLS) * CW, (index // COLS) * CH


uipx = ui.load()
# 1 實心、2 淡網點
for idx, pattern in ((1, lambda xx, yy: True), (2, lambda xx, yy: (xx + yy) % 2 == 0)):
    ox, oy = cell_origin(idx)
    for yy in range(CH):
        for xx in range(CW):
            if pattern(xx, yy):
                uipx[ox + xx, oy + yy] = 255

# 3～8 框線：─ │ ┌ ┐ └ ┘（線在格子正中，視窗的邊框用）
MX, MY = CW // 2, CH // 2
for idx, (h0, h1, v0, v1) in {3: (0, CW, None, None), 4: (None, None, 0, CH), 5: (MX, CW, MY, CH),
                              6: (0, MX + 1, MY, CH), 7: (MX, CW, 0, MY + 1), 8: (0, MX + 1, 0, MY + 1)}.items():
    ox, oy = cell_origin(idx)
    if h0 is not None:
        for xx in range(h0, h1):
            uipx[ox + xx, oy + MY] = 255
    if v0 is not None:
        for yy in range(v0, v1):
            uipx[ox + MX, oy + yy] = 255

# 英數：放大畫好再縮，墨水置中；比一格寬的（W、M、@）橫向縮到剛好放得下
for cp in range(33, 127):
    if cp not in cmap:
        continue
    x0, _, x1, _ = latin.getbbox(chr(cp), anchor='ls')
    w = max(1, x1 - x0)
    big = Image.new('L', (w, CH * SCALE), 0)
    ImageDraw.Draw(big).text((-x0, BASE * SCALE), chr(cp), font=latin, fill=255, anchor='ls')
    room = CW * SCALE - 2
    if w > room:
        big = big.resize((room, CH * SCALE), Image.LANCZOS)
        w = room
    cell = Image.new('L', (CW * SCALE, CH * SCALE), 0)
    cell.paste(big, ((CW * SCALE - w) // 2, 0))
    ui.paste(cell.resize((CW, CH), Image.BOX), cell_origin(cp))

for i, cp in enumerate(wide):
    ch = chr(cp)
    cell = Image.new('L', (2 * CW, CH), 0)
    adv = zh.getlength(ch)
    ImageDraw.Draw(cell).text(((2 * CW - adv) / 2, BASE), ch, font=zh, fill=255, anchor='ls')
    ui.paste(cell.crop((0, 0, CW, CH)), cell_origin(256 + 2 * i))
    ui.paste(cell.crop((CW, 0, 2 * CW, CH)), cell_origin(257 + 2 * i))

rgba = white(ui)
rgba.save(os.path.join(out_dir, 'ui_zh_9x22.png'), optimize=True)
write_font('ui_zh_9x22', 'ui_zh_9x22.png', CW, CH, COLS, 1)
with open(os.path.join(out_dir, 'ui_zh_wide.txt'), 'w', encoding='utf-8') as f:
    f.write(''.join(chr(c) for c in wide))
print('wide chars', len(wide), 'image', ui.size)

# ---- 按鈕圖示 36×44：圖畫在正中間 24×24，畫四倍大再縮小 ----
S = 4
def blank():
    im = Image.new('L', (24 * S, 24 * S), 0)
    return im, ImageDraw.Draw(im)


def pts(*p):
    return [(x * S, y * S) for x, y in p]


def menu(d):
    for y in (6, 12, 18):
        d.line(pts((4, y), (20, y)), 255, 2 * S)


def minimap(d):
    d.rectangle(pts((2, 4), (22, 20)), outline=255, width=int(1.7 * S))
    d.rectangle(pts((6, 8), (11, 12)), fill=255)
    d.rectangle(pts((14, 12), (18, 16)), fill=255)


def nearby(d):
    d.polygon(pts((12, 2), (21, 7), (12, 12), (3, 7)), fill=255)
    d.polygon(pts((3, 9), (11, 13.5), (11, 22), (3, 17.5)), fill=255)
    d.polygon(pts((21, 9), (13, 13.5), (13, 22), (21, 17.5)), fill=170)


def look(d):
    d.ellipse(pts((8, 2), (21, 15)), outline=255, width=2 * S)
    d.line(pts((10, 13), (3, 21)), 255, 3 * S)


def rest(d):
    d.line(pts((5, 3), (19, 3)), 255, 2 * S)
    d.line(pts((5, 21), (19, 21)), 255, 2 * S)
    d.line(pts((7, 4), (7, 7), (11, 12), (7, 17), (7, 20)), 255, int(1.5 * S))
    d.line(pts((17, 4), (17, 7), (13, 12), (17, 17), (17, 20)), 255, int(1.5 * S))
    d.polygon(pts((8.5, 20), (15.5, 20), (12, 15)), fill=255)


def character(d):
    d.rectangle(pts((2, 4), (22, 20)), outline=255, width=int(1.7 * S))
    d.ellipse(pts((6, 7), (10.5, 11.5)), fill=255)
    d.pieslice(pts((4.5, 12), (12, 21)), 180, 360, fill=255)
    for y in (9, 12, 15):
        d.line(pts((14, y), (19, y)), 255, int(1.3 * S))


def places(d):
    from math import cos, pi, sin
    d.polygon([((12 + (10 if i % 2 == 0 else 4.2) * sin(i * pi / 5)) * S, (12.8 - (10 if i % 2 == 0 else 4.2) * cos(i * pi / 5)) * S) for i in range(10)], fill=255)


def world(d):
    d.ellipse(pts((2, 2), (22, 22)), outline=255, width=int(1.7 * S))
    d.ellipse(pts((8, 2), (16, 22)), outline=255, width=int(1.3 * S))
    d.line(pts((3, 12), (21, 12)), 255, int(1.3 * S))
    d.line(pts((5, 7), (19, 7)), 255, int(1.1 * S))
    d.line(pts((5, 17), (19, 17)), 255, int(1.1 * S))


def explore(d):
    d.ellipse(pts((2, 2), (22, 22)), outline=255, width=int(1.7 * S))
    d.polygon(pts((17, 7), (13.6, 13.6), (10.4, 10.4)), fill=255)
    d.polygon(pts((7, 17), (13.6, 13.6), (10.4, 10.4)), fill=140)


def stairs(d, up):
    d.line(pts((2, 7), (7, 7), (7, 11.5), (12, 11.5), (12, 16), (17, 16), (17, 20.5), (22, 20.5)), 255, 2 * S)
    a, b = pts((12, 4), (20, 12))
    d.line([a, b], 255, int(1.6 * S))
    d.polygon(pts((11, 3), (16.5, 3.6), (11.6, 8.5)) if up else pts((21, 13), (15.5, 12.4), (20.4, 7.5)), fill=255)


icons = [menu, minimap, nearby, look, rest, character, places, world, explore, lambda d: stairs(d, False), lambda d: stairs(d, True)]
sheet = Image.new('L', (16 * 36, 44), 0)
for i, draw in enumerate(icons):
    im, d = blank()
    draw(d)
    sheet.paste(im.resize((24, 24), Image.LANCZOS), ((i + 1) * 36 + 6, 10))
sheet.paste(255, (15 * 36, 0, 16 * 36, 44))
white(sheet).save(os.path.join(out_dir, 'buttons_36x44.png'))
write_font('buttons_36x44', 'buttons_36x44.png', 36, 44, 16, 15)
