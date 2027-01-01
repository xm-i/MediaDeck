using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;

namespace MediaDeck.ViewModels.Panes.StatusPanes;

/// <summary>
/// ステータスバーに表示する、選択中のファイルの情報の ViewModel。
/// 1 件だけ選択しているときは設定で選んだ項目を、複数選択しているときは件数と合計サイズを表示します。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class SelectedFileInfoViewModel : ViewModelBase {
	/// <summary>
	/// 選択中の件数を表す項目の ID。設定で選ぶ項目ではないため、設定ファイルには保存しない
	/// </summary>
	internal const string SelectedCountItemId = "SelectedCount";

	private readonly DisplayItemsConfigModel _config;
	private readonly MediaCardItemFormatter _formatter;
	private readonly IStringProvider _stringProvider;
	private readonly SerialDisposable _fileChangedSubscription = new();
	private IReadOnlyList<IMediaItemModel> _files = [];

	/// <summary>
	/// <see cref="SelectedFileInfoViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="config">表示する項目の設定モデル</param>
	/// <param name="formatter">項目の文字列を作るクラス</param>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public SelectedFileInfoViewModel(
		DisplayItemsConfigModel config,
		MediaCardItemFormatter formatter,
		ITagsManager tagsManager,
		CustomPropertiesManager customProperties,
		IStringProvider stringProvider) {
		this._config = config;
		this._formatter = formatter;
		this._stringProvider = stringProvider;
		this._fileChangedSubscription.AddTo(this.CompositeDisposable);
		this.Items = new BindableReactiveProperty<IReadOnlyList<StatusBarItem>>([]).AddTo(this.CompositeDisposable);
		this.HasItems = this.Items
			.Select(x => x.Count > 0)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		// タグの付け外しと、タグやカスタムプロパティの名前の変更は、ファイルの変更としては通知されない
		Observable
			.Merge(
				config.StatusBarItems.Skip(1).AsUnitObservable(),
				tagsManager.UsageCountChanged,
				tagsManager.TagChanged.AsUnitObservable(),
				tagsManager.Tags.ObserveRemove().AsUnitObservable(),
				customProperties.Definitions.Skip(1).AsUnitObservable())
			.CoalesceOnCurrentContext()
			.Subscribe(_ => this.Refresh())
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 表示する情報（左から表示する順）を取得します。選択していないときと、設定ですべての項目を外しているときは空です。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<StatusBarItem>> Items {
		get;
	}

	/// <summary>
	/// 表示する情報があるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasItems {
		get;
	}

	/// <summary>
	/// 情報を表示するファイルを設定します。
	/// 複数選択時は個別ファイルの変更通知を購読しないため、まとまり単位の更新が終わったあとに <see cref="Refresh"/> を呼び出します。
	/// </summary>
	/// <param name="files">選択中のファイル</param>
	public void SetFiles(IReadOnlyList<IMediaItemModel> files) {
		ArgumentNullException.ThrowIfNull(files);
		this._files = files;
		this._fileChangedSubscription.Disposable = files is [var single]
			? single.Changed
				.CoalesceOnCurrentContext()
				.Subscribe(_ => this.Refresh())
			: null;
		this.Refresh();
	}

	/// <summary>
	/// 今のファイルの内容と設定で、表示する情報を作り直します。
	/// </summary>
	public void Refresh() {
		var items = this.CreateItems();
		// 表示が変わらないときは、画面の部品を並べ直さない
		if (!this.Items.Value.SequenceEqual(items)) {
			this.Items.Value = items;
		}
	}

	/// <summary>
	/// 表示する情報を作ります。
	/// </summary>
	/// <returns>表示する情報（左から表示する順）</returns>
	private StatusBarItem[] CreateItems() {
		var itemIds = DisplayItemCatalog.ResolveStatusBarItems(this._config.StatusBarItems.Value);
		if (itemIds.Count == 0) {
			return [];
		}
		return this._files switch {
			[] => [],
			[var file] => [.. itemIds.Select(x => this.CreateItem(x, file)).Where(x => !x.Content.IsEmpty)],
			_ => this.CreateSummary(),
		};
	}

	/// <summary>
	/// 1 件のファイルの、1 項目分の情報を作ります。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="file">ファイル</param>
	/// <returns>1 項目分の情報</returns>
	private StatusBarItem CreateItem(string itemId, IMediaItemModel file) {
		return new StatusBarItem(
			itemId,
			this._formatter.Format(itemId, file),
			this._formatter.FormatToolTip([itemId], file),
			IsPrimary: itemId == DisplayItemIds.FileName,
			CanShrink: MediaCardItemFormatter.IsVariableLength(itemId));
	}

	/// <summary>
	/// 複数のファイルの件数と合計サイズを作ります。
	/// </summary>
	/// <returns>件数と合計サイズ</returns>
	private StatusBarItem[] CreateSummary() {
		var count = this._files.Count;
		return [
			new StatusBarItem(
				SelectedCountItemId,
				new(this._stringProvider.GetPluralString("Details_Summary_SelectedCountFormat", count, count.ToString("N0", CultureInfo.CurrentCulture))),
				ToolTip: null,
				IsPrimary: true,
				CanShrink: false),
			new StatusBarItem(
				DisplayItemIds.FileSize,
				new(this._stringProvider.GetString("Details_Summary_TotalFormat", FileSizeText.Format(this._files.Sum(x => x.FileSize)))),
				ToolTip: null,
				IsPrimary: false,
				CanShrink: false),
		];
	}
}