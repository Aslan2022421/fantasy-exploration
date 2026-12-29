"""編譯整個方案再跑測試。
後面接類別名就只跑那幾組；--changed 看 git 改了哪裡自己挑（後面可接比較的提交，預設 HEAD），牽連太廣就不跑，要自己寫類別名；
--fast 跑快的（1700 多個，幾乎是全部）、不接就全部跑：這兩種只在合併前跑，先問過使用者。"""
import sys
import time

from changed import pick
from common import SLN, build, dotnet

args = sys.argv[1:]
names, kind = args, "相關" if args else "全部"
if args[:1] == ["--changed"]:
    names, why = pick(*args[1:2])
    print(why)
    if names == []:
        print("沒有挑到測試")
        sys.exit(0)
    if names is None:
        print("牽連太廣，沒有跑。自己挑幾組寫類別名，例如 test.py FatigueTests TreeTests")
        sys.exit(2)
    kind = "相關"
elif args[:1] == ["--fast"]:
    names, kind = None, "快的"
only = []
if kind == "快的":
    only = ["--filter", "Speed!=Slow"]
elif names:
    print("、".join(names))
    only = ["--filter", "|".join(f"FullyQualifiedName~{n}" for n in names)]
build()
start = time.time()
code, text = dotnet("test", SLN, "-c", "Release", "--no-build", *only)
print(text.strip())
print(f"{kind}測試花了 {time.time() - start:.0f} 秒，結束代碼 {code}")
if "Engine.Tests.dll" not in text.splitlines()[-1] and code == 0:
    print("沒有看到測試結果那一行，可能是類別名打錯，一個都沒跑到")
    code = 1
sys.exit(code)
