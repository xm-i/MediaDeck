#!/usr/bin/env python3
"""画面の撮影（.github/workflows/screenshots.yml）で使う、見本のライブラリーを用意する。

リポジトリの CI の結果は誰でも見られるため、画像や動画はすべて FFmpeg で描いて作り、ほかの人の著作物は使わない。

使い方（take.ps1 が順に呼び出す）:
  python prepare.py media <作業フォルダー> <ffmpeg>   見本のファイルと、最初にそれを取り込むための設定を作る
  python prepare.py wait  <作業フォルダー>            アプリが取り込みを終えるまで待つ
  python prepare.py seed  <作業フォルダー>            取り込んだファイルに評価・タグ・アルバムを付ける
  python prepare.py state <作業フォルダー> <light|dark>  撮影する画面の状態（テーマとタブ）を作る
  python prepare.py history <作業フォルダー>          「履歴」に、一度に読み込む数より多いファイルを足す
  python prepare.py programs <作業フォルダー> <light|dark>  state と同じ状態に、外部プログラムの登録を加える
  python prepare.py filters <作業フォルダー> <light|dark>  state と同じ状態に、フィルターの登録を加える
  python prepare.py moved <作業フォルダー> <light|dark>  データの保存先が変わり、設定が前の保存先（前の保存先フォルダー）を指したままの状態を作る
  python prepare.py cloud <作業フォルダー> <light|dark> [数]  クラウドのみのファイルを見る状態を作る。数を付けると、その数だけファイルを置き、起動したときに取り込む設定にする
  python prepare.py cloud-wait <作業フォルダー> <数>  cloud で置いたファイルを、アプリが取り込み終えるまで待つ
必要なもの: Python 3.12 以降（標準ライブラリのみ）
"""
import json
import pathlib
import shutil
import sqlite3
import subprocess
import sys
import time
import uuid
import zipfile
import zlib

LANGUAGE = "ja-JP"
THEMES = {"light": 1, "dark": 2, "contrast": 2}
WINDOW = {"X": 200, "Y": 60, "Width": 1440, "Height": 900, "Scale": 1.0, "IsMaximized": False}

# ファイルの場所 →（FFmpeg の描画方法, 評価, タグ）。
# gradients の座標は、画像の大きさ以上にすると毎回ランダムな値になるため、必ず内側の値にする
IMAGES = {
    "風景/朝焼け.jpg": ("gradients=s=1600x1000:n=3:c0=0x2b5876:c1=0xff7e5f:c2=0xfeb47b:x0=800:y0=0:x1=800:y1=999", 5, ["空", "暖色"]),
    "風景/夜空.jpg": ("gradients=s=1600x1000:n=2:t=radial:c0=0x4b6cb7:c1=0x0b1026:x0=1100:y0=300:x1=1599:y1=999", 4, ["空", "寒色"]),
    "風景/海.png": ("gradients=s=1280x960:n=3:c0=0x89f7fe:c1=0x2193b0:c2=0x134e5e:x0=640:y0=0:x1=640:y1=959", 3, ["海", "寒色"]),
    "風景/パノラマ.jpg": ("gradients=s=3000x700:n=4:c0=0x134e5e:c1=0x71b280:c2=0xf6d365:c3=0xfda085:x0=0:y0=350:x1=2999:y1=350", 0, ["山"]),
    "風景/一覧やカードで長い名前がどこで省略されるかを確かめるための画像_2026年12月24日.jpg": ("gradients=s=1920x1080:n=3:t=circular:c0=0xf6d365:c1=0xfda085:c2=0x6a3093:x0=960:y0=540:x1=0:y1=0", 0, []),
    "図形/フラクタル（縦長）.png": ("mandelbrot=s=1000x1500:start_scale=0.6:end_scale=0.6", 5, ["図形", "寒色"]),
    "図形/三角形.png": ("sierpinski=s=1200x1200:type=triangle:seed=1", 2, ["図形"]),
    "図形/渦.png": ("gradients=s=1200x900:n=4:t=spiral:c0=0xee9ca7:c1=0x6a3093:c2=0x2193b0:c3=0xf6d365:x0=600:y0=450:x1=1199:y1=899", 1, ["図形", "暖色"]),
    "図形/小さい画像.png": ("testsrc2=s=96x96", 0, []),
    # 背景が透明な画像。左から、黒い線の円・塗りが半透明の円・白い線の円
    "図形/ロゴ（背景が透明）.png": ("color=c=black:s=1200x600,format=rgba,geq=r='if(gt(X,800),255,if(gt(X,400),255*lt(hypot(X-600,Y-300),150),0))':g='if(gt(X,800),255,0)':b='if(gt(X,800),255,0)':a='if(lt(abs(hypot(mod(X,400)-200,Y-300)-160),10),255,if(between(X,400,799),128*lt(hypot(X-600,Y-300),150),0))'", 0, ["図形"]),
}
# PNG のテキストチャンク（キー → 値）。画像生成ソフトの書き込みをまねて、詳細ペインで省略される長い値・改行の多い値と、ダイアログでも途中までしか表示されない巨大な値を入れる
PNG_TEXTS = {
    # 書庫の 3 ページ目になり、ビューアーの「ページの情報」に出る
    "風景/海.png": {
        "Title": "海",
        "Author": "見本の撮影者",
        "Software": "見本の画像生成ソフト",
        "Creation Time": "2026-01-15 09:30",
        "Description": "沖に向かって少しずつ色が濃くなる海。" * 10,
        "Comment": "\n".join(f"{line} 行目のメモ" for line in range(1, 21)),
    },
    "図形/小さい画像.png": {
        "Software": "見本の画像生成ソフト",
        "parameters": "夕焼けの海辺に立つ灯台、水彩画のような淡い色、細部まで描き込まれた背景、遠くに見える帆船、" * 6 + "\nNegative prompt: 文字, 枠線, ぼやけた輪郭\nSteps: 28, Sampler: Euler a, CFG scale: 7, Seed: 1234567890, Size: 96x96",
        "notes": "\n".join(f"{line} 行目のメモ" for line in range(1, 21)),
        "workflow": json.dumps({"nodes": [{"id": node, "type": "KSampler", "pos": [node * 10, node * 20], "widgets_values": [node * 1234567, "randomize", 28, 7.0, "euler", "normal", 1.0]} for node in range(1500)]}),
    },
}
VIDEOS = {
    "動画/テスト映像.mp4": ("testsrc2=s=640x360:r=30:d=12", 4, ["動きのあるもの"]),
    "動画/縦の動画.mp4": ("mandelbrot=s=360x640:r=30:start_scale=2:end_scale=0.5:end_pts=240,trim=duration=8", 0, ["動きのあるもの", "図形"]),
}
DUPLICATES = {"図形/三角形のコピー.png": "図形/三角形.png"}
TRANSPARENT_IMAGE = "図形/ロゴ（背景が透明）.png"
# 一覧の先頭に並び、スクロールしなくても選べるフォルダー名にする
PDF = "PDF・書庫/説明書.pdf"
ARCHIVE = "PDF・書庫/画像セット.zip"

# ほかのソフトで付けた評価とキーワード。画像の横の .xmp ファイルに書いておき、「評価とキーワードの取り込み」の画面で使う。
# ファイル →（評価, キーワード）。「|」で区切ると、親子のキーワードになる。今あるタグを使うもの、新しく作るもの、複数のタグに当てはまるもの、もう評価してあるファイルを入れる
ANNOTATIONS = {
    "風景/パノラマ.jpg": (3, ["山", "海", "旅行", "CAT"]),
    "図形/小さい画像.png": (4, ["場所|日本|東京", "旅行"]),
    "風景/夜空.jpg": (5, ["CAT", "場所|日本|一覧で長いキーワードがどこで省略されるかを確かめるためのとても長いキーワード"]),
}

# カテゴリ → タグ。「その他」とカテゴリの数は、一覧がスクロールする長さにするためのもの
TAGS = {
    "場所": ["海", "山", "空"],
    "色": ["暖色", "寒色"],
    "内容": ["図形", "動きのあるもの"],
    "その他": [f"見本のタグ {i:02}" for i in range(1, 31)],
    "動物": ["猫", "ネコ", "黒猫", "三毛猫"],
    **{f"見本のカテゴリ {i:02}": [] for i in range(1, 21)},
}
# 同じ意味のタグを 2 つ作ってしまったときの見本。タグの統合の画面で「ネコ」を「猫」に統合する。
# タグ →（読み, 説明, 親タグ, エイリアス, ファイル）
SAME_MEANING_TAGS = {
    "猫": ("", "", None, [("にゃんこ", "")], ["図形/渦.png", "風景/パノラマ.jpg"]),
    "ネコ": ("ねこ", "近所の猫の写真", None, [("CAT", "きゃっと")], ["図形/渦.png", "図形/小さい画像.png", "図形/三角形のコピー.png"]),
    "黒猫": ("", "", "猫", [], []),
    "三毛猫": ("", "", "ネコ", [("CAT", "")], []),
}
# 撮影日。カレンダーに、写真のある日・複数ある日・別の月や年が出るようにする（ほかのファイルは撮影日時なし）
TAKEN_DATES = {
    "風景/朝焼け.jpg": "2026-01-03", "風景/夜空.jpg": "2026-01-03", "風景/海.png": "2026-01-12", "風景/パノラマ.jpg": "2026-01-15",
    "図形/フラクタル（縦長）.png": "2026-01-23", "図形/渦.png": "2025-11-08", "図形/三角形.png": "2024-05-05",
}
# 最後に開いた日時。左ペインの「履歴」に、新しい順に並ぶ
VIEWED_TIMES = {
    "風景/朝焼け.jpg": "2026-01-14 21:05:00", "動画/テスト映像.mp4": "2026-01-14 20:48:00", "図形/渦.png": "2026-01-12 08:30:00", "PDF・書庫/説明書.pdf": "2025-12-28 13:15:00",
    "風景/一覧やカードで長い名前がどこで省略されるかを確かめるための画像_2026年12月24日.jpg": "2025-12-28 13:10:00", "風景/海.png": "2025-11-03 09:00:00",
}
FAVORITES = ["風景/朝焼け.jpg", "図形/フラクタル（縦長）.png"]
# 「履歴」を下までスクロールする画面で足すファイルの数。一度に読み込む数（500 件）より多くする
HISTORY_COUNT = 600
ALBUMS = {"お気に入り": ["風景/朝焼け.jpg", "図形/フラクタル（縦長）.png"], "旅行/2026年": ["風景/海.png"]}

# 撮影する画面ごとのタブ。take.ps1 が表示名で選ぶ
VIEWERS = {"grid": 0, "list": 1, "detail": 2, "calendar": 4}
REPOSITORIES = {"folder": 0, "album": 1, "tag": 2, "history": 3}
# 狭くした左ペイン。中の文字が切れずに読めるかを確かめる
NARROW_PANE = 180
GROUP_BY_MEDIA_TYPE = 5
# カスタムプロパティの名前 →（値の種類, 複数の値を入れるか, 最小, 最大, 選択肢, ファイルごとの値）。種類の番号は CustomPropertyValueType と同じ
TEXT, NUMBER, DATE, BOOLEAN, CHOICE = range(5)
CUSTOM_PROPERTIES = {
    "作者": (TEXT, True, None, None, [], {"図形/フラクタル（縦長）.png": ["見本の作者 A", "見本の作者 B"], "図形/三角形.png": ["見本の作者 A"]}),
    "価格": (NUMBER, False, 0, 10000, [], {"図形/フラクタル（縦長）.png": [1200], "図形/三角形.png": [800], "風景/海.png": [500]}),
    "購入日": (DATE, False, None, None, [], {"図形/フラクタル（縦長）.png": ["2026-01-10"], "動画/テスト映像.mp4": ["2026-02-01"]}),
    "用途": (CHOICE, True, None, None, ["壁紙", "印刷", "SNS"], {"図形/フラクタル（縦長）.png": ["壁紙", "印刷"], "図形/三角形.png": ["壁紙"]}),
    "整理済み": (BOOLEAN, False, None, None, [], {"図形/フラクタル（縦長）.png": [1]}),
}
# 値がなくても入力欄を出すメディアの種類（2 = 動画、4 = PDF の和。CustomPropertyMediaTypes と同じ）。画像を選んだほかの画面が変わらないように、画像は選ばない
INPUT_MEDIA_TYPES = {"作者": 6, "用途": 2}
# 値を入れられないようにしたメディアの種類（2 = 動画）。動画には、使えなくする前に入れた値が残っていることにする
UNAVAILABLE_MEDIA_TYPES = {"購入日": 2}
# 外部プログラムの登録。メディアの種類（1 = 動画、2 = PDF）, 名前, 既定かどうか, 実行方法（0 = 外部プログラム、1 = MediaDeck 内）。
# 撮るのは右クリックメニューだけで、起動はしない。既定のものがメニューの先頭に出ることが分かるように、動画では最後に登録する
PROGRAMS = [(1, "VLC", False, 0), (1, "", False, 1), (1, "", False, 0), (1, "mpv", True, 0), (2, "SumatraPDF", True, 0)]
# フィルターの登録。名前, ルール。2 つ目は長い名前と要約が省略されるもの、3 つ目は名前もルールもないもの。残りは、一覧がスクロールする長さにするためのもの
FILTERS = [
    ("高評価の画像", [{"___Type": "rate", "Rate": 4, "SearchType": 1}, {"___Type": "mediaType", "MediaType": 0}]),
    ("一覧やボタンで長い名前がどこで省略されるかを確かめるためのフィルター", [{"___Type": "filePath", "Text": "途中で省略されるくらい長いフォルダーの名前", "SearchType": 1}]),
    ("", []),
    *[(f"見本のフィルター {i:02}", [{"___Type": "rate", "Rate": 0, "SearchType": 1}]) for i in range(1, 10)],
]
# クラウドのみのファイルの見本。「クラウド」フォルダーに置く名前 → 元のファイル。中身をなくすのは take.ps1 で行う。
# 1 つ目だけは、中身のあるうちに取り込んでおき、サムネイルがあるファイルとして使う
CLOUD_FILES = {"読み込み済みの写真.jpg": "風景/朝焼け.jpg", "まだ読み込んでいない写真.png": "風景/海.png", "まだ読み込んでいない動画.mp4": "動画/テスト映像.mp4"}
CLOUD_CONDITIONS = [{"___Type": "word", "Word": "クラウド"}]
CLOUD_TABS = {
    "クラウド": {"conditions": CLOUD_CONDITIONS},
    "クラウドのリスト": {"viewer": "list", "conditions": CLOUD_CONDITIONS},
    "クラウドの詳細": {"viewer": "detail", "conditions": CLOUD_CONDITIONS},
}
TABS = {
    "グリッド": {},
    "グループ": {"group": GROUP_BY_MEDIA_TYPE},
    "リスト": {"viewer": "list"},
    "詳細": {"viewer": "detail"},
    "タグ": {"repository": "tag"},
    "アルバム": {"repository": "album", "left_width": NARROW_PANE},
    # 中央の一覧にないファイルも履歴から選べることが分かるように、履歴のファイルの一部だけが出る条件にする
    "履歴": {"repository": "history", "conditions": [{"___Type": "word", "Word": "風景"}]},
    "左右を隠す": {"panes": False},
    "カレンダー": {"viewer": "calendar"},
}


def write_pdf(path: pathlib.Path) -> None:
    """文字だけの 3 ページの PDF を作る。"""
    pages = 3
    objects = [
        "<< /Type /Catalog /Pages 2 0 R >>",
        f"<< /Type /Pages /Count {pages} /Kids [{' '.join(f'{4 + i * 2} 0 R' for i in range(pages))}] >>",
        "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>",
    ]
    for page in range(1, pages + 1):
        text = f"0.13 0.31 0.37 rg 0 700 595 142 re f 1 g BT /F1 40 Tf 60 750 Td (Sample document) Tj ET 0 g BT /F1 24 Tf 60 620 Td (Page {page} of {pages}) Tj ET"
        objects.append(f"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents {len(objects) + 2} 0 R /Resources << /Font << /F1 3 0 R >> >> >>")
        objects.append(f"<< /Length {len(text)} >>\nstream\n{text}\nendstream")
    body, offsets = "%PDF-1.4\n", []
    for number, content in enumerate(objects, 1):
        offsets.append(len(body))
        body += f"{number} 0 obj\n{content}\nendobj\n"
    xref = "".join(f"{offset:010} 00000 n \n" for offset in offsets)
    body += f"xref\n0 {len(objects) + 1}\n0000000000 65535 f \n{xref}trailer\n<< /Size {len(objects) + 1} /Root 1 0 R >>\nstartxref\n{len(body)}\n%%EOF\n"
    path.write_bytes(body.encode("ascii"))


def add_png_texts(path: pathlib.Path, texts: dict[str, str]) -> None:
    """PNG の先頭のチャンク（IHDR）のすぐ後ろに、UTF-8 のテキストチャンクを足す。"""
    image, header_end = path.read_bytes(), 8 + 25
    chunks = b""
    for key, value in texts.items():
        body = b"tEXt" + key.encode("ascii") + b"\0" + value.encode("utf-8")
        chunks += (len(body) - 4).to_bytes(4) + body + zlib.crc32(body).to_bytes(4)
    path.write_bytes(image[:header_end] + chunks + image[header_end:])


def create_media(work: pathlib.Path, ffmpeg: str) -> None:
    media = work / "見本"

    def run(source: str, target: pathlib.Path, *options: str) -> None:
        target.parent.mkdir(parents=True, exist_ok=True)
        subprocess.run([ffmpeg, "-v", "error", "-y", "-f", "lavfi", "-i", source, *options, str(target)], check=True)

    for name, (source, _, _) in IMAGES.items():
        run(source, media / name, "-frames:v", "1", "-update", "1", "-q:v", "3")
    for name, texts in PNG_TEXTS.items():
        add_png_texts(media / name, texts)
    for name, (source, _, _) in VIDEOS.items():
        run(source, media / name, "-f", "lavfi", "-i", "sine=frequency=440", "-shortest", "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt", "yuv420p", "-c:a", "aac")
    for name, original in DUPLICATES.items():
        shutil.copyfile(media / original, media / name)
    (media / PDF).parent.mkdir(exist_ok=True)
    write_pdf(media / PDF)
    with zipfile.ZipFile(media / ARCHIVE, "w") as archive:
        # 名前の順がページの順になる。先頭のページは、サムネイルに使われる
        for page, name in enumerate([*list(IMAGES)[:3], TRANSPARENT_IMAGE], 1):
            archive.write(media / name, f"{page}{pathlib.PurePath(name).suffix}")

    for name, (rate, keywords) in ANNOTATIONS.items():
        write_annotations(media / f"{name}.xmp", rate, keywords)

    write_config(work, scan=True)


def write_annotations(path: pathlib.Path, rate: int, keywords: list[str]) -> None:
    flat = "".join(f"<rdf:li>{keyword.split('|')[-1]}</rdf:li>" for keyword in keywords)
    hierarchical = "".join(f"<rdf:li>{keyword}</rdf:li>" for keyword in keywords)
    path.write_text(f"""<x:xmpmeta xmlns:x="adobe:ns:meta/"><rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#">
<rdf:Description rdf:about="" xmlns:xmp="http://ns.adobe.com/xap/1.0/" xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:lr="http://ns.adobe.com/lightroom/1.0/" xmp:Rating="{rate}">
<dc:subject><rdf:Bag>{flat}</rdf:Bag></dc:subject><lr:hierarchicalSubject><rdf:Bag>{hierarchical}</rdf:Bag></lr:hierarchicalSubject>
</rdf:Description></rdf:RDF></x:xmpmeta>""", encoding="utf-8")


def media_files(work: pathlib.Path) -> list[pathlib.Path]:
    return [path for path in (work / "見本").rglob("*") if path.is_file() and path.suffix != ".xmp"]


def write_config(work: pathlib.Path, scan: bool, theme: int = 1, **sections: dict) -> None:
    config = {
        "LanguageConfig": {"Language": LANGUAGE},
        "EnvironmentConfig": {"Theme": theme, "CheckForUpdatesOnStartup": False},
        "FolderManagerConfig": {"Folders": [{"FolderPath": str(work / "見本"), "IsGroupingRoot": False, "ScanOnStartup": scan}]},
        **sections,
    }
    data = work / "data"
    data.mkdir(parents=True, exist_ok=True)
    (data / "MediaDeck.config").write_text(json.dumps(config, ensure_ascii=False, indent=2), encoding="utf-8")


def wait_for_scan(work: pathlib.Path, timeout: float = 120) -> None:
    expected, deadline, status = len(media_files(work)), time.monotonic() + timeout, "データベースがまだない"
    while time.monotonic() < deadline:
        time.sleep(1)
        try:
            with sqlite3.connect(f"file:{(work / 'data' / 'pix.db').as_posix()}?mode=ro", uri=True) as db:
                total, ready = db.execute("SELECT COUNT(*), COUNT(ThumbnailFileName) FROM MediaItems").fetchone()
        except sqlite3.OperationalError as error:
            status = str(error)
            continue
        status = f"{expected} 件のうち、登録 {total} 件・サムネイル {ready} 件"
        if ready >= expected:
            print(status)
            return
    sys.exit(f"取り込みが終わりません: {status}")


def seed_database(work: pathlib.Path) -> None:
    now = "2026-01-15 09:30:00"
    with sqlite3.connect(work / "data" / "pix.db") as db:
        ids = {pathlib.PureWindowsPath(path).relative_to(work / "見本").as_posix(): media_id for media_id, path in db.execute("SELECT MediaItemId, FilePath FROM MediaItems")}
        # 登録日時は撮影のたびに変わるため、画面を見比べられるように固定する
        db.execute("UPDATE MediaItems SET RegisteredTime = ?", (now,))

        tag_ids = {}
        for category, tags in TAGS.items():
            category_id = db.execute("INSERT INTO TagCategories (TagCategoryName, Detail) VALUES (?, ?)", (category, "")).lastrowid
            for tag in tags:
                tag_ids[tag] = db.execute("INSERT INTO Tags (TagCategoryId, TagName, Ruby, Detail) VALUES (?, ?, ?, ?)", (category_id, tag, "", "")).lastrowid
        db.executemany("INSERT INTO TagAliases (TagId, TagAliasId, Alias, Ruby) VALUES (?, ?, ?, ?)", [(tag_ids["見本のタグ 01"], i, alias, "") for i, alias in enumerate(["別名 1", "別名 2", "別名 3"], 1)])

        for tag, (ruby, detail, parent, aliases, files) in SAME_MEANING_TAGS.items():
            db.execute("UPDATE Tags SET Ruby = ?, Detail = ?, ParentTagId = ? WHERE TagId = ?", (ruby, detail, tag_ids.get(parent), tag_ids[tag]))
            db.executemany("INSERT INTO TagAliases (TagId, TagAliasId, Alias, Ruby) VALUES (?, ?, ?, ?)", [(tag_ids[tag], i, alias, alias_ruby) for i, (alias, alias_ruby) in enumerate(aliases, 1)])
            db.executemany("INSERT INTO MediaItemTags (MediaItemId, TagId) VALUES (?, ?)", [(ids[name], tag_ids[tag]) for name in files])

        for name, (_, rate, tags) in {**IMAGES, **VIDEOS}.items():
            db.execute("UPDATE MediaItems SET Rate = ? WHERE MediaItemId = ?", (rate, ids[name]))
            db.executemany("INSERT INTO MediaItemTags (MediaItemId, TagId) VALUES (?, ?)", [(ids[name], tag_ids[tag]) for tag in tags])
        db.executemany("UPDATE MediaItems SET IsFavorite = 1 WHERE MediaItemId = ?", [(ids[name],) for name in FAVORITES])
        db.executemany("UPDATE MediaItems SET TakenTime = ? WHERE MediaItemId = ?", [(f"{date} 10:00:00", ids[name]) for name, date in TAKEN_DATES.items()])
        db.executemany("UPDATE MediaItems SET LastViewedTime = ? WHERE MediaItemId = ?", [(time, ids[name]) for name, time in VIEWED_TIMES.items()])
        # 「履歴」は記録した順（ID の降順）に並ぶため、古いものから入れる
        db.executemany("INSERT INTO MediaItemViewHistories (MediaItemId, ViewedTime, ViewSource) VALUES (?, ?, 1)", [(ids[name], time) for name, time in reversed(VIEWED_TIMES.items())])
        for order, (name, (value_type, is_array, minimum, maximum, choices, files)) in enumerate(CUSTOM_PROPERTIES.items()):
            property_id = db.execute("INSERT INTO CustomProperties (PropertyName, ValueType, IsArray, MinValue, MaxValue, SortOrder, InputMediaTypes, UnavailableMediaTypes) VALUES (?, ?, ?, ?, ?, ?, ?, ?)", (name, value_type, is_array, minimum, maximum, order, INPUT_MEDIA_TYPES.get(name, 0), UNAVAILABLE_MEDIA_TYPES.get(name, 0))).lastrowid
            choice_ids = {choice: db.execute("INSERT INTO CustomPropertyChoices (CustomPropertyId, ChoiceName, SortOrder) VALUES (?, ?, ?)", (property_id, choice, i)).lastrowid for i, choice in enumerate(choices)}
            for file, values in files.items():
                for seq, value in enumerate(values):
                    columns = (value, None, None) if value_type in (TEXT, DATE) else (None, None, choice_ids[value]) if value_type == CHOICE else (None, value, None)
                    db.execute("INSERT INTO MediaItemCustomProperties (MediaItemId, CustomPropertyId, Seq, Value, NumberValue, CustomPropertyChoiceId) VALUES (?, ?, ?, ?, ?, ?)", (ids[file], property_id, seq, *columns))
        for album, names in ALBUMS.items():
            album_id = db.execute("INSERT INTO Albums (Path, CreatedTime, LastAccessedTime) VALUES (?, ?, ?)", (album, now, now)).lastrowid
            db.executemany("INSERT INTO MediaItemAlbums (MediaItemId, AlbumId, AddedTime) VALUES (?, ?, ?)", [(ids[name], album_id, now) for name in names])


def add_view_history(work: pathlib.Path) -> None:
    """「履歴」に、一度に読み込む数より多いファイルを足す。実物はなく、データベースにだけ登録する。"""
    with sqlite3.connect(work / "data" / "pix.db") as db:
        columns = [name for (name,) in db.execute("SELECT name FROM pragma_table_info('MediaItems') WHERE name <> 'MediaItemId'")]
        values = {"FilePath": "?", "ThumbnailFileName": "NULL"}
        copy = f"INSERT INTO MediaItems ({', '.join(columns)}) SELECT {', '.join(values.get(column, column) for column in columns)} FROM MediaItems ORDER BY MediaItemId LIMIT 1"
        for number in range(1, HISTORY_COUNT + 1):
            media_id = db.execute(copy, (str(work / "見本" / f"履歴{number:04}.jpg"),)).lastrowid
            db.execute("INSERT INTO MediaItemViewHistories (MediaItemId, ViewedTime, ViewSource) VALUES (?, '2026-01-15 09:00:00', 1)", (media_id,))


def write_moved_config(work: pathlib.Path, theme: str) -> None:
    previous = work / "前の保存先"
    shutil.copytree(work / "data" / "thumbs", previous / "thumbs", dirs_exist_ok=True)
    write_config(work, scan=False, theme=THEMES[theme], PathConfig={"ThumbnailFolderPath": str(previous / "thumbs"), "TemporaryFolderPath": str(previous / "temp")})


def write_cloud(work: pathlib.Path, theme: str, count: str = "0") -> None:
    folder = work / "クラウド"
    folder.mkdir(exist_ok=True)
    for name, original in list(CLOUD_FILES.items())[:int(count)]:
        if not (folder / name).exists():
            shutil.copyfile(work / "見本" / original, folder / name)
    folders = [{"FolderPath": str(path), "IsGroupingRoot": False, "ScanOnStartup": path == folder and count != "0"} for path in (work / "見本", folder)]
    write_state(work, theme, CLOUD_TABS, FolderManagerConfig={"Folders": folders})
    # 前のテーマで失敗したダウンロードの記録を消し、撮影のたびに変わる登録日時を固定して、画面を見比べられるようにする
    with sqlite3.connect(work / "data" / "pix.db") as db:
        db.execute("UPDATE MediaItems SET ErrorMessage = NULL, RegisteredTime = '2026-01-15 09:30:00' WHERE DirectoryPath = ?", (str(folder),))


def wait_for_cloud(work: pathlib.Path, count: str) -> None:
    """1 つ目だけを置いたときはサムネイルができるまで、残りも置いたときはすべてクラウドのみになるまで待つ。"""
    column = "ThumbnailFileName IS NOT NULL" if count == "1" else "IsCloudOnly = 1"
    deadline, ready = time.monotonic() + 60, 0
    while time.monotonic() < deadline:
        with sqlite3.connect(f"file:{(work / 'data' / 'pix.db').as_posix()}?mode=ro", uri=True) as db:
            ready, = db.execute(f"SELECT COUNT(*) FROM MediaItems WHERE DirectoryPath = ? AND {column}", (str(work / "クラウド"),)).fetchone()
        if ready >= int(count):
            return
        time.sleep(1)
    sys.exit(f"クラウドのファイルの取り込みが終わりません: {count} 件のうち {ready} 件")


def write_programs(work: pathlib.Path, theme: str) -> None:
    keys = ("MediaType", "Name", "IsDefault", "ExecutionType")
    programs = [{"___Type": "default", **dict(zip(keys, program)), "Path": f"C:\\Tools\\{program[1]}.exe" if program[1] else "", "Args": "", "PositionArgs": "{path}"} for program in PROGRAMS]
    write_state(work, theme, ExecutionConfig={"ExecutionPrograms": programs})


def write_filters(work: pathlib.Path, theme: str) -> None:
    filters = [{"Id": str(uuid.uuid5(uuid.NAMESPACE_URL, f"filter{i}")), "DisplayName": name, "FilterItemObjects": rules} for i, (name, rules) in enumerate(FILTERS)]
    write_state(work, theme, SearchDefinitions={"FilteringConditions": filters})


def write_state(work: pathlib.Path, theme: str, views: dict = TABS, **sections: dict) -> None:
    # メニューや管理の画面を、検索バーのボタンから開けるようにする（既定ではオフ。既定の見た目は、起動し直して撮る main-thumbnail-folder-* に出る）
    write_config(work, scan=False, theme=THEMES[theme], UiConfig={"ShowSortInSearchBar": True, "ShowGroupInSearchBar": True, "ShowFilterInSearchBar": True}, **sections)
    tabs = []
    for name, tab in views.items():
        tabs.append({
            "TabId": str(uuid.uuid5(uuid.NAMESPACE_URL, name)),
            "DisplayName": name,
            "SearchState": {"GroupKey": tab.get("group", 0), "SearchCondition": tab.get("conditions", [])},
            "ViewerState": {"ItemSize": 180, "ActiveViewer": VIEWERS[tab.get("viewer", "grid")]},
            "ActiveRepository": REPOSITORIES[tab.get("repository", "folder")],
            "LeftPaneWidth": tab.get("left_width", 250),
            "IsLeftPaneOpen": tab.get("panes", True),
            "IsRightPaneOpen": tab.get("panes", True),
            "ExpandedFolderPaths": [str(work), str(work / "見本")],
        })
    tab_ids = [tab["TabId"] for tab in tabs]
    state = {"Tabs": tabs, "Windows": [{"WindowId": str(uuid.uuid5(uuid.NAMESPACE_URL, "window")), "TabIds": tab_ids, "SelectedTabId": tab_ids[0], "Placement": WINDOW}]}
    (work / "data" / "MediaDeck.states").write_text(json.dumps(state, ensure_ascii=False, indent=2), encoding="utf-8")


def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8")
    command, work, *rest = sys.argv[1:]
    work = pathlib.Path(work).resolve()
    {"media": create_media, "wait": wait_for_scan, "seed": seed_database, "history": add_view_history, "state": write_state, "programs": write_programs, "filters": write_filters, "moved": write_moved_config, "cloud": write_cloud, "cloud-wait": wait_for_cloud}[command](work, *rest)


if __name__ == "__main__":
    main()
