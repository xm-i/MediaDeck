#!/usr/bin/env python3
"""CHANGELOG から、リリースに付ける更新内容を作る。

使い方:
    python tools/build-release-notes.py package v2.1.0 RELEASE_NOTE.md
    python tools/build-release-notes.py github v2.1.0 RELEASE_BODY.md

- package: 更新パッケージ（Velopack）に入れる更新内容。英語と日本語を併記する。
  v2.0.0 以前のアプリは日本語の更新内容をここからしか読めないため、日本語も残す。
- github: GitHub Releases の本文。ダウンロードのリンク、英語の更新内容、他の言語の CHANGELOG へのリンクの順に載せる。

「### English」「### 日本語」の見出しは、アプリ（ReleaseNotesLocalizer）とサイト（fetch-releases.mjs）が言語を分けるために使う。
リンクも「###」の見出しの下に置き、英語の更新内容に混ざらないようにする。
"""

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
REPOSITORY_URL = "https://github.com/xm-i/MediaDeck"
ENGLISH_CHANGELOG = "CHANGELOG.md"
JAPANESE_CHANGELOG = "docs/changelog/CHANGELOG.ja.md"

# ダウンロードのリンクに載せるファイル。名前は Velopack が packId とチャンネル（tools/installer/pack.ps1）から付ける
DOWNLOAD_FILES = {
    "Installer": "MediaDeck-win-{}-Setup.exe",
    "Portable (zip)": "MediaDeck-win-{}-Portable.zip",
}
ARCHITECTURES = {"x64": "x64", "ARM64": "arm64"}


def read_version_note(path: str, tag: str) -> str:
    """CHANGELOG の「## vX.Y.Z」の節を取り出す。言語の見出し（###）の下に置くため、見出しを 1 段下げる。"""
    collected: list[str] = []
    collecting = False
    for line in (ROOT / path).read_text(encoding="utf-8-sig").splitlines():
        heading = re.match(r"##\s+(\S+)", line)
        if heading:
            if collecting:
                break
            collecting = heading[1] == tag
        elif collecting:
            collected.append(re.sub(r"^(#{3,5}\s)", r"#\1", line))
    return "\n".join(collected).strip()


def build_language_section(heading: str, path: str, tag: str) -> str:
    """1 言語分の更新内容を、言語の見出しを付けて返す。その版が載っていなければ空文字を返す。"""
    note = read_version_note(path, tag)
    return f"### {heading}\n{note}" if note else ""


def build_download_links(tag: str) -> str:
    """その版のインストーラーとポータブル版を、直接ダウンロードするリンクを作る。"""
    lines = []
    for label, file_name in DOWNLOAD_FILES.items():
        links = [
            f"[{name}]({REPOSITORY_URL}/releases/download/{tag}/{file_name.format(architecture)})"
            for name, architecture in ARCHITECTURES.items()
        ]
        lines.append(f"- **{label}**: {' ・ '.join(links)}")
    return "\n".join(lines)


def build_changelog_links(tag: str) -> str:
    """英語版 CHANGELOG の先頭にある言語の切り替えリンクから、その版のタグの時点の各言語の CHANGELOG へのリンクを作る。"""
    changelog = (ROOT / ENGLISH_CHANGELOG).read_text(encoding="utf-8-sig")
    links = re.findall(r'<a href="(docs/changelog/CHANGELOG\.[^"]+\.md)">([^<]+)</a>', changelog)
    if not links:
        raise SystemExit(f"{ENGLISH_CHANGELOG} に他の言語へのリンクが見つかりません。")
    # GitHub の見出しのアンカーは、「v2.1.0」から記号を除いた「v210」になる
    anchor = tag.replace(".", "")
    return " ・ ".join(f"[{name}]({REPOSITORY_URL}/blob/{tag}/{path}#{anchor})" for path, name in links)


def main() -> None:
    if len(sys.argv) != 4 or sys.argv[1] not in ("package", "github"):
        raise SystemExit("使い方: python tools/build-release-notes.py <package|github> <タグ> <出力先>")
    kind, tag, output = sys.argv[1:]

    english = build_language_section("English", ENGLISH_CHANGELOG, tag)
    if kind == "package":
        sections = [english, build_language_section("日本語", JAPANESE_CHANGELOG, tag)]
    else:
        sections = [english, f"### Other languages\n{build_changelog_links(tag)}"] if english else []

    note = "\n\n".join(x for x in sections if x)
    if not note:
        print(f"No changelog entry found for {tag}, using default note.")
        note = f"Release {tag}"
    if kind == "github":
        # 言語の見出しがない本文は、アプリとサイトが全文を更新内容として表示する。リンクが混ざらないように見出しを付ける
        body = note if english else f"### English\n{note}"
        note = f"### Download\n{build_download_links(tag)}\n\n{body}"
    Path(output).write_text(note, encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()
