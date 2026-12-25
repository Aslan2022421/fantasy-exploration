"""視窗開在螢幕外，照 play/Scenario.cs 玩一遍並存圖。用法：play.py <種子> <圖片資料夾>"""
import subprocess
import sys
from pathlib import Path

from common import build

if len(sys.argv) != 3:
    print(__doc__)
    sys.exit(2)
here, seed, out = Path(__file__).resolve().parent / "play", sys.argv[1], Path(sys.argv[2]).resolve()
build(here / "Play.csproj")
out.mkdir(parents=True, exist_ok=True)
exe = here / "bin/Release/net10.0/Play.exe"
try:
    done = subprocess.run([exe, seed, out], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=170)
except subprocess.TimeoutExpired as late:
    print((late.stdout or b"").decode("utf-8", errors="replace"))
    print("超過 170 秒，停掉了")
    sys.exit(1)
text = done.stdout.decode("utf-8", errors="replace")
print(text)
# 遊戲收掉圖形套件時會卡住，所以是自己結束行程的，結束代碼不能用；看有沒有走到最後一行
sys.exit(0 if "走完了" in text else 1)
