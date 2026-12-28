"""看 git 改了哪裡，挑出該跑的測試類別（test.py --changed 用；單獨執行只列出來，不跑）。

做法：改到的那一行屬於哪個函式，找出提到它的測試；再往外兩層，找呼叫它的函式，看測試有沒有提到那些。
簡化：只比對名字，不懂繼承與事件，可能漏掉或多挑，所以合併前還是要跑全部。牽連超過 MOST 類就改跑快的那一組。
"""
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
TESTS = ROOT / "tests" / "Engine.Tests"
MOST, LAYERS = 40, 2
WORD = re.compile(r"[A-Za-z_]\w{2,}")
MEMBER = re.compile(r"^ {0,8}(?:\[[^\]]*\] *)*(?:public|private|internal|protected)\b[^=;({]*?(\w+)\s*(?:<[^>]*>)?\s*(?:\(|=|\{|;|$)")
TYPE = re.compile(r"\b(?:class|record|struct|enum|interface)\s+(?:struct\s+|class\s+)?(\w+)")
TRUNK = ("src/Engine/Core/Objects/", "tests/Engine.Tests/TestData.cs", ".csproj", ".sln")


def git(*args):
    return subprocess.run(["git", "-C", str(ROOT), "-c", "core.quotepath=off", *args], capture_output=True, encoding="utf-8").stdout


def changed_lines(since):
    """改到的檔案，和新版裡改到第幾行；新檔案算整份"""
    files, path = {}, None
    for line in git("diff", "-U0", since, "--").splitlines():
        if line.startswith("+++ "):
            path = line[6:] if line.startswith("+++ b/") else None
        elif path and (m := re.match(r"@@ -\S+ \+(\d+)(?:,(\d+))? @@", line)):
            start, count = int(m[1]), int(m[2] or 1)
            files.setdefault(path, set()).update(range(start, start + max(count, 1)))
        elif line.startswith("--- a/"):
            files.setdefault(line[6:], set())
    for new in git("ls-files", "--others", "--exclude-standard").splitlines():
        if (ROOT / new).suffix in (".cs", ".xml"):
            files[new] = set(range(1, len((ROOT / new).read_text("utf-8-sig").splitlines()) + 1))
    return files


def members(text):
    """每一行屬於哪個成員（沒有就是型別）"""
    name, owner = "", []
    for line in text.splitlines():
        if m := TYPE.search(line) if not line.lstrip().startswith("//") else None:
            name = m[1]
        # 回傳值是 (int x, int y)? 這種的，先換成一個字，才認得出後面的函式名
        elif m := MEMBER.match(re.sub(r"\([^()]*\)\??(?=\s+\w)", "T", line)):
            name = m[1]
        owner.append(name)
    return owner


def pick(since="HEAD"):
    """回傳（測試類別，說明）；類別是 None 表示跑快的那一組"""
    files = changed_lines(since)
    if trunk := [f for f in files if any(t in f for t in TRUNK)]:
        return None, f"動到大家都用的 {trunk[0]}"
    tests = {}
    for p in TESTS.glob("*.cs"):
        text = p.read_text("utf-8-sig")
        for cls in re.findall(r"public class (\w+Tests)\b", text):
            tests[cls] = set(WORD.findall(text))
    bodies = {}
    for p in (ROOT / "src" / "Engine").rglob("*.cs"):
        if {"bin", "obj"} & set(p.parts):
            continue
        text = p.read_text("utf-8-sig")
        for owner, line in zip(members(text), text.splitlines()):
            if owner:
                bodies.setdefault(owner, set()).update(WORD.findall(line.split("//")[0]))
    found, names, screen = set(), set(), []
    for f, lines in files.items():
        path = ROOT / f
        if not path.exists():
            continue
        text = path.read_text("utf-8-sig")
        if f.startswith("tests/"):
            found.update(re.findall(r"public class (\w+Tests)\b", text))
        elif f.startswith("src/Engine/"):
            owner = members(text)
            names.update(owner[n - 1] for n in lines if 0 < n <= len(owner))
            # 同一個檔管同一件事：用到檔裡其他函式的測試也算（型別名太常見，不算）
            siblings = set(owner) - {"", "GameState", "ZoneManager", "Zone", "GameObject", "SaveGame"}
            found.update(c for c, words in tests.items() if words & siblings)
        elif f.startswith("src/Game/"):
            screen.append(f)
        elif f.startswith("data/"):
            rows = text.splitlines()
            for n in lines:
                # 往上找這一行屬於哪一筆
                for i in range(min(n, len(rows)) - 1, -1, -1):
                    if m := re.search(r'<(?!part|tag|stat)\w+[^>]*\b(?:Name|Id)="([^"]+)"', rows[i]):
                        names.update(WORD.findall(m[1]))
                        break
    names.discard("")
    start, seen, layer = sorted(names), set(names), names
    for _ in range(LAYERS + 1):
        found.update(c for c, words in tests.items() if words & layer)
        if len(found) > MOST:
            return None, f"牽連到 {len(found)} 類以上"
        layer = {n for n, words in bodies.items() if n not in seen and words & layer}
        seen |= layer
    note = f"改到 {'、'.join(start[:8]) or '沒有引擎的函式'}{'…' if len(start) > 8 else ''}"
    if screen:
        note += f"；另有 {len(screen)} 個畫面檔沒有測試，要開遊戲看"
    return sorted(found), note


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    classes, why = pick(sys.argv[1] if len(sys.argv) > 1 else "HEAD")
    print(why)
    print("跑快的那一組" if classes is None else "\n".join(classes) or "沒有要跑的")
