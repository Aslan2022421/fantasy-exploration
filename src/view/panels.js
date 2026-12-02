// 文字面板：頂部狀態列、生命與等級長條、地圖下面那一行、右側訊息欄、大視窗（H 紀錄、B 背包）、地圖上的浮框與地名。
// 都畫在疊在地圖上面的那張 canvas，用烘焙點陣字

import { COLORS } from './colors.js';
import { ellipsis, wrap } from './wrap.js';

// entries：[{ time, text, color }]；time 是 null 的是說明文字（不是紀錄）
function visualLines(font, entries, width, scale) {
  const out = [];
  const measure = (ch) => font.measure(ch, scale);
  for (const e of entries) {
    const prefix = e.time == null ? '' : `${e.time}　`;
    const indent = font.measure(prefix, scale);
    wrap(e.text, width - indent, measure).forEach((text, i) => {
      out.push({ prefix: i === 0 ? prefix : '', indent, text, color: e.color ?? COLORS.text });
    });
  }
  return out;
}

function drawLine(ctx, font, line, x, y, scale) {
  if (line.prefix) font.drawText(ctx, line.prefix, x, y, scale, COLORS.dim);
  font.drawText(ctx, line.text, x + line.indent, y, scale, line.color);
}

// 細框：框線用實心的 2 像素（畫布會縮放到視窗大小，1 像素的線縮小後會斷斷續續）
function frame(ctx, rect, fill, border) {
  const x = Math.round(rect.x);
  const y = Math.round(rect.y);
  const w = Math.round(rect.w);
  const h = Math.round(rect.h);
  ctx.fillStyle = fill;
  ctx.fillRect(x, y, w, h);
  if (!border) return;
  const t = 2;
  ctx.fillStyle = border;
  ctx.fillRect(x, y, w, t);
  ctx.fillRect(x, y + h - t, w, t);
  ctx.fillRect(x, y, t, h);
  ctx.fillRect(x + w - t, y, t, h);
}

// 奇幻感的外框：雙線框（兩圈細線），標題嵌在上框線中間，兩端各一個 ☼
function ornateFrame(ctx, font, rect, title, scale, pad) {
  ctx.fillStyle = COLORS.bg;
  ctx.fillRect(rect.x, rect.y, rect.w, rect.h);
  const gap = Math.max(2, Math.round(scale * 1.5));
  ctx.strokeStyle = COLORS.line2;
  ctx.lineWidth = Math.max(2, Math.floor(scale / 2));
  for (const d of [0, gap]) ctx.strokeRect(rect.x + d + 0.5, rect.y + d + 0.5, rect.w - d * 2 - 1, rect.h - d * 2 - 1);
  if (!title) return;
  const label = `☼ ${title} ☼`;
  const w = font.measure(label, scale);
  const x = rect.x + Math.floor((rect.w - w) / 2);
  const h = 12 * scale;
  ctx.fillStyle = COLORS.bg;
  ctx.fillRect(x - pad * 2, rect.y, w + pad * 4, gap + 2);
  font.drawText(ctx, label, x, rect.y - Math.floor(h / 2) + gap, scale, COLORS.head);
}

// 分隔線：細線，正中間「• ♦ •」
function ornateRule(ctx, font, x, y, w, scale, pad) {
  const mark = '•  ♦  •';
  const mw = font.measure(mark, scale);
  const mx = x + Math.floor((w - mw) / 2);
  const ly = y + Math.floor(6 * scale);
  ctx.fillStyle = COLORS.line2;
  ctx.fillRect(x, ly, mx - pad * 2 - x, Math.max(2, Math.floor(scale / 2)));
  ctx.fillRect(mx + mw + pad * 2, ly, x + w - (mx + mw + pad * 2), Math.max(2, Math.floor(scale / 2)));
  font.drawText(ctx, mark, mx, y, scale, COLORS.line2);
}

export function createPanels(font) {
  return {
    // 最上面的狀態列（照 Qud）：parts 是 [[{ text, color }, ...], ...]，每一段之間用暗色的「::」隔開，放不下的段落從後面丟掉
    status(ctx, s, parts) {
      const { top, pad, textScale } = s;
      frame(ctx, top, COLORS.panelDark);
      const sep = ' :: ';
      const sepW = font.measure(sep, textScale);
      let x = pad * 2;
      parts.forEach((segs, i) => {
        const w = segs.reduce((sum, g) => sum + font.measure(g.text, textScale), 0);
        if (x + w + (i ? sepW : 0) > top.w - pad * 2) return;
        if (i) {
          font.drawText(ctx, sep, x, 0, textScale, COLORS.line2);
          x += sepW;
        }
        for (const g of segs) {
          font.drawText(ctx, g.text, x, 0, textScale, g.color ?? COLORS.text);
          x += font.measure(g.text, textScale);
        }
      });
    },

    // 長條（生命、等級）：rect 整條填底色，value / max 的比例填 color，字壓在左邊（照 Qud「HP: 21 / 21」）
    bar(ctx, s, rect, label, value, max, color) {
      const { pad, textScale } = s;
      frame(ctx, rect, COLORS.panelDark);
      const ratio = Math.max(0, Math.min(1, max > 0 ? value / max : 0));
      ctx.fillStyle = color;
      ctx.fillRect(rect.x, rect.y + 1, Math.round(rect.w * ratio), rect.h - 2);
      font.drawText(ctx, label, rect.x + pad * 4, rect.y + s.scale, textScale, COLORS.bright);
    },

    // 地圖下面那一行（照 Qud）：cols 是 [{ label, text, color, w 佔幾成 }]，各欄之間一條細線，標籤暗色、內容超出就省略
    info(ctx, s, cols) {
      const { info, pad, textScale } = s;
      frame(ctx, info, COLORS.panelDark);
      ctx.fillStyle = COLORS.line;
      ctx.fillRect(info.x, info.y, info.w, 1);
      const measure = (ch) => font.measure(ch, textScale);
      let x = info.x;
      cols.forEach((c, i) => {
        const w = Math.round(info.w * c.w);
        if (i) {
          ctx.fillStyle = COLORS.line;
          ctx.fillRect(x, info.y, 2, info.h);
        }
        const label = c.label ? `${c.label}：` : '';
        const lw = font.measure(label, textScale);
        font.drawText(ctx, label, x + pad * 2, info.y + s.scale, textScale, COLORS.dim);
        const text = ellipsis(c.text, w - lw - pad * 4, measure);
        font.drawText(ctx, text, x + pad * 2 + lw, info.y + s.scale, textScale, c.color ?? COLORS.text);
        x += w;
      });
    },

    // 地圖上那一格旁邊的多行浮框（右鍵查看）：先放右邊、放不下放左邊，上下也不超出地圖。
    // lines：[{ text, color }]，寬度最多 maxW，超過就換行
    floatBox(ctx, s, px, py, lines, maxW) {
      const { pad, tile, map, lineHeight, textScale } = s;
      const measure = (ch) => font.measure(ch, textScale);
      const rows = lines.flatMap((l) => wrap(l.text, maxW, measure).map((text) => ({ text, color: l.color })));
      const w = Math.min(maxW, Math.max(...rows.map((r) => font.measure(r.text, textScale)))) + pad * 4;
      const h = rows.length * lineHeight + pad * 2;
      let x = px + tile + pad;
      if (x + w > map.x + map.w) x = px - w - pad;
      x = Math.max(map.x + pad, Math.min(x, map.x + map.w - w - pad));
      const y = Math.max(map.y + pad, Math.min(py - lineHeight, map.y + map.h - h - pad));
      frame(ctx, { x, y, w, h }, COLORS.bg, COLORS.line2);
      rows.forEach((r, i) => {
        font.drawText(ctx, r.text, x + pad * 2, y + pad + i * lineHeight, textScale, r.color ?? COLORS.text);
      });
    },

    // 最新的在下面；scroll 是往上捲了幾行。回傳最多能捲幾行
    log(ctx, s, entries, scroll) {
      const { side, pad, textScale, lineHeight } = s;
      frame(ctx, side, COLORS.panelDark);
      ctx.fillStyle = COLORS.line2;
      ctx.fillRect(side.x, side.y, 2, side.h);
      const lines = visualLines(font, entries, side.w - pad * 8, textScale);
      const visible = Math.max(1, Math.floor((side.h - pad * 2) / lineHeight));
      const maxScroll = Math.max(0, lines.length - visible);
      const start = Math.max(0, lines.length - visible - Math.min(scroll, maxScroll));
      lines.slice(start, start + visible).forEach((line, i) => {
        drawLine(ctx, font, line, side.x + pad * 4, side.y + pad * 2 + i * lineHeight, textScale);
      });
      return maxScroll;
    },

    // 大視窗的外框與標題（蓋在地圖上）：雙線框，標題嵌在上框線中間；回傳內容區 { x, y, w, h }
    windowBox(ctx, s, title) {
      const { map, pad, textScale, lineHeight } = s;
      const box = { x: map.x + pad * 3, y: map.y + pad * 4, w: map.w - pad * 6, h: map.h - pad * 7 };
      ornateFrame(ctx, font, box, title, textScale, pad);
      const top = box.y + pad * 3 + Math.floor(lineHeight / 2);
      return { x: box.x + pad * 4, y: top, w: box.w - pad * 8, h: box.y + box.h - pad * 2 - top };
    },

    // 整張畫布的雙線外框（建角畫面）；回傳內容區
    screenBox(ctx, s, title) {
      const { pad, textScale, lineHeight } = s;
      ctx.fillStyle = COLORS.dark;
      ctx.fillRect(0, 0, s.width, s.height);
      const box = { x: pad * 6, y: pad * 6, w: s.width - pad * 12, h: s.height - pad * 12 };
      ornateFrame(ctx, font, box, title, textScale, pad);
      const top = box.y + pad * 3 + Math.floor(lineHeight / 2);
      return { x: box.x + pad * 6, y: top, w: box.w - pad * 12, h: box.y + box.h - pad * 3 - top };
    },

    // 分隔線（一行高）
    rule(ctx, s, x, y, w) {
      ornateRule(ctx, font, x, y, w, s.textScale, s.pad);
    },

    // 細線框（建角的欄、裝備格）
    box(ctx, rect, fill = COLORS.bg, border = COLORS.line) {
      frame(ctx, rect, fill, border);
    },

    measure: (text, s) => font.measure(text, s.textScale),

    // 大視窗（H 紀錄、B 背包、Esc 選單）：內容從上往下排；scroll 是往下捲了幾行。回傳最多能捲幾行
    window(ctx, s, title, entries, scroll) {
      return this.lines(ctx, s, this.windowBox(ctx, s, title), entries, scroll);
    },

    // 一段會換行的字，回傳用掉的高度（資訊欄用）
    para(ctx, s, text, x, y, w, color = COLORS.text) {
      const rows = wrap(text, w, (ch) => font.measure(ch, s.textScale));
      rows.forEach((r, i) => {
        font.drawText(ctx, r, x, y + i * s.lineHeight, s.textScale, color);
      });
      return rows.length * s.lineHeight;
    },

    // 在 body 裡從上往下排 entries（會換行）；scroll 是往下捲了幾行。回傳最多能捲幾行
    lines(ctx, s, body, entries, scroll) {
      const { textScale, lineHeight } = s;
      const lines = visualLines(font, entries, body.w, textScale);
      const visible = Math.max(1, Math.floor(body.h / lineHeight));
      const maxScroll = Math.max(0, lines.length - visible);
      const start = Math.min(scroll, maxScroll);
      lines.slice(start, start + visible).forEach((line, i) => {
        drawLine(ctx, font, line, body.x, body.y + i * lineHeight, textScale);
      });
      return maxScroll;
    },

    // 小視窗（跟村民說話）：地圖中間偏下，寬度是地圖的一半，高度照內容
    dialog(ctx, s, title, lines) {
      const { map, pad, textScale, lineHeight } = s;
      const w = Math.floor(map.w / 2);
      const body = visualLines(
        font,
        lines.map((text) => ({ time: null, text })),
        w - pad * 8,
        textScale,
      );
      const h = body.length * lineHeight + pad * 7 + lineHeight;
      const box = { x: map.x + Math.floor((map.w - w) / 2), y: map.y + Math.floor(map.h * 0.55), w, h };
      ornateFrame(ctx, font, box, title, textScale, pad);
      const top = box.y + pad * 3 + Math.floor(lineHeight / 2);
      body.forEach((line, i) => {
        drawLine(ctx, font, line, box.x + pad * 4, top + i * lineHeight, textScale);
      });
    },

    // 一行字（左上角在 x, y）
    text(ctx, s, text, x, y, color = COLORS.text) {
      font.drawText(ctx, text, x, y, s.textScale, color);
    },

    // 地圖上的小標籤（路線終點的步數、懸停提示框）；(px, py) 是那格的左上角（實體像素）。
    // 字跟介面字一樣大；描一圈框線跟地圖分開
    // 地圖上那格旁邊的單行小框：先放右邊、放不下放左邊，整個框不超出地圖
    routeLabel(ctx, s, px, py, label, color) {
      const { pad, tile, map, lineHeight, textScale: scale } = s;
      const w = font.measure(label, scale);
      let lx = px + tile + pad;
      if (lx + w + pad * 2 > map.x + map.w) lx = px - w - pad * 3;
      lx = Math.max(map.x + pad, Math.min(lx, map.x + map.w - w - pad));
      const ly = Math.max(map.y, py - lineHeight);
      frame(ctx, { x: lx - pad, y: ly, w: w + pad * 2, h: lineHeight }, COLORS.bg, COLORS.line2);
      font.drawText(ctx, label, lx, ly + scale, scale, color);
    },

    // 地名：以 cx 為中心、左上角的 y 由呼叫的人定（place-names.js），左右不超出地圖；不描框、底色半透明，據點用另一個顏色
    mapName(ctx, s, cx, y, name, nest) {
      const { pad, map, lineHeight, textScale: scale } = s;
      const w = font.measure(name, scale);
      const x = Math.max(map.x + pad * 2, Math.min(Math.round(cx - w / 2), map.x + map.w - w - pad * 2));
      ctx.fillStyle = 'rgba(8, 10, 12, 0.6)';
      ctx.fillRect(x - pad, y, w + pad * 2, lineHeight);
      font.drawText(ctx, name, x, y + scale, scale, nest ? COLORS.bad : COLORS.head);
    },
  };
}
