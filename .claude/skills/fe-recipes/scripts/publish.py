"""打包成單一個 exe，換上根目錄的 Fantasy Exploration.exe。遊戲開著時換不了，會說明並結束。"""
import shutil
import sys
import tempfile
from pathlib import Path

from common import ROOT, dotnet

with tempfile.TemporaryDirectory() as out:
    code, text = dotnet("publish", ROOT / "src/Game/Game.csproj", "-c", "Release", "-o", out, "-v", "q", "-clp:ErrorsOnly")
    if code:
        print(text)
        sys.exit(code)
    made, target = Path(out) / "FantasyExploration.exe", ROOT / "Fantasy Exploration.exe"
    try:
        shutil.copyfile(made, target)
    except PermissionError:
        print("換不上去：遊戲可能還開著。關掉之後再跑一次。")
        sys.exit(1)
    same = made.read_bytes() == target.read_bytes()
    print(f"{'換上了' if same else '內容不一樣，沒有換成功'}：{target}（{target.stat().st_size:,} 位元組）")
    sys.exit(0 if same else 1)
