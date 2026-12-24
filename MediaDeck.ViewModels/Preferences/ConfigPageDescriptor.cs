namespace MediaDeck.ViewModels.Preferences;

/// <summary>
/// 設定ウィンドウのナビゲーション項目に必要な軽量メタ情報。
/// ページ ViewModel を遅延生成することで起動時の初期化コストを抑えます。
/// </summary>
/// <param name="Kind">設定ページの種別。</param>
/// <param name="PageName">ページ名。</param>
/// <param name="PageDescription">ページの説明文。</param>
/// <param name="PageIconGlyph">ページのアイコン（Segoe Fluent Icons のグリフ文字）。</param>
/// <param name="StartsNewGroup">この項目の前にナビゲーション区切り線を挿入するかどうか。</param>
public sealed record ConfigPageDescriptor(
	ConfigPageKind Kind,
	string PageName,
	string PageDescription,
	string PageIconGlyph,
	bool StartsNewGroup = false);