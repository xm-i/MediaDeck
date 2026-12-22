using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// アーカイブのエントリを読み出すストリームを包み、読み出した量が上限を超えたら例外にする読み取り専用のストリーム。
/// </summary>
/// <remarks>
/// エントリのサイズはアーカイブに書かれた値で、実際に展開される量と一致するとは限らない。
/// 極端に圧縮率の高いエントリ（いわゆる zip 爆弾）を読み込んでメモリを使い切らないよう、実際に読み出した量で打ち切る。
/// </remarks>
public sealed class ArchiveEntryReadLimitStream : Stream {
	private readonly Stream _inner;
	private readonly long _maxBytes;
	private readonly string _entryName;
	private long _totalRead;

	/// <summary>
	/// <see cref="ArchiveEntryReadLimitStream"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="inner">包むストリーム。このストリームの破棄時に一緒に破棄します。</param>
	/// <param name="maxBytes">読み出せる量の上限（バイト）。</param>
	/// <param name="entryName">エラーメッセージに使うエントリ名。</param>
	public ArchiveEntryReadLimitStream(Stream inner, long maxBytes, string entryName) {
		this._inner = inner;
		this._maxBytes = maxBytes;
		this._entryName = entryName;
	}

	/// <inheritdoc />
	public override bool CanRead {
		get {
			return true;
		}
	}

	/// <inheritdoc />
	public override bool CanSeek {
		get {
			return false;
		}
	}

	/// <inheritdoc />
	public override bool CanWrite {
		get {
			return false;
		}
	}

	/// <inheritdoc />
	public override long Length {
		get {
			throw new NotSupportedException();
		}
	}

	/// <inheritdoc />
	public override long Position {
		get {
			return this._totalRead;
		}
		set {
			throw new NotSupportedException();
		}
	}

	/// <inheritdoc />
	public override int Read(byte[] buffer, int offset, int count) {
		return this.Count(this._inner.Read(buffer, offset, count));
	}

	/// <inheritdoc />
	public override int Read(Span<byte> buffer) {
		return this.Count(this._inner.Read(buffer));
	}

	/// <inheritdoc />
	public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) {
		return this.Count(await this._inner.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).ConfigureAwait(false));
	}

	/// <inheritdoc />
	public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) {
		return this.Count(await this._inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));
	}

	/// <inheritdoc />
	public override void Flush() {
	}

	/// <inheritdoc />
	public override long Seek(long offset, SeekOrigin origin) {
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public override void SetLength(long value) {
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public override void Write(byte[] buffer, int offset, int count) {
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			this._inner.Dispose();
		}
		base.Dispose(disposing);
	}

	/// <inheritdoc />
	public override async ValueTask DisposeAsync() {
		await this._inner.DisposeAsync().ConfigureAwait(false);
		await base.DisposeAsync().ConfigureAwait(false);
	}

	/// <summary>
	/// 読み出した量を加算し、上限を超えた場合は例外を送出します。
	/// </summary>
	/// <param name="read">今回読み出した量。</param>
	/// <returns>今回読み出した量。</returns>
	/// <exception cref="InvalidDataException">読み出した量が上限を超えた場合。</exception>
	private int Count(int read) {
		this._totalRead += read;
		if (this._totalRead > this._maxBytes) {
			throw new InvalidDataException($"Archive entry exceeds the size limit ({this._maxBytes} bytes): {this._entryName}");
		}
		return read;
	}
}
