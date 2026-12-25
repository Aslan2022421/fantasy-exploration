"""三支腳本共用：專案在哪、dotnet 在哪、怎麼編譯。"""
import subprocess
import sys
from pathlib import Path

sys.stdout.reconfigure(encoding="utf-8")

ROOT = next(p for p in Path(__file__).resolve().parents if (p / "FantasyExploration.sln").exists())
DOTNET = r"C:\Program Files\dotnet\dotnet.exe"
SLN = ROOT / "FantasyExploration.sln"


def dotnet(*args):
    """跑一次 dotnet，回傳結束代碼與輸出。"""
    done = subprocess.run([DOTNET, *map(str, args)], cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    return done.returncode, done.stdout.decode("utf-8", errors="replace")


def build(target=SLN, *args):
    """編譯；失敗就印出錯誤並結束。"""
    code, text = dotnet("build", target, "-c", "Release", "-v", "q", "-clp:ErrorsOnly", *args)
    if code:
        print("\n".join(sorted({line.strip() for line in text.splitlines() if "error" in line})) or text)
        sys.exit(code)
