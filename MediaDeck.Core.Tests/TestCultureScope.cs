using System.Globalization;

namespace MediaDeck.Core.Tests;

/// <summary>
/// テスト中だけ現在のスレッドのカルチャ（書式と UI の両方）を切り替え、破棄時に元へ戻すスコープ。
/// </summary>
public sealed class TestCultureScope : IDisposable {
	private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
	private readonly CultureInfo _originalUICulture = CultureInfo.CurrentUICulture;

	/// <summary>
	/// 書式と UI のカルチャを同じカルチャに切り替えます。
	/// </summary>
	/// <param name="name">カルチャ名（例: <c>de-DE</c>）。</param>
	public TestCultureScope(string name) : this(name, name) {
	}

	/// <summary>
	/// 書式と UI のカルチャを個別に切り替えます。
	/// </summary>
	/// <param name="cultureName">書式のカルチャ名。</param>
	/// <param name="uiCultureName">UI のカルチャ名。</param>
	public TestCultureScope(string cultureName, string uiCultureName) {
		CultureInfo.CurrentCulture = new CultureInfo(cultureName);
		CultureInfo.CurrentUICulture = new CultureInfo(uiCultureName);
	}

	/// <summary>
	/// 元のカルチャに戻します。
	/// </summary>
	public void Dispose() {
		CultureInfo.CurrentCulture = this._originalCulture;
		CultureInfo.CurrentUICulture = this._originalUICulture;
	}
}