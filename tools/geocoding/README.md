# オフライン逆ジオコーディング用 DB 作成ツール

[Overture Maps Foundation](https://overturemaps.org/) の `divisions` テーマ（OpenStreetMap 由来）から、
MediaDeck のオフライン逆ジオコーディング用 SQLite DB (`geocoding.db`) を構築・検証するスクリプト一式です。

SpatiaLite などのネイティブ拡張に依存せず、SQLite 標準の `rtree` 仮想テーブルと軽量ポリゴンバイナリ形式（`MDPG1`）だけで検索できます。
アプリ側の検索処理は共通で、使用する `.db` ファイルを差し替えるだけで 3 つの公式パックを切り替えられます（座標スケールは DB 内の `meta.coord_scale` を参照）。

## ファイル構成

| ファイル | 内容 |
| --- | --- |
| `requirements.txt` | 必要な Python パッケージ（`duckdb`, `zstandard`） |
| `mdpg.py` | WKB Polygon パーサおよび `MDPG1` エンコード／デコード／Ray-casting 包含判定のリファレンス実装（単体テスト内蔵） |
| `build_geocoding_db.py` | Overture Maps `divisions` から `geocoding.db`（および `manifest.json`）を生成する CLI |
| `query_geocoding_db.py` | 生成した `geocoding.db` の統計確認・単一座標検索・セルフテスト／レイテンシ計測 CLI |

## 公式パック（3 プリセット）

全世界のキャッシュ Parquet 1 セットから、以下の 3 パックを生成できます（数値はリリース `2026-12-16.0`・`zstd` レベル 19 での実測値）。

| プリセット（`pack_id`） | 対象階層 | `coord_scale` / `tolerance_scale` | 展開サイズ (`.db`) | 圧縮サイズ (`.db.zst`) | 行政区画数 / ポリゴン数 | 既定ファイル名 |
| --- | --- | --- | ---: | ---: | ---: | --- |
| `world-standard`<br>（全世界・標準） | `country` 〜 `macrohood`<br>（市区町村・政令指定都市の区まで） | `10000` (≒11m) / `2.0` | 186.26 MB | 122.24 MB | 670,222 / 807,564 | `geocoding-world-standard.db` |
| `world-detailed-compact`<br>（全世界・詳細・低精度） | 全階層（`microhood` まで） | `10000` (≒11m) / `2.0` | 256.69 MB | 163.72 MB | 1,085,945 / 1,237,515 | `geocoding-world-detailed-compact.db` |
| `world-detailed-high`<br>（全世界・詳細・高精度） | 全階層（`microhood` まで） | `100000` (≒1.1m) / `1.0` | 405.12 MB | 276.21 MB | 1,085,945 / 1,248,087 | `geocoding-world-detailed-high.db` |

※ 検索レイテンシ（Python・`--self-test` 実測）: `world-standard` は world 平均 8.84 ms / jp 平均 3.61 ms、`world-detailed-compact` は world 平均 9.00 ms / jp 平均 3.85 ms、`world-detailed-high` は world 平均 11.19 ms / jp 平均 4.62 ms。
※ `world-standard` の対象 `subtype`: `country, dependency, macroregion, region, macrocounty, county, localadmin, locality, borough, macrohood`。
※ `world-detailed-compact` は量子化により極小ポリゴン 324 件（全体の 0.03%、主に `microhood`）が退化スキップされます。

## ライセンス

元データである Overture Maps の `divisions` テーマは **ODbL 1.0**（© OpenStreetMap contributors / Overture Maps Foundation）です。
生成した `geocoding.db` を配布する場合は、クレジット表記と ODbL 1.0 の条件（派生データベースまたは生成スクリプトの公開）を満たしてください。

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

### 3 パック一括ビルド＋`manifest.json` 生成（推奨）

`--cache-dir` を指定すると、S3 からの取得は全階層分 1 回だけで済み、3 パックすべてでキャッシュを共有します。

```powershell
.\.venv\Scripts\python tools\geocoding\build_geocoding_db.py `
  --build-all-presets `
  --output-dir .\dist `
  --cache-dir .\cache
```

- `--compress` を省略すると、`--build-all-presets` では既定で `zstd`（レベル 19）で圧縮されます。
- `--base-url` は任意の配布 URL 埋め込み用オプションです（GitHub Actions の R2 デプロイ時はアップロード時に自動付与されます）。
- 途中から再開したい場合や、既存ファイルから `manifest.json` だけを作り直したい場合は `--skip-existing` を付けます。

```powershell
.\.venv\Scripts\python tools\geocoding\build_geocoding_db.py `
  --build-all-presets `
  --output-dir .\dist `
  --cache-dir .\cache `
  --skip-existing
```

- 一部のプリセットだけ作りたい場合は `--presets world-standard,world-detailed-compact` のように指定します。

### 単体プリセットビルド

```powershell
.\.venv\Scripts\python tools\geocoding\build_geocoding_db.py `
  --preset world-standard `
  --output .\geocoding-world-standard.db `
  --cache-dir .\cache `
  --compress zstd
```

※ `--preset` と一緒に `--subtypes` / `--coord-scale` / `--tolerance-scale` / `--geometry-mode` / `--include-points` を指定すると上書きできます（その場合、未指定の `meta.pack_id` は `custom` になります）。

### 日本だけテストビルド / カスタムビルド

```powershell
.\.venv\Scripts\python tools\geocoding\build_geocoding_db.py `
  --output geocoding-jp.db `
  --countries JP `
  --cache-dir .\cache `
  --compress zstd
```

※ 既に `all`（全階層）キャッシュが `--cache-dir` にある場合は、`--subtypes` を絞っても S3 から再取得せずローカルで絞り込みます。

### 主なオプション（`build_geocoding_db.py`）

| オプション | 説明 |
| --- | --- |
| `--output <path>` | 単体ビルド時の出力 SQLite ファイルパス（`--build-all-presets` と排他） |
| `--preset <name>` | 単体ビルド時に適用するプリセット（`world-standard` / `world-detailed-compact` / `world-detailed-high`） |
| `--pack-id <id>` | `meta.pack_id` に記録する識別子（省略時はプリセット名、上書きあり・未指定時は `custom`） |
| `--build-all-presets` | 公式プリセットを一括ビルドし、`manifest.json` を生成する |
| `--presets <list>` | `--build-all-presets` 時に生成するプリセットのカンマ区切り（既定: 3 パックすべて） |
| `--output-dir <dir>` | `--build-all-presets` 時の出力先ディレクトリ（必須） |
| `--base-url <url>` | `manifest.json` の各パック `url` に使うベース URL（任意。未指定時は `url` キーを省略） |
| `--skip-existing` | `--build-all-presets` 時に既存ファイルがあるパックの再ビルドをスキップして `manifest.json` を再生成する |
| `--release <tag>` | Overture Maps リリース名（省略時は S3 バケットから最新リリースを自動取得、失敗時は STAC カタログへフォールバック） |
| `--countries <JP,US,...>` | 抽出する国コードのカンマ区切り（省略時は全世界） |
| `--subtypes <list>` | 対象の `subtype` のカンマ区切り（省略時は `microhood` まで含む全階層） |
| `--geometry-mode <territorial\|land>` | 同一 `division_id` で複数ジオメトリがあるときの優先（既定: `territorial`） |
| `--tolerance-scale <float>` | 階層別簡略化トレランス倍率（既定: `1.0`、`0` で簡略化なし） |
| `--coord-scale <int>` | `MDPG1` ポリゴン座標の量子化スケール（既定: `100000` ≒ 1.1m、`10000` ≒ 11m） |
| `--include-points` / `--no-include-points` | ポリゴンを持たない `division`（代表点のみ）を `division_points` へ含めるかどうか（既定: 含めない） |
| `--cache-dir <dir>` | DuckDB で抽出した中間 Parquet の保存・再利用先 |
| `--compress <none\|zstd\|gzip>` | 出力 DB の圧縮方式（既定: 単体ビルド時は `none`、`--build-all-presets` 時は `zstd`） |
| `--zstd-level <int>` | `--compress zstd` 時の圧縮レベル（1〜22、既定: `19`） |

### 検証・セルフテスト（`query_geocoding_db.py`）

```powershell
# 統計表示と全世界 12 都市セルフテスト
.\.venv\Scripts\python tools\geocoding\query_geocoding_db.py .\dist\geocoding-world-standard.db --stats --self-test world

# CI と同等の厳格検証（基本整合性＋日本・全世界セルフテスト、違反時は終了コード 1）
.\.venv\Scripts\python tools\geocoding\query_geocoding_db.py .\dist\geocoding-world-standard.db --stats --self-test all --strict

# 単一座標検索（対応 11 言語から任意に指定可）
.\.venv\Scripts\python tools\geocoding\query_geocoding_db.py .\dist\geocoding-world-standard.db `
  --lat 35.6812 --lon 139.7671 --langs ja,en,zh-Hans,ko,de
```

## GitHub Actions によるビルド・Cloudflare R2 デプロイ

手動実行ワークフロー（`.github/workflows/geocoding-db.yml`）を使って、GitHub Actions 上で 3 パックのビルド・検証・Cloudflare R2 へのデプロイを行えます。

- **ジョブ構成**: 秘密情報を持たない `build` ジョブでビルドと検証（`mdpg.py -v`、`.db.zst` ストリーミング展開・SHA-256 照合、`query_geocoding_db.py --strict`）を行い、検証済み成果物だけを artifact 経由で `deploy` ジョブ（`geocoding` Environment）へ渡してアップロードします。
- **入力パラメータ（`workflow_dispatch`）**:
  - `dry_run`（既定 `true`）: オンにするとビルド・検証のみ実行し、R2 へはアップロードしません（任意のブランチから実行可）。本番反映時はオフにします。
  - `release`（既定 空）: Overture Maps リリース名。空の場合は S3 バケットから最新リリースを自動取得します。
  - `countries`（既定 空）: テスト用の国コード絞り込み（例: `JP`）。`dry_run=true` のときのみ指定できます。
- **本番デプロイの許可ブランチ**: `dry_run=false` は `develop` または `master` ブランチからのみ実行できます。

### R2 バケット内の配置とキャッシュ設定

```text
<bucket>/
└── geocoding/
    ├── <release>/                                 # Cache-Control: public, max-age=31536000, immutable
    │   ├── geocoding-world-standard.db.zst
    │   ├── geocoding-world-detailed-compact.db.zst
    │   └── geocoding-world-detailed-high.db.zst
    └── v1/
        └── manifest.json                          # Cache-Control: public, max-age=300
```

アップロード時は切り替え途中の 404 を防ぐため、3 つの `.db.zst` をすべてアップロードし終えた**最後**に `geocoding/v1/manifest.json` を上書きします（各パックの `url` はデプロイ時に自動付与されます）。
新しいリリースへ切り替えて十分時間が経ったら、古い `geocoding/<release>/` フォルダは削除できます。

### GitHub Environment（`geocoding`）の設定

リポジトリの **Settings → Environments** で `geocoding` 環境を作成し、以下を設定してください。

- **Deployment branches and tags**: `develop` と `master` のみを許可
- **Environment secrets（3 件）**:
  - `R2_ACCOUNT_ID`: Cloudflare アカウント ID
  - `R2_ACCESS_KEY_ID`: R2 API トークンの Access Key ID（対象バケット限定の **Object Read & Write** 権限を推奨）
  - `R2_SECRET_ACCESS_KEY`: R2 API トークンの Secret Access Key
- **Environment variables（2 件）**:
  - `R2_BUCKET`: 対象 R2 バケット名
  - `R2_PUBLIC_BASE_URL`: バケットの公開ルート URL（例: `https://data.xm-i.net`。末尾の `/` および `/geocoding` は含めない）

### 実行手順

1. **初回テスト（dry-run）**: Actions の **Geocoding DB** → **Run workflow** で `dry_run=true`・`countries=JP` を指定して実行し、ビルド・厳格検証・artifact 作成が通ることを確認します。
2. **本番デプロイ**: `develop` または `master` ブランチを選び、`dry_run=false`・`countries` 空欄（必要に応じて `release` を固定）で実行します。完了するとジョブの Summary に `manifest.json` と各パックの公開 URL・SHA-256 が出力されます。

## `manifest.json` 仕様

`--build-all-presets` 実行時に出力ディレクトリへ生成されます。アプリ側はこれを読むだけで、パック一覧・サイズ・更新有無・ダウンロード検証（SHA-256）を動的に扱えます。

```json
{
  "schemaVersion": 1,
  "geometryFormat": "MDPG1",
  "overtureRelease": "2026-12-16.0",
  "generatedAt": "2026-12-31T02:03:09+00:00",
  "license": "ODbL-1.0 (Overture Maps Foundation / OpenStreetMap contributors)",
  "packs": [
    {
      "id": "world-standard",
      "countries": "ALL",
      "subtypes": "country,dependency,macroregion,region,macrocounty,county,localadmin,locality,borough,macrohood",
      "coordScale": 10000,
      "toleranceScale": 2.0,
      "geometryMode": "territorial",
      "divisionsCount": 670222,
      "polygonsCount": 807564,
      "compression": "zstd",
      "fileName": "geocoding-world-standard.db.zst",
      "downloadBytes": 128176752,
      "downloadSha256": "...",
      "uncompressedBytes": 195305472,
      "uncompressedSha256": "...",
      "url": "https://data.example.com/geocoding/geocoding-world-standard.db.zst"
    }
  ]
}
```

※ `--compress none` のときは `fileName` が `.db` 名になり、`downloadBytes` / `downloadSha256` は非圧縮値と同じになります。`--base-url` 未指定時は `url` キーを含めません。

## SQLite スキーマ（`geocoding.db` / `schema_version = 1`）

ページサイズは `8192` バイトです。検索で使わない列（`overture_id`, `has_polygon`）や不要インデックスを除き、`polygons.id` を「`subtype_rank DESC, area_deg2 ASC, division_id ASC`」順で採番しています（検索時は `ORDER BY p.id ASC` だけで最詳細・最小面積順になります）。

```sql
CREATE TABLE meta (
    key   TEXT PRIMARY KEY,
    value TEXT NOT NULL
) WITHOUT ROWID;

CREATE TABLE subtypes (
    rank INTEGER PRIMARY KEY,
    name TEXT NOT NULL UNIQUE
) WITHOUT ROWID;

CREATE TABLE divisions (
    id           INTEGER PRIMARY KEY,
    parent_id    INTEGER,
    subtype_rank INTEGER NOT NULL,
    country_code TEXT,
    primary_name TEXT NOT NULL,
    en_name      TEXT,
    lat_e5       INTEGER,
    lon_e5       INTEGER
);

CREATE TABLE division_names (
    division_id  INTEGER NOT NULL,
    lang         TEXT NOT NULL,
    name         TEXT NOT NULL,
    PRIMARY KEY (division_id, lang)
) WITHOUT ROWID;

CREATE TABLE polygons (
    id           INTEGER PRIMARY KEY,
    division_id  INTEGER NOT NULL,
    geom         BLOB NOT NULL
);

CREATE VIRTUAL TABLE polygons_rtree USING rtree(
    id, min_lon, max_lon, min_lat, max_lat
);
```

- `meta` には `pack_id`、`schema_version`、`geometry_format`、`coord_scale`、`division_coord_scale`、`page_size`、`overture_release`、`built_at`、`countries`、`subtypes`、`geometry_mode`、`tolerance_scale`、`include_points`、`license` を記録します。
- `divisions.lat_e5` / `lon_e5` は常に `100_000` 倍（`round(lat * 100_000)`）で格納されます（`MDPG1` ポリゴンの `--coord-scale` とは独立です）。
- `--include-points` 指定時は `division_points`（`lon_e5`, `lat_e5`）と `division_points_rtree` も追加されます。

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

座標スケールは `meta.coord_scale` に記録されます（既定 `100_000` = 0.00001° ≒ 1.1m、`--coord-scale 10000` なら 0.0001° ≒ 11m）。

1. `ring_count`: unsigned LEB128 (varint)。先頭が外輪、2 番目以降が穴。
2. 各リング:
   - `point_count`: unsigned LEB128 (varint)。閉じ点（末尾 == 先頭）は含めない。
   - `point_count` 個の `(lon, lat)` 頂点:
     - 整数化した座標 `qx = round(lon * coord_scale)`, `qy = round(lat * coord_scale)` について、`prev_lon = 0, prev_lat = 0` からの差分 `dlon = qx - prev_lon`, `dlat = qy - prev_lat` を計算
     - 各差分を ZigZag エンコード（`v >= 0 ? v << 1 : ((-v << 1) - 1)`）し、unsigned LEB128 (varint) で書き出す
3. 点包含判定は `qx = lon * coord_scale`, `qy = lat * coord_scale` に対し、外輪に含まれ、かつどの穴にも含まれないことを Ray-casting 法で判定する（`mdpg.py` の `point_in_ring` / `point_in_mdpg1` を参照）。
