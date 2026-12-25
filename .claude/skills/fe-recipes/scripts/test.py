"""編譯整個方案再跑測試。後面接類別名就只跑那幾組，不接就全部跑。"""
import sys
import time

from common import SLN, build, dotnet

build()
names = sys.argv[1:]
only = ["--filter", "|".join(f"FullyQualifiedName~{n}" for n in names)] if names else []
start = time.time()
code, text = dotnet("test", SLN, "-c", "Release", "--no-build", *only)
print(text.strip())
print(f"{'相關' if names else '全部'}測試花了 {time.time() - start:.0f} 秒，結束代碼 {code}")
if "Engine.Tests.dll" not in text.splitlines()[-1] and code == 0:
    print("沒有看到測試結果那一行，可能是類別名打錯，一個都沒跑到")
    code = 1
sys.exit(code)
