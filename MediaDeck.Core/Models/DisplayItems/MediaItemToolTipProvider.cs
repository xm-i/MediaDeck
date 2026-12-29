using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Stores.Config.Model;

namespace MediaDeck.Core.Models.DisplayItems;

/// <summary>
/// ファイルのツールチップの文字列を、設定で選んだ項目から作るクラス。
/// </summary>
/// <remarks>
/// 設定は呼び出しのたびに読むため、変えた項目は次にツールチップを出すときから反映される。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
public class MediaItemToolTipProvider {
	private readonly DisplayItemsConfigModel _config;
	private readonly MediaCardItemFormatter _formatter;

	/// <summary>
	/// <see cref="MediaItemToolTipProvider"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="config">表示する項目の設定モデル</param>
	/// <param name="formatter">項目の文字列を作るクラス</param>
	public MediaItemToolTipProvider(DisplayItemsConfigModel config, MediaCardItemFormatter formatter) {
		this._config = config;
		this._formatter = formatter;
	}

	/// <summary>
	/// ツールチップの文字列を取得します。
	/// </summary>
	/// <param name="file">対象ファイル</param>
	/// <returns>ツールチップの文字列。表示するものがない場合は <see langword="null"/></returns>
	public string? GetText(IMediaItemModel file) {
		return this._formatter.FormatToolTip(DisplayItemCatalog.ResolveToolTipItems(this._config.ToolTipItems.Value), file);
	}
}