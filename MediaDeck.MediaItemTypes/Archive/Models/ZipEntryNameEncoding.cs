using System.Globalization;
using System.Text;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// 文字コードの印がない ZIP のエントリ名を読むための文字コード。
/// </summary>
/// <remarks>
/// Windows のエクスプローラーなどは、エントリ名を PC の言語の文字コード（日本語なら Shift_JIS）で書き、印を付けない。
/// macOS は UTF-8 で書くが、こちらも印を付けない。UTF-8 として正しく読めるかどうかで見分ける。
/// すべてを UTF-8 として読むと、文字化けするだけでなく、別の名前が同じ文字列になって一部のページが見つからなくなる。
/// </remarks>
public sealed class ZipEntryNameEncoding : Encoding {
	/// <summary>
	/// 専用の文字コードがない言語の Windows が、コマンド プロンプトで使う文字コード（英語の IBM437）。
	/// </summary>
	private const int DefaultOemCodePage = 437;

	private static readonly UTF8Encoding StrictUtf8 = new(false, true);
	private readonly Encoding _fallback;

	/// <summary>
	/// <see cref="ZipEntryNameEncoding"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="fallback">UTF-8 として読めない場合に使う文字コード</param>
	public ZipEntryNameEncoding(Encoding fallback) {
		this._fallback = fallback;
	}

	/// <summary>
	/// PC の言語の文字コードを使うインスタンスを作成します。
	/// </summary>
	/// <returns>作成したインスタンス</returns>
	public static ZipEntryNameEncoding CreateForSystem() {
		// 言語ごとの文字コードは登録しないと使えない。何度登録しても問題ない
		RegisterProvider(CodePagesEncodingProvider.Instance);
		// 日本語・中国語・韓国語では、Windows の「Unicode 対応ではないプログラムの言語」の文字コードで書かれている
		var systemEncoding = GetEncoding(0);
		if (!systemEncoding.IsSingleByte && systemEncoding.CodePage != UTF8.CodePage) {
			return new ZipEntryNameEncoding(systemEncoding);
		}
		// 欧米の言語では、それとは別の、コマンド プロンプト用の文字コードで書かれている。
		// CurrentCulture はアプリの表示言語の設定で変わるため、Windows の言語を使う
		return new ZipEntryNameEncoding(GetOemEncoding(CultureInfo.InstalledUICulture));
	}

	/// <summary>
	/// 指定した言語の、コマンド プロンプト用の文字コードを取得します。
	/// </summary>
	/// <param name="culture">言語</param>
	/// <returns>文字コード。ヒンディー語のように専用のものがない言語では、IBM437</returns>
	internal static Encoding GetOemEncoding(CultureInfo culture) {
		// 言語ごとの文字コードは登録しないと使えない。何度登録しても問題ない
		RegisterProvider(CodePagesEncodingProvider.Instance);
		var codePage = culture.TextInfo.OEMCodePage;
		try {
			if (codePage != UTF8.CodePage) {
				return GetEncoding(codePage);
			}
		} catch (Exception ex) when (ex is ArgumentException or NotSupportedException) {
			// 専用の文字コードがない言語
		}
		// UTF-8 を使うと、読めない文字がすべて同じ文字に置き換わり、別の名前が同じになることがある
		return GetEncoding(DefaultOemCodePage);
	}

	/// <inheritdoc />
	public override int GetByteCount(char[] chars, int index, int count) {
		return StrictUtf8.GetByteCount(chars, index, count);
	}

	/// <inheritdoc />
	public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex) {
		return StrictUtf8.GetBytes(chars, charIndex, charCount, bytes, byteIndex);
	}

	/// <inheritdoc />
	public override int GetCharCount(byte[] bytes, int index, int count) {
		return this.Select(bytes, index, count).GetCharCount(bytes, index, count);
	}

	/// <inheritdoc />
	public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex) {
		return this.Select(bytes, byteIndex, byteCount).GetChars(bytes, byteIndex, byteCount, chars, charIndex);
	}

	/// <inheritdoc />
	public override int GetMaxByteCount(int charCount) {
		return StrictUtf8.GetMaxByteCount(charCount);
	}

	/// <inheritdoc />
	public override int GetMaxCharCount(int byteCount) {
		return Math.Max(StrictUtf8.GetMaxCharCount(byteCount), this._fallback.GetMaxCharCount(byteCount));
	}

	/// <summary>
	/// バイト列を読むための文字コードを選びます。
	/// </summary>
	/// <param name="bytes">バイト列</param>
	/// <param name="index">読み始める位置</param>
	/// <param name="count">読むバイト数</param>
	/// <returns>UTF-8 として正しい場合は UTF-8、それ以外は PC の言語の文字コード</returns>
	private Encoding Select(byte[] bytes, int index, int count) {
		try {
			StrictUtf8.GetCharCount(bytes, index, count);
			return StrictUtf8;
		} catch (DecoderFallbackException) {
			return this._fallback;
		}
	}
}