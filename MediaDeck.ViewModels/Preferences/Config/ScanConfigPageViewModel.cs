using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// スキャン設定ページの ViewModel。メディア種別ごとのグループと拡張子チップ一覧を管理します。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ScanConfigPageViewModel : ViewModelBase, IConfigPageViewModel {
	/// <summary>
	/// 拡張子に含められない文字の一覧（クロスプラットフォームで同一の規則にするため区切り文字とワイルドカード、先頭以外のドットを含める）
	/// </summary>
	private static readonly char[] _invalidExtensionChars = [.. Path.GetInvalidFileNameChars(), '/', '\\', '*', '?', '.'];

	/// <summary>
	/// 常に表示する既定のメディアタイプ順
	/// </summary>
	private static readonly MediaType[] _defaultMediaTypes = [
		MediaType.Image,
		MediaType.Video,
		MediaType.Pdf,
		MediaType.Archive,
	];

	private readonly ScanConfigModel _scanConfig;
	private readonly IStringProvider _stringProvider;
	private readonly ObservableList<ScanExtensionGroupViewModel> _extensionGroups = [];
	private readonly Dictionary<MediaType, ScanExtensionGroupViewModel> _groupMap = [];

	/// <inheritdoc />
	public string PageName {
		get;
	}

	/// <inheritdoc />
	public string PageIconGlyph {
		get;
	} = "\uE721";

	/// <inheritdoc />
	public string PageDescription {
		get;
	}

	/// <summary>
	/// 新規拡張子の追加時に選択可能なメディアタイプ一覧
	/// </summary>
	public MediaType[] AvailableMediaTypes {
		get;
	} = _defaultMediaTypes;

	/// <summary>
	/// 新規拡張子のメディアタイプ
	/// </summary>
	public BindableReactiveProperty<MediaType> SelectedMediaType {
		get;
	}

	/// <summary>
	/// 新規追加する拡張子の入力テキスト
	/// </summary>
	public BindableReactiveProperty<string> NewExtensionText {
		get;
	}

	/// <summary>
	/// 拡張子追加時のバリデーションエラーメッセージ
	/// </summary>
	public BindableReactiveProperty<string> InputErrorMessage {
		get;
	}

	/// <summary>
	/// メディアタイプごとの拡張子グループ一覧
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<ScanExtensionGroupViewModel> ExtensionGroups {
		get;
	}

	/// <summary>
	/// 拡張子追加コマンド
	/// </summary>
	public ReactiveCommand AddExtensionCommand {
		get;
	}

	/// <summary>
	/// スキャンでの、クラウドのみのファイルの扱い方の選択肢
	/// </summary>
	public IReadOnlyList<DisplayObject<CloudOnlyFileScanMode>> CloudOnlyFileScanModeOptions {
		get;
	}

	/// <summary>
	/// 選択中の、クラウドのみのファイルの扱い方
	/// </summary>
	public BindableReactiveProperty<DisplayObject<CloudOnlyFileScanMode>?> SelectedCloudOnlyFileScanMode {
		get;
	}

	/// <summary>
	/// 選択中の扱い方で何が起きるかの説明
	/// </summary>
	public BindableReactiveProperty<string> CloudOnlyFileScanModeDescription {
		get;
	}

	/// <summary>
	/// <see cref="ScanConfigPageViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="scanConfig">スキャン設定モデル。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	public ScanConfigPageViewModel(ScanConfigModel scanConfig, IStringProvider stringProvider) {
		this._scanConfig = scanConfig;
		this._stringProvider = stringProvider;
		this.PageName = stringProvider.GetString("Config_Scan_Name");
		this.PageDescription = stringProvider.GetString("Config_Scan_Description");

		this.SelectedMediaType = new BindableReactiveProperty<MediaType>(MediaType.Image).AddTo(this.CompositeDisposable);
		this.NewExtensionText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.InputErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		// 番号の順ではなく、読み込む量の少ない順に並べる
		this.CloudOnlyFileScanModeOptions = new[] { CloudOnlyFileScanMode.Exclude, CloudOnlyFileScanMode.RegisterWithoutDownload, CloudOnlyFileScanMode.Download }
			.Select(x => new DisplayObject<CloudOnlyFileScanMode>(stringProvider.GetString($"Config_Scan_CloudOnlyFileScanMode_{x}"), x))
			.ToArray();
		this.SelectedCloudOnlyFileScanMode = new BindableReactiveProperty<DisplayObject<CloudOnlyFileScanMode>?>(
				this.CloudOnlyFileScanModeOptions.FirstOrDefault(x => x.Value == scanConfig.CloudOnlyFileScanMode.Value)
				?? this.CloudOnlyFileScanModeOptions.First(x => x.Value == CloudOnlyFileScanMode.RegisterWithoutDownload))
			.AddTo(this.CompositeDisposable);
		// 画面側の選択が外れて null が届いても、設定は変えない
		this.SelectedCloudOnlyFileScanMode
			.Subscribe(option => scanConfig.CloudOnlyFileScanMode.Value = option?.Value ?? scanConfig.CloudOnlyFileScanMode.Value)
			.AddTo(this.CompositeDisposable);
		this.CloudOnlyFileScanModeDescription = scanConfig.CloudOnlyFileScanMode
			.Select(x => stringProvider.GetString($"Config_Scan_CloudOnlyFileScanMode_{x}_Description"))
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);

		this.ExtensionGroups = this._extensionGroups
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);

		foreach (var mediaType in _defaultMediaTypes) {
			var group = this.GetOrCreateGroup(mediaType);
			// 既定グループは破棄時まで維持するため、明示的に CompositeDisposable へ登録する
			group.AddTo(this.CompositeDisposable);
		}
		this.RebuildGroupsFromConfig();

		// 入力欄を編集し始めたら前回のエラーメッセージを消す
		this.NewExtensionText
			.Subscribe(_ => {
				if (!string.IsNullOrEmpty(this.InputErrorMessage.Value)) {
					this.InputErrorMessage.Value = string.Empty;
				}
			})
			.AddTo(this.CompositeDisposable);

		this.AddExtensionCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.AddExtensionCommand
			.Subscribe(_ => this.TryAddExtension())
			.AddTo(this.CompositeDisposable);

		this._scanConfig.TargetExtensions
			.ObserveAdd()
			.Subscribe(e => this.AddToGroup(e.Value))
			.AddTo(this.CompositeDisposable);

		this._scanConfig.TargetExtensions
			.ObserveRemove()
			.Subscribe(e => this.RemoveFromGroups(e.Value))
			.AddTo(this.CompositeDisposable);

		this._scanConfig.TargetExtensions
			.ObserveReset()
			.Subscribe(_ => this.RebuildGroupsFromConfig())
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 拡張子文字列をトリム・先頭ドット補完・小文字化して正規化します。
	/// </summary>
	/// <param name="raw">入力文字列。</param>
	/// <returns>正規化済みの拡張子。空または空白のみの場合は空文字。</returns>
	public static string NormalizeExtension(string? raw) {
		if (string.IsNullOrWhiteSpace(raw)) {
			return string.Empty;
		}

		var trimmed = raw.Trim();
		if (!trimmed.StartsWith('.')) {
			trimmed = "." + trimmed;
		}

		return trimmed.ToLowerInvariant();
	}

	/// <summary>
	/// 入力された拡張子を検証してスキャン対象に追加します。
	/// </summary>
	private void TryAddExtension() {
		var normalized = NormalizeExtension(this.NewExtensionText.Value);
		if (!IsValidExtension(normalized)) {
			this.InputErrorMessage.Value = this._stringProvider.GetString("ScanConfigPage_InvalidExtensionError");
			return;
		}

		var isDuplicate = this._scanConfig.TargetExtensions.Any(x =>
			string.Equals(x.Extension.Value, normalized, StringComparison.OrdinalIgnoreCase));
		if (isDuplicate) {
			this.InputErrorMessage.Value = this._stringProvider.GetString("ScanConfigPage_DuplicateExtensionError");
			return;
		}

		var mediaType = this.SelectedMediaType.Value;
		this._scanConfig.AddTargetExtension(normalized, mediaType);
		this.NewExtensionText.Value = string.Empty;
		this.InputErrorMessage.Value = string.Empty;
		var group = this.GetOrCreateGroup(mediaType);
		group.IsExpanded.Value = true;
	}

	/// <summary>
	/// 正規化済み拡張子が有効な形式かどうかを判定します。
	/// </summary>
	/// <param name="normalized">正規化済みの拡張子。</param>
	/// <returns>有効な場合は true。</returns>
	private static bool IsValidExtension(string normalized) {
		if (normalized.Length <= 1 || normalized[0] != '.') {
			return false;
		}

		var body = normalized.AsSpan(1);
		foreach (var ch in body) {
			if (char.IsWhiteSpace(ch)) {
				return false;
			}
		}

		return body.IndexOfAny(_invalidExtensionChars) < 0;
	}

	/// <summary>
	/// 設定モデルから全グループのチップ一覧を再構築します。
	/// </summary>
	private void RebuildGroupsFromConfig() {
		foreach (var group in this._extensionGroups) {
			group.ClearExtensions();
		}

		foreach (var model in this._scanConfig.TargetExtensions) {
			this.AddToGroup(model);
		}
	}

	/// <summary>
	/// 指定した拡張子設定モデルを対応メディアタイプのグループに追加します。
	/// </summary>
	/// <param name="model">追加する拡張子設定モデル。</param>
	private void AddToGroup(ExtensionObjectModel model) {
		var group = this.GetOrCreateGroup(model.MediaType.Value);
		group.AddExtension(model);
	}

	/// <summary>
	/// 指定した拡張子設定モデルをグループから削除します。
	/// 既定外のメディアタイプグループが空になった場合は一覧から外して破棄します。
	/// </summary>
	/// <param name="model">削除する拡張子設定モデル。</param>
	private void RemoveFromGroups(ExtensionObjectModel model) {
		foreach (var group in this._extensionGroups.ToList()) {
			if (!group.RemoveExtension(model)) {
				continue;
			}

			if (!_defaultMediaTypes.Contains(group.MediaType) && !group.HasExtensions.Value) {
				this._extensionGroups.Remove(group);
				this._groupMap.Remove(group.MediaType);
				group.Dispose();
			}
			break;
		}
	}

	/// <summary>
	/// 指定したメディアタイプのグループを取得し、存在しない場合は作成します。
	/// </summary>
	/// <param name="mediaType">メディアタイプ。</param>
	/// <returns>対応するグループ ViewModel。</returns>
	private ScanExtensionGroupViewModel GetOrCreateGroup(MediaType mediaType) {
		if (this._groupMap.TryGetValue(mediaType, out var existing)) {
			return existing;
		}

		var created = new ScanExtensionGroupViewModel(mediaType, this._scanConfig, this._stringProvider);
		this._groupMap[mediaType] = created;
		this._extensionGroups.Add(created);
		return created;
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			foreach (var group in this._extensionGroups) {
				group.Dispose();
			}
			this._extensionGroups.Clear();
			this._groupMap.Clear();
		}
		base.Dispose(disposing);
	}
}