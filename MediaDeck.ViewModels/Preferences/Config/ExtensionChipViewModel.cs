using MediaDeck.Common.Base;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// スキャン設定ページの拡張子チップ1件を表す ViewModel。
/// </summary>
public sealed class ExtensionChipViewModel : ViewModelBase {
	/// <summary>
	/// 対応する拡張子設定モデル
	/// </summary>
	public ExtensionObjectModel Model {
		get;
	}

	/// <summary>
	/// 拡張子文字列（例: .mp4）
	/// </summary>
	public BindableReactiveProperty<string> Extension {
		get;
	}

	/// <summary>
	/// この拡張子をスキャン対象から削除するコマンド
	/// </summary>
	public ReactiveCommand RemoveCommand {
		get;
	}

	/// <summary>
	/// <see cref="ExtensionChipViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">拡張子設定モデル。</param>
	/// <param name="scanConfig">スキャン設定モデル。</param>
	public ExtensionChipViewModel(ExtensionObjectModel model, ScanConfigModel scanConfig) {
		this.Model = model;
		this.Extension = model.Extension
			.ToBindableReactiveProperty(model.Extension.Value ?? string.Empty)
			.AddTo(this.CompositeDisposable);

		this.RemoveCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RemoveCommand
			.Subscribe(_ => scanConfig.RemoveTargetExtension(model))
			.AddTo(this.CompositeDisposable);
	}
}