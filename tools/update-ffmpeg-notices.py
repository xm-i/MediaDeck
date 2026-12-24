#!/usr/bin/env python3
"""同梱する FFmpeg に静的リンクされているライブラリのライセンス表記（MediaDeck/Licenses/FFmpeg-components.txt）を作り直す。

FFmpeg-Builds の配布物には FFmpeg 本体の LICENSE.txt しか入っていないため、release.yml の ffmpeg_url が指す
リリースのビルドスクリプト（scripts.d）から、リンクされるライブラリの取得元とコミットを読み取り、そのコミットのライセンス文を集める。

使い方: python tools/update-ffmpeg-notices.py（FFmpeg の版を変えたあとに、リポジトリのルートで実行する）
必要なもの: Python 3.12 以降（標準ライブラリのみ）と cargo（rav1e と librsvg に入る Rust クレートの一覧に使う）
"""
import base64
import concurrent.futures
import io
import os
import pathlib
import re
import subprocess
import sys
import tarfile
import tempfile
import urllib.error
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parent.parent
OUTPUT = ROOT / "MediaDeck" / "Licenses" / "FFmpeg-components.txt"
BUILDS = "FFmpeg-Builds/FFmpeg-Builds"

GPL2, GPL3 = "GPL-2.0-or-later", "GPL-3.0-or-later"
LGPL2, LGPL21, LGPL3 = "LGPL-2.0-or-later", "LGPL-2.1-or-later", "LGPL-3.0-or-later"

# scripts.d のファイル名（先頭の番号と拡張子を除く）→（ライセンス, 著作権表示と条文を載せるファイル）。
# GPL / LGPL / MPL / Apache の条文は末尾に 1 回だけ載せるため、ファイルを書かない。
COMPONENTS = {
    "mingw-std-threads": ("BSD-2-Clause", ["LICENSE"]),
    "mingw": ("ZPL-2.1 and other permissive licenses", ["COPYING", "COPYING.MinGW-w64-runtime/COPYING.MinGW-w64-runtime.txt", "mingw-w64-libraries/winpthreads/COPYING"]),
    "libiconv": (LGPL21, []),
    "zlib": ("Zlib", ["LICENSE"]),
    "fftw3": (GPL2, []),
    "fribidi": (LGPL21, []),
    "gmp": (f"{LGPL3} OR {GPL2}", []),
    "libogg": ("BSD-3-Clause", ["COPYING"]),
    "libpng": ("libpng-2.0", ["LICENSE.md"]),
    "libxml2": ("MIT", ["Copyright"]),
    "openssl": ("Apache-2.0", []),
    "xz": ("0BSD", []),
    "brotli": ("MIT", ["LICENSE"]),
    "freetype": (f"FTL OR {GPL2}", ["docs/FTL.TXT"]),
    "fontconfig": ("HPND-sell-variant and other permissive licenses", ["COPYING"]),
    "harfbuzz": ("MIT-Modern-Variant", ["COPYING"]),
    "lcms2": ("MIT", ["LICENSE"]),
    "libffi": ("MIT", ["LICENSE"]),
    "libsamplerate": ("BSD-2-Clause", ["COPYING"]),
    "libudfread": (LGPL21, []),
    "libunibreak": ("Zlib", ["LICENCE"]),
    "libvorbis": ("BSD-3-Clause", ["COPYING"]),
    "opencl": ("Apache-2.0", []),
    "pcre2": ("BSD-3-Clause", ["LICENCE.md"]),
    "pixman": ("MIT", ["COPYING"]),
    "vmaf": ("BSD-2-Clause-Patent", ["LICENSE"]),
    "xxhash": ("BSD-2-Clause", ["LICENSE"]),
    "zstd": ("BSD-3-Clause OR GPL-2.0-only", ["LICENSE"]),
    "vulkan-headers": ("Apache-2.0 OR MIT", []),
    "vulkan-loader": ("MIT", ["LICENSE"]),
    "shaderc": ("Apache-2.0 (includes glslang and SPIRV-Tools)", ["third_party/LICENSE.glslang"]),
    "spirv-cross": ("Apache-2.0 OR MIT", []),
    "spirv-headers": ("MIT", ["LICENSE"]),
    "amf": ("MIT", ["LICENSE.txt"]),
    "aom": ("BSD-2-Clause", ["LICENSE", "PATENTS"]),
    "avisynth": (f"{GPL2} with an exception for the C interface", []),
    "chromaprint": (f"MIT and {LGPL21}", ["LICENSE.md"]),
    "dav1d": ("BSD-2-Clause", ["COPYING"]),
    "davs2": (GPL2, []),
    "libdvdcss": (GPL2, []),
    "libdvdread": (GPL2, []),
    "libdvdnav": (GPL2, []),
    "ffnvcodec": ("MIT", ["include/ffnvcodec/nvEncodeAPI.h"]),
    "frei0r": (GPL2, []),
    "gme": (LGPL21, []),
    "kvazaar": ("BSD-3-Clause", ["LICENSE"]),
    "lcevcdec": ("BSD-3-Clause-Clear", ["LICENSE.md", "COPYING"]),
    "libaribb24": (LGPL3, []),
    "libaribcaption": ("MIT", ["LICENSE"]),
    "libass": ("ISC", ["COPYING"]),
    "libbluray": (LGPL21, []),
    "libjxl": ("BSD-3-Clause (includes Highway, Apache-2.0 OR BSD-3-Clause)", ["LICENSE", "PATENTS"]),
    "libmp3lame": (LGPL2, []),
    "libopus": ("BSD-3-Clause", ["COPYING"]),
    "libplacebo": (LGPL21, []),
    "mbedtls": (f"Apache-2.0 OR {GPL2}", []),
    "librist": ("BSD-2-Clause", ["COPYING"]),
    "glib": (LGPL21, []),
    "cairo": ("LGPL-2.1-only OR MPL-1.1", []),
    "pango": (LGPL2, []),
    "librsvg": (f"{LGPL21} (includes the Rust crates listed below)", []),
    "libssh": (LGPL21, []),
    "libtheora": ("BSD-3-Clause", ["COPYING", "LICENSE"]),
    "libvpx": ("BSD-3-Clause", ["LICENSE", "PATENTS"]),
    "libwebp": ("BSD-3-Clause", ["COPYING", "PATENTS"]),
    "libzmq": ("MPL-2.0", []),
    "lv2": ("ISC", ["COPYING"]),
    "serd": ("ISC", ["COPYING"]),
    "zix": ("ISC", ["COPYING"]),
    "sord": ("ISC", ["COPYING"]),
    "sratom": ("ISC", ["COPYING"]),
    "lilv": ("ISC", ["COPYING"]),
    "onevpl": ("MIT", ["LICENSE"]),
    "openal": (f"{LGPL2} (includes PFFFT, fmt and GSL)", ["LICENSE-pffft", "LICENSE.BSD-3-Clause.txt", "fmt-11.2.0/LICENSE", "gsl/LICENSE"]),
    "openapv": ("BSD-3-Clause", ["LICENSE"]),
    "opencore-amr": ("Apache-2.0", []),
    "openh264": ("BSD-2-Clause", ["LICENSE"]),
    "openjpeg": ("BSD-2-Clause", ["LICENSE"]),
    "openmpt": ("BSD-3-Clause", ["LICENSE"]),
    "rav1e": ("BSD-2-Clause (includes the Rust crates listed below)", ["LICENSE", "PATENTS"]),
    "rubberband": (GPL2, []),
    "sdl": ("Zlib", ["LICENSE.txt"]),
    "snappy": ("BSD-3-Clause", ["COPYING"]),
    "soxr": (LGPL21, []),
    "srt": ("MPL-2.0", []),
    "svtav1": ("BSD-3-Clause-Clear", ["LICENSE.md", "LICENSE-BSD2.md", "PATENTS.md"]),
    "twolame": (LGPL21, []),
    "uavs3d": ("BSD-3-Clause", ["COPYING"]),
    "libva": ("MIT", ["COPYING"]),
    "vapoursynth": (LGPL21, []),
    "vidstab": (LGPL21, []),
    "vvenc": ("BSD-3-Clause-Clear", ["LICENSE.txt"]),
    "x264": (GPL2, []),
    "x265": (GPL2, []),
    "xavs2": (GPL2, []),
    "xvid": (GPL2, []),
    "zimg": ("WTFPL", []),
    "zvbi": (f"{LGPL2} and other compatible licenses", ["COPYING.md"]),
}

# Windows の gpl-shared 9.0 ビルドにはリンクされないもの（Linux 専用、nonfree 専用、9.0 より後で有効になる libcurl とその依存）
NOT_LINKED = {
    "base", "finalize", "enable", "final", "schannel", "rustdedup", "xorg-macros", "pulseaudio", "libpciaccess", "libdrm",
    "fdk-aac", "whisper", "libcurl", "libpsl", "nghttp2", "nghttp3", "ngtcp2",
}

# 取得元のホストに届かないときに使う GitHub のミラーと、同じコミットがあるかどうか（ないものは既定ブランチのライセンス文を使う）
MIRRORS = {
    "gitlab.freedesktop.org/freetype/freetype": ("freetype/freetype", True),
    "gitlab.freedesktop.org/fontconfig/fontconfig": ("ImageMagick/fontconfig", False),
    "gitlab.freedesktop.org/pixman/pixman": ("ImageMagick/pixman", False),
    "code.videolan.org/videolan/dav1d": ("videolan/dav1d", True),
    "aomedia.googlesource.com/aom": ("ImageMagick/aom", False),
    "chromium.googlesource.com/webm/libvpx": ("webmproject/libvpx", True),
    "chromium.googlesource.com/webm/libwebp": ("webmproject/libwebp", True),
    "gitlab.com/AOMediaCodec/SVT-AV1": ("AOMediaCodec/SVT-AV1", True),
}

# 末尾に 1 回だけ載せる条文。GPLv3 は同じフォルダーの LICENSE.txt にある
SHARED_TEXTS = [
    ("GNU General Public License, version 2", "gmp", "COPYINGv2"),
    ("GNU Lesser General Public License, version 3", "gmp", "COPYING.LESSERv3"),
    ("GNU Lesser General Public License, version 2.1", "fribidi", "COPYING"),
    ("GNU Library General Public License, version 2", "openal", "COPYING"),
    ("Mozilla Public License, version 2.0", "srt", "LICENSE"),
    ("Apache License, version 2.0", "openssl", "LICENSE.txt"),
]


def download(url: str) -> bytes:
    """URL の内容を取得する。"""
    with urllib.request.urlopen(url, timeout=60) as response:
        return response.read()


def decode(data: bytes) -> str:
    """文字コードと改行をそろえた文字列にする。古いファイルには Latin-1 のものがある。"""
    try:
        text = data.decode("utf-8-sig")
    except UnicodeDecodeError:
        text = data.decode("latin-1")
    return text.replace("\r\n", "\n").strip("\n")


def is_googlesource(repository: str) -> bool:
    """取得元が googlesource.com のサブドメイン（aomedia、chromium など）かどうかを、ホスト名だけで判定する。"""
    return repository.partition("/")[0].endswith(".googlesource.com")


def raw_url(repository: str, commit: str, path: str) -> str:
    """リポジトリの種類に応じて、あるコミットのファイルをそのまま返す URL を作る。"""
    host, _, name = repository.partition("/")
    if host == "github.com":
        return f"https://raw.githubusercontent.com/{name}/{commit}/{path}"
    if is_googlesource(repository):
        return f"https://{repository}/+/{commit}/{path}?format=TEXT"
    if host == "git.code.sf.net":
        return f"https://sourceforge.net/{name}/ci/{commit}/tree/{path}?format=raw"
    return f"https://{repository}/-/raw/{commit}/{path}"


def fetch_text(repository: str, commit: str, path: str) -> str:
    """ライセンスのファイルを取得する。取得元に届かないときはミラーを使う。"""
    try:
        data = download(raw_url(repository, commit, path))
        if is_googlesource(repository):
            data = base64.b64decode(data)
    except (urllib.error.URLError, OSError):
        if repository not in MIRRORS:
            raise
        mirror, has_commit = MIRRORS[repository]
        if not has_commit:
            print(f"警告: {repository} に届かないため、{mirror} の {path} を使います（版が違う場合があります）。", file=sys.stderr)
        data = download(raw_url(f"github.com/{mirror}", commit if has_commit else "HEAD", path))
    text = decode(data)
    return text[: text.index("*/") + 2] if path.endswith(".h") else text


def read_release() -> tuple[str, str]:
    """release.yml から、FFmpeg-Builds のリリースのタグと FFmpeg の版を読み取る。"""
    workflow = (ROOT / ".github" / "workflows" / "release.yml").read_text(encoding="utf-8")
    match = re.search(r"releases/download/([^/]+)/ffmpeg-(n[\w.]+(?:-\d+-g[0-9a-f]+)?)-win64-gpl-shared-", workflow)
    if not match:
        sys.exit("release.yml に FFmpeg-Builds の win64-gpl-shared の ffmpeg_url が見つかりません。")
    return match.group(1), match.group(2)


def read_components(tag: str) -> list[dict]:
    """そのリリースのビルドスクリプトから、リンクされるライブラリの取得元とコミットを読み取る。"""
    components = []
    archive = download(f"https://codeload.github.com/{BUILDS}/tar.gz/refs/tags/{tag}")
    with tarfile.open(fileobj=io.BytesIO(archive)) as tar:
        for member in sorted(tar.getmembers(), key=lambda x: x.name):
            path = member.name.partition("/")[2]
            if not (member.isfile() and re.fullmatch(r"scripts\.d/.+\.sh", path)) or "/45-x11/" in path:
                continue
            name = re.sub(r"^(\d+|zz)-", "", os.path.basename(path)[:-3])
            if name in NOT_LINKED or any(x["name"] == name for x in components):
                continue
            if name not in COMPONENTS:
                sys.exit(f"{path} のライセンスが COMPONENTS にありません。リンクされるかどうかとライセンスを確認して追加してください。")
            script = tar.extractfile(member).read().decode("utf-8")
            values = dict(re.findall(r'^SCRIPT_(\w+)="([^"]*)"', script, re.MULTILINE))
            repository = values["REPO"].removeprefix("https://").removesuffix(".git")
            components.append({
                "name": name,
                "repository": repository,
                "commit": values.get("COMMIT") or f"r{values['REV']}",
                "x64_only": bool(re.search(r"\$TARGET == (winarm64|\*arm64) \]\] && return -1|\$TARGET != winarm\* \]\] \|\| return -1", script)),
            })
    unused = set(COMPONENTS) - {x["name"] for x in components}
    if unused:
        sys.exit(f"COMPONENTS にあるのにビルドスクリプトにないもの: {sorted(unused)}")
    return components


def read_crates(component: dict, package: list[str], work: pathlib.Path) -> dict[str, tuple[str, pathlib.Path]]:
    """Rust で書かれたライブラリに入るクレートの、名前と版・ライセンス・展開先を返す。"""
    name = component["repository"].partition("/")[2]
    with tarfile.open(fileobj=io.BytesIO(download(f"https://codeload.github.com/{name}/tar.gz/{component['commit']}"))) as tar:
        tar.extractall(work, filter="data")
    source = next(work.glob(f"{name.split('/')[1]}-*"))
    result = subprocess.run(
        ["cargo", "tree", "--locked", *package, "--target", "x86_64-pc-windows-gnu", "--edges", "normal", "--prefix", "none", "--format", "{p}|{l}"],
        cwd=source, env={**os.environ, "CARGO_HOME": str(work / "cargo")}, check=True, capture_output=True, text=True)
    crates = {}
    for line in result.stdout.splitlines():
        # 「名前 v版|ライセンス」の形で、2 回目以降に出たクレートは末尾に (*) が付く
        crate, _, license_name = line.removesuffix(" (*)").partition("|")
        match = re.fullmatch(r"(\S+) v(\S+)(?: \(proc-macro\))?", crate)
        if match:  # ビルド中だけ使う手続きマクロも、数が少ないため区別せずに載せる
            key = f"{match.group(1)} {match.group(2)}"
            directory = next((work / "cargo" / "registry" / "src").glob(f"*/{match.group(1)}-{match.group(2)}"))
            crates[key] = (license_name, directory)
    return crates


def describe_crates(crates: dict[str, tuple[str, pathlib.Path]]) -> tuple[list[str], list[str]]:
    """クレートの一覧と、条文を載せる必要があるもののライセンス文（同じ文はまとめる）を返す。"""
    rows, texts = [], {}
    for key, (license_name, directory) in sorted(crates.items()):
        rows.append(f"  {key} - {license_name}")
        if "Apache-2.0" in license_name and " AND " not in license_name or license_name in ("MPL-2.0", LGPL21):
            continue  # Apache-2.0 を選べるものと、条文を末尾に載せるもの
        files = sorted(x for x in directory.iterdir() if x.is_file() and re.match(r"(licen[sc]e|copying|unlicense)", x.name, re.IGNORECASE) and "apache" not in x.name.lower())
        if not files:
            print(f"警告: クレート {key} にライセンスのファイルがありません。", file=sys.stderr)
        for file in files:
            texts.setdefault(decode(file.read_bytes()), []).append(key)
    return rows, [f"{', '.join(dict.fromkeys(keys))}\n\n{text}" for text, keys in texts.items()]


def main() -> None:
    """ライセンス表記を集めて書き出す。"""
    tag, version = read_release()
    components = read_components(tag)
    by_name = {x["name"]: x for x in components}

    requests = [(x, path) for x in components for path in COMPONENTS[x["name"]][1]] + [(by_name[name], path) for _, name, path in SHARED_TEXTS]
    texts = {}
    with concurrent.futures.ThreadPoolExecutor(8) as executor:
        futures = {executor.submit(fetch_text, x["repository"], x["commit"], path): (x["name"], path) for x, path in requests}
        for future, key in futures.items():
            try:
                texts[key] = future.result()
            except (urllib.error.URLError, OSError) as error:
                print(f"警告: {key[0]} の {key[1]} を取得できませんでした（{error}）。", file=sys.stderr)

    with tempfile.TemporaryDirectory() as directory:
        work = pathlib.Path(directory)
        crates = {
            **read_crates(by_name["rav1e"], [], work / "rav1e"),
            **read_crates(by_name["librsvg"], ["--package", "librsvg-c", "--features", "avif"], work / "librsvg"),
        }
        crate_rows, crate_texts = describe_crates(crates)

    commit = version.rpartition("-g")[2]
    line = "=" * 80
    out = [
        "FFmpeg components / FFmpeg に含まれるライブラリ",
        line,
        "",
        f"MediaDeck ships FFmpeg {version} under GPL-3.0-or-later. The full text of the GNU General Public",
        "License, version 3 is in LICENSE.txt in this folder. The binaries are the win64-gpl-shared and",
        f"winarm64-gpl-shared builds of FFmpeg-Builds, release {tag}, unmodified.",
        "",
        "Source code",
        f"  FFmpeg:        https://github.com/FFmpeg/FFmpeg/tree/{commit}",
        f"  Build scripts: https://github.com/{BUILDS}/tree/{tag}",
        "  Libraries:     the repository and the commit listed below",
        "",
        "This file is generated by tools/update-ffmpeg-notices.py from those build scripts.",
        "",
        "Libraries linked into the FFmpeg binaries",
        line,
        "",
    ]
    for x in components:
        note = " (x64 build only)" if x["x64_only"] else ""
        out += [f"{x['name']}{note}", f"  License: {COMPONENTS[x['name']][0]}", f"  Source:  https://{x['repository']} @ {x['commit']}"]
    out += [
        "GCC runtime libraries (libgcc, libstdc++, libgomp)",
        f"  License: {GPL3} WITH GCC-exception-3.1",
        "  Source:  https://gcc.gnu.org/",
        "Rust standard library",
        "  License: MIT OR Apache-2.0",
        "  Source:  https://github.com/rust-lang/rust",
        "",
        "Rust crates linked into librsvg and rav1e (sources: https://crates.io/)",
        line,
        "",
        *crate_rows,
        "",
    ]
    for x in components:
        for path in COMPONENTS[x["name"]][1]:
            text = texts.get((x["name"], path), f"See {raw_url(x['repository'], x['commit'], path)}")
            out += [line, f"{x['name']}: {path}", line, "", text, ""]
    for text in crate_texts:
        heading, _, body = text.partition("\n\n")
        out += [line, f"Rust crates: {heading}", line, "", body, ""]
    for title, name, path in SHARED_TEXTS:
        out += [line, title, line, "", texts[(name, path)], ""]
    OUTPUT.parent.mkdir(exist_ok=True)
    OUTPUT.write_text("\n".join(x.rstrip() for x in "\n".join(out).split("\n")).rstrip("\n") + "\n", encoding="utf-8", newline="\n")
    print(f"{OUTPUT.relative_to(ROOT)} を書き出しました（ライブラリ {len(components)} 件、Rust クレート {len(crates)} 件）。")


if __name__ == "__main__":
    main()
