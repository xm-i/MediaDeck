# オフライン逆ジオコーディング用 DB 作成ツール

[Overture Maps Foundation](https://overturemaps.org/) の `divisions` テーマ（OpenStreetMap 由来）から、
MediaDeck のオフライン逆ジオコーディング用 SQLite DB (`geocoding.db`) を構築・検証するスクリプト一式です。

SpatiaLite などのネイティブ拡張に依存せず、SQLite 標準の `rtree` 仮想テーブルと軽量ポリゴンバイナリ形式（`MDPG1`）だけで検索できます。

## ファイル構成

| ファイル | 内容 |
| --- | --- |
| `requirements.txt` | 必要な Python パッケージ（`duckdb`, `zstandard`） |
| `mdpg.py` | WKB Polygon パーサおよび `MDPG1` エンコード／デコード／Ray-casting 包含判定のリファレンス実装（単体テスト内蔵） |
| `build_geocoding_db.py` | Overture Maps `divisions` から `geocoding.db` を生成する CLI |
| `query_geocoding_db.py` | 生成した `geocoding.db` の統計確認・単一座標検索・セルフテスト／レイテンシ計測 CLI |

## ライセンス

元データである Overture Maps の `divisions` テーマは **ODbL 1.0**（© OpenStreetMap contributors / Overture Maps Foundation）です。
生成した `geocoding.db` をアプリに同梱・配布する場合は、クレジット表記と ODbL 1.0 の条件（派生データベースまたは生成スクリプトの公開）を満たしてください。

## セットアップ

リポジトリを汚さないよう、作業用ディレクトリに仮想環境を作成します。

```powershell
python -m venv .venv
.\.venv\Scripts\pip install -r tools\geocoding\requirements.txt
```

## 使い方

### 単体テスト（`mdpg.py`）

```powershell
python tools\geocoding\mdpg.py -v
```

### 日本だけテストビルド

```powershell
.\.venv\Scripts\python tools\geocoding\build_geocoding_db.py `
  --output geocoding-jp.db `
  --countries JP `
  --cache-dir .\cache `
  --compress zstd
```

### 全世界・全階層ビルド

```powershell
.\.venv\Scripts\python tools\geocoding\build_geocoding_db.py `
  --output geocoding.db `
  --cache-dir .\cache `
  --compress zstd
```

### 主なオプション（`build_geocoding_db.py`）

| オプション | 説明 |
| --- | --- |
| `--output <path>` | 出力 SQLite ファイルパス（必須） |
| `--release <tag>` | Overture Maps リリース名（省略時は STAC カタログの `latest`） |
| `--countries <JP,US,...>` | 抽出する国コードのカンマ区切り（省略時は全世界） |
| `--subtypes <list>` | 対象の `subtype` のカンマ区切り（省略時は `microhood` まで含む全階層） |
| `--geometry-mode <territorial\|land>` | 同一 `division_id` で複数ジオメトリがあるときの優先（既定: `territorial`） |
| `--tolerance-scale <float>` | 階層別簡略化トレランス倍率（既定: `1.0`、`0` で簡略化なし） |
| `--include-points` | ポリゴンを持たない `division`（代表点のみ）も `division_points` へ含める |
| `--cache-dir <dir>` | DuckDB で抽出した中間 Parquet の保存・再利用先 |
| `--compress <none\|zstd\|gzip>` | 出力 DB の圧縮版（`.zst` / `.gz`）も生成する |

### 検証・セルフテスト（`query_geocoding_db.py`）

```powershell
# 統計表示と日本向けセルフテスト
.\.venv\Scripts\python tools\geocoding\query_geocoding_db.py geocoding-jp.db --stats --self-test jp

# 単一座標検索（対応 11 言語から任意に指定可）
.\.venv\Scripts\python tools\geocoding\query_geocoding_db.py geocoding-jp.db `
  --lat 35.6812 --lon 139.7671 --langs ja,en,zh-Hans,ko,de
```

## SQLite スキーマ（`geocoding.db`）

```sql
CREATE TABLE meta (
    key   TEXT PRIMARY KEY,
    value TEXT NOT NULL
) WITHOUT ROWID;

CREATE TABLE divisions (
    id           INTEGER PRIMARY KEY,
    overture_id  TEXT NOT NULL UNIQUE,
    parent_id    INTEGER,
    subtype      TEXT NOT NULL,
    subtype_rank INTEGER NOT NULL,
    country_code TEXT,
    primary_name TEXT NOT NULL,
    en_name      TEXT,
    lat          REAL,
    lon          REAL,
    has_polygon  INTEGER NOT NULL DEFAULT 0
);
CREATE INDEX ix_divisions_parent ON divisions(parent_id);

CREATE TABLE division_names (
    division_id  INTEGER NOT NULL,
    lang         TEXT NOT NULL,
    name         TEXT NOT NULL,
    PRIMARY KEY (division_id, lang)
) WITHOUT ROWID;

CREATE TABLE polygons (
    id           INTEGER PRIMARY KEY,
    division_id  INTEGER NOT NULL,
    subtype_rank INTEGER NOT NULL,
    area_deg2    REAL NOT NULL,
    geom         BLOB NOT NULL
);
CREATE INDEX ix_polygons_division ON polygons(division_id);

CREATE VIRTUAL TABLE polygons_rtree USING rtree(
    id, min_lon, max_lon, min_lat, max_lat
);
```

`--include-points` 指定時は `division_points` と `division_points_rtree` も追加されます。

### 対象 11 言語と名前解決

MediaDeck が対応する 11 言語（`en`, `ja`, `zh-Hans`, `zh-Hant`, `ko`, `de`, `es`, `fr`, `pt-BR`, `ru`, `it`）を格納します。

- `divisions.en_name`: `en` が `primary_name` と異なる場合のみ保存（同一なら `NULL`）
- `division_names`: `en` 以外の 10 言語を、`names.common` に一致したものについて格納
- 名前解決の順序:
  1. `division_names[lang]`
  2. `lang` が `country_code` の主要言語と一致するなら `primary_name`
  3. `en_name`
  4. `primary_name`

## `MDPG1` バイナリフォーマット仕様

座標スケール `COORD_SCALE = 100_000`（0.00001° ≒ 1.1m）。

1. `ring_count`: unsigned LEB128 (varint)。先頭が外輪、2 番目以降が穴。
2. 各リング:
   - `point_count`: unsigned LEB128 (varint)。閉じ点（末尾 == 先頭）は含めない。
   - `point_count` 個の `(lon, lat)` 頂点:
     - 整数化した座標 `qx = round(lon * 100_000)`, `qy = round(lat * 100_000)` について、`prev_lon = 0, prev_lat = 0` からの差分 `dlon = qx - prev_lon`, `dlat = qy - prev_lat` を計算
     - 各差分を ZigZag エンコード（`v >= 0 ? v << 1 : ((-v << 1) - 1)`）し、unsigned LEB128 (varint) で書き出す
3. 点包含判定は `qx = lon * 100_000`, `qy = lat * 100_000` に対し、外輪に含まれ、かつどの穴にも含まれないことを Ray-casting 法で判定する（`mdpg.py` の `point_in_ring` / `point_in_mdpg1` を参照）。
