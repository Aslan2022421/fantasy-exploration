"""這些腳本共用：專案在哪、dotnet 在哪、怎麼編譯，以及不讓電腦變慢的限制。

使用者會一邊用這台電腦，所以載入這一份就會：
- 只用 CORES 個核心；之後叫起來的 dotnet、測試、遊戲視窗都照這個限制。優先權也調低，但 dotnet test 會自己改回一般，靠的是核心數。
- 每支 .NET 程式的記憶體最多用 MEMORY_GB；超過時是那支程式自己失敗，不會把整台電腦的記憶體吃光。
- 不留編譯用的背景程式。
- 一次只准跑一支，別的對話、別的工作樹也算；已經有人在跑就說明並結束。
"""
import ctypes
import msvcrt
import os
import subprocess
import sys
import tempfile
from ctypes import wintypes
from pathlib import Path

sys.stdout.reconfigure(encoding="utf-8")
sys.stderr.reconfigure(encoding="utf-8")

ROOT = next(p for p in Path(__file__).resolve().parents if (p / "FantasyExploration.sln").exists())
DOTNET = r"C:\Program Files\dotnet\dotnet.exe"
SLN = ROOT / "FantasyExploration.sln"
CORES = 4  # 要改的話，tests/Engine.Tests/xunit.runner.json 的 maxParallelThreads 一起改
MEMORY_GB = 5
BELOW_NORMAL = 0x4000


def _go_easy():
    """限制這支腳本自己，叫起來的程式會繼承。"""
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.GetCurrentProcess.restype = wintypes.HANDLE
    kernel.SetPriorityClass.argtypes = [wintypes.HANDLE, wintypes.DWORD]
    kernel.SetProcessAffinityMask.argtypes = [wintypes.HANDLE, ctypes.c_size_t]
    me, count = kernel.GetCurrentProcess(), os.cpu_count() or 1
    use = min(CORES, count)
    # 用最後面那幾個核心
    mask = ((1 << use) - 1) << (count - use)
    if not (kernel.SetPriorityClass(me, BELOW_NORMAL) and kernel.SetProcessAffinityMask(me, mask)):
        sys.exit(f"限制不了 CPU（錯誤 {ctypes.get_last_error()}），先不跑，免得電腦變慢。")
    os.environ["MSBUILDDISABLENODEREUSE"] = "1"
    os.environ["UseSharedCompilation"] = "false"
    os.environ["DOTNET_GCHeapHardLimit"] = f"{MEMORY_GB << 30:X}"  # .NET 規定寫十六進位


def _only_one():
    """鎖住一個大家共用的檔；腳本結束就自動放開。"""
    lock = open(Path(tempfile.gettempdir()) / "fantasy-exploration-scripts.lock", "a+")
    lock.seek(0)
    try:
        msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK, 1)
    except OSError:
        sys.exit("已經有另一批編譯、測試或實玩在跑，等它跑完再跑，不要同時跑兩批。")
    return lock


_lock = _only_one()
_go_easy()


def dotnet(*args):
    """跑一次 dotnet，回傳結束代碼與輸出。"""
    done = subprocess.run([DOTNET, *map(str, args)], cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    return done.returncode, done.stdout.decode("utf-8", errors="replace")


def build(target=SLN, *args):
    """編譯；失敗就印出錯誤並結束。"""
    code, text = dotnet("build", target, "-c", "Release", "-v", "q", "-clp:ErrorsOnly", f"-m:{CORES}", *args)
    if code:
        print("\n".join(sorted({line.strip() for line in text.splitlines() if "error" in line})) or text)
        sys.exit(code)
