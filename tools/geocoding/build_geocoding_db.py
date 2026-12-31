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
import json
import os
import pathlib
import sqlite3
import sys
import tempfile
import time
import urllib.request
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
SCHEMA_VERSION = 1
GEOMETRY_FORMAT = "MDPG1"
LICENSE_TEXT = "ODbL-1.0 (Overture Maps Foundation / OpenStreetMap contributors)"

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


def fetch_latest_release() -> str:
    """Overture Maps の STAC カタログから最新リリース名を取得する。"""
    req = urllib.request.Request(
        STAC_CATALOG_URL,
        headers={"User-Agent": "MediaDeck-GeocodingBuilder/1.0"},
    )
    with urllib.request.urlopen(req, timeout=30) as resp:
        data = json.load(resp)
    latest = data.get("latest")
    if not latest or not isinstance(latest, str):
        raise RuntimeError(f"STAC カタログから latest リリース名を取得できませんでした: {data.keys()}")
    return latest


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
    conn.executescript(
        """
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
        """
    )
    if include_points:
        conn.executescript(
            """
            CREATE TABLE division_points (
                id           INTEGER PRIMARY KEY,
                division_id  INTEGER NOT NULL,
                subtype_rank INTEGER NOT NULL,
                lon          REAL NOT NULL,
                lat          REAL NOT NULL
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

    area_cache = cache_dir / f"division_area_{release}_{country_tag}_{subtype_tag}.parquet"
    # division テーブルは祖先解決・ポイント補完に使うため subtypes で絞らない
    div_cache = cache_dir / f"division_{release}_{country_tag}_all.parquet"

    area_s3 = f"{S3_BUCKET_PREFIX}/{release}/theme=divisions/type=division_area/*.parquet"
    div_s3 = f"{S3_BUCKET_PREFIX}/{release}/theme=divisions/type=division/*.parquet"

    if not area_cache.exists():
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
) -> int:
    """division_area を division_id ごとに 1 行へ重複排除し、一時テーブル deduped_areas を作る。"""
    if geometry_mode == "territorial":
        order_expr = "is_territorial DESC, is_land DESC, id ASC"
    else:
        order_expr = "is_land DESC, is_territorial DESC, id ASC"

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
    for oid in sorted_oids:
        row = by_oid[oid]
        div_id = oid_to_id[oid]
        parent_oid = row[1]
        parent_id = oid_to_id.get(parent_oid) if parent_oid else None
        subtype = row[2] or ""
        subtype_rank, _ = get_subtype_spec(subtype, unknown_subtypes)
        country_code = row[3]
        en_val = row[en_idx]
        primary_name = row[4] if row[4] is not None else (en_val or "")
        en_name = en_val if (en_val is not None and en_val != primary_name) else None
        lat = row[lat_idx]
        lon = row[lon_idx]

        div_batch.append(
            (div_id, oid, parent_id, subtype, subtype_rank, country_code, primary_name, en_name, lat, lon, 0)
        )
        # en 以外の 10 言語は、欠落による英語への誤フォールバックを防ぐため省略せず格納する
        for lang, col_idx in non_en_indices:
            localized = row[col_idx]
            if localized:
                name_batch.append((div_id, lang, localized))

        if len(div_batch) >= 10_000:
            conn.executemany(
                "INSERT INTO divisions (id, overture_id, parent_id, subtype, subtype_rank, country_code, primary_name, en_name, lat, lon, has_polygon) "
                "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)",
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
            "INSERT INTO divisions (id, overture_id, parent_id, subtype, subtype_rank, country_code, primary_name, en_name, lat, lon, has_polygon) "
            "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)",
            div_batch,
        )
    if name_batch:
        conn.executemany(
            "INSERT INTO division_names (division_id, lang, name) VALUES (?, ?, ?)",
            name_batch,
        )

    log(f"divisions 投入完了: {len(oid_to_id):,} 件")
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


def _dump_and_insert_polygons(
    duck: duckdb.DuckDBPyConnection,
    conn: sqlite3.Connection,
    oid_to_id: dict[str, int],
    tolerance_scale: float,
    unknown_subtypes: set[str],
    stats_by_subtype: dict[str, dict[str, int]],
    next_polygon_id: int,
    target_oids_sql: str | None = None,
    use_simplify: bool = True,
) -> tuple[int, set[int], set[str]]:
    """deduped_areas を簡略化・単一 Polygon 展開して polygons / polygons_rtree へ挿入する。

    戻り値:
      - 次の polygon_id
      - 有効なポリゴンを 1 つ以上挿入した整数 division_id の集合
      - パーツが 1 つも残らず退化した overture division_id の集合
    """
    case_parts: list[str] = []
    where_clause = f"WHERE division_id IN ({target_oids_sql})" if target_oids_sql else ""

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
                    geometry AS orig_geom,
                    TRY(ST_SimplifyPreserveTopology(geometry, ({tol_expr}))) AS simp_geom
                FROM deduped_areas
                {where_clause}
            ),
            chosen AS (
                SELECT
                    division_id,
                    subtype,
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
                    UNNEST(ST_Dump(geom)).geom AS part_geom
                FROM chosen
            )
            SELECT
                division_id,
                subtype,
                ST_Area(part_geom) AS area_deg2,
                ST_AsWKB(part_geom) AS wkb
            FROM dumped
            WHERE ST_GeometryType(part_geom) = 'POLYGON'
        """
    else:
        prepared_sql = f"""
            WITH dumped AS (
                SELECT
                    division_id,
                    subtype,
                    UNNEST(ST_Dump(geometry)).geom AS part_geom
                FROM deduped_areas
                {where_clause}
            )
            SELECT
                division_id,
                subtype,
                ST_Area(part_geom) AS area_deg2,
                ST_AsWKB(part_geom) AS wkb
            FROM dumped
            WHERE ST_GeometryType(part_geom) = 'POLYGON'
        """

    cursor = duck.execute(prepared_sql)

    poly_batch: list[tuple] = []
    rtree_batch: list[tuple] = []
    inserted_div_ids: set[int] = set()
    seen_oids: set[str] = set()
    succeeded_oids: set[str] = set()
    poly_id = next_polygon_id

    while True:
        rows = cursor.fetchmany(_FETCH_BATCH_SIZE)
        if not rows:
            break
        for oid, subtype, area_deg2, wkb in rows:
            seen_oids.add(oid)
            div_id = oid_to_id.get(oid)
            if div_id is None or wkb is None:
                continue
            rings = mdpg.parse_wkb_polygon(bytes(wkb))
            blob = mdpg.encode_mdpg1(rings)
            if blob is None:
                continue
            subtype_rank, _ = get_subtype_spec(subtype or "", unknown_subtypes)
            min_lon, max_lon, min_lat, max_lat = _quantized_bbox_from_mdpg1(blob)
            vertices = mdpg.count_vertices_mdpg1(blob)

            poly_batch.append((poly_id, div_id, subtype_rank, float(area_deg2 or 0.0), blob))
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
                "INSERT INTO polygons (id, division_id, subtype_rank, area_deg2, geom) VALUES (?, ?, ?, ?, ?)",
                poly_batch,
            )
            conn.executemany(
                "INSERT INTO polygons_rtree (id, min_lon, max_lon, min_lat, max_lat) VALUES (?, ?, ?, ?, ?)",
                rtree_batch,
            )
            poly_batch.clear()
            rtree_batch.clear()
            log(f"  ポリゴン挿入中... {poly_id - 1:,} パーツ完了")

    if poly_batch:
        conn.executemany(
            "INSERT INTO polygons (id, division_id, subtype_rank, area_deg2, geom) VALUES (?, ?, ?, ?, ?)",
            poly_batch,
        )
        conn.executemany(
            "INSERT INTO polygons_rtree (id, min_lon, max_lon, min_lat, max_lat) VALUES (?, ?, ?, ?, ?)",
            rtree_batch,
        )

    degenerate_oids = seen_oids - succeeded_oids
    return poly_id, inserted_div_ids, degenerate_oids


def populate_polygons(
    duck: duckdb.DuckDBPyConnection,
    conn: sqlite3.Connection,
    oid_to_id: dict[str, int],
    tolerance_scale: float,
    unknown_subtypes: set[str],
) -> tuple[set[int], dict[str, dict[str, int]]]:
    """全 division_area のポリゴンを簡略化・MDPG1 化して SQLite へ投入する。"""
    log(f"ポリゴンの簡略化・MDPG1 エンコードを開始 (tolerance_scale={tolerance_scale})...")
    stats_by_subtype: dict[str, dict[str, int]] = {}
    all_area_oids = {
        r[0] for r in duck.execute("SELECT division_id FROM deduped_areas").fetchall()
    }

    next_id, inserted_div_ids, degenerate_oids = _dump_and_insert_polygons(
        duck,
        conn,
        oid_to_id,
        tolerance_scale,
        unknown_subtypes,
        stats_by_subtype,
        next_polygon_id=1,
        use_simplify=(tolerance_scale > 0),
    )

    # 簡略化でパーツが 0 件になってしまった division があれば、元ジオメトリで救済する
    missing_oids = {
        oid for oid in all_area_oids if oid in oid_to_id and oid_to_id[oid] not in inserted_div_ids
    }
    retry_oids = (degenerate_oids | missing_oids) & set(oid_to_id.keys())
    if retry_oids and tolerance_scale > 0:
        log(f"簡略化で退化した {len(retry_oids):,} 件の division を元ジオメトリで再試行します...")
        id_list = sorted(retry_oids)
        for start in range(0, len(id_list), 500):
            batch = id_list[start : start + 500]
            in_sql = ", ".join(sql_quote(oid) for oid in batch)
            next_id, retried_ids, _ = _dump_and_insert_polygons(
                duck,
                conn,
                oid_to_id,
                tolerance_scale=0.0,
                unknown_subtypes=unknown_subtypes,
                stats_by_subtype=stats_by_subtype,
                next_polygon_id=next_id,
                target_oids_sql=in_sql,
                use_simplify=False,
            )
            inserted_div_ids.update(retried_ids)

    # has_polygon フラグを更新
    if inserted_div_ids:
        conn.executemany(
            "UPDATE divisions SET has_polygon = 1 WHERE id = ?",
            [(div_id,) for div_id in inserted_div_ids],
        )

    log(f"ポリゴン投入完了: {next_id - 1:,} パーツ（有効 division {len(inserted_div_ids):,} 件）")
    return inserted_div_ids, stats_by_subtype


def populate_points(
    conn: sqlite3.Connection,
    inserted_div_ids: set[int],
) -> int:
    """ポリゴンを持たない division の代表点を division_points / division_points_rtree へ投入する。"""
    log("ポリゴンを持たない division の代表点を投入中...")
    cur = conn.execute(
        "SELECT id, subtype_rank, lon, lat FROM divisions WHERE has_polygon = 0 AND lon IS NOT NULL AND lat IS NOT NULL"
    )
    pt_batch: list[tuple] = []
    rtree_batch: list[tuple] = []
    pt_id = 1
    while True:
        rows = cur.fetchmany(10_000)
        if not rows:
            break
        for div_id, subtype_rank, lon, lat in rows:
            if div_id in inserted_div_ids:
                continue
            pt_batch.append((pt_id, div_id, subtype_rank, float(lon), float(lat)))
            rtree_batch.append((pt_id, float(lon), float(lon), float(lat), float(lat)))
            pt_id += 1
        if len(pt_batch) >= 20_000:
            conn.executemany(
                "INSERT INTO division_points (id, division_id, subtype_rank, lon, lat) VALUES (?, ?, ?, ?, ?)",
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
            "INSERT INTO division_points (id, division_id, subtype_rank, lon, lat) VALUES (?, ?, ?, ?, ?)",
            pt_batch,
        )
        conn.executemany(
            "INSERT INTO division_points_rtree (id, min_lon, max_lon, min_lat, max_lat) VALUES (?, ?, ?, ?, ?)",
            rtree_batch,
        )
    count = pt_id - 1
    log(f"代表点投入完了: {count:,} 件")
    return count


def compress_output(db_path: pathlib.Path, method: str) -> pathlib.Path | None:
    """出力 DB を指定方式（zstd / gzip）で圧縮し、出力パスを返す。"""
    if method == "none":
        return None
    if method == "zstd":
        out_path = db_path.with_suffix(db_path.suffix + ".zst")
        log(f"zstd 圧縮中 -> {out_path.name}")
        cctx = zstandard.ZstdCompressor(level=10, threads=-1)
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
        conn.execute("SELECT subtype, COUNT(*) FROM divisions GROUP BY subtype").fetchall()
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


def parse_args(argv: Iterable[str] | None = None) -> argparse.Namespace:
    """CLI 引数をパースする。"""
    parser = argparse.ArgumentParser(
        description="Overture Maps の divisions テーマからオフライン逆ジオコーディング用 SQLite DB (geocoding.db) を構築します。"
    )
    parser.add_argument("--output", required=True, type=pathlib.Path, help="出力 SQLite ファイルパス")
    parser.add_argument("--release", default=None, help="Overture Maps リリース名（省略時は STAC カタログの latest）")
    parser.add_argument("--countries", default=None, help="抽出する ISO 3166-1 alpha-2 国コード（カンマ区切り、省略時は全世界）")
    parser.add_argument("--subtypes", default=None, help="抽出する subtype（カンマ区切り、省略時は全 subtype）")
    parser.add_argument(
        "--geometry-mode",
        choices=("territorial", "land"),
        default="territorial",
        help="同一 division_id で複数ジオメトリがある場合の優先モード（既定: territorial）",
    )
    parser.add_argument(
        "--tolerance-scale",
        type=float,
        default=1.0,
        help="階層別簡略化トレランスの倍率（既定: 1.0、0 で簡略化なし）",
    )
    parser.add_argument(
        "--include-points",
        action="store_true",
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
        default="none",
        help="出力 DB の圧縮版も生成する（既定: none）",
    )
    return parser.parse_args(list(argv) if argv is not None else None)


def main(argv: Iterable[str] | None = None) -> int:
    """エントリポイント。"""
    t0 = time.perf_counter()
    args = parse_args(argv)
    if args.tolerance_scale < 0:
        raise ValueError("--tolerance-scale は 0 以上を指定してください。")

    output_path: pathlib.Path = args.output.resolve()
    output_path.parent.mkdir(parents=True, exist_ok=True)
    tmp_db_path = output_path.with_name(output_path.name + ".tmp")

    countries = parse_csv_list(args.countries, upper=True)
    subtypes = parse_csv_list(args.subtypes, upper=False)
    release = args.release or fetch_latest_release()
    log(
        f"ビルド開始: release={release}, countries={countries or 'ALL'}, "
        f"subtypes={subtypes or 'ALL'}, geometry_mode={args.geometry_mode}, "
        f"tolerance_scale={args.tolerance_scale}, include_points={args.include_points}"
    )

    duck = duckdb.connect()
    duck.execute("INSTALL httpfs; LOAD httpfs; INSTALL spatial; LOAD spatial; SET s3_region='us-west-2';")

    unknown_subtypes: set[str] = set()
    temp_dir_ctx = None
    try:
        if args.cache_dir is not None:
            cache_dir = args.cache_dir.resolve()
        else:
            temp_dir_ctx = tempfile.TemporaryDirectory(prefix="mediadeck_geocoding_")
            cache_dir = pathlib.Path(temp_dir_ctx.name)

        area_parquet, div_parquet = prepare_cached_parquet(duck, release, countries, subtypes, cache_dir)
        register_deduped_areas(duck, area_parquet, args.geometry_mode)

        if tmp_db_path.exists():
            tmp_db_path.unlink()

        conn = sqlite3.connect(tmp_db_path)
        try:
            conn.execute("PRAGMA journal_mode = OFF;")
            conn.execute("PRAGMA synchronous = OFF;")
            conn.execute("PRAGMA temp_store = MEMORY;")
            create_sqlite_schema(conn, include_points=args.include_points)

            oid_to_id = populate_divisions(
                duck,
                conn,
                div_parquet,
                release,
                countries,
                args.include_points,
                unknown_subtypes,
            )
            inserted_div_ids, stats_by_subtype = populate_polygons(
                duck,
                conn,
                oid_to_id,
                args.tolerance_scale,
                unknown_subtypes,
            )
            if args.include_points:
                populate_points(conn, inserted_div_ids)

            built_at = dt.datetime.now(dt.timezone.utc).isoformat(timespec="seconds")
            meta_rows = [
                ("schema_version", str(SCHEMA_VERSION)),
                ("geometry_format", GEOMETRY_FORMAT),
                ("coord_scale", str(mdpg.COORD_SCALE)),
                ("overture_release", release),
                ("built_at", built_at),
                ("countries", ",".join(countries) if countries else "ALL"),
                ("subtypes", ",".join(subtypes) if subtypes else "ALL"),
                ("geometry_mode", args.geometry_mode),
                ("tolerance_scale", str(args.tolerance_scale)),
                ("include_points", "1" if args.include_points else "0"),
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
        compressed_path = compress_output(output_path, args.compress)

        with sqlite3.connect(f"file:{output_path}?mode=ro", uri=True) as ro_conn:
            print_build_summary(
                ro_conn,
                output_path,
                compressed_path,
                stats_by_subtype,
                time.perf_counter() - t0,
            )
    finally:
        duck.close()
        if temp_dir_ctx is not None:
            temp_dir_ctx.cleanup()

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
