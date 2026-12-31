#!/usr/bin/env python3
"""Overture Maps の divisions テーマからオフライン逆ジオコーディング用 SQLite DB (geocoding.db) を作成する。

ライセンス:
  元データである Overture Maps Foundation の divisions テーマ（OpenStreetMap 由来）は ODbL 1.0 です。
  生成した DB を配布する場合は、クレジット表記および ODbL 1.0 の条件（派生データベースまたは生成手順の公開）を満たしてください。

使い方（例）:
  # 日本だけテストビルド（zstd 圧縮版も生成）
  python tools/geocoding/build_geocoding_db.py --output geocoding-jp.db --countries JP --compress zstd

  # 全世界・全階層ビルド（キャッシュディレクトリ併用推奨）
  python tools/geocoding/build_geocoding_db.py --output geocoding.db --cache-dir ./cache --compress zstd
"""

from __future__ import annotations

import argparse
import datetime as dt
import gzip
import hashlib
import json
import math
import os
import pathlib
import re
import sqlite3
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET
from typing import Iterable

import duckdb
import zstandard

# 同ディレクトリの mdpg.py を直接実行時にも解決できるようにする
_SCRIPT_DIR = pathlib.Path(__file__).resolve().parent
if str(_SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(_SCRIPT_DIR))

import mdpg  # noqa: E402

STAC_CATALOG_URL = "https://stac.overturemaps.org/catalog.json"
S3_BUCKET_PREFIX = "s3://overturemaps-us-west-2/release"
S3_HTTP_ENDPOINT = "https://overturemaps-us-west-2.s3.us-west-2.amazonaws.com"
_S3_XML_NS = {"s3": "http://s3.amazonaws.com/doc/2006-03-01/"}
_RELEASE_TAG_RE = re.compile(r"^(\d{4}-\d{2}-\d{2})\.(\d+)$")
SCHEMA_VERSION = 1
DIVISION_COORD_SCALE = 100_000
PAGE_SIZE = 8192
GEOMETRY_FORMAT = "MDPG1"
LICENSE_TEXT = "ODbL-1.0 (Overture Maps Foundation / OpenStreetMap contributors)"

# 標準パック（市区町村・政令指定都市の区まで）の対象 subtype
STANDARD_SUBTYPES: tuple[str, ...] = (
    "country",
    "dependency",
    "macroregion",
    "region",
    "macrocounty",
    "county",
    "localadmin",
    "locality",
    "borough",
    "macrohood",
)

# 公式配布パックのプリセット定義
PRESETS: dict[str, dict[str, object]] = {
    "world-standard": {
        "subtypes": list(STANDARD_SUBTYPES),
        "coord_scale": 10_000,
        "tolerance_scale": 2.0,
        "geometry_mode": "territorial",
        "include_points": False,
        "default_filename": "geocoding-world-standard.db",
    },
    "world-detailed-compact": {
        "subtypes": None,
        "coord_scale": 10_000,
        "tolerance_scale": 2.0,
        "geometry_mode": "territorial",
        "include_points": False,
        "default_filename": "geocoding-world-detailed-compact.db",
    },
    "world-detailed-high": {
        "subtypes": None,
        "coord_scale": 100_000,
        "tolerance_scale": 1.0,
        "geometry_mode": "territorial",
        "include_points": False,
        "default_filename": "geocoding-world-detailed-high.db",
    },
}
DEFAULT_PRESET_NAMES: tuple[str, ...] = (
    "world-standard",
    "world-detailed-compact",
    "world-detailed-high",
)

# subtype ごとの階層ランク（小さいほど広域）と簡略化トレランス（度）
SUBTYPE_SPECS: dict[str, tuple[int, float]] = {
    "country": (10, 0.002),
    "dependency": (15, 0.002),
    "macroregion": (20, 0.002),
    "region": (30, 0.001),
    "macrocounty": (40, 0.001),
    "county": (50, 0.0005),
    "localadmin": (60, 0.0005),
    "locality": (70, 0.0003),
    "borough": (75, 0.0003),
    "macrohood": (80, 0.00015),
    "neighborhood": (90, 0.0001),
    "microhood": (100, 0.00005),
}
DEFAULT_SUBTYPE_RANK = 95
DEFAULT_SUBTYPE_TOLERANCE = 0.0001

# MediaDeck の対応 11 言語と Overture Maps names.common の参照優先順
TARGET_LANGUAGES: dict[str, tuple[str, ...]] = {
    "en": ("en",),
    "ja": ("ja",),
    "zh-Hans": ("zh-Hans", "zh-CN", "zh"),
    "zh-Hant": ("zh-Hant", "zh-TW", "zh-HK", "zh"),
    "ko": ("ko",),
    "de": ("de",),
    "es": ("es",),
    "fr": ("fr",),
    "pt-BR": ("pt-BR", "pt"),
    "ru": ("ru",),
    "it": ("it",),
}

_FETCH_BATCH_SIZE = 2000


def log(message: str) -> None:
    """タイムスタンプ付きで標準出力へ進捗ログを出力する。"""
    now = dt.datetime.now().strftime("%H:%M:%S")
    print(f"[{now}] {message}", flush=True)


def _s3_list_objects_v2(
    prefix: str,
    delimiter: str = "",
    max_keys: int = 1000,
    continuation_token: str | None = None,
) -> tuple[list[str], list[str], str | None]:
    """Overture Maps の公開 S3 バケットに ListObjectsV2 リクエストを送り、プレフィックス・キー・次ページトークンを返す。"""
    params: dict[str, str] = {
        "list-type": "2",
        "prefix": prefix,
        "max-keys": str(max_keys),
    }
    if delimiter:
        params["delimiter"] = delimiter
    if continuation_token:
        params["continuation-token"] = continuation_token

    url = f"{S3_HTTP_ENDPOINT}/?{urllib.parse.urlencode(params)}"
    req = urllib.request.Request(
        url,
        headers={"User-Agent": "MediaDeck-GeocodingBuilder/1.0"},
    )
    with urllib.request.urlopen(req, timeout=30) as resp:
        xml_data = resp.read()

    root = ET.fromstring(xml_data)
    prefixes = [
        el.text
        for el in root.findall(".//s3:CommonPrefixes/s3:Prefix", _S3_XML_NS)
        if el.text
    ]
    keys = [
        el.text
        for el in root.findall(".//s3:Contents/s3:Key", _S3_XML_NS)
        if el.text
    ]
    truncated_el = root.find("s3:IsTruncated", _S3_XML_NS)
    next_token_el = root.find("s3:NextContinuationToken", _S3_XML_NS)
    next_token = (
        next_token_el.text
        if truncated_el is not None and truncated_el.text == "true" and next_token_el is not None and next_token_el.text
        else None
    )
    return prefixes, keys, next_token


def _s3_has_divisions_release(release: str) -> bool:
    """指定リリースに division_area と division の両オブジェクトが存在するか確認する。"""
    for type_name in ("division_area", "division"):
        prefix = f"release/{release}/theme=divisions/type={type_name}/"
        _, keys, _ = _s3_list_objects_v2(prefix=prefix, max_keys=1)
        if not keys:
            return False
    return True


def _parse_release_sort_key(tag: str) -> tuple[str, int] | None:
    """リリース名（YYYY-MM-DD.N）を数値比較可能なソートキーへ変換する。"""
    match = _RELEASE_TAG_RE.match(tag)
    if not match:
        return None
    return match.group(1), int(match.group(2))


def _fetch_latest_release_from_s3() -> str:
    """Overture Maps の S3 バケットから divisions 公開済みの最新リリース名を取得する。"""
    candidates: list[tuple[tuple[str, int], str]] = []
    seen: set[str] = set()
    token: str | None = None

    while True:
        prefixes, _, token = _s3_list_objects_v2(
            prefix="release/",
            delimiter="/",
            max_keys=1000,
            continuation_token=token,
        )
        for prefix in prefixes:
            if not prefix.startswith("release/"):
                continue
            tag = prefix[len("release/") :].rstrip("/")
            if tag in seen:
                continue
            sort_key = _parse_release_sort_key(tag)
            if sort_key is None:
                continue
            seen.add(tag)
            candidates.append((sort_key, tag))
        if token is None:
            break

    candidates.sort(key=lambda item: item[0], reverse=True)
    for _, tag in candidates:
        if _s3_has_divisions_release(tag):
            return tag

    raise RuntimeError("S3 バケット内に有効な divisions リリースが見つかりませんでした。")


def _fetch_latest_release_from_stac() -> str:
    """Overture Maps の STAC カタログから最新リリース名を取得する（429 / 5xx 時は簡易リトライ付き）。"""
    req = urllib.request.Request(
        STAC_CATALOG_URL,
        headers={"User-Agent": "MediaDeck-GeocodingBuilder/1.0"},
    )
    retry_delays = (2, 5)
    for attempt in range(len(retry_delays) + 1):
        try:
            with urllib.request.urlopen(req, timeout=30) as resp:
                data = json.load(resp)
            break
        except urllib.error.HTTPError as exc:
            if exc.code in (429, 500, 502, 503, 504) and attempt < len(retry_delays):
                delay = retry_delays[attempt]
                log(f"STAC カタログ取得が HTTP {exc.code} で失敗したため {delay} 秒後に再試行します...")
                time.sleep(delay)
                continue
            raise

    latest = data.get("latest")
    if not latest or not isinstance(latest, str):
        raise RuntimeError(f"STAC カタログから latest リリース名を取得できませんでした: {data.keys()}")
    return latest


def fetch_latest_release() -> str:
    """最新リリース名を S3 バケットから直接取得し、失敗時のみ STAC カタログへフォールバックする。"""
    try:
        return _fetch_latest_release_from_s3()
    except (urllib.error.URLError, ET.ParseError, RuntimeError, OSError) as s3_exc:
        log(f"警告: S3 バケットからの最新リリース取得に失敗しました ({s3_exc})。STAC カタログへフォールバックします。")
        try:
            return _fetch_latest_release_from_stac()
        except Exception as stac_exc:
            raise RuntimeError(
                f"最新リリース名の取得に失敗しました (S3: {s3_exc} / STAC: {stac_exc})"
            ) from stac_exc


def sql_quote(value: str) -> str:
    """SQL 文字列リテラル用にシングルクォートをエスケープする。"""
    return "'" + value.replace("'", "''") + "'"


def parse_csv_list(raw: str | None, upper: bool = False) -> list[str] | None:
    """カンマ区切りの引数を整形済みリストへ変換する。空なら None。"""
    if not raw:
        return None
    items: list[str] = []
    for part in raw.split(","):
        cleaned = part.strip()
        if not cleaned:
            continue
        items.append(cleaned.upper() if upper else cleaned)
    return items or None


def build_lang_select_sql(alias: str = "") -> str:
    """names.common から 11 言語を取り出す DuckDB SELECT 句を生成する。"""
    prefix = f"{alias}." if alias else ""
    parts: list[str] = []
    for lang, keys in TARGET_LANGUAGES.items():
        col_name = f"name_{lang.lower().replace('-', '_')}"
        coalesce_args = ", ".join(f"{prefix}names.common[{sql_quote(k)}]" for k in keys)
        parts.append(f"COALESCE({coalesce_args}) AS {col_name}")
    return ",\n            ".join(parts)


def lang_column_name(lang: str) -> str:
    """言語タグに対応する DuckDB 一時テーブルの列名を返す。"""
    return f"name_{lang.lower().replace('-', '_')}"


def get_subtype_spec(subtype: str, unknown_seen: set[str]) -> tuple[int, float]:
    """subtype の階層ランクと簡略化トレランス（度）を返す。"""
    spec = SUBTYPE_SPECS.get(subtype)
    if spec is not None:
        return spec
    if subtype not in unknown_seen:
        unknown_seen.add(subtype)
        log(
            f"警告: 未知の subtype '{subtype}' を検出しました。"
            f"rank={DEFAULT_SUBTYPE_RANK}, tol={DEFAULT_SUBTYPE_TOLERANCE} として取り込みます。"
        )
    return (DEFAULT_SUBTYPE_RANK, DEFAULT_SUBTYPE_TOLERANCE)


def create_sqlite_schema(conn: sqlite3.Connection, include_points: bool) -> None:
    """出力 SQLite DB のスキーマを作成する。"""
    conn.execute(f"PRAGMA page_size = {PAGE_SIZE};")
    conn.executescript(
        """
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
        """
    )
    if include_points:
        conn.executescript(
            """
            CREATE TABLE division_points (
                id           INTEGER PRIMARY KEY,
                division_id  INTEGER NOT NULL,
                subtype_rank INTEGER NOT NULL,
                lon_e5       INTEGER NOT NULL,
                lat_e5       INTEGER NOT NULL
            );

            CREATE VIRTUAL TABLE division_points_rtree USING rtree(
                id, min_lon, max_lon, min_lat, max_lat
            );
            """
        )


def build_filter_clause(
    countries: list[str] | None,
    subtypes: list[str] | None,
    include_subtypes: bool = True,
) -> str:
    """countries / subtypes フィルタの WHERE 条件文字列を生成する。"""
    conditions: list[str] = []
    if countries:
        in_list = ", ".join(sql_quote(c) for c in countries)
        conditions.append(f"country IN ({in_list})")
    if include_subtypes and subtypes:
        in_list = ", ".join(sql_quote(s) for s in subtypes)
        conditions.append(f"subtype IN ({in_list})")
    return " AND ".join(conditions) if conditions else "TRUE"


def prepare_cached_parquet(
    duck: duckdb.DuckDBPyConnection,
    release: str,
    countries: list[str] | None,
    subtypes: list[str] | None,
    cache_dir: pathlib.Path,
) -> tuple[pathlib.Path, pathlib.Path]:
    """Overture Maps の S3 から必要な列だけをローカル Parquet に抽出・キャッシュする。"""
    cache_dir.mkdir(parents=True, exist_ok=True)
    country_tag = "all" if not countries else "-".join(sorted(countries))
    subtype_tag = "all" if not subtypes else "-".join(sorted(subtypes))
    # ファイル名が長くなりすぎるのを避ける
    if len(country_tag) > 40:
        country_tag = f"{len(countries)}countries"
    if len(subtype_tag) > 40:
        subtype_tag = f"{len(subtypes)}subtypes"

    all_area_cache = cache_dir / f"division_area_{release}_{country_tag}_all.parquet"
    area_cache = cache_dir / f"division_area_{release}_{country_tag}_{subtype_tag}.parquet"
    # division テーブルは祖先解決・ポイント補完に使うため subtypes で絞らない
    div_cache = cache_dir / f"division_{release}_{country_tag}_all.parquet"

    area_s3 = f"{S3_BUCKET_PREFIX}/{release}/theme=divisions/type=division_area/*.parquet"
    div_s3 = f"{S3_BUCKET_PREFIX}/{release}/theme=divisions/type=division/*.parquet"

    # subtypes 指定時でも全階層キャッシュが既にあれば、S3 から再取得せずローカルで絞り込む
    if subtypes and all_area_cache.exists():
        log(f"division_area 全階層キャッシュを再利用: {all_area_cache.name}")
        area_cache = all_area_cache
    elif not area_cache.exists():
        log(f"S3 から division_area を抽出中 -> {area_cache.name}")
        where_area = build_filter_clause(countries, subtypes, include_subtypes=True)
        tmp_area = area_cache.with_suffix(".parquet.tmp")
        duck.execute(
            f"""
            COPY (
                SELECT
                    id,
                    division_id,
                    subtype,
                    country,
                    is_land,
                    is_territorial,
                    geometry
                FROM read_parquet('{area_s3}', hive_partitioning=1)
                WHERE {where_area}
            ) TO {sql_quote(tmp_area.as_posix())} (FORMAT PARQUET, COMPRESSION ZSTD)
            """
        )
        tmp_area.replace(area_cache)
        size_mb = area_cache.stat().st_size / (1024 * 1024)
        log(f"division_area キャッシュ完了: {size_mb:.1f} MB")
    else:
        log(f"division_area キャッシュを再利用: {area_cache.name}")

    if not div_cache.exists():
        log(f"S3 から division を抽出中 -> {div_cache.name}")
        where_div = build_filter_clause(countries, None, include_subtypes=False)
        lang_sql = build_lang_select_sql()
        tmp_div = div_cache.with_suffix(".parquet.tmp")
        duck.execute(
            f"""
            COPY (
                SELECT
                    id,
                    parent_division_id,
                    subtype,
                    country,
                    names."primary" AS primary_name,
                    {lang_sql},
                    CASE
                        WHEN ST_GeometryType(geometry) = 'POINT' THEN ST_Y(geometry)
                        ELSE ST_Y(ST_Centroid(geometry))
                    END AS lat,
                    CASE
                        WHEN ST_GeometryType(geometry) = 'POINT' THEN ST_X(geometry)
                        ELSE ST_X(ST_Centroid(geometry))
                    END AS lon
                FROM read_parquet('{div_s3}', hive_partitioning=1)
                WHERE {where_div}
            ) TO {sql_quote(tmp_div.as_posix())} (FORMAT PARQUET, COMPRESSION ZSTD)
            """
        )
        tmp_div.replace(div_cache)
        size_mb = div_cache.stat().st_size / (1024 * 1024)
        log(f"division キャッシュ完了: {size_mb:.1f} MB")
    else:
        log(f"division キャッシュを再利用: {div_cache.name}")

    return area_cache, div_cache


def register_deduped_areas(
    duck: duckdb.DuckDBPyConnection,
    area_parquet: pathlib.Path,
    geometry_mode: str,
    subtypes: list[str] | None = None,
) -> int:
    """division_area を division_id ごとに 1 行へ重複排除し、一時テーブル deduped_areas を作る。"""
    if geometry_mode == "territorial":
        order_expr = "is_territorial DESC, is_land DESC, id ASC"
    else:
        order_expr = "is_land DESC, is_territorial DESC, id ASC"

    where_clause = build_filter_clause(None, subtypes, include_subtypes=True)
    duck.execute(
        f"""
        CREATE OR REPLACE TEMP TABLE deduped_areas AS
        SELECT
            division_id,
            subtype,
            country,
            is_land,
            is_territorial,
            geometry
        FROM (
            SELECT
                *,
                ROW_NUMBER() OVER (PARTITION BY division_id ORDER BY {order_expr}) AS rn
            FROM read_parquet({sql_quote(area_parquet.as_posix())})
            WHERE {where_clause}
        )
        WHERE rn = 1
        """
    )
    count = duck.execute("SELECT COUNT(*) FROM deduped_areas").fetchone()[0]
    log(f"重複排除後の division_area 件数 ({geometry_mode}): {count:,}")
    return int(count)


def load_missing_ancestors_from_s3(
    duck: duckdb.DuckDBPyConnection,
    release: str,
    known_ids: set[str],
    pending_parent_ids: set[str],
) -> list[tuple]:
    """ローカル抽出結果に含まれない国外の祖先 division を S3 から反復取得する。"""
    div_s3 = f"{S3_BUCKET_PREFIX}/{release}/theme=divisions/type=division/*.parquet"
    lang_sql = build_lang_select_sql()
    fetched_rows: list[tuple] = []
    frontier = {pid for pid in pending_parent_ids if pid and pid not in known_ids}

    while frontier:
        log(f"対象国フィルタ外の祖先 division を S3 から取得中: {len(frontier):,} 件")
        id_list = sorted(frontier)
        next_frontier: set[str] = set()
        for start in range(0, len(id_list), 500):
            batch = id_list[start : start + 500]
            in_sql = ", ".join(sql_quote(i) for i in batch)
            rows = duck.execute(
                f"""
                SELECT
                    id,
                    parent_division_id,
                    subtype,
                    country,
                    names."primary" AS primary_name,
                    {lang_sql},
                    CASE
                        WHEN ST_GeometryType(geometry) = 'POINT' THEN ST_Y(geometry)
                        ELSE ST_Y(ST_Centroid(geometry))
                    END AS lat,
                    CASE
                        WHEN ST_GeometryType(geometry) = 'POINT' THEN ST_X(geometry)
                        ELSE ST_X(ST_Centroid(geometry))
                    END AS lon
                FROM read_parquet('{div_s3}', hive_partitioning=1)
                WHERE id IN ({in_sql})
                """
            ).fetchall()
            for row in rows:
                oid = row[0]
                if oid not in known_ids:
                    known_ids.add(oid)
                    fetched_rows.append(row)
                    parent_oid = row[1]
                    if parent_oid and parent_oid not in known_ids:
                        next_frontier.add(parent_oid)
        frontier = next_frontier

    return fetched_rows


def populate_divisions(
    duck: duckdb.DuckDBPyConnection,
    conn: sqlite3.Connection,
    div_parquet: pathlib.Path,
    release: str,
    countries: list[str] | None,
    include_points: bool,
    unknown_subtypes: set[str],
) -> dict[str, int]:
    """divisions / division_names（および必要時 division_points）を SQLite へ投入する。

    戻り値:
      - overture_id -> 整数 division.id のマップ
    """
    log("divisions と祖先階層を解決中...")
    lang_cols = [lang_column_name(lang) for lang in TARGET_LANGUAGES]
    select_lang_cols = ", ".join(lang_cols)

    # ローカルの division テーブル全体を一度辞書へ読み込む（日本なら約 22 万件、全世界でも必要列のみ）。
    # --include-points 時は全 division、通常時はポリゴンを持つ division とその祖先だけを残す。
    area_div_ids = {
        r[0] for r in duck.execute("SELECT division_id FROM deduped_areas").fetchall()
    }
    log(f"ポリゴン対象 division_id 数: {len(area_div_ids):,}")

    # parent_division_id -> row 解決用にメモリ効率よく走査するため、まず全行の親リンクと必要行を読む
    if include_points:
        query = f"""
            SELECT id, parent_division_id, subtype, country, primary_name, {select_lang_cols}, lat, lon
            FROM read_parquet({sql_quote(div_parquet.as_posix())})
        """
    else:
        # ポリゴンを持つ division から祖先を辿る再帰 CTE（ローカル Parquet に対する処理なので高速）
        query = f"""
            WITH RECURSIVE src AS (
                SELECT id, parent_division_id, subtype, country, primary_name, {select_lang_cols}, lat, lon
                FROM read_parquet({sql_quote(div_parquet.as_posix())})
            ),
            needed AS (
                SELECT d.id, d.parent_division_id
                FROM src d
                JOIN deduped_areas a ON a.division_id = d.id
                UNION
                SELECT p.id, p.parent_division_id
                FROM src p
                JOIN needed n ON n.parent_division_id = p.id
            )
            SELECT s.*
            FROM src s
            JOIN (SELECT DISTINCT id FROM needed) n ON n.id = s.id
        """

    rows = duck.execute(query).fetchall()
    by_oid: dict[str, tuple] = {row[0]: row for row in rows}

    # 対象国フィルタで漏れた祖先（例: 属領の本国）があれば S3 から取得
    if countries:
        missing_parents = {
            row[1] for row in by_oid.values() if row[1] and row[1] not in by_oid
        }
        if missing_parents:
            extra_rows = load_missing_ancestors_from_s3(
                duck, release, set(by_oid.keys()), missing_parents
            )
            for row in extra_rows:
                by_oid[row[0]] = row

    # division_area にあるが division に存在しなかった孤児 ID の安全確認
    orphan_ids = area_div_ids - set(by_oid.keys())
    if orphan_ids:
        log(f"警告: division テーブルに見つからない division_area の division_id が {len(orphan_ids):,} 件あります。")

    # 階層ランクの昇順・ID 昇順で決定論的に整数 ID を採番する
    en_idx = 5 + list(TARGET_LANGUAGES.keys()).index("en")
    non_en_indices = [
        (lang, 5 + i)
        for i, lang in enumerate(TARGET_LANGUAGES.keys())
        if lang != "en"
    ]
    lat_idx = 5 + len(TARGET_LANGUAGES)
    lon_idx = lat_idx + 1

    sorted_oids = sorted(
        by_oid.keys(),
        key=lambda oid: (get_subtype_spec(by_oid[oid][2] or "", unknown_subtypes)[0], oid),
    )
    oid_to_id: dict[str, int] = {oid: idx for idx, oid in enumerate(sorted_oids, start=1)}

    div_batch: list[tuple] = []
    name_batch: list[tuple] = []
    used_subtypes: dict[int, str] = {}
    for oid in sorted_oids:
        row = by_oid[oid]
        div_id = oid_to_id[oid]
        parent_oid = row[1]
        parent_id = oid_to_id.get(parent_oid) if parent_oid else None
        subtype = row[2] or ""
        subtype_rank, _ = get_subtype_spec(subtype, unknown_subtypes)
        used_subtypes.setdefault(subtype_rank, subtype)
        country_code = row[3]
        en_val = row[en_idx]
        primary_name = row[4] if row[4] is not None else (en_val or "")
        en_name = en_val if (en_val is not None and en_val != primary_name) else None
        lat = row[lat_idx]
        lon = row[lon_idx]
        lat_e5 = round(lat * DIVISION_COORD_SCALE) if (lat is not None and math.isfinite(lat)) else None
        lon_e5 = round(lon * DIVISION_COORD_SCALE) if (lon is not None and math.isfinite(lon)) else None

        div_batch.append(
            (div_id, parent_id, subtype_rank, country_code, primary_name, en_name, lat_e5, lon_e5)
        )
        # en 以外の 10 言語は、欠落による英語への誤フォールバックを防ぐため省略せず格納する
        for lang, col_idx in non_en_indices:
            localized = row[col_idx]
            if localized:
                name_batch.append((div_id, lang, localized))

        if len(div_batch) >= 10_000:
            conn.executemany(
                "INSERT INTO divisions (id, parent_id, subtype_rank, country_code, primary_name, en_name, lat_e5, lon_e5) "
                "VALUES (?, ?, ?, ?, ?, ?, ?, ?)",
                div_batch,
            )
            div_batch.clear()
        if len(name_batch) >= 50_000:
            conn.executemany(
                "INSERT INTO division_names (division_id, lang, name) VALUES (?, ?, ?)",
                name_batch,
            )
            name_batch.clear()

    if div_batch:
        conn.executemany(
            "INSERT INTO divisions (id, parent_id, subtype_rank, country_code, primary_name, en_name, lat_e5, lon_e5) "
            "VALUES (?, ?, ?, ?, ?, ?, ?, ?)",
            div_batch,
        )
    if name_batch:
        conn.executemany(
            "INSERT INTO division_names (division_id, lang, name) VALUES (?, ?, ?)",
            name_batch,
        )

    conn.executemany(
        "INSERT OR IGNORE INTO subtypes (rank, name) VALUES (?, ?)",
        sorted(used_subtypes.items()),
    )

    log(f"divisions 投入完了: {len(oid_to_id):,} 件（subtype {len(used_subtypes)} 種）")
    return oid_to_id


def _quantized_bbox_from_mdpg1(blob: bytes, scale: int = mdpg.COORD_SCALE) -> tuple[float, float, float, float]:
    """MDPG1 バイナリの量子化後座標から外接矩形 (min_lon, max_lon, min_lat, max_lat) を求める。"""
    rings = mdpg.decode_mdpg1(blob)
    outer = rings[0]
    min_qx = outer[0][0]
    max_qx = outer[0][0]
    min_qy = outer[0][1]
    max_qy = outer[0][1]
    for qx, qy in outer[1:]:
        if qx < min_qx:
            min_qx = qx
        elif qx > max_qx:
            max_qx = qx
        if qy < min_qy:
            min_qy = qy
        elif qy > max_qy:
            max_qy = qy
    return (min_qx / scale, max_qx / scale, min_qy / scale, max_qy / scale)


def _build_subtype_rank_case_sql() -> str:
    """subtype から subtype_rank へ変換する DuckDB CASE 式を生成する。"""
    parts = [f"WHEN {sql_quote(st)} THEN {rank}" for st, (rank, _) in SUBTYPE_SPECS.items()]
    return f"CASE subtype {' '.join(parts)} ELSE {DEFAULT_SUBTYPE_RANK} END"


def _dump_and_insert_polygons(
    duck: duckdb.DuckDBPyConnection,
    conn: sqlite3.Connection,
    oid_to_id: dict[str, int],
    tolerance_scale: float,
    coord_scale: int,
    stats_by_subtype: dict[str, dict[str, int]],
    next_polygon_id: int,
    target_oids_sql: str | None = None,
    use_simplify: bool = True,
) -> tuple[int, set[int], set[str], int]:
    """deduped_areas を簡略化・単一 Polygon 展開して polygons / polygons_rtree へ挿入する。

    polygons.id は subtype_rank DESC, area_deg2 ASC, division_id ASC の順に採番するため、
    検索時は ORDER BY p.id ASC だけで最詳細・最小面積順になる。

    戻り値:
      - 次の polygon_id
      - 有効なポリゴンを 1 つ以上挿入した整数 division_id の集合
      - パーツが 1 つも残らず退化した overture division_id の集合
      - 量子化で退化（面積ゼロ等）して除外されたパーツ件数
    """
    case_parts: list[str] = []
    where_clause = f"WHERE division_id IN ({target_oids_sql})" if target_oids_sql else ""
    rank_expr = _build_subtype_rank_case_sql()

    # DuckDB でサブクエリ内に ST_SimplifyPreserveTopology を 1 回だけ評価してから ST_Dump で展開する
    if use_simplify and tolerance_scale > 0:
        for st, (_, base_tol) in SUBTYPE_SPECS.items():
            tol = base_tol * tolerance_scale
            case_parts.append(f"WHEN {sql_quote(st)} THEN {tol:.10f}")
        default_tol = DEFAULT_SUBTYPE_TOLERANCE * tolerance_scale
        tol_expr = f"CASE subtype {' '.join(case_parts)} ELSE {default_tol:.10f} END"
        prepared_sql = f"""
            WITH simplified_src AS (
                SELECT
                    division_id,
                    subtype,
                    ({rank_expr}) AS subtype_rank,
                    geometry AS orig_geom,
                    TRY(ST_SimplifyPreserveTopology(geometry, ({tol_expr}))) AS simp_geom
                FROM deduped_areas
                {where_clause}
            ),
            chosen AS (
                SELECT
                    division_id,
                    subtype,
                    subtype_rank,
                    CASE
                        WHEN simp_geom IS NOT NULL
                             AND NOT ST_IsEmpty(simp_geom)
                             AND ST_GeometryType(simp_geom) IN ('POLYGON', 'MULTIPOLYGON')
                        THEN simp_geom
                        ELSE orig_geom
                    END AS geom
                FROM simplified_src
            ),
            dumped AS (
                SELECT
                    division_id,
                    subtype,
                    subtype_rank,
                    UNNEST(ST_Dump(geom)).geom AS part_geom
                FROM chosen
            )
            SELECT
                division_id,
                subtype,
                ST_AsWKB(part_geom) AS wkb
            FROM dumped
            WHERE ST_GeometryType(part_geom) = 'POLYGON'
            ORDER BY subtype_rank DESC, ST_Area(part_geom) ASC, division_id ASC
        """
    else:
        prepared_sql = f"""
            WITH dumped AS (
                SELECT
                    division_id,
                    subtype,
                    ({rank_expr}) AS subtype_rank,
                    UNNEST(ST_Dump(geometry)).geom AS part_geom
                FROM deduped_areas
                {where_clause}
            )
            SELECT
                division_id,
                subtype,
                ST_AsWKB(part_geom) AS wkb
            FROM dumped
            WHERE ST_GeometryType(part_geom) = 'POLYGON'
            ORDER BY subtype_rank DESC, ST_Area(part_geom) ASC, division_id ASC
        """

    cursor = duck.execute(prepared_sql)

    poly_batch: list[tuple] = []
    rtree_batch: list[tuple] = []
    inserted_div_ids: set[int] = set()
    seen_oids: set[str] = set()
    succeeded_oids: set[str] = set()
    quantized_dropped = 0
    poly_id = next_polygon_id

    while True:
        rows = cursor.fetchmany(_FETCH_BATCH_SIZE)
        if not rows:
            break
        for oid, subtype, wkb in rows:
            seen_oids.add(oid)
            div_id = oid_to_id.get(oid)
            if div_id is None or wkb is None:
                continue
            rings = mdpg.parse_wkb_polygon(bytes(wkb))
            blob = mdpg.encode_mdpg1(rings, scale=coord_scale)
            if blob is None:
                quantized_dropped += 1
                continue
            min_lon, max_lon, min_lat, max_lat = _quantized_bbox_from_mdpg1(blob, scale=coord_scale)
            vertices = mdpg.count_vertices_mdpg1(blob)

            poly_batch.append((poly_id, div_id, blob))
            rtree_batch.append((poly_id, min_lon, max_lon, min_lat, max_lat))
            poly_id += 1
            inserted_div_ids.add(div_id)
            succeeded_oids.add(oid)

            st_stat = stats_by_subtype.setdefault(
                subtype or "",
                {"divisions": 0, "polygons": 0, "vertices": 0, "blob_bytes": 0},
            )
            st_stat["polygons"] += 1
            st_stat["vertices"] += vertices
            st_stat["blob_bytes"] += len(blob)

        if len(poly_batch) >= 10_000:
            conn.executemany(
                "INSERT INTO polygons (id, division_id, geom) VALUES (?, ?, ?)",
                poly_batch,
            )
            conn.executemany(
                "INSERT INTO polygons_rtree (id, min_lon, max_lon, min_lat, max_lat) VALUES (?, ?, ?, ?, ?)",
                rtree_batch,
            )
            poly_batch.clear()
            rtree_batch.clear()
            if (poly_id - 1) % 100_000 < 10_000:
                log(f"  ポリゴン挿入中... {poly_id - 1:,} パーツ完了")

    if poly_batch:
        conn.executemany(
            "INSERT INTO polygons (id, division_id, geom) VALUES (?, ?, ?)",
            poly_batch,
        )
        conn.executemany(
            "INSERT INTO polygons_rtree (id, min_lon, max_lon, min_lat, max_lat) VALUES (?, ?, ?, ?, ?)",
            rtree_batch,
        )

    degenerate_oids = seen_oids - succeeded_oids
    return poly_id, inserted_div_ids, degenerate_oids, quantized_dropped


def populate_polygons(
    duck: duckdb.DuckDBPyConnection,
    conn: sqlite3.Connection,
    oid_to_id: dict[str, int],
    tolerance_scale: float,
    coord_scale: int,
) -> tuple[set[int], dict[str, dict[str, int]]]:
    """全 division_area のポリゴンを簡略化・MDPG1 化して SQLite へ投入する。"""
    log(
        f"ポリゴンの簡略化・MDPG1 エンコードを開始 "
        f"(tolerance_scale={tolerance_scale}, coord_scale={coord_scale})..."
    )
    stats_by_subtype: dict[str, dict[str, int]] = {}
    all_area_oids = {
        r[0] for r in duck.execute("SELECT division_id FROM deduped_areas").fetchall()
    }

    next_id, inserted_div_ids, degenerate_oids, quantized_dropped = _dump_and_insert_polygons(
        duck,
        conn,
        oid_to_id,
        tolerance_scale,
        coord_scale,
        stats_by_subtype,
        next_polygon_id=1,
        use_simplify=(tolerance_scale > 0),
    )

    # 簡略化でパーツが 0 件になってしまった division があれば、元ジオメトリで救済する
    missing_oids = {
        oid for oid in all_area_oids if oid in oid_to_id and oid_to_id[oid] not in inserted_div_ids
    }
    retry_oids = (degenerate_oids | missing_oids) & set(oid_to_id.keys())
    retried_dropped = 0
    if retry_oids and tolerance_scale > 0:
        log(f"簡略化で退化した {len(retry_oids):,} 件の division を元ジオメトリで再試行します...")
        id_list = sorted(retry_oids)
        for start in range(0, len(id_list), 500):
            batch = id_list[start : start + 500]
            in_sql = ", ".join(sql_quote(oid) for oid in batch)
            next_id, retried_ids, _, dropped = _dump_and_insert_polygons(
                duck,
                conn,
                oid_to_id,
                tolerance_scale=0.0,
                coord_scale=coord_scale,
                stats_by_subtype=stats_by_subtype,
                next_polygon_id=next_id,
                target_oids_sql=in_sql,
                use_simplify=False,
            )
            inserted_div_ids.update(retried_ids)
            retried_dropped += dropped

    log(
        f"ポリゴン投入完了: {next_id - 1:,} パーツ（有効 division {len(inserted_div_ids):,} 件、"
        f"量子化退化スキップ: 初回 {quantized_dropped:,} 件 / 再試行 {retried_dropped:,} 件）"
    )
    return inserted_div_ids, stats_by_subtype


def populate_points(
    conn: sqlite3.Connection,
    inserted_div_ids: set[int],
) -> int:
    """ポリゴンを持たない division の代表点を division_points / division_points_rtree へ投入する。"""
    log("ポリゴンを持たない division の代表点を投入中...")
    cur = conn.execute(
        "SELECT id, subtype_rank, lon_e5, lat_e5 FROM divisions WHERE lon_e5 IS NOT NULL AND lat_e5 IS NOT NULL"
    )
    pt_batch: list[tuple] = []
    rtree_batch: list[tuple] = []
    pt_id = 1
    while True:
        rows = cur.fetchmany(10_000)
        if not rows:
            break
        for div_id, subtype_rank, lon_e5, lat_e5 in rows:
            if div_id in inserted_div_ids:
                continue
            lon = lon_e5 / DIVISION_COORD_SCALE
            lat = lat_e5 / DIVISION_COORD_SCALE
            pt_batch.append((pt_id, div_id, subtype_rank, int(lon_e5), int(lat_e5)))
            rtree_batch.append((pt_id, lon, lon, lat, lat))
            pt_id += 1
        if len(pt_batch) >= 20_000:
            conn.executemany(
                "INSERT INTO division_points (id, division_id, subtype_rank, lon_e5, lat_e5) VALUES (?, ?, ?, ?, ?)",
                pt_batch,
            )
            conn.executemany(
                "INSERT INTO division_points_rtree (id, min_lon, max_lon, min_lat, max_lat) VALUES (?, ?, ?, ?, ?)",
                rtree_batch,
            )
            pt_batch.clear()
            rtree_batch.clear()
    if pt_batch:
        conn.executemany(
            "INSERT INTO division_points (id, division_id, subtype_rank, lon_e5, lat_e5) VALUES (?, ?, ?, ?, ?)",
            pt_batch,
        )
        conn.executemany(
            "INSERT INTO division_points_rtree (id, min_lon, max_lon, min_lat, max_lat) VALUES (?, ?, ?, ?, ?)",
            rtree_batch,
        )
    count = pt_id - 1
    log(f"代表点投入完了: {count:,} 件")
    return count


def compress_output(db_path: pathlib.Path, method: str, zstd_level: int = 19) -> pathlib.Path | None:
    """出力 DB を指定方式（zstd / gzip）で圧縮し、出力パスを返す。"""
    if method == "none":
        return None
    if method == "zstd":
        out_path = db_path.with_suffix(db_path.suffix + ".zst")
        log(f"zstd 圧縮中 (level={zstd_level}) -> {out_path.name}")
        cctx = zstandard.ZstdCompressor(level=zstd_level, threads=-1)
        with db_path.open("rb") as src, out_path.open("wb") as dst:
            cctx.copy_stream(src, dst)
        return out_path
    if method == "gzip":
        out_path = db_path.with_suffix(db_path.suffix + ".gz")
        log(f"gzip 圧縮中 -> {out_path.name}")
        with db_path.open("rb") as src, out_path.open("wb") as dst_raw:
            with gzip.GzipFile(filename="", mode="wb", compresslevel=6, fileobj=dst_raw, mtime=0) as dst:
                while chunk := src.read(1024 * 1024):
                    dst.write(chunk)
        return out_path
    raise ValueError(f"未対応の圧縮方式: {method}")


def print_build_summary(
    conn: sqlite3.Connection,
    db_path: pathlib.Path,
    compressed_path: pathlib.Path | None,
    stats_by_subtype: dict[str, dict[str, int]],
    elapsed_sec: float,
) -> None:
    """ビルド結果の統計情報を表示する。"""
    div_counts = dict(
        conn.execute(
            "SELECT s.name, COUNT(*) FROM divisions d JOIN subtypes s ON s.rank = d.subtype_rank GROUP BY s.name"
        ).fetchall()
    )
    all_subtypes = sorted(
        set(div_counts.keys()) | set(stats_by_subtype.keys()),
        key=lambda s: SUBTYPE_SPECS.get(s, (DEFAULT_SUBTYPE_RANK, 0.0))[0],
    )
    print("\n=== ビルド統計 ===")
    print(f"{'subtype':14s} {'divisions':>10s} {'polygons':>10s} {'vertices':>12s} {'blob (MB)':>10s}")
    total_divs = total_polys = total_verts = total_bytes = 0
    for st in all_subtypes:
        d_cnt = div_counts.get(st, 0)
        s = stats_by_subtype.get(st, {})
        p_cnt = s.get("polygons", 0)
        v_cnt = s.get("vertices", 0)
        b_cnt = s.get("blob_bytes", 0)
        total_divs += d_cnt
        total_polys += p_cnt
        total_verts += v_cnt
        total_bytes += b_cnt
        print(f"{st:14s} {d_cnt:>10,} {p_cnt:>10,} {v_cnt:>12,} {b_cnt / (1024 * 1024):>10.2f}")
    print("-" * 60)
    print(f"{'TOTAL':14s} {total_divs:>10,} {total_polys:>10,} {total_verts:>12,} {total_bytes / (1024 * 1024):>10.2f}")

    name_count = conn.execute("SELECT COUNT(*) FROM division_names").fetchone()[0]
    raw_size = db_path.stat().st_size
    print(f"\ndivision_names 行数: {name_count:,}")
    print(f"出力 SQLite サイズ : {raw_size / (1024 * 1024):.2f} MB ({raw_size:,} bytes)")
    if compressed_path is not None:
        comp_size = compressed_path.stat().st_size
        ratio = (comp_size / raw_size * 100.0) if raw_size > 0 else 0.0
        print(f"圧縮後サイズ       : {comp_size / (1024 * 1024):.2f} MB ({ratio:.1f}%) -> {compressed_path}")
    print(f"所要時間           : {elapsed_sec:.1f} 秒")


def compute_sha256(path: pathlib.Path) -> str:
    """ファイルの SHA-256 ハッシュをストリーミング計算して 16 進文字列で返す。"""
    digest = hashlib.sha256()
    with path.open("rb") as f:
        while chunk := f.read(1024 * 1024):
            digest.update(chunk)
    return digest.hexdigest()


def compressed_path_for(db_path: pathlib.Path, method: str) -> pathlib.Path | None:
    """圧縮方式に対応する出力ファイルパスを返す。none なら None。"""
    if method == "none":
        return None
    if method == "zstd":
        return db_path.with_suffix(db_path.suffix + ".zst")
    if method == "gzip":
        return db_path.with_suffix(db_path.suffix + ".gz")
    raise ValueError(f"未対応の圧縮方式: {method}")


def make_manifest_entry(
    db_path: pathlib.Path,
    compressed_path: pathlib.Path | None,
    compression: str,
    base_url: str | None,
) -> dict[str, object]:
    """生成済み DB（および圧縮ファイル）から manifest.json の 1 パック分の要素を作る。"""
    with sqlite3.connect(f"file:{db_path}?mode=ro", uri=True) as ro_conn:
        meta = dict(ro_conn.execute("SELECT key, value FROM meta").fetchall())
        divisions_count = int(ro_conn.execute("SELECT COUNT(*) FROM divisions").fetchone()[0])
        polygons_count = int(ro_conn.execute("SELECT COUNT(*) FROM polygons").fetchone()[0])

    uncompressed_bytes = db_path.stat().st_size
    uncompressed_sha256 = compute_sha256(db_path)

    if compressed_path is not None:
        download_path = compressed_path
        download_bytes = compressed_path.stat().st_size
        download_sha256 = compute_sha256(compressed_path)
    else:
        download_path = db_path
        download_bytes = uncompressed_bytes
        download_sha256 = uncompressed_sha256

    entry: dict[str, object] = {
        "id": meta.get("pack_id", "custom"),
        "countries": meta.get("countries", "ALL"),
        "subtypes": meta.get("subtypes", "ALL"),
        "coordScale": int(meta.get("coord_scale", str(mdpg.COORD_SCALE))),
        "toleranceScale": float(meta.get("tolerance_scale", "1.0")),
        "geometryMode": meta.get("geometry_mode", "territorial"),
        "divisionsCount": divisions_count,
        "polygonsCount": polygons_count,
        "compression": compression,
        "fileName": download_path.name,
        "downloadBytes": download_bytes,
        "downloadSha256": download_sha256,
        "uncompressedBytes": uncompressed_bytes,
        "uncompressedSha256": uncompressed_sha256,
    }
    if base_url:
        entry["url"] = f"{base_url.rstrip('/')}/{download_path.name}"
    return entry


def write_manifest(
    manifest_path: pathlib.Path,
    release: str,
    entries: list[dict[str, object]],
) -> None:
    """manifest.json を一時ファイル経由で原子的に書き出す。"""
    payload = {
        "schemaVersion": SCHEMA_VERSION,
        "geometryFormat": GEOMETRY_FORMAT,
        "overtureRelease": release,
        "generatedAt": dt.datetime.now(dt.timezone.utc).isoformat(timespec="seconds"),
        "license": LICENSE_TEXT,
        "packs": entries,
    }
    tmp_path = manifest_path.with_name(manifest_path.name + ".tmp")
    tmp_path.write_text(json.dumps(payload, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    os.replace(tmp_path, manifest_path)
    log(f"manifest.json を書き出しました -> {manifest_path}")


def build_single_pack(
    duck: duckdb.DuckDBPyConnection,
    area_parquet: pathlib.Path,
    div_parquet: pathlib.Path,
    output_path: pathlib.Path,
    release: str,
    countries: list[str] | None,
    subtypes: list[str] | None,
    geometry_mode: str,
    tolerance_scale: float,
    coord_scale: int,
    include_points: bool,
    compression: str,
    zstd_level: int,
    pack_id: str,
    base_url: str | None = None,
) -> dict[str, object]:
    """1 パック分の SQLite DB（および任意の圧縮ファイル）を構築し、manifest エントリを返す。"""
    t0 = time.perf_counter()
    output_path = output_path.resolve()
    output_path.parent.mkdir(parents=True, exist_ok=True)
    tmp_db_path = output_path.with_name(output_path.name + ".tmp")

    log(
        f"ビルド開始: pack_id={pack_id}, release={release}, countries={countries or 'ALL'}, "
        f"subtypes={subtypes or 'ALL'}, geometry_mode={geometry_mode}, "
        f"tolerance_scale={tolerance_scale}, coord_scale={coord_scale}, "
        f"include_points={include_points}, compress={compression}"
        + (f"(L{zstd_level})" if compression == "zstd" else "")
    )

    register_deduped_areas(duck, area_parquet, geometry_mode, subtypes)

    if tmp_db_path.exists():
        tmp_db_path.unlink()

    unknown_subtypes: set[str] = set()
    conn = sqlite3.connect(tmp_db_path)
    try:
        conn.execute("PRAGMA journal_mode = OFF;")
        conn.execute("PRAGMA synchronous = OFF;")
        conn.execute("PRAGMA temp_store = MEMORY;")
        create_sqlite_schema(conn, include_points=include_points)

        oid_to_id = populate_divisions(
            duck,
            conn,
            div_parquet,
            release,
            countries,
            include_points,
            unknown_subtypes,
        )
        inserted_div_ids, stats_by_subtype = populate_polygons(
            duck,
            conn,
            oid_to_id,
            tolerance_scale,
            coord_scale,
        )
        if include_points:
            populate_points(conn, inserted_div_ids)

        built_at = dt.datetime.now(dt.timezone.utc).isoformat(timespec="seconds")
        meta_rows = [
            ("pack_id", pack_id),
            ("schema_version", str(SCHEMA_VERSION)),
            ("geometry_format", GEOMETRY_FORMAT),
            ("coord_scale", str(coord_scale)),
            ("division_coord_scale", str(DIVISION_COORD_SCALE)),
            ("page_size", str(PAGE_SIZE)),
            ("overture_release", release),
            ("built_at", built_at),
            ("countries", ",".join(countries) if countries else "ALL"),
            ("subtypes", ",".join(subtypes) if subtypes else "ALL"),
            ("geometry_mode", geometry_mode),
            ("tolerance_scale", str(tolerance_scale)),
            ("include_points", "1" if include_points else "0"),
            ("license", LICENSE_TEXT),
        ]
        conn.executemany("INSERT INTO meta (key, value) VALUES (?, ?)", meta_rows)
        conn.commit()

        log("SQLite の最適化 (ANALYZE / VACUUM) を実行中...")
        conn.execute("ANALYZE;")
        conn.execute("PRAGMA journal_mode = DELETE;")
        conn.execute("PRAGMA synchronous = FULL;")
        conn.execute("VACUUM;")
        conn.close()
    except Exception:
        conn.close()
        if tmp_db_path.exists():
            tmp_db_path.unlink()
        raise

    os.replace(tmp_db_path, output_path)
    compressed_path = compress_output(output_path, compression, zstd_level)

    with sqlite3.connect(f"file:{output_path}?mode=ro", uri=True) as ro_conn:
        print_build_summary(
            ro_conn,
            output_path,
            compressed_path,
            stats_by_subtype,
            time.perf_counter() - t0,
        )

    return make_manifest_entry(output_path, compressed_path, compression, base_url)


def resolve_pack_options(args: argparse.Namespace, preset_name: str | None) -> dict[str, object]:
    """プリセット値と CLI の明示指定から、1 パック分のビルド設定を解決する。"""
    preset = PRESETS[preset_name] if preset_name is not None else None
    has_override = any(
        [
            args.subtypes is not None,
            args.geometry_mode is not None,
            args.tolerance_scale is not None,
            args.coord_scale is not None,
            args.include_points is not None,
        ]
    )

    if args.subtypes is not None:
        subtypes = parse_csv_list(args.subtypes, upper=False)
    elif preset is not None:
        raw_subtypes = preset["subtypes"]
        subtypes = list(raw_subtypes) if isinstance(raw_subtypes, list) else None
    else:
        subtypes = None

    geometry_mode = (
        args.geometry_mode
        if args.geometry_mode is not None
        else (str(preset["geometry_mode"]) if preset is not None else "territorial")
    )
    tolerance_scale = (
        args.tolerance_scale
        if args.tolerance_scale is not None
        else (float(preset["tolerance_scale"]) if preset is not None else 1.0)
    )
    coord_scale = (
        args.coord_scale
        if args.coord_scale is not None
        else (int(preset["coord_scale"]) if preset is not None else mdpg.COORD_SCALE)
    )
    include_points = (
        args.include_points
        if args.include_points is not None
        else (bool(preset["include_points"]) if preset is not None else False)
    )

    if args.pack_id is not None:
        pack_id = args.pack_id
    elif preset_name is not None and not has_override:
        pack_id = preset_name
    else:
        pack_id = "custom"

    if tolerance_scale < 0:
        raise ValueError("--tolerance-scale は 0 以上を指定してください。")
    if coord_scale <= 0:
        raise ValueError("--coord-scale は正の整数を指定してください。")

    return {
        "pack_id": pack_id,
        "subtypes": subtypes,
        "geometry_mode": geometry_mode,
        "tolerance_scale": tolerance_scale,
        "coord_scale": coord_scale,
        "include_points": include_points,
        "default_filename": str(preset["default_filename"]) if preset is not None else "geocoding.db",
    }


def parse_args(argv: Iterable[str] | None = None) -> argparse.Namespace:
    """CLI 引数をパースする。"""
    parser = argparse.ArgumentParser(
        description="Overture Maps の divisions テーマからオフライン逆ジオコーディング用 SQLite DB (geocoding.db) を構築します。"
    )
    parser.add_argument("--output", default=None, type=pathlib.Path, help="単体ビルド時の出力 SQLite ファイルパス")
    parser.add_argument(
        "--preset",
        choices=tuple(PRESETS.keys()),
        default=None,
        help="単体ビルド時に適用する公式パックのプリセット",
    )
    parser.add_argument(
        "--pack-id",
        default=None,
        help="meta.pack_id に記録する識別子（省略時はプリセット名または custom）",
    )
    parser.add_argument(
        "--build-all-presets",
        action="store_true",
        help="公式プリセット（既定 3 パック）を一括ビルドし、manifest.json を生成する",
    )
    parser.add_argument(
        "--presets",
        default=None,
        help=f"--build-all-presets 時に生成するプリセット（カンマ区切り、既定: {','.join(DEFAULT_PRESET_NAMES)}）",
    )
    parser.add_argument(
        "--output-dir",
        default=None,
        type=pathlib.Path,
        help="--build-all-presets 時の出力ディレクトリ（必須）",
    )
    parser.add_argument(
        "--base-url",
        default=None,
        help="manifest.json の各パック url に使うベース URL（任意。例: https://data.example.com/geocoding）",
    )
    parser.add_argument(
        "--skip-existing",
        action="store_true",
        help="--build-all-presets 時に既存ファイルがあるパックの再ビルドをスキップして manifest.json に反映する",
    )
    parser.add_argument("--release", default=None, help="Overture Maps リリース名（省略時は S3 バケットから最新リリースを自動取得）")
    parser.add_argument("--countries", default=None, help="抽出する ISO 3166-1 alpha-2 国コード（カンマ区切り、省略時は全世界）")
    parser.add_argument("--subtypes", default=None, help="抽出する subtype（カンマ区切り、省略時は全 subtype）")
    parser.add_argument(
        "--geometry-mode",
        choices=("territorial", "land"),
        default=None,
        help="同一 division_id で複数ジオメトリがある場合の優先モード（既定: territorial）",
    )
    parser.add_argument(
        "--tolerance-scale",
        type=float,
        default=None,
        help="階層別簡略化トレランスの倍率（既定: 1.0、0 で簡略化なし）",
    )
    parser.add_argument(
        "--coord-scale",
        type=int,
        default=None,
        help="MDPG1 ポリゴン座標の量子化スケール（既定: 100000 ≒ 1.1m、10000 ≒ 11m）",
    )
    parser.add_argument(
        "--include-points",
        action=argparse.BooleanOptionalAction,
        default=None,
        help="ポリゴンを持たない division（代表点のみ）も division_points / division_points_rtree へ含める",
    )
    parser.add_argument(
        "--cache-dir",
        type=pathlib.Path,
        default=None,
        help="DuckDB で抽出した中間 Parquet を保存・再利用するディレクトリ",
    )
    parser.add_argument(
        "--compress",
        choices=("none", "zstd", "gzip"),
        default=None,
        help="出力 DB の圧縮方式（既定: 単体ビルド時は none、--build-all-presets 時は zstd）",
    )
    parser.add_argument(
        "--zstd-level",
        type=int,
        default=19,
        help="--compress zstd 時の圧縮レベル（1〜22、既定: 19）",
    )
    return parser.parse_args(list(argv) if argv is not None else None)


def main(argv: Iterable[str] | None = None) -> int:
    """エントリポイント。"""
    args = parse_args(argv)
    if not (1 <= args.zstd_level <= 22):
        raise ValueError("--zstd-level は 1〜22 の範囲で指定してください。")

    if args.build_all_presets:
        if args.output is not None:
            raise ValueError("--build-all-presets と --output は同時に指定できません。")
        if args.preset is not None:
            raise ValueError("--build-all-presets と --preset は同時に指定できません。")
        if args.pack_id is not None:
            raise ValueError("--build-all-presets と --pack-id は同時に指定できません。")
        if args.output_dir is None:
            raise ValueError("--build-all-presets を使う場合は --output-dir を指定してください。")
        preset_names = parse_csv_list(args.presets, upper=False) or list(DEFAULT_PRESET_NAMES)
        unknown_presets = [name for name in preset_names if name not in PRESETS]
        if unknown_presets:
            raise ValueError(f"未知のプリセットが指定されました: {', '.join(unknown_presets)}")
        compression = args.compress if args.compress is not None else "zstd"
    else:
        if args.output is None:
            raise ValueError("--output または --build-all-presets のいずれかを指定してください。")
        if args.output_dir is not None or args.presets is not None or args.skip_existing:
            raise ValueError("--output-dir / --presets / --skip-existing は --build-all-presets と組み合わせて指定してください。")
        preset_names = []
        compression = args.compress if args.compress is not None else "none"

    countries = parse_csv_list(args.countries, upper=True)
    release = args.release or fetch_latest_release()

    duck = duckdb.connect()
    duck.execute("INSTALL httpfs; LOAD httpfs; INSTALL spatial; LOAD spatial; SET s3_region='us-west-2';")

    temp_dir_ctx = None
    try:
        if args.cache_dir is not None:
            cache_dir = args.cache_dir.resolve()
        else:
            temp_dir_ctx = tempfile.TemporaryDirectory(prefix="mediadeck_geocoding_")
            cache_dir = pathlib.Path(temp_dir_ctx.name)

        if args.build_all_presets:
            output_dir: pathlib.Path = args.output_dir.resolve()
            output_dir.mkdir(parents=True, exist_ok=True)
            total_t0 = time.perf_counter()

            # 既存パックを全スキップできる場合は S3 キャッシュの確認・取得すら行わない
            plan: list[tuple[str, dict[str, object], pathlib.Path, pathlib.Path | None, bool]] = []
            needs_build = False
            for name in preset_names:
                opts = resolve_pack_options(args, name)
                db_path = output_dir / str(opts["default_filename"])
                comp_path = compressed_path_for(db_path, compression)
                exists = db_path.exists() and (comp_path is None or comp_path.exists())
                skip = bool(args.skip_existing and exists)
                if not skip:
                    needs_build = True
                plan.append((name, opts, db_path, comp_path, skip))

            area_parquet: pathlib.Path | None = None
            div_parquet: pathlib.Path | None = None
            if needs_build:
                # 3 パックすべてで共有できるよう、最初の 1 回だけ全階層キャッシュを用意する
                area_parquet, div_parquet = prepare_cached_parquet(
                    duck, release, countries, subtypes=None, cache_dir=cache_dir
                )

            entries: list[dict[str, object]] = []
            for name, opts, db_path, comp_path, skip in plan:
                if skip:
                    log(f"既存ファイルのためスキップ: {name} -> {db_path.name}")
                    entries.append(make_manifest_entry(db_path, comp_path, compression, args.base_url))
                    continue
                assert area_parquet is not None and div_parquet is not None
                entry = build_single_pack(
                    duck=duck,
                    area_parquet=area_parquet,
                    div_parquet=div_parquet,
                    output_path=db_path,
                    release=release,
                    countries=countries,
                    subtypes=opts["subtypes"],  # type: ignore[arg-type]
                    geometry_mode=str(opts["geometry_mode"]),
                    tolerance_scale=float(opts["tolerance_scale"]),
                    coord_scale=int(opts["coord_scale"]),
                    include_points=bool(opts["include_points"]),
                    compression=compression,
                    zstd_level=args.zstd_level,
                    pack_id=str(opts["pack_id"]),
                    base_url=args.base_url,
                )
                entries.append(entry)

            write_manifest(output_dir / "manifest.json", release, entries)
            log(f"一括ビルド完了: {len(entries)} パック（合計 {time.perf_counter() - total_t0:.1f} 秒）")
        else:
            opts = resolve_pack_options(args, args.preset)
            area_parquet, div_parquet = prepare_cached_parquet(
                duck,
                release,
                countries,
                subtypes=opts["subtypes"],  # type: ignore[arg-type]
                cache_dir=cache_dir,
            )
            build_single_pack(
                duck=duck,
                area_parquet=area_parquet,
                div_parquet=div_parquet,
                output_path=args.output,
                release=release,
                countries=countries,
                subtypes=opts["subtypes"],  # type: ignore[arg-type]
                geometry_mode=str(opts["geometry_mode"]),
                tolerance_scale=float(opts["tolerance_scale"]),
                coord_scale=int(opts["coord_scale"]),
                include_points=bool(opts["include_points"]),
                compression=compression,
                zstd_level=args.zstd_level,
                pack_id=str(opts["pack_id"]),
                base_url=args.base_url,
            )
    finally:
        duck.close()
        if temp_dir_ctx is not None:
            temp_dir_ctx.cleanup()

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
