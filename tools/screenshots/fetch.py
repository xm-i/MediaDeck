#!/usr/bin/env python3
"""CI の「Screenshots」で撮った画面の画像を、実行結果のログから取り出す。

Artifacts をダウンロードできない環境（クラウドで動く AI アシスタント）でも、画像を見られるようにするためのもの。

使い方: python tools/screenshots/fetch.py <PR の番号 | ブランチ名> [保存先のフォルダー]
        保存先を省略すると、一時フォルダーに保存して場所を表示する。
必要なもの: Python 3.12 以降（標準ライブラリのみ）と gh（ログイン済みのもの）
"""
import base64
import json
import pathlib
import re
import subprocess
import sys
import tempfile

LINE = re.compile(r"^\S+ SCREENSHOT (\S+) (\d+) (\S+)$")
# 画面やテーマを指定して撮ったときに、take.ps1 が書き出す
SCOPE = re.compile(r"^\S+ SCREENSHOT-SCOPE (.+)$")


def gh(*args: str) -> str:
    return subprocess.run(["gh", "api", *args], check=True, capture_output=True, text=True, encoding="utf-8").stdout


def get(path: str, *options: str) -> str:
    return gh(f"repos/{{owner}}/{{repo}}/{path}", *options)


def log_options() -> list[str]:
    """新しい gh は、制御文字を含むログをこの指定なしでは出力しない。古い gh にはこの指定がないため、あるときだけ付ける。"""
    option = "--allow-escape-sequences"
    return [option] if option in gh("--help") else []


def main() -> None:
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    target = sys.argv[1]
    branch = json.loads(get(f"pulls/{target}"))["head"]["ref"] if target.isdecimal() else target
    runs = json.loads(get(f"actions/workflows/screenshots.yml/runs?branch={branch}&per_page=1"))["workflow_runs"]
    if not runs:
        sys.exit(f"{branch} では撮影が実行されていません。")
    run = runs[0]
    print(f"{run['html_url']}（{run['head_sha'][:8]}, {run['status']}, {run['conclusion']}）")
    if run["status"] != "completed":
        sys.exit("撮影がまだ終わっていません。")

    output = pathlib.Path(sys.argv[2] if len(sys.argv) == 3 else tempfile.mkdtemp(prefix="mediadeck-screenshots-"))
    output.mkdir(parents=True, exist_ok=True)
    pictures: dict[str, tuple[int, list[str]]] = {}
    scope = None
    options = log_options()
    for job in json.loads(get(f"actions/runs/{run['id']}/jobs"))["jobs"]:
        for line in get(f"actions/jobs/{job['id']}/logs", *options).splitlines():
            if match := LINE.match(line):
                pictures.setdefault(match[1], (int(match[2]), []))[1].append(match[3])
            elif match := SCOPE.match(line):
                scope = match[1]
    for name, (length, parts) in pictures.items():
        text = "".join(parts)
        if len(text) != length:
            sys.exit(f"{name} がログの途中で切れています。")
        (output / pathlib.PurePath(name).name).write_bytes(base64.b64decode(text))
    print(f"{len(pictures)} 枚を {output} に保存しました。")
    if scope:
        print(f"一部だけの撮影です（{scope}）。ほかの画面は、この実行では確かめていません。")


if __name__ == "__main__":
    main()
