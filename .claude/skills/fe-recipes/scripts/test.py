"""編譯整個方案再跑測試。
後面接枝名（Villages、Trade，就是 tests/Engine.Tests 底下的資料夾）或類別名（MarketTests），只跑那幾組；
--changed 看 git 改了哪裡自己挑（後面可接比較的提交，預設 HEAD），動到大家都用的底層就不跑，要自己寫枝名；
--fast 跑快的（幾乎是全部）、不接就全部跑：這兩種只在改到生成或存檔、要合併前跑，先問過使用者。
跑完列出最慢的幾項；沒標 Slow 卻超過 SLOW 秒的會註明。"""
import re
import sys
import tempfile
import time
import xml.etree.ElementTree as ET
from pathlib import Path

from changed import TESTS, classes_in, pick
from common import SLN, build, dotnet

SLOW, SHOW = 3, 10


def expand(names):
    """枝名換成那一枝的類別；不認得的就說明並結束，不會一個都沒跑到還算過"""
    every = classes_in(TESTS)
    found, unknown = [], []
    for name in names:
        if (TESTS / name).is_dir():
            found += classes_in(TESTS / name)
        elif name in every:
            found.append(name)
        else:
            unknown.append(name)
    if unknown:
        print(f"沒有這個枝或類別：{'、'.join(unknown)}")
        sys.exit(2)
    return sorted(set(found))


def slowest(report):
    """從測試的紀錄檔讀每一項花了幾秒，印出最慢的幾項"""
    ns = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
    root = ET.parse(report).getroot()
    marked = set()
    for test in root.iterfind(".//t:UnitTest", ns):
        method = test.find("t:TestMethod", ns)
        file = next((p for p in TESTS.rglob("*.cs") if p.stem == method.get("className").split(".")[-1]), None)
        if file and re.search(r'"Slow"\)\][^{]*?\b' + re.escape(method.get("name").split("(")[0]) + r"\(", file.read_text("utf-8-sig")):
            marked.add(test.get("id"))
    rows = []
    for r in root.iterfind(".//t:UnitTestResult", ns):
        h, m, s = (r.get("duration") or "0:0:0").split(":")
        rows.append((int(h) * 3600 + int(m) * 60 + float(s), r.get("testName").removeprefix("FantasyExploration.Engine.Tests."), r.get("testId") in marked))
    rows.sort(reverse=True)
    print(f"每一項加起來 {sum(r[0] for r in rows):.0f} 秒，最慢的 {SHOW} 項占 {sum(r[0] for r in rows[:SHOW]):.0f} 秒：")
    for seconds, name, slow in rows[:SHOW]:
        print(f"  {seconds:6.1f} 秒　{name}{'　← 沒標 Slow' if seconds > SLOW and not slow else ''}")
    classes = {}
    for seconds, name, _ in rows:
        classes.setdefault(name.split(".")[0], []).append(seconds)
    print(f"最花時間的 {SHOW * 2} 類：")
    for name, each in sorted(classes.items(), key=lambda c: -sum(c[1]))[:SHOW * 2]:
        print(f"  {sum(each):6.1f} 秒　{name}（{len(each)} 項）")


args = sys.argv[1:]
names, kind = args, "相關" if args else "全部"
if args[:1] == ["--changed"]:
    names, why = pick(*args[1:2])
    print(why)
    if names == []:
        print("沒有挑到測試")
        sys.exit(0)
    if names is None:
        print("牽連太廣，沒有跑。自己挑幾枝寫枝名，例如 test.py Survival TreeTests")
        sys.exit(2)
    kind = "相關"
elif args[:1] == ["--fast"]:
    names, kind = None, "快的"
only = []
if kind == "快的":
    only = ["--filter", "Speed!=Slow"]
elif names:
    names = expand(names)
    print("、".join(names))
    # 前後加點，整個類別名一樣才算：不然寫 TradeTests 會連 VillageTradeTests 一起跑
    only = ["--filter", "|".join(f"FullyQualifiedName~.{n}." for n in names)]
build()
start = time.time()
with tempfile.TemporaryDirectory() as out:
    code, text = dotnet("test", SLN, "-c", "Release", "--no-build", *only, "--logger", "trx;LogFileName=tests.trx", "--results-directory", out)
    print(text.strip())
    if (report := Path(out) / "tests.trx").exists():
        slowest(report)
print(f"{kind}測試花了 {time.time() - start:.0f} 秒，結束代碼 {code}")
if "Engine.Tests.dll" not in text.splitlines()[-1] and code == 0:
    print("沒有看到測試結果那一行，可能一個都沒跑到")
    code = 1
sys.exit(code)
