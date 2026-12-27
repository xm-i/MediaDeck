namespace MediaDeck.WebViewer.Media;

/// <summary>
/// 1 つの変換が書き出したセグメントを再生している位置を、要求されたセグメントの番号から求めて保持するクラス
/// </summary>
/// <remarks>
/// どの端末からの要求かは区別できない（同じ PC の別のブラウザや、Cookie を送らないプレイヤーもある）ため、
/// 直前の要求に近い番号の要求を、同じ再生の続きとみなします。
/// </remarks>
/// <param name="timeProvider">時刻の提供元</param>
internal sealed class HlsRequestedPositions(TimeProvider timeProvider) {
	/// <summary>
	/// 同じ再生の続きとみなす、セグメントの番号の差の上限
	/// </summary>
	private const int SamePlaybackDistance = 3;

	private readonly List<(int Segment, long Timestamp)> _positions = [];

	/// <summary>
	/// 最後に要求された時刻（<see cref="TimeProvider.GetTimestamp"/> の値）
	/// </summary>
	public long LastAccessTimestamp {
		get;
		private set;
	} = timeProvider.GetTimestamp();

	/// <summary>
	/// 最も前の再生位置。再生中の端末がない場合は <c>null</c>
	/// </summary>
	public int? Earliest {
		get {
			return this._positions.Count == 0 ? null : this._positions.Min(x => x.Segment);
		}
	}

	/// <summary>
	/// 最も先の再生位置。再生中の端末がない場合は <c>null</c>
	/// </summary>
	public int? Latest {
		get {
			return this._positions.Count == 0 ? null : this._positions.Max(x => x.Segment);
		}
	}

	/// <summary>
	/// 最後に要求されてからの時間を取得します。
	/// </summary>
	/// <returns>経過時間</returns>
	public TimeSpan GetIdleTime() {
		return timeProvider.GetElapsedTime(this.LastAccessTimestamp);
	}

	/// <summary>
	/// セグメントが要求されたことを記録します。近い再生位置がある場合は、その位置を進めます。
	/// </summary>
	/// <param name="segmentIndex">要求されたセグメントの番号</param>
	public void Mark(int segmentIndex) {
		this.LastAccessTimestamp = timeProvider.GetTimestamp();
		var index = this._positions.FindIndex(x => Math.Abs(x.Segment - segmentIndex) <= SamePlaybackDistance);
		if (index >= 0) {
			this._positions[index] = (segmentIndex, this.LastAccessTimestamp);
		} else {
			this._positions.Add((segmentIndex, this.LastAccessTimestamp));
		}
	}

	/// <summary>
	/// しばらく要求のない再生位置（停止した端末や、シークする前の位置）を取り除きます。
	/// </summary>
	/// <param name="retention">要求がないまま残す時間</param>
	public void RemoveExpired(TimeSpan retention) {
		this._positions.RemoveAll(x => timeProvider.GetElapsedTime(x.Timestamp) > retention);
	}
}