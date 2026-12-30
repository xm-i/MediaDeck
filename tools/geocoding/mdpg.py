#!/usr/bin/env python3
"""WKB Polygon パーサおよび MDPG1 軽量ポリゴンバイナリ形式のリファレンス実装。

後続の C# 実装へそのまま移植できるよう、標準ライブラリのみで記述している。

MDPG1 フォーマット（座標スケール既定値: 100,000 = 0.00001° ≒ 1.1m）:
  - ring_count: unsigned LEB128 (varint)。先頭が外輪、2 番目以降が穴。
  - 各リング:
    - point_count: unsigned LEB128 (varint)。閉じ点（末尾 == 先頭）は含めない。
    - point_count 個の (lon, lat) ペア:
      - 初期値 prev_lon = 0, prev_lat = 0 からの差分 dlon, dlat を整数で計算
      - 差分を ZigZag エンコードし、unsigned LEB128 (varint) で書き出す
"""

from __future__ import annotations

import struct
import unittest
from typing import Sequence

COORD_SCALE = 100_000

# WKB / EWKB 定数
_WKB_TYPE_POLYGON = 3
_EWKB_FLAG_Z = 0x80000000
_EWKB_FLAG_M = 0x40000000
_EWKB_FLAG_SRID = 0x20000000
_EWKB_TYPE_MASK = 0x1FFFFFFF


def _write_uvarint(buf: bytearray, value: int) -> None:
    """符号なし整数を unsigned LEB128 でバッファへ書き出す。"""
    if value < 0:
        raise ValueError(f"unsigned varint に負の値は指定できません: {value}")
    while value >= 0x80:
        buf.append((value & 0x7F) | 0x80)
        value >>= 7
    buf.append(value)


def _read_uvarint(data: bytes | memoryview, pos: int) -> tuple[int, int]:
    """バイト列から unsigned LEB128 を 1 つ読み取り、(値, 次位置) を返す。"""
    result = 0
    shift = 0
    length = len(data)
    while True:
        if pos >= length:
            raise ValueError("MDPG1 varint の読み取り途中で終端に達しました。")
        byte = data[pos]
        pos += 1
        result |= (byte & 0x7F) << shift
        if (byte & 0x80) == 0:
            return result, pos
        shift += 7
        if shift > 63:
            raise ValueError("MDPG1 varint が長すぎます。")


def _zigzag_encode(value: int) -> int:
    """符号付き整数を ZigZag エンコードする（任意精度整数対応、32bit 範囲では (v << 1) ^ (v >> 31) と同一）。"""
    return (value << 1) if value >= 0 else ((-value << 1) - 1)


def _zigzag_decode(value: int) -> int:
    """ZigZag エンコードされた符号なし整数を符号付き整数へ戻す。"""
    return (value >> 1) ^ -(value & 1)


def parse_wkb_polygon(wkb: bytes | bytearray | memoryview) -> list[list[tuple[float, float]]]:
    """WKB / EWKB の Polygon をパースし、リングごとの (lon, lat) 座標リストを返す。

    Little-endian / Big-endian、ISO WKB (Z/M/ZM)、EWKB (Z/M/SRID フラグ) に対応する。
    Polygon 以外のジオメトリ種別が渡された場合は ValueError を送出する。
    """
    view = memoryview(wkb)
    length = len(view)
    if length < 5:
        raise ValueError(f"WKB データが短すぎます: {length} bytes")

    byte_order = view[0]
    if byte_order == 1:
        endian = "<"
    elif byte_order == 0:
        endian = ">"
    else:
        raise ValueError(f"不正な WKB バイトオーダー: {byte_order}")

    pos = 1
    raw_type = struct.unpack_from(f"{endian}I", view, pos)[0]
    pos += 4

    has_z = bool(raw_type & _EWKB_FLAG_Z)
    has_m = bool(raw_type & _EWKB_FLAG_M)
    has_srid = bool(raw_type & _EWKB_FLAG_SRID)
    geom_type = raw_type & _EWKB_TYPE_MASK

    if has_srid:
        if pos + 4 > length:
            raise ValueError("EWKB SRID の読み取り途中で終端に達しました。")
        pos += 4

    # ISO WKB の Z (1000..1999), M (2000..2999), ZM (3000..3999) を判定
    if geom_type >= 1000:
        dim_code = geom_type // 1000
        geom_type = geom_type % 1000
        if dim_code == 1:
            has_z = True
        elif dim_code == 2:
            has_m = True
        elif dim_code == 3:
            has_z = True
            has_m = True
        else:
            raise ValueError(f"未対応の ISO WKB 次元コード: {raw_type}")

    if geom_type != _WKB_TYPE_POLYGON:
        raise ValueError(f"Polygon 以外の WKB ジオメトリです: type={geom_type} (raw={raw_type:#x})")

    dims = 2 + (1 if has_z else 0) + (1 if has_m else 0)
    point_byte_size = dims * 8

    if pos + 4 > length:
        raise ValueError("WKB num_rings の読み取り途中で終端に達しました。")
    num_rings = struct.unpack_from(f"{endian}I", view, pos)[0]
    pos += 4

    unpack_xy = struct.Struct(f"{endian}dd").unpack_from
    rings: list[list[tuple[float, float]]] = []
    for _ in range(num_rings):
        if pos + 4 > length:
            raise ValueError("WKB num_points の読み取り途中で終端に達しました。")
        num_points = struct.unpack_from(f"{endian}I", view, pos)[0]
        pos += 4

        end_pos = pos + num_points * point_byte_size
        if end_pos > length:
            raise ValueError("WKB 座標データの読み取り途中で終端に達しました。")

        ring: list[tuple[float, float]] = []
        if dims == 2:
            for x, y in struct.iter_unpack(f"{endian}dd", view[pos:end_pos]):
                ring.append((x, y))
        else:
            offset = pos
            for _ in range(num_points):
                ring.append(unpack_xy(view, offset))
                offset += point_byte_size
        pos = end_pos
        rings.append(ring)

    return rings


def _quantize_ring(ring: Sequence[tuple[float, float]], scale: int) -> list[tuple[int, int]]:
    """リングの座標を量子化し、連続重複頂点と閉じ点（末尾 == 先頭）を除去する。"""
    quantized: list[tuple[int, int]] = []
    for lon, lat in ring:
        pt = (round(lon * scale), round(lat * scale))
        if not quantized or quantized[-1] != pt:
            quantized.append(pt)
    if len(quantized) >= 2 and quantized[-1] == quantized[0]:
        quantized.pop()
    return quantized


def encode_mdpg1(
    rings: Sequence[Sequence[tuple[float, float]]],
    scale: int = COORD_SCALE,
) -> bytes | None:
    """ポリゴンのリング一覧を MDPG1 バイナリ形式にエンコードする。

    外輪が 3 頂点未満に退化する場合は None を返す。
    穴リングが 3 頂点未満に退化する場合は、その穴のみスキップする。
    """
    if not rings:
        return None

    outer = _quantize_ring(rings[0], scale)
    if len(outer) < 3:
        return None

    encoded_rings = [outer]
    for hole_raw in rings[1:]:
        hole = _quantize_ring(hole_raw, scale)
        if len(hole) >= 3:
            encoded_rings.append(hole)

    buf = bytearray()
    _write_uvarint(buf, len(encoded_rings))
    for ring in encoded_rings:
        _write_uvarint(buf, len(ring))
        prev_lon = 0
        prev_lat = 0
        for q_lon, q_lat in ring:
            dlon = q_lon - prev_lon
            dlat = q_lat - prev_lat
            _write_uvarint(buf, _zigzag_encode(dlon))
            _write_uvarint(buf, _zigzag_encode(dlat))
            prev_lon = q_lon
            prev_lat = q_lat

    return bytes(buf)


def decode_mdpg1(blob: bytes | bytearray | memoryview) -> list[list[tuple[int, int]]]:
    """MDPG1 バイナリを整数座標（スケール済み）のリング一覧へデコードする。"""
    view = memoryview(blob)
    ring_count, pos = _read_uvarint(view, 0)
    rings: list[list[tuple[int, int]]] = []
    for _ in range(ring_count):
        point_count, pos = _read_uvarint(view, pos)
        prev_lon = 0
        prev_lat = 0
        ring: list[tuple[int, int]] = []
        for _ in range(point_count):
            z_lon, pos = _read_uvarint(view, pos)
            z_lat, pos = _read_uvarint(view, pos)
            prev_lon += _zigzag_decode(z_lon)
            prev_lat += _zigzag_decode(z_lat)
            ring.append((prev_lon, prev_lat))
        rings.append(ring)
    return rings


def count_vertices_mdpg1(blob: bytes | bytearray | memoryview) -> int:
    """MDPG1 バイナリに含まれる全リングの頂点合計数を返す。"""
    view = memoryview(blob)
    ring_count, pos = _read_uvarint(view, 0)
    total = 0
    for _ in range(ring_count):
        point_count, pos = _read_uvarint(view, pos)
        total += point_count
        # 各頂点につき 2 個の uvarint をスキップ
        remaining = point_count * 2
        length = len(view)
        while remaining > 0:
            if pos >= length:
                raise ValueError("MDPG1 頂点スキップ中に終端に達しました。")
            if (view[pos] & 0x80) == 0:
                remaining -= 1
            pos += 1
    return total


def point_in_ring(qx: float, qy: float, ring: Sequence[tuple[int, int]]) -> bool:
    """Ray-casting 法で点 (qx, qy) がリング内部に含まれるか判定する。

    (y1 > qy) != (y2 > qy) を条件とするため y1 == y2（水平辺）では除算が走らず、
    ゼロ除算や頂点二重カウントが起きない。
    """
    count = len(ring)
    if count < 3:
        return False

    inside = False
    x1, y1 = ring[-1]
    for i in range(count):
        x2, y2 = ring[i]
        if (y1 > qy) != (y2 > qy):
            x_intersect = x1 + (qy - y1) * (x2 - x1) / (y2 - y1)
            if qx < x_intersect:
                inside = not inside
        x1, y1 = x2, y2
    return inside


def point_in_mdpg1(
    blob: bytes | bytearray | memoryview,
    lon: float,
    lat: float,
    scale: int = COORD_SCALE,
) -> bool:
    """MDPG1 ポリゴンが座標 (lon, lat) を含むか判定する（外輪内かつ全穴外）。"""
    rings = decode_mdpg1(blob)
    if not rings:
        return False

    qx = lon * scale
    qy = lat * scale
    if not point_in_ring(qx, qy, rings[0]):
        return False

    for hole in rings[1:]:
        if point_in_ring(qx, qy, hole):
            return False
    return True


def _build_wkb_polygon(
    rings: Sequence[Sequence[tuple[float, ...]]],
    endian: str = "<",
    type_code: int = _WKB_TYPE_POLYGON,
    srid: int | None = None,
) -> bytes:
    """テスト用の WKB / EWKB Polygon バイト列を生成する。"""
    order_byte = b"\x01" if endian == "<" else b"\x00"
    buf = bytearray(order_byte)
    buf.extend(struct.pack(f"{endian}I", type_code))
    if srid is not None:
        buf.extend(struct.pack(f"{endian}I", srid))
    buf.extend(struct.pack(f"{endian}I", len(rings)))
    for ring in rings:
        buf.extend(struct.pack(f"{endian}I", len(ring)))
        for pt in ring:
            buf.extend(struct.pack(f"{endian}{len(pt)}d", *pt))
    return bytes(buf)


class TestMdpg(unittest.TestCase):
    """WKB パーサおよび MDPG1 エンコード／デコード／包含判定の単体テスト。"""

    def test_parse_wkb_variants(self) -> None:
        """LE/BE、ISO Z/M/ZM、EWKB Z/M/SRID のすべてで XY 座標を正しく読み取れること。"""
        ring2d = [(139.7, 35.6), (139.8, 35.6), (139.8, 35.7), (139.7, 35.7), (139.7, 35.6)]
        ring3d = [(x, y, 10.0) for x, y in ring2d]
        ring4d = [(x, y, 10.0, 20.0) for x, y in ring2d]

        cases = [
            _build_wkb_polygon([ring2d], "<", 3),
            _build_wkb_polygon([ring2d], ">", 3),
            _build_wkb_polygon([ring3d], "<", 1003),
            _build_wkb_polygon([ring3d], ">", 2003),
            _build_wkb_polygon([ring4d], "<", 3003),
            _build_wkb_polygon([ring3d], "<", 3 | _EWKB_FLAG_Z),
            _build_wkb_polygon([ring3d], "<", 3 | _EWKB_FLAG_M),
            _build_wkb_polygon([ring4d], "<", 3 | _EWKB_FLAG_Z | _EWKB_FLAG_M | _EWKB_FLAG_SRID, srid=4326),
        ]
        for wkb in cases:
            parsed = parse_wkb_polygon(wkb)
            self.assertEqual(parsed, [ring2d])

    def test_parse_wkb_rejects_non_polygon(self) -> None:
        """Polygon 以外の WKB を渡したときに ValueError を送出すること。"""
        point_wkb = b"\x01" + struct.pack("<Idd", 1, 139.7, 35.6)
        with self.assertRaises(ValueError):
            parse_wkb_polygon(point_wkb)

    def test_roundtrip_and_negative_coords(self) -> None:
        """南半球・西半球を含むポリゴンが MDPG1 往復で一致すること。"""
        outer = [(-74.05, -33.90), (-73.95, -33.90), (-73.95, -33.80), (-74.05, -33.80), (-74.05, -33.90)]
        hole = [(-74.02, -33.87), (-73.98, -33.87), (-73.98, -33.83), (-74.02, -33.83), (-74.02, -33.87)]
        blob = encode_mdpg1([outer, hole])
        self.assertIsNotNone(blob)
        assert blob is not None

        decoded = decode_mdpg1(blob)
        self.assertEqual(len(decoded), 2)
        self.assertEqual(len(decoded[0]), 4)
        self.assertEqual(len(decoded[1]), 4)
        self.assertEqual(count_vertices_mdpg1(blob), 8)
        self.assertEqual(
            decoded[0],
            [(-7405000, -3390000), (-7395000, -3390000), (-7395000, -3380000), (-7405000, -3380000)],
        )
        self.assertEqual(
            decoded[1],
            [(-7402000, -3387000), (-7398000, -3387000), (-7398000, -3383000), (-7402000, -3383000)],
        )

    def test_point_in_polygon_with_hole_and_boundary(self) -> None:
        """穴あきポリゴン・水平辺通過・頂点高さ一致で正しく包含判定すること。"""
        outer = [(139.0, 35.0), (140.0, 35.0), (140.0, 36.0), (139.0, 36.0), (139.0, 35.0)]
        hole = [(139.4, 35.4), (139.6, 35.4), (139.6, 35.6), (139.4, 35.6), (139.4, 35.4)]
        blob = encode_mdpg1([outer, hole])
        assert blob is not None

        self.assertTrue(point_in_mdpg1(blob, 139.2, 35.2))
        self.assertTrue(point_in_mdpg1(blob, 139.2, 35.4))  # 穴の底辺と同じ高さ
        self.assertFalse(point_in_mdpg1(blob, 139.5, 35.5))  # 穴の中
        self.assertFalse(point_in_mdpg1(blob, 138.9, 35.5))  # 外側
        self.assertFalse(point_in_mdpg1(blob, 139.5, 36.1))  # 上側外
        # 水平辺上でも例外にならないこと
        _ = point_in_mdpg1(blob, 139.5, 35.0)
        _ = point_in_mdpg1(blob, 139.5, 36.0)

    def test_degenerate_rings_removed(self) -> None:
        """退化した外輪は None、退化した穴だけがスキップされること。"""
        line_outer = [(139.0, 35.0), (139.000001, 35.0), (139.1, 35.0), (139.0, 35.0)]
        self.assertIsNone(encode_mdpg1([line_outer]))

        valid_outer = [(139.0, 35.0), (139.1, 35.0), (139.1, 35.1), (139.0, 35.0)]
        tiny_hole = [(139.02, 35.02), (139.0200001, 35.02), (139.02, 35.02)]
        blob = encode_mdpg1([valid_outer, tiny_hole])
        self.assertIsNotNone(blob)
        assert blob is not None
        self.assertEqual(len(decode_mdpg1(blob)), 1)


if __name__ == "__main__":
    unittest.main()
