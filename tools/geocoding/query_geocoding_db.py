#!/usr/bin/env python3
"""geocoding.db の検証・ベンチマーク用逆ジオコーディング CLI。

後続の C# 実装と同じ検索手順（R-Tree BBox 絞り込み -> MDPG1 Ray-casting -> 祖先階層マージ
-> 必要時の近傍フォールバック -> 言語別名前解決）で結果を表示する。
"""

from __future__ import annotations

import argparse
import math
import pathlib
import sqlite3
import sys
import time
from dataclasses import dataclass
from typing import Iterable

_SCRIPT_DIR = pathlib.Path(__file__).resolve().parent
if str(_SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(_SCRIPT_DIR))

import mdpg  # noqa: E402

# 国コードごとの主要言語（primary_name がその言語であることを期待できる国）
COUNTRY_PRIMARY_LANGS: dict[str, set[str]] = {
    "JP": {"ja"},
    "CN": {"zh-Hans"},
    "SG": {"zh-Hans", "en"},
    "TW": {"zh-Hant"},
    "HK": {"zh-Hant", "en"},
    "MO": {"zh-Hant"},
    "KR": {"ko"},
    "DE": {"de"},
    "AT": {"de"},
    "CH": {"de", "fr", "it"},
    "LI": {"de"},
    "FR": {"fr"},
    "MC": {"fr"},
    "IT": {"it"},
    "SM": {"it"},
    "VA": {"it"},
    "ES": {"es"},
    "MX": {"es"},
    "AR": {"es"},
    "CO": {"es"},
    "CL": {"es"},
    "PE": {"es"},
    "EC": {"es"},
    "UY": {"es"},
    "PY": {"es"},
    "BO": {"es"},
    "VE": {"es"},
    "CU": {"es"},
    "DO": {"es"},
    "GT": {"es"},
    "HN": {"es"},
    "NI": {"es"},
    "CR": {"es"},
    "PA": {"es"},
    "SV": {"es"},
    "PR": {"es"},
    "BR": {"pt-BR"},
    "RU": {"ru"},
    "BY": {"ru"},
    "US": {"en"},
    "GB": {"en"},
    "CA": {"en", "fr"},
    "AU": {"en"},
    "NZ": {"en"},
    "IE": {"en"},
}

JP_SELF_TEST_POINTS: list[tuple[str, float, float]] = [
    ("東京駅（丸の内）", 35.681236, 139.767125),
    ("渋谷スクランブル交差点", 35.659482, 139.700559),
    ("横浜みなとみらい", 35.454736, 139.631390),
    ("京都市役所付近", 35.011564, 135.768149),
    ("富士山頂", 35.360626, 138.727363),
    ("多摩川・東京都大田区側", 35.546800, 139.705200),
    ("多摩川・神奈川県川崎市側", 35.537000, 139.699000),
    ("那覇市（国際通り）", 26.215400, 127.684500),
    ("小笠原・父島", 27.094200, 142.192000),
    ("札幌市（大通公園）", 43.060200, 141.354500),
    ("東京湾・お台場海浜公園（海際）", 35.630500, 139.776000),
]

WORLD_SELF_TEST_POINTS: list[tuple[str, float, float]] = [
    ("東京駅", 35.681236, 139.767125),
    ("ニューヨーク・タイムズスクエア", 40.7580, -73.9855),
    ("パリ・エッフェル塔", 48.8584, 2.2945),
    ("ベルリン・ブランデンブルク門", 52.5163, 13.3777),
    ("ソウル・光化門", 37.5759, 126.9769),
    ("台北101", 25.0339, 121.5645),
    ("北京・天安門", 39.9087, 116.3975),
    ("シドニー・オペラハウス", -33.8568, 151.2153),
    ("リオデジャネイロ", -22.9068, -43.1729),
    ("ローマ・コロッセオ", 41.8902, 12.4922),
    ("マドリード・プラド美術館", 40.4138, -3.6921),
    ("モスクワ・赤の広場", 55.7539, 37.6208),
]


DIVISION_COORD_SCALE = 100_000


@dataclass(frozen=True)
class DivisionRow:
    """divisions テーブルの 1 行。"""

    id: int
    parent_id: int | None
    subtype: str
    subtype_rank: int
    country_code: str | None
    primary_name: str
    en_name: str | None
    lat: float | None
    lon: float | None


def _row_to_division(row: tuple) -> DivisionRow:
    """SQLite の (..., lat_e5, lon_e5) 行を DivisionRow へ変換する。"""
    lat_e5 = row[7]
    lon_e5 = row[8]
    return DivisionRow(
        id=row[0],
        parent_id=row[1],
        subtype=row[2],
        subtype_rank=row[3],
        country_code=row[4],
        primary_name=row[5],
        en_name=row[6],
        lat=lat_e5 / DIVISION_COORD_SCALE if lat_e5 is not None else None,
        lon=lon_e5 / DIVISION_COORD_SCALE if lon_e5 is not None else None,
    )


@dataclass(frozen=True)
class LookupResult:
    """逆ジオコーディングの検索結果。"""

    hierarchy: list[DivisionRow]
    is_fallback: bool
    fallback_distance_km: float | None
    candidates_checked: int
    elapsed_ms: float


def _haversine_km(lat1: float, lon1: float, lat2: float, lon2: float) -> float:
    """2 点間の大円距離（km）を返す。"""
    rad = math.pi / 180.0
    dlat = (lat2 - lat1) * rad
    dlon = (lon2 - lon1) * rad
    a = (
        math.sin(dlat / 2) ** 2
        + math.cos(lat1 * rad) * math.cos(lat2 * rad) * math.sin(dlon / 2) ** 2
    )
    return 6371.0 * 2.0 * math.asin(min(1.0, math.sqrt(a)))


class GeocodingDb:
    """geocoding.db（読み取り専用）を検索するヘルパークラス。"""

    def __init__(self, db_path: pathlib.Path) -> None:
        self.db_path = db_path
        self.conn = sqlite3.connect(f"file:{db_path.resolve()}?mode=ro", uri=True)
        self.meta = dict(self.conn.execute("SELECT key, value FROM meta").fetchall())
        self.coord_scale = int(self.meta.get("coord_scale", str(mdpg.COORD_SCALE)))
        self.has_points_table = (
            self.conn.execute(
                "SELECT 1 FROM sqlite_master WHERE type='table' AND name='division_points_rtree'"
            ).fetchone()
            is not None
        )

    def close(self) -> None:
        """接続を閉じる。"""
        self.conn.close()

    def __enter__(self) -> GeocodingDb:
        return self

    def __exit__(self, *_: object) -> None:
        self.close()

    def get_division(self, div_id: int) -> DivisionRow | None:
        """整数 ID から division を取得する。"""
        row = self.conn.execute(
            "SELECT d.id, d.parent_id, s.name, d.subtype_rank, d.country_code, "
            "d.primary_name, d.en_name, d.lat_e5, d.lon_e5 "
            "FROM divisions d "
            "JOIN subtypes s ON s.rank = d.subtype_rank "
            "WHERE d.id = ?",
            (div_id,),
        ).fetchone()
        return _row_to_division(row) if row else None

    def get_localized_name(self, div: DivisionRow, lang: str) -> str:
        """指定言語で division の表示名を解決する。"""
        row = self.conn.execute(
            "SELECT name FROM division_names WHERE division_id = ? AND lang = ?",
            (div.id, lang),
        ).fetchone()
        if row and row[0]:
            return row[0]

        if div.country_code and lang in COUNTRY_PRIMARY_LANGS.get(div.country_code, set()):
            return div.primary_name

        if div.en_name:
            return div.en_name

        return div.primary_name

    def _build_hierarchy(self, hit_divisions: dict[int, DivisionRow]) -> list[DivisionRow]:
        """最詳細ヒットから parent_id を遡り、他階層ヒットを重複なく統合して昇順で返す。"""
        merged: dict[int, DivisionRow] = dict(hit_divisions)
        deepest = max(
            hit_divisions.values(),
            key=lambda d: (d.subtype_rank, d.id),
        )
        cur_parent = deepest.parent_id
        visited: set[int] = {deepest.id}
        while cur_parent is not None and cur_parent not in visited:
            visited.add(cur_parent)
            if cur_parent in merged:
                parent_row = merged[cur_parent]
            else:
                parent_row = self.get_division(cur_parent)
                if parent_row is None:
                    break
                merged[cur_parent] = parent_row
            cur_parent = parent_row.parent_id

        return sorted(merged.values(), key=lambda d: (d.subtype_rank, d.id))

    def _fallback_nearest(
        self,
        lat: float,
        lon: float,
        radius_deg: float,
    ) -> tuple[DivisionRow | None, float | None]:
        """ポリゴン外だった場合に近傍の代表点へフォールバックする。"""
        min_lon = lon - radius_deg
        max_lon = lon + radius_deg
        min_lat = lat - radius_deg
        max_lat = lat + radius_deg

        candidates: dict[int, DivisionRow] = {}
        rows = self.conn.execute(
            """
            SELECT DISTINCT d.id, d.parent_id, s.name, d.subtype_rank,
                            d.country_code, d.primary_name, d.en_name, d.lat_e5, d.lon_e5
            FROM polygons_rtree r
            JOIN polygons p ON p.id = r.id
            JOIN divisions d ON d.id = p.division_id
            JOIN subtypes s ON s.rank = d.subtype_rank
            WHERE r.min_lon <= ? AND r.max_lon >= ?
              AND r.min_lat <= ? AND r.max_lat >= ?
            """,
            (max_lon, min_lon, max_lat, min_lat),
        ).fetchall()
        for row in rows:
            d = _row_to_division(row)
            candidates[d.id] = d

        if self.has_points_table:
            pt_rows = self.conn.execute(
                """
                SELECT DISTINCT d.id, d.parent_id, s.name, d.subtype_rank,
                                d.country_code, d.primary_name, d.en_name, d.lat_e5, d.lon_e5
                FROM division_points_rtree r
                JOIN division_points pt ON pt.id = r.id
                JOIN divisions d ON d.id = pt.division_id
                JOIN subtypes s ON s.rank = d.subtype_rank
                WHERE r.min_lon <= ? AND r.max_lon >= ?
                  AND r.min_lat <= ? AND r.max_lat >= ?
                """,
                (max_lon, min_lon, max_lat, min_lat),
            ).fetchall()
            for row in pt_rows:
                d = _row_to_division(row)
                candidates[d.id] = d

        best_div: DivisionRow | None = None
        best_dist = float("inf")
        best_rank = -1
        for d in candidates.values():
            if d.lat is None or d.lon is None:
                continue
            dist = _haversine_km(lat, lon, d.lat, d.lon)
            if dist < best_dist or (math.isclose(dist, best_dist) and d.subtype_rank > best_rank):
                best_dist = dist
                best_div = d
                best_rank = d.subtype_rank

        return (best_div, best_dist) if best_div is not None else (None, None)

    def reverse_geocode(
        self,
        lat: float,
        lon: float,
        fallback_radius_deg: float = 0.05,
    ) -> LookupResult:
        """指定座標 (lat, lon) を逆ジオコーディングする。"""
        t0 = time.perf_counter()
        rows = self.conn.execute(
            """
            SELECT p.division_id, p.geom,
                   d.id, d.parent_id, s.name, d.subtype_rank,
                   d.country_code, d.primary_name, d.en_name, d.lat_e5, d.lon_e5
            FROM polygons_rtree r
            JOIN polygons p ON p.id = r.id
            JOIN divisions d ON d.id = p.division_id
            JOIN subtypes s ON s.rank = d.subtype_rank
            WHERE r.min_lon <= ? AND r.max_lon >= ?
              AND r.min_lat <= ? AND r.max_lat >= ?
            ORDER BY p.id ASC
            """,
            (lon, lon, lat, lat),
        ).fetchall()

        hit_divisions: dict[int, DivisionRow] = {}
        for row in rows:
            div_id = row[0]
            if div_id in hit_divisions:
                continue
            geom_blob = row[1]
            if mdpg.point_in_mdpg1(geom_blob, lon, lat, self.coord_scale):
                hit_divisions[div_id] = _row_to_division(row[2:])

        if hit_divisions:
            hierarchy = self._build_hierarchy(hit_divisions)
            elapsed_ms = (time.perf_counter() - t0) * 1000.0
            return LookupResult(
                hierarchy=hierarchy,
                is_fallback=False,
                fallback_distance_km=None,
                candidates_checked=len(rows),
                elapsed_ms=elapsed_ms,
            )

        if fallback_radius_deg > 0:
            nearest, dist_km = self._fallback_nearest(lat, lon, fallback_radius_deg)
            if nearest is not None:
                hierarchy = self._build_hierarchy({nearest.id: nearest})
                elapsed_ms = (time.perf_counter() - t0) * 1000.0
                return LookupResult(
                    hierarchy=hierarchy,
                    is_fallback=True,
                    fallback_distance_km=dist_km,
                    candidates_checked=len(rows),
                    elapsed_ms=elapsed_ms,
                )

        elapsed_ms = (time.perf_counter() - t0) * 1000.0
        return LookupResult(
            hierarchy=[],
            is_fallback=False,
            fallback_distance_km=None,
            candidates_checked=len(rows),
            elapsed_ms=elapsed_ms,
        )

    def print_stats(self) -> None:
        """meta と subtype 別件数を表示する。"""
        size_bytes = self.db_path.stat().st_size
        print(f"DB ファイル: {self.db_path}")
        print(f"サイズ     : {size_bytes / (1024 * 1024):.2f} MB ({size_bytes:,} bytes)")
        print("\n=== meta ===")
        for key, value in sorted(self.meta.items()):
            print(f"  {key:18s}: {value}")

        print("\n=== subtype 別件数 ===")
        rows = self.conn.execute(
            """
            WITH poly_counts AS (
                SELECT division_id, COUNT(*) AS part_cnt
                FROM polygons
                GROUP BY division_id
            )
            SELECT s.name,
                   d.subtype_rank,
                   COUNT(d.id) AS div_cnt,
                   SUM(CASE WHEN pc.part_cnt IS NOT NULL THEN 1 ELSE 0 END) AS with_poly,
                   COALESCE(SUM(pc.part_cnt), 0) AS poly_cnt
            FROM divisions d
            JOIN subtypes s ON s.rank = d.subtype_rank
            LEFT JOIN poly_counts pc ON pc.division_id = d.id
            GROUP BY s.name, d.subtype_rank
            ORDER BY d.subtype_rank ASC
            """
        ).fetchall()
        print(f"{'subtype':14s} {'rank':>5s} {'divisions':>10s} {'with_poly':>10s} {'poly_parts':>11s}")
        for subtype, rank, div_cnt, with_poly, poly_cnt in rows:
            print(f"{subtype:14s} {rank:>5d} {div_cnt:>10,} {with_poly:>10,} {poly_cnt:>11,}")

        name_cnt = self.conn.execute("SELECT COUNT(*) FROM division_names").fetchone()[0]
        print(f"\ndivision_names 行数: {name_cnt:,}")
        if self.has_points_table:
            pt_cnt = self.conn.execute("SELECT COUNT(*) FROM division_points").fetchone()[0]
            print(f"division_points 行数: {pt_cnt:,}")

    def verify_basic_integrity(self) -> list[str]:
        """スキーマ・形式メタデータと主要テーブル件数の整合性を検証する。"""
        errors: list[str] = []
        schema_version = self.meta.get("schema_version")
        if schema_version != "2":
            errors.append(f"schema_version が想定外です: {schema_version!r} (期待値: '2')")

        geometry_format = self.meta.get("geometry_format")
        if geometry_format != "MDPG1":
            errors.append(f"geometry_format が想定外です: {geometry_format!r} (期待値: 'MDPG1')")

        try:
            divisions_cnt = int(self.conn.execute("SELECT COUNT(*) FROM divisions").fetchone()[0])
            polygons_cnt = int(self.conn.execute("SELECT COUNT(*) FROM polygons").fetchone()[0])
            rtree_cnt = int(self.conn.execute("SELECT COUNT(*) FROM polygons_rtree").fetchone()[0])
        except sqlite3.Error as exc:
            errors.append(f"基本テーブルの件数取得に失敗しました: {exc}")
            return errors

        if divisions_cnt <= 0:
            errors.append(f"divisions テーブルが空です: {divisions_cnt}")
        if polygons_cnt <= 0:
            errors.append(f"polygons テーブルが空です: {polygons_cnt}")
        if rtree_cnt != polygons_cnt:
            errors.append(f"polygons_rtree 件数 ({rtree_cnt:,}) が polygons 件数 ({polygons_cnt:,}) と一致しません")

        return errors


def format_result(db: GeocodingDb, result: LookupResult, langs: list[str]) -> list[str]:
    """検索結果を表示用の行リストに整形する。"""
    lines: list[str] = []
    if not result.hierarchy:
        lines.append(f"  (該当なし / 候補 {result.candidates_checked} 件 / {result.elapsed_ms:.2f} ms)")
        return lines

    fb_note = (
        f" [FALLBACK {result.fallback_distance_km:.2f} km]"
        if result.is_fallback and result.fallback_distance_km is not None
        else ""
    )
    lines.append(f"  候補 {result.candidates_checked} 件 / {result.elapsed_ms:.2f} ms{fb_note}")
    for lang in langs:
        parts = [f"{db.get_localized_name(d, lang)}({d.subtype})" for d in result.hierarchy]
        lines.append(f"    [{lang:7s}] " + " > ".join(parts))
    return lines


def run_self_test(
    db: GeocodingDb,
    suite: str,
    langs: list[str],
    fallback_radius_deg: float,
    strict: bool,
) -> list[str]:
    """指定スイートのセルフテストとレイテンシ計測を実行し、strict 時の検証エラー一覧を返す。"""
    points = JP_SELF_TEST_POINTS if suite == "jp" else WORLD_SELF_TEST_POINTS
    print(f"\n=== セルフテスト ({suite}) ===")
    times_ms: list[float] = []
    errors: list[str] = []
    region_ids_by_label: dict[str, int] = {}

    for label, lat, lon in points:
        print(f"\n● {label} ({lat}, {lon})")
        result = db.reverse_geocode(lat, lon, fallback_radius_deg)
        times_ms.append(result.elapsed_ms)
        for line in format_result(db, result, langs):
            print(line)

        if not strict:
            continue

        if not result.hierarchy:
            errors.append(f"[{suite}] {label}: 該当する行政区画が見つかりませんでした")
            continue
        if result.is_fallback:
            errors.append(f"[{suite}] {label}: ポリゴン直接ヒットではなくフォールバックになりました")
        if len(result.hierarchy) < 2:
            errors.append(f"[{suite}] {label}: 階層の深さが不足しています ({len(result.hierarchy)})")
        if result.hierarchy[0].subtype not in ("country", "dependency"):
            errors.append(
                f"[{suite}] {label}: 先頭階層が country/dependency ではありません ({result.hierarchy[0].subtype})"
            )

        for lang in langs:
            for div in result.hierarchy:
                localized = db.get_localized_name(div, lang)
                if not localized or not localized.strip():
                    errors.append(f"[{suite}] {label}: 言語 {lang} の名称が空です (division_id={div.id})")

        if suite == "jp":
            if result.hierarchy[0].country_code != "JP":
                errors.append(
                    f"[{suite}] {label}: 先頭階層の country_code が JP ではありません ({result.hierarchy[0].country_code!r})"
                )
            if label in ("多摩川・東京都大田区側", "多摩川・神奈川県川崎市側"):
                region = next((d for d in result.hierarchy if d.subtype == "region"), None)
                if region is None:
                    errors.append(f"[{suite}] {label}: region（都道府県）階層が見つかりません")
                else:
                    region_ids_by_label[label] = region.id

    if strict and suite == "jp":
        ota_region = region_ids_by_label.get("多摩川・東京都大田区側")
        kawasaki_region = region_ids_by_label.get("多摩川・神奈川県川崎市側")
        if ota_region is not None and kawasaki_region is not None and ota_region == kawasaki_region:
            errors.append(
                f"[{suite}] 多摩川の両岸が同じ region に判定されました (id={ota_region})"
            )

    avg_ms = sum(times_ms) / len(times_ms)
    max_ms = max(times_ms)
    print(f"\nレイテンシ: 平均 {avg_ms:.2f} ms / 最大 {max_ms:.2f} ms ({len(times_ms)} 地点)")
    return errors


def parse_args(argv: Iterable[str] | None = None) -> argparse.Namespace:
    """CLI 引数をパースする。"""
    parser = argparse.ArgumentParser(
        description="geocoding.db の統計表示・単一座標検索・セルフテストを行います。"
    )
    parser.add_argument("db", type=pathlib.Path, help="geocoding.db のパス")
    parser.add_argument("--lat", type=float, default=None, help="緯度")
    parser.add_argument("--lon", type=float, default=None, help="経度")
    parser.add_argument("--langs", default="ja,en,zh-Hans,ko", help="表示言語（カンマ区切り、既定: ja,en,zh-Hans,ko）")
    parser.add_argument("--stats", action="store_true", help="統計情報を表示する")
    parser.add_argument(
        "--self-test",
        choices=("jp", "world", "all"),
        default=None,
        help="代表座標でのセルフテストとレイテンシ計測を実行する（all は jp と world の両方）",
    )
    parser.add_argument(
        "--strict",
        action="store_true",
        help="メタデータ・テーブル整合性・セルフテスト条件を厳格に検証し、違反時は終了コード 1 を返す",
    )
    parser.add_argument(
        "--fallback-radius-deg",
        type=float,
        default=0.05,
        help="ポリゴン外だったときの近傍フォールバック半径（度、既定: 0.05 ≒ 約 5km）",
    )
    return parser.parse_args(list(argv) if argv is not None else None)


def main(argv: Iterable[str] | None = None) -> int:
    """エントリポイント。"""
    args = parse_args(argv)
    langs = [x.strip() for x in args.langs.split(",") if x.strip()]
    errors: list[str] = []

    with GeocodingDb(args.db) as db:
        if args.stats:
            db.print_stats()

        if args.strict:
            errors.extend(db.verify_basic_integrity())

        if args.lat is not None and args.lon is not None:
            print(f"\n=== 検索: ({args.lat}, {args.lon}) ===")
            result = db.reverse_geocode(args.lat, args.lon, args.fallback_radius_deg)
            for line in format_result(db, result, langs):
                print(line)

        if args.self_test is not None:
            suites = ("jp", "world") if args.self_test == "all" else (args.self_test,)
            for suite in suites:
                errors.extend(run_self_test(db, suite, langs, args.fallback_radius_deg, args.strict))

    if errors:
        print("\n=== 厳格検証エラー ===", file=sys.stderr)
        for err in errors:
            print(f"ERROR: {err}", file=sys.stderr)
        return 1

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
