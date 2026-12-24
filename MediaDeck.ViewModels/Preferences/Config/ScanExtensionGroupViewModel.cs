using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.ViewModels.Thumbnails;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// スキャン設定ページでメディア種別ごとの拡張子チップ一覧を管理する ViewModel。
/// </summary>
public sealed class ScanExtensionGroupViewModel : ViewModelBase {
	private readonly ObservableList<ExtensionChipViewModel> _extensions = [];
	private readonly ScanConfigModel _scanConfig;
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// メディアタイプ
	/// </summary>
	public MediaType MediaType {
		get;
	}

	/// <summary>
	/// メディアタイプの表示名
	/// </summary>
	public string DisplayName {
		get;
	}

	/// <summary>
	/// メディアタイプのアイコン（Segoe Fluent Icons のグリフ文字）
	/// </summary>
	public string IconGlyph {
		get;
	}

	/// <summary>
	/// このグループに含まれる拡張子チップ一覧
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<ExtensionChipViewModel> Extensions {
		get;
	}

	/// <summary>
	/// 登録されている拡張子件数の表示テキスト
	/// </summary>
	public BindableReactiveProperty<string> CountText {
		get;
	}

	/// <summary>
	/// 1件以上の拡張子が登録されているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasExtensions {
		get;
	}

	/// <summary>
	/// グループが展開されているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsExpanded {
		get;
	}

	/// <summary>
	/// <see cref="ScanExtensionGroupViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="mediaType">対象のメディアタイプ。</param>
	/// <param name="scanConfig">スキャン設定モデル。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	public ScanExtensionGroupViewModel(MediaType mediaType, ScanConfigModel scanConfig, IStringProvider stringProvider) {
		this.MediaType = mediaType;
		this._scanConfig = scanConfig;
		this._stringProvider = stringProvider;
		this.DisplayName = BulkThumbnailMediaTypeHelper.GetDisplayName(mediaType, stringProvider);
		this.IconGlyph = BulkThumbnailMediaTypeHelper.GetIconGlyph(mediaType);

		this.Extensions = this._extensions
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);
		this.CountText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HasExtensions = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsExpanded = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.UpdateSummary();
	}

	/// <summary>
	/// 指定した拡張子設定モデルに対応するチップを追加します。
	/// </summary>
	/// <param name="model">追加する拡張子設定モデル。</param>
	public void AddExtension(ExtensionObjectModel model) {
		var chip = new ExtensionChipViewModel(model, this._scanConfig);
		this._extensions.Add(chip);
		this.UpdateSummary();
	}

	/// <summary>
	/// 指定した拡張子設定モデルに対応するチップを削除して破棄します。
	/// </summary>
	/// <param name="model">削除する拡張子設定モデル。</param>
	/// <returns>削除した場合は true。</returns>
	public bool RemoveExtension(ExtensionObjectModel model) {
		var index = -1;
		for (var i = 0; i < this._extensions.Count; i++) {
			if (ReferenceEquals(this._extensions[i].Model, model)) {
				index = i;
				break;
			}
		}

		if (index < 0) {
			return false;
		}

		var chip = this._extensions[index];
		this._extensions.RemoveAt(index);
		chip.Dispose();
		this.UpdateSummary();
		return true;
	}

	/// <summary>
	/// グループ内の全チップを削除して破棄します。
	/// </summary>
	public void ClearExtensions() {
		foreach (var chip in this._extensions) {
			chip.Dispose();
		}
		this._extensions.Clear();
		this.UpdateSummary();
	}

	/// <summary>
	/// 件数表示テキストと有無フラグを更新します。
	/// </summary>
	private void UpdateSummary() {
		var count = this._extensions.Count;
		this.CountText.Value = this._stringProvider.GetPluralString("ScanConfigPage_ExtensionCountFormat", count, count);
		this.HasExtensions.Value = count > 0;
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			this.ClearExtensions();
		}
		base.Dispose(disposing);
	}
}