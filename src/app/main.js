// 瀏覽器入口：地圖與文字面板都畫在同一張畫布（#screen）
// 回合由 ROT.js 的排程與引擎管：輪到冒險者時才接受花時間的動作（actions.js）。網址加 ?nosave 用記憶體存檔

import fontUrl from '../../assets/fonts/fusion-pixel-12px-proportional-zh_tw.ttf';
import { browserStore, memoryStore } from '../core/store.js';
import { createTurnLoop } from '../core/turns.js';
import { DATA } from '../data/load.js';
import { createAsciiMap } from '../view/asciimap.js';
import { COLORS } from '../view/colors.js';
import { loadPixelFont } from '../view/font.js';
import { WORLD_GLYPHS } from '../view/glyphset.js';
import { createMapView } from '../view/mapview.js';
import { createPanels } from '../view/panels.js';
import { cssSize, gridLabel, layout } from '../view/screen.js';
import { createTileset } from '../view/tiles.js';
import { createWorldView } from '../view/worldview.js';
import { logLines } from '../world/describe.js';
import { loadGame, newGame } from '../world/game.js';
import { LEVEL_CAP, levelNeed, xpText } from '../world/growth.js';
import { describePlace, regionBiome, regionLabel } from '../world/place.js';
import { clockOf } from '../world/rules.js';
import { talkLines } from '../world/talk.js';
import { tracksAt } from '../world/tracks.js';
import { createActions } from './actions.js';
import { buttonAt, drawButtons } from './button-bar.js';
import { runCreation } from './creation.js';
import { bindDebugGlobals } from './debug-globals.js';
import { footLines } from './foot.js';
import { createGameWindows } from './game-windows.js';
import { statusParts } from './hud.js';
import { bindKeys } from './keys.js';
import { showLoading } from './loading.js';
import { bindMapMouse, drawMapLabels } from './mouse.js';
import { drawPlaceNames } from './place-names.js';
import { newSeed } from './seed.js';
import { createZoom } from './zoom.js';

// 版本號後面接打包時的提交（vite.config.js 的 __BUILD__，例如 0.1.5·e2f8072），分得出是哪一次打包
const BUILD = typeof __BUILD__ === 'undefined' ? 'dev' : __BUILD__;
const VERSION = `0.1.6·${BUILD}`;
const SAVE_KEY = 'world';

const params = new URLSearchParams(location.search);
// 測試模式：網址加 ?goto=village（town、city、fort、fortress）從最近那一種聚落出發，
// 不碰存檔、跳過建角（用預設角色）
const goto = params.get('goto') ?? undefined;
// ?cmd= 是測試控制台的指令（console-url.js），一樣用記憶體存檔，不蓋掉玩家的存檔
const store = params.has('nosave') || goto || params.has('cmd') ? memoryStore() : browserStore();
// 測試用：網址加 ?class=rogue&race=dwarf 換預設角色（只在開新遊戲時有用）
const heroOptions = { race: params.get('race') ?? undefined, cls: params.get('class') ?? undefined, goto };
const canvas = document.getElementById('screen');
const ctx = canvas.getContext('2d');

const font = await loadPixelFont(fontUrl, 'FusionPixel12TW');
const mapView = createMapView(ctx); // 主地圖用我們自己畫的 12×12 字（glyphset.js）
const panels = createPanels(font);

await showLoading(canvas, ctx, panels, '生成世界中');
const game = loadGame(store.load(SAVE_KEY, null)) ?? (await startNewGame());

// 開新遊戲：先建角（網址有 ?class= 或 ?race= 時跳過，用預設選擇），選完才生成世界
async function startNewGame() {
  // ?cmd= 是測試控制台的指令，也要跳過建角（用預設角色），不然指令下在還沒有冒險者的時候
  if (params.has('class') || params.has('race') || params.has('cmd') || goto) return newGame(newSeed(), heroOptions);
  const choices = await runCreation({ canvas, ctx, panels, data: DATA });
  await showLoading(canvas, ctx, panels, '生成世界中');
  return newGame(newSeed(), { choices });
}

const turns = createTurnLoop();
turns.start();

let screen;
let hover = null; // 滑鼠指著的地圖格
let logScroll = 0;
let maxLogScroll = 0;
let buttonHits = []; // 按鈕列的點擊範圍（button-bar.js）

const player = () => game.state.player;
const world = game.world; // 疊上採過的格子的世界
const worldView = createWorldView(mapView, world, DATA);
const camera = () => worldView.focus(screen, player());
const windows = createGameWindows({
  panels,
  game,
  data: DATA,
  // 世界地圖 96×96 個字用 12 點會比畫面高，用另一套 8×8 的小字
  asciiMap: createAsciiMap(world, DATA, createTileset(WORLD_GLYPHS)),
  // 主畫面看得到的範圍（附近地圖畫白框）
  camera: () => ({ ...camera(), w: screen.map.w / screen.tile, h: screen.map.h / screen.tile }),
  actions: () => actions,
  entries,
  version: VERSION,
  // Esc 選單裡的除錯資訊：座標、區號、地圖可視幾格
  debugInfo: () =>
    `位置 ${player().x}, ${player().y}｜${regionLabel(world, DATA, player().x, player().y)}｜${gridLabel(screen)}`,
  // 清掉存檔重新載入：載入時沒有存檔就會進建角
  restart() {
    store.remove(SAVE_KEY);
    location.reload();
  },
});
const actions = createActions({
  game,
  turns,
  worldView,
  describe: describeCell,
  persist() {
    logScroll = 0;
    store.save(SAVE_KEY, game.serialize());
  },
  redraw: () => render(),
  talk: (npc) => npc && windows.talk(talkLines(world, DATA, npc, game.talkExtra(npc))),
});

function entries() {
  return [
    { time: null, text: 'Esc 選單裡有操作說明。', color: COLORS.dim },
    // 生物的回合播放中，訊息只顯示到播到的那一筆
    ...logLines(game.log.all().slice(0, actions.logUpTo ?? undefined)).map((l) => ({
      time: clockOf(l.time),
      text: l.text,
    })),
  ];
}

const layoutAt = (z) => layout(window.innerWidth, window.innerHeight, window.devicePixelRatio || 1, z);
const zoom = createZoom(store, (z) => layoutAt(z).tile);

function resize() {
  screen = layoutAt(zoom.value);
  canvas.width = screen.width;
  canvas.height = screen.height;
  const css = cssSize(screen, window.innerWidth, window.innerHeight);
  canvas.style.width = `${css.w}px`;
  canvas.style.height = `${css.h}px`;
  mapView.resize(screen);
  render();
}

let frameRequested = false; // 相機還沒到位就在下一個畫面再畫一次

function render() {
  const cam = camera();
  const examined = actions.examined;
  const route = windows.open ? null : actions.shownPath();
  const target = actions.walking.at(-1) ?? (route ? examined : null);
  const p = player();
  ctx.imageSmoothingEnabled = false;
  ctx.clearRect(0, 0, canvas.width, canvas.height);
  const moving = worldView.draw(screen, cam, { route, target, examined, player: p });
  if (moving && !frameRequested) {
    frameRequested = true;
    requestAnimationFrame(() => {
      frameRequested = false;
      render();
    });
  }

  const s = game.state;
  const h = game.hero;
  // 照 Caves of Qud 的版面：介面字一行比 24 像素高一點，由下往上畫，上面那列的字才不會被下面那列的底蓋掉
  // 等級長條：這一級到下一級的進度；可用經驗（還沒花的）寫在後面
  const lvNow = levelNeed(s.hero.level);
  const lvNext = s.hero.level < LEVEL_CAP ? levelNeed(s.hero.level + 1) : lvNow;
  const free = xpText(s.growth.total - s.growth.spent);
  const total = xpText(s.growth.total);
  const lvText =
    s.hero.level < LEVEL_CAP
      ? `等級 ${s.hero.level}　經驗 ${total} / ${lvNext}　可用 ${free}（K 升級）`
      : `等級 ${s.hero.level}（最高）　經驗 ${total}　可用 ${free}（K 升級）`;
  panels.bar(ctx, screen, screen.lvBar, lvText, s.growth.total - lvNow, Math.max(1, lvNext - lvNow), COLORS.lv);
  panels.bar(ctx, screen, screen.hpBar, `生命 ${s.hp} / ${h.hpMax}`, s.hp, h.hpMax, COLORS.hp);
  // 座標、區號、可視格數在 Esc 選單
  panels.status(ctx, screen, statusParts(DATA, s, regionBiome(world, DATA, p.x, p.y)));
  // 訊息欄照 Qud 每則前面一個「::」，時間留給 H 紀錄
  maxLogScroll = panels.log(
    ctx,
    screen,
    entries().map((e) => (e.time == null ? e : { ...e, time: '::' })),
    logScroll,
  );
  const walking = actions.walking.length > 0;
  panels.info(ctx, screen, footLines({ world, state: s, player: p, examined, describe: describeCell, walking }));
  buttonHits = drawButtons({ ctx, s: screen, panels, world, examined, open: windows.open, state: s });
  if (!windows.open) {
    drawPlaceNames({ ctx, screen, panels, world, data: DATA, worldView, cam, player: p });
    const hc = hover && world.inside(hover.x, hover.y) ? world.cell(hover.x, hover.y) : null;
    const tip = hc ? { cell: hover, text: describeCell(hover), place: !!(hc.settle || hc.nest) } : null;
    // 右鍵查看的浮框：走路中不畫（會擋路），選定的格子在世界外也不畫
    const lookText = examined && !actions.walking.length ? describeCell(examined) : null;
    const look = lookText ? { cell: examined, text: lookText } : null;
    drawMapLabels({ ctx, screen, panels, worldView, cam, route, target, tip, look });
  }
  windows.draw(ctx, screen);
}

// 滑鼠 → 世界格：疊層錯開了，要用滑鼠的實際位置換算
function mapCellAt(e) {
  const v = mapView.cellAt(e);
  return v ? worldView.cellAt(camera(), v.x, v.y, v.fx, v.fy) : null;
}

function describeCell(cell) {
  if (cell.x === player().x && cell.y === player().y) return '你自己';
  const text = describePlace(world, cell.x, cell.y, game.state.know);
  const c = world.cell(cell.x, cell.y);
  if (!text || c?.creature || c?.npc) return text;
  const tracks = tracksAt(world, cell.x, cell.y, game.state.hero?.skills?.tracking ?? 0);
  return tracks ? `${text} ${tracks.text}` : text;
}

bindKeys({ windows, actions, zoom, resize, render });
window.addEventListener(
  'wheel',
  (e) => {
    const lines = Math.sign(e.deltaY) * 3;
    if (windows.open) {
      windows.scroll(lines);
      return render();
    }
    const rect = canvas.getBoundingClientRect(); // 畫布置中、可能被縮小，用實際位置與大小換算
    if ((e.clientX - rect.left) * (canvas.width / rect.width) >= screen.side.x) {
      logScroll = Math.max(0, Math.min(maxLogScroll, logScroll - lines));
      render();
    }
  },
  { passive: true },
);

// 點按鈕列：當成按那個鍵（keys.js 照同一套規則處理，Esc 一樣依情境）；
// 大視窗開著時，其他地方點的是視窗（頁籤、B 頁選裝備、C 頁點 +）
canvas.addEventListener('click', (e) => {
  if (actions.busy) return;
  const rect = canvas.getBoundingClientRect();
  const k = canvas.width / rect.width;
  const x = (e.clientX - rect.left) * k;
  const y = (e.clientY - rect.top) * k;
  const code = buttonAt(buttonHits, x, y);
  if (code) {
    window.dispatchEvent(new KeyboardEvent('keydown', { code }));
    window.dispatchEvent(new KeyboardEvent('keyup', { code }));
    return;
  }
  if (!windows.open) return;
  windows.click(x, y, e.detail >= 2);
  render();
});
// 大視窗開著時，滑鼠移動交給視窗（M 世界地圖的懸停提示）
canvas.addEventListener('mousemove', (e) => {
  if (!windows.open) return;
  const rect = canvas.getBoundingClientRect();
  const k = canvas.width / rect.width;
  if (windows.hover((e.clientX - rect.left) * k, (e.clientY - rect.top) * k)) render();
});
canvas.addEventListener('mouseleave', () => {
  if (windows.open && windows.hover(null, null)) render();
});

bindMapMouse(mapView.canvas, {
  cellAt: mapCellAt,
  hover(cell) {
    if (cell?.x === hover?.x && cell?.y === hover?.y) return;
    hover = cell;
    render();
  },
  leave() {
    hover = null;
    render();
  },
  // 右鍵：查看那一格兼選定成目標（訊息欄寫結果、地圖畫路線），再按同一格收起
  look(cell) {
    if (windows.open || actions.busy) return;
    actions.stop();
    actions.look(cell);
    render();
  },
  // 左鍵：直接走過去，查看開著也順便收起
  go(cell) {
    if (windows.open || actions.busy) return;
    actions.go(cell);
    render();
  },
});
window.addEventListener('resize', resize);
resize();

// 測試控制台（fe('…')、?cmd=…）與 Playwright 看的 __fe；成功的指令自己會寫紀錄，訊息欄看得到
bindDebugGlobals({
  game,
  data: DATA,
  mapView,
  actions,
  screen: () => screen,
  buttonHits: () => buttonHits,
  windows,
  version: VERSION,
  onRun: () => render(),
});
