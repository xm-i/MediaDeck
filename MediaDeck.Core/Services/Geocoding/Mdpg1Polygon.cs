namespace MediaDeck.Core.Services.Geocoding;

/// <summary>
/// <c>MDPG1</c> 軽量ポリゴンバイナリ形式に対するゼロアロケーション点包含判定を提供します。
/// </summary>
/// <remarks>
/// フォーマット仕様は <c>tools/geocoding/mdpg.py</c> と完全互換です。
/// 先頭リングが外輪、2 番目以降が穴リングとして扱われます。
/// </remarks>
internal static class Mdpg1Polygon {
	/// <summary>
	/// <c>MDPG1</c> バイナリが指定座標 <c>(lon, lat)</c> を含むか判定します（外輪内かつ全穴外）。
	/// 破損・切り詰め・不正な入力に対しては例外を投げず <see langword="false"/> を返します。
	/// </summary>
	/// <param name="blob"><c>MDPG1</c> 形式のバイト列。</param>
	/// <param name="lon">経度（度）。</param>
	/// <param name="lat">緯度（度）。</param>
	/// <param name="coordScale">DB の <c>meta.coord_scale</c> 値（例: 10000 または 100000）。</param>
	/// <returns>ポリゴン内部に含まれる場合は <see langword="true"/>。</returns>
	public static bool ContainsPoint(ReadOnlySpan<byte> blob, double lon, double lat, int coordScale) {
		if (blob.IsEmpty || coordScale <= 0 || !double.IsFinite(lon) || !double.IsFinite(lat)) {
			return false;
		}

		var pos = 0;
		if (!TryReadUVarint(blob, ref pos, out var ringCount) || ringCount == 0) {
			return false;
		}

		var qx = lon * coordScale;
		var qy = lat * coordScale;

		for (ulong ringIndex = 0; ringIndex < ringCount; ringIndex++) {
			if (!TryEvaluateRing(blob, ref pos, qx, qy, out var isInside, out var isValidRing)) {
				return false;
			}

			if (ringIndex == 0) {
				if (!isValidRing || !isInside) {
					return false;
				}
			} else if (isValidRing && isInside) {
				return false;
			}
		}

		return true;
	}

	/// <summary>
	/// 1 つのリングを読み取り、Ray-casting 法で点がリング内部に含まれるか判定します。
	/// </summary>
	/// <param name="blob">バイト列全体。</param>
	/// <param name="pos">読み取り位置（完了時は次リング先頭へ進みます）。</param>
	/// <param name="qx">スケール済みの経度。</param>
	/// <param name="qy">スケール済みの緯度。</param>
	/// <param name="isInside">リング内部に含まれる場合は <see langword="true"/>。</param>
	/// <param name="isValidRing">有効な 3 頂点以上のリングだった場合は <see langword="true"/>。</param>
	/// <returns>バイナリを最後まで正常に読み取れた場合は <see langword="true"/>。</returns>
	private static bool TryEvaluateRing(
		ReadOnlySpan<byte> blob,
		ref int pos,
		double qx,
		double qy,
		out bool isInside,
		out bool isValidRing) {
		isInside = false;
		isValidRing = false;

		if (!TryReadUVarint(blob, ref pos, out var pointCount)) {
			return false;
		}

		var remainingBytes = blob.Length - pos;
		if (pointCount > (ulong)(remainingBytes / 2)) {
			return false;
		}

		if (pointCount < 3) {
			var valuesToSkip = pointCount * 2;
			for (ulong i = 0; i < valuesToSkip; i++) {
				if (!TryReadUVarint(blob, ref pos, out _)) {
					return false;
				}
			}
			return true;
		}

		isValidRing = true;
		long curX = 0;
		long curY = 0;
		long firstX = 0;
		long firstY = 0;
		long prevX = 0;
		long prevY = 0;
		var inside = false;

		for (ulong i = 0; i < pointCount; i++) {
			if (!TryReadUVarint(blob, ref pos, out var zLon) || !TryReadUVarint(blob, ref pos, out var zLat)) {
				return false;
			}
			curX += ZigZagDecode(zLon);
			curY += ZigZagDecode(zLat);

			if (i == 0) {
				firstX = curX;
				firstY = curY;
			} else {
				ToggleIfCrosses(qx, qy, prevX, prevY, curX, curY, ref inside);
			}

			prevX = curX;
			prevY = curY;
		}

		// 閉じ辺（末尾頂点 -> 先頭頂点）
		ToggleIfCrosses(qx, qy, prevX, prevY, firstX, firstY, ref inside);
		isInside = inside;
		return true;
	}

	/// <summary>
	/// 辺 <c>(x1, y1) - (x2, y2)</c> が <c>(qx, qy)</c> から右方向へ伸ばした半直線と交差する場合に内外フラグを反転します。
	/// 水平辺では除算が走らないためゼロ除算や頂点二重カウントが起きません。
	/// </summary>
	private static void ToggleIfCrosses(
		double qx,
		double qy,
		long x1,
		long y1,
		long x2,
		long y2,
		ref bool inside) {
		if ((y1 > qy) != (y2 > qy)) {
			var xIntersect = x1 + ((qy - y1) * ((double)x2 - x1) / ((double)y2 - y1));
			if (qx < xIntersect) {
				inside = !inside;
			}
		}
	}

	/// <summary>
	/// unsigned LEB128 (varint) を 1 つ読み取ります。
	/// </summary>
	private static bool TryReadUVarint(ReadOnlySpan<byte> data, ref int pos, out ulong value) {
		value = 0;
		var shift = 0;
		while (true) {
			if (pos >= data.Length) {
				return false;
			}
			var b = data[pos++];
			value |= (ulong)(b & 0x7F) << shift;
			if ((b & 0x80) == 0) {
				return true;
			}
			shift += 7;
			if (shift > 63) {
				return false;
			}
		}
	}

	/// <summary>
	/// ZigZag エンコードされた符号なし整数を符号付き整数へ戻します。
	/// </summary>
	private static long ZigZagDecode(ulong value) {
		return (long)((value >> 1) ^ (0UL - (value & 1UL)));
	}
}