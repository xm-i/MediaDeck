using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Primitives;
using MediaDeck.ViewModels.Dialogs;
using MediaDeck.ViewModels.Panes.ViewerPanes;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// プロパティ詳細ペイン（メタデータ・評価・説明文・共通プロパティ）の ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class PropertiesDetailViewModel : ViewModelBase {
	private readonly PropertiesDetailModel _model;
	private readonly IClipboardService _clipboardService;
	private readonly FileReanalyzer _fileReanalyzer;
	private readonly ISearchConditionNotificationDispatcher _searchConditionNotificationDispatcher;
	private readonly SearchConfigModel _searchConfig;
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// 説明文を表示しているファイル（1 件だけ選択しているとき以外は null）
	/// </summary>
	private IMediaItemModel? _descriptionTarget;

	/// <summary>
	/// 最後に表示または保存した説明文（<see cref="Description"/> がこれと違えば、保存していない入力がある）
	/// </summary>
	private string _savedDescription = string.Empty;

	/// <summary>
	/// カスタムプロパティの欄
	/// </summary>
	public CustomPropertiesDetailViewModel CustomProperties {
		get;
	}

	/// <summary>
	/// 対象ファイル群
	/// </summary>
	public BindableReactiveProperty<IMediaItemModel[]?> TargetFiles {
		get;
	} = new();

	/// <summary>
	/// プレビュー対象のファイル群（単一選択時は本プレビュー、複数選択時は先頭最大 3 件のサムネイルを重ねて表示する）
	/// </summary>
	public BindableReactiveProperty<IMediaItemViewModel[]> PreviewItems {
		get;
	} = new([]);

	/// <summary>
	/// メインの表示（詳細ビューア・画像の比較など）ですでに大きく表示しているため、詳細ペインのプレビューを抑止するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsPreviewSuppressed {
		get;
	} = new(false);

	/// <summary>
	/// 右ペイン（詳細）が表示されているかどうか（閉じている間はプレビューの再生・読み込みを止める）
	/// </summary>
	public BindableReactiveProperty<bool> IsPaneVisible {
		get;
	} = new(true);

	/// <summary>
	/// 詳細ペインのプレビュー欄を表示するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsPreviewVisible {
		get;
	}

	/// <summary>
	/// 詳細ペインのプレビューを実際に動かしてよいかどうか（表示中かつ右ペインが開いている間だけ <c>true</c>）
	/// </summary>
	public BindableReactiveProperty<bool> IsPreviewActive {
		get;
	}

	/// <summary>
	/// いちばん上にプレビューを表示するかどうか（表示中で、かつ設定の先頭がプレビューのとき）
	/// </summary>
	public BindableReactiveProperty<bool> ShowsLeadingPreview {
		get;
	}

	private IMediaItemModel[] TargetFileModels {
		get {
			return this.TargetFiles.Value ?? Array.Empty<IMediaItemModel>();
		}
	}

	/// <summary>
	/// 複数のファイルを選択しているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsMultipleSelection {
		get;
	}

	/// <summary>
	/// 選択中の件数の表示（複数選択時のみ。それ以外は空文字列）
	/// </summary>
	public BindableReactiveProperty<string> SelectedCountText {
		get;
	}

	/// <summary>
	/// 選択中のファイルの種別ごとの件数の表示（複数選択時のみ。それ以外は空文字列）
	/// </summary>
	public BindableReactiveProperty<string> MediaTypeSummary {
		get;
	}

	/// <summary>
	/// 代表ファイルパス
	/// </summary>
	public BindableReactiveProperty<string> RepresentativeFilePath {
		get;
	}

	/// <summary>
	/// 表示する項目のまとまり（上から表示する順）。表示する項目の設定が変わったときだけ入れ替わります
	/// </summary>
	public BindableReactiveProperty<DetailPaneSectionViewModel[]> Sections {
		get;
	}

	/// <summary>
	/// いちばん上の見出しを表示するかどうか（複数選択時は、項目を選んでいなくても件数を表示する）
	/// </summary>
	public BindableReactiveProperty<bool> ShowsLeadingHeading {
		get;
	}

	/// <summary>
	/// 評価値（複数選択時は評価済みのファイルの平均）
	/// </summary>
	public BindableReactiveProperty<double> Rate {
		get;
	}

	/// <summary>
	/// 評価コントロールに表示するキャプション（評価が混ざっている場合は平均と未評価の件数。未評価の場合は空文字列）
	/// </summary>
	public BindableReactiveProperty<string> RateCaption {
		get;
	}

	/// <summary>
	/// 選択中のファイルがすべてお気に入りかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsFavorite {
		get;
	}

	/// <summary>
	/// お気に入りのファイルと、そうでないファイルを一緒に選択しているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsFavoriteMixed {
		get;
	}

	/// <summary>
	/// 説明文の入力欄の内容。入力のたびに書き換わり、<see cref="CommitDescriptionEdit"/> で保存します
	/// </summary>
	public BindableReactiveProperty<string> Description {
		get;
	}

	/// <summary>
	/// 説明文に空白以外の文字が入っているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasDescription {
		get;
	}

	/// <summary>
	/// 読み取り専用の説明文テキストを表示するかどうかを取得します（単一選択かつ説明あり）。
	/// </summary>
	public BindableReactiveProperty<bool> ShowsDescriptionText {
		get;
	}

	/// <summary>
	/// 説明文の空表示を出すかどうかを取得します（単一選択かつ説明なし）。
	/// </summary>
	public BindableReactiveProperty<bool> ShowsNoDescription {
		get;
	}

	/// <summary>
	/// メタデータ
	/// </summary>
	public BindableReactiveProperty<MediaMetadata?> Metadata {
		get;
	}

	/// <summary>
	/// メタデータの各項目（一覧に表示する省略した値と、検索可否フラグ付き）
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<MetadataDetailItem>> MetadataItems {
		get;
	}

	/// <summary>
	/// フォルダで検索できるかどうか（単一選択かつフォルダパスあり）
	/// </summary>
	public BindableReactiveProperty<bool> CanSearchByFolder {
		get;
	}

	/// <summary>
	/// 評価で検索できるかどうか（1 件以上選択中かつ評価がそろっているとき）
	/// </summary>
	public BindableReactiveProperty<bool> CanSearchByRate {
		get;
	}

	/// <summary>
	/// 読み込みエラー状態のファイルが含まれるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasReadError {
		get;
	}

	/// <summary>
	/// 読み込みエラーの表示用メッセージ
	/// </summary>
	public BindableReactiveProperty<string> ReadErrorMessage {
		get;
	}

	/// <summary>
	/// クラウドのみのファイルが含まれるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasCloudOnlyFiles {
		get;
	}

	/// <summary>
	/// クラウドのみのファイルについての表示用メッセージ
	/// </summary>
	public BindableReactiveProperty<string> CloudOnlyMessage {
		get;
	}

	/// <summary>
	/// 再読み込み処理を実行中かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsReanalyzing {
		get;
	}

	/// <summary>
	/// エクスプローラーで開く操作が有効かどうか（単一選択かつパスあり）
	/// </summary>
	public BindableReactiveProperty<bool> CanOpenInExplorer {
		get;
	}

	/// <summary>
	/// 評価値更新コマンド
	/// </summary>
	public ReactiveCommand<double> UpdateRateCommand {
		get;
	} = new();

	/// <summary>
	/// 選択中のファイルをお気に入りに追加する・お気に入りから外すを切り替えるコマンド
	/// </summary>
	public ReactiveCommand ToggleFavoriteCommand {
		get;
	} = new();

	/// <summary>
	/// 代表ファイルのパスをクリップボードにコピーするコマンド
	/// </summary>
	public ReactiveCommand CopyFilePathCommand {
		get;
	} = new();

	/// <summary>
	/// 読み込みエラー状態のファイルを再解析するコマンド
	/// </summary>
	public ReactiveCommand ReanalyzeCommand {
		get;
	}

	/// <summary>
	/// クラウドのみのファイルをダウンロードして読み込むコマンド
	/// </summary>
	public ReactiveCommand DownloadCommand {
		get;
	}

	/// <summary>
	/// 代表ファイルの場所をエクスプローラーで開くコマンド
	/// </summary>
	public ReactiveCommand OpenInExplorerCommand {
		get;
	}

	/// <summary>
	/// 代表ファイルと同じフォルダ直下を検索するコマンド。今の条件に足すときは追加先の行を渡す
	/// </summary>
	public ReactiveCommand<SearchConditionRowTarget?> SearchByFolderCommand {
		get;
	}

	/// <summary>
	/// 選択中のファイルの評価で検索するコマンド。今の条件に足すときは追加先の行を渡す
	/// </summary>
	public ReactiveCommand<SearchConditionRowTarget?> SearchByRateCommand {
		get;
	}

	/// <summary>
	/// 説明文で一致検索するコマンド。今の条件に足すときは追加先の行を渡す
	/// </summary>
	public ReactiveCommand<SearchConditionRowTarget?> SearchByDescriptionCommand {
		get;
	}

	/// <summary>
	/// このタブの検索条件の ViewModel（今の条件に足すときの、追加先の行の選択に使う）
	/// </summary>
	public SearchConditionManagerViewModel? SearchConditionManagerViewModel {
		get;
	}

	/// <summary>
	/// <see cref="PropertiesDetailViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">プロパティ詳細モデル</param>
	/// <param name="clipboardService">クリップボード操作サービス</param>
	/// <param name="fileReanalyzer">ファイル再解析サービス</param>
	/// <param name="searchConditionNotificationDispatcher">検索条件通知ディスパッチャー</param>
	/// <param name="searchConfig">検索設定モデル</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="favoriteToggle">お気に入りを切り替える操作の ViewModel</param>
	/// <param name="displayItemsConfig">表示する項目の設定モデル</param>
	/// <param name="customProperties">カスタムプロパティの欄の ViewModel</param>
	/// <param name="searchConditionManagerViewModel">このタブの検索条件の ViewModel</param>
	public PropertiesDetailViewModel(
		PropertiesDetailModel model,
		IClipboardService clipboardService,
		FileReanalyzer fileReanalyzer,
		ISearchConditionNotificationDispatcher searchConditionNotificationDispatcher,
		SearchConfigModel searchConfig,
		IStringProvider stringProvider,
		FavoriteToggleViewModel favoriteToggle,
		DisplayItemsConfigModel displayItemsConfig,
		CustomPropertiesDetailViewModel customProperties,
		SearchConditionManagerViewModel? searchConditionManagerViewModel = null) {
		this._model = model.AddTo(this.CompositeDisposable);
		this._clipboardService = clipboardService;
		this.CustomProperties = customProperties.AddTo(this.CompositeDisposable);
		this._fileReanalyzer = fileReanalyzer;
		this._searchConditionNotificationDispatcher = searchConditionNotificationDispatcher;
		this._searchConfig = searchConfig;
		this.SearchConditionManagerViewModel = searchConditionManagerViewModel;
		this._stringProvider = stringProvider;
		this.TargetFiles.AddTo(this.CompositeDisposable);
		this.PreviewItems.AddTo(this.CompositeDisposable);
		this.IsPreviewSuppressed.AddTo(this.CompositeDisposable);
		this.IsPaneVisible.AddTo(this.CompositeDisposable);
		this.UpdateRateCommand.AddTo(this.CompositeDisposable);
		this.ToggleFavoriteCommand.AddTo(this.CompositeDisposable);
		this.CopyFilePathCommand.AddTo(this.CompositeDisposable);

		this.RepresentativeFilePath = model.RepresentativeFilePath.ToBindableReactiveProperty(string.Empty).AddTo(this.CompositeDisposable);
		var sectionDisposable = new SerialDisposable().AddTo(this.CompositeDisposable);
		this.Sections = displayItemsConfig.DetailPaneItems
			.Select(x => {
				var disposables = new CompositeDisposable();
				// 項目を一度も変えていないときは、複数選択時の要約を見やすい順（合計が先、日時があと）のまま並べる
				var sections = DetailPaneSection.Create(DisplayItemCatalog.ResolveDetailPaneItems(x))
					.Select(section => new DetailPaneSectionViewModel(section, model.Properties, keepsPropertyOrder: x is null).AddTo(disposables))
					.ToArray();
				sectionDisposable.Disposable = disposables;
				return sections;
			})
			.ToBindableReactiveProperty([])
			.AddTo(this.CompositeDisposable);
		this.Rate = model.RateSummary.Select(x => x.Average).ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.RateCaption = model.RateSummary
			.Select(this.CreateRateCaption)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		this.IsFavorite = model.FavoriteSummary.Select(x => x.IsAll).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.IsFavoriteMixed = model.FavoriteSummary.Select(x => x.IsMixed).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.IsMultipleSelection = this.TargetFiles
			.Select(x => x is { Length: > 1 })
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsPreviewVisible = this.Sections
			.Select(sections => sections.Any(x => x.Kind == DetailPaneSectionKind.Preview))
			.CombineLatest(
				this.IsPreviewSuppressed,
				this.PreviewItems,
				(hasSection, suppressed, items) => hasSection && !suppressed && items.Length > 0)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsPreviewActive = this.IsPreviewVisible
			.CombineLatest(this.IsPaneVisible, (visible, isPaneVisible) => visible && isPaneVisible)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.ShowsLeadingPreview = this.IsPreviewVisible
			.CombineLatest(this.Sections, (visible, sections) => visible && sections is [{ Kind: DetailPaneSectionKind.Preview }, ..])
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.ShowsLeadingHeading = this.IsMultipleSelection
			.CombineLatest(this.Sections, (isMultipleSelection, sections) => isMultipleSelection || HasLeadingHeading(sections))
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.SelectedCountText = this.TargetFiles
			.Select(x => x is { Length: > 1 }
				? this._stringProvider.GetPluralString("Details_Summary_SelectedCountFormat", x.Length, x.Length.ToString("N0", CultureInfo.CurrentCulture))
				: string.Empty)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		this.MediaTypeSummary = this.TargetFiles
			.Select(x => x is { Length: > 1 } ? this.CreateMediaTypeSummary(x) : string.Empty)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		this.Description = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HasDescription = this.Description
			.Select(x => !string.IsNullOrWhiteSpace(x))
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.ShowsDescriptionText = this.IsMultipleSelection
			.CombineLatest(this.HasDescription, (isMultiple, hasDescription) => !isMultiple && hasDescription)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.ShowsNoDescription = this.IsMultipleSelection
			.CombineLatest(this.HasDescription, (isMultiple, hasDescription) => !isMultiple && !hasDescription)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		model.Description.Subscribe(_ => this.ShowDescription()).AddTo(this.CompositeDisposable);
		this.Metadata = model.Metadata.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.MetadataItems = model.Metadata
			.Select(metadata => metadata is null
				? (IReadOnlyList<MetadataDetailItem>)[]
				: [.. metadata.Entries.Select(e => new MetadataDetailItem(e.Key, e.Value, DetailSearchConditionFactory.CanSearchMetadata(e.Key, e.Value)))])
			.ToBindableReactiveProperty<IReadOnlyList<MetadataDetailItem>>([])
			.AddTo(this.CompositeDisposable);
		this.CanSearchByFolder = model.RepresentativeDirectoryPath
			.Select(path => !string.IsNullOrWhiteSpace(path))
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.CanSearchByRate = this.TargetFiles
			.CombineLatest(model.RateSummary, (files, summary) => files is { Length: > 0 } && !summary.IsMixed)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.HasReadError = model.HasReadError.ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.ReadErrorMessage = model.ReadErrorCount
			.CombineLatest(model.ErrorMessage, (count, msg) => {
				if (count > 1) {
					return this._stringProvider.GetPluralString("Details_ReadError_MultipleFormat", count);
				}
				if (!string.IsNullOrWhiteSpace(msg)) {
					return msg;
				}
				return this._stringProvider.GetString("Details_ReadError_UnknownReason");
			})
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		this.HasCloudOnlyFiles = model.CloudOnlySummary.Select(x => x.Count > 0).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.CloudOnlyMessage = model.CloudOnlySummary
			.Select(this.CreateCloudOnlyMessage)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		this.IsReanalyzing = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.CanOpenInExplorer = this.RepresentativeFilePath
			.Select(path => !string.IsNullOrWhiteSpace(path))
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.ReanalyzeCommand = this.HasReadError
			.CombineLatest(this.IsReanalyzing, (hasError, running) => hasError && !running)
			.ToReactiveCommand(false)
			.AddTo(this.CompositeDisposable);
		this.ReanalyzeCommand.SubscribeAwait(async (_, ct) => {
			await this.ReanalyzeErrorFilesAsync(ct);
		}, AwaitOperation.Sequential).AddTo(this.CompositeDisposable);

		this.DownloadCommand = this.HasCloudOnlyFiles
			.CombineLatest(this.IsReanalyzing, (hasCloudOnlyFiles, running) => hasCloudOnlyFiles && !running)
			.ToReactiveCommand(false)
			.AddTo(this.CompositeDisposable);
		this.DownloadCommand.SubscribeAwait(async (_, ct) => {
			await this.ReanalyzeAsync([.. this.TargetFileModels.Where(CloudOnlySummary.IsTarget)], ct);
		}, AwaitOperation.Sequential).AddTo(this.CompositeDisposable);

		this.OpenInExplorerCommand = this.CanOpenInExplorer
			.ToReactiveCommand(false)
			.AddTo(this.CompositeDisposable);
		this.OpenInExplorerCommand.Subscribe(_ => {
			var path = this.RepresentativeFilePath.Value;
			if (!string.IsNullOrWhiteSpace(path) && (File.Exists(path) || Directory.Exists(path))) {
				ShellUtility.ShowInExplorer(path);
			}
		}).AddTo(this.CompositeDisposable);

		this.SearchByFolderCommand = this.CanSearchByFolder
			.ToReactiveCommand<SearchConditionRowTarget?>(false)
			.AddTo(this.CompositeDisposable);
		this.SearchByFolderCommand
			.Subscribe(addTo => this.ApplySearchConditions(DetailSearchConditionFactory.CreateFolderConditions(model.RepresentativeDirectoryPath.Value), addTo))
			.AddTo(this.CompositeDisposable);

		this.SearchByRateCommand = this.CanSearchByRate
			.ToReactiveCommand<SearchConditionRowTarget?>(false)
			.AddTo(this.CompositeDisposable);
		this.SearchByRateCommand.Subscribe(addTo => {
			var summary = model.RateSummary.Value;
			if (this.TargetFileModels.Length == 0 || summary.IsMixed) {
				return;
			}
			var rate = double.IsNaN(summary.Average) || summary.Average < 1 ? 0 : (int)Math.Round(summary.Average);
			this.ApplySearchConditions(DetailSearchConditionFactory.CreateRateConditions(rate), addTo);
		}).AddTo(this.CompositeDisposable);

		this.SearchByDescriptionCommand = this.ShowsDescriptionText
			.ToReactiveCommand<SearchConditionRowTarget?>(false)
			.AddTo(this.CompositeDisposable);
		this.SearchByDescriptionCommand.Subscribe(addTo => {
			if (this.TargetFileModels.Length != 1) {
				return;
			}
			this.CommitDescriptionEdit();
			this.ApplySearchConditions(DetailSearchConditionFactory.CreateDescriptionConditions(this.Description.Value), addTo);
		}).AddTo(this.CompositeDisposable);

		this.CopyFilePathCommand
			.Subscribe(_ => this.CopyText(this.RepresentativeFilePath.Value))
			.AddTo(this.CompositeDisposable);

		this.TargetFiles
			.Where(x => x != null)
			.Subscribe(_ => this.ApplyTargetFiles())
			.AddTo(this.CompositeDisposable);

		// 保存中も操作を続けられるため、続けて変更した場合も順に保存する。
		// 保存を待つ間に選択が変わることがあるため、対象のファイルは操作した時点のものに固定する
		this.UpdateRateCommand
			.Where(x => double.IsInteger(x) && this.TargetFiles.Value is not null)
			.Select(x => (Files: this.TargetFileModels, Rate: (int)x))
			.SubscribeAwait(async (x, ct) => {
				await model.UpdateRateAsync(x.Files, x.Rate);
			}, AwaitOperation.Sequential).AddTo(this.CompositeDisposable);

		this.ToggleFavoriteCommand
			.Subscribe(_ => favoriteToggle.Toggle(this.TargetFileModels))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 最初のまとまり（先頭がプレビューのときはその次のまとまり）が見出しかどうかを判定します。
	/// </summary>
	/// <param name="sections">表示する項目のまとまり。</param>
	/// <returns>見出しがいちばん上にある場合は <c>true</c>。</returns>
	private static bool HasLeadingHeading(DetailPaneSectionViewModel[] sections) {
		return sections is [{ Kind: DetailPaneSectionKind.Heading }, ..]
			or [{ Kind: DetailPaneSectionKind.Preview }, { Kind: DetailPaneSectionKind.Heading }, ..];
	}

	/// <summary>
	/// 評価コントロールに表示するキャプションを作ります。評価が混ざっている場合は、平均と未評価の件数を示します。
	/// </summary>
	/// <param name="summary">評価の集計結果</param>
	/// <returns>キャプション（未評価の場合は空文字列）</returns>
	private string CreateRateCaption(MediaItemRateSummary summary) {
		var rate = RateDisplayUtility.ToCaptionText(summary.Average);
		if (!summary.IsMixed) {
			return rate;
		}
		var average = this._stringProvider.GetString("Details_Summary_RateAverageFormat", rate);
		return summary.UnratedCount == 0
			? average
			: this._stringProvider.FormatParenthesized(
				average,
				this._stringProvider.GetString("Details_Summary_UnratedCountFormat", summary.UnratedCount.ToString("N0", CultureInfo.CurrentCulture)));
	}

	/// <summary>
	/// 選択中のファイルの種別ごとの件数（例: <c>画像 10、動画 2</c>）を作ります。
	/// </summary>
	/// <param name="files">選択中のファイル</param>
	/// <returns>表示用の文字列</returns>
	private string CreateMediaTypeSummary(IMediaItemModel[] files) {
		return this._stringProvider.JoinList(files
			.GroupBy(x => x.MediaType)
			.OrderBy(x => x.Key)
			.Select(x => this._stringProvider.GetString(
				"Details_Summary_MediaTypeCountFormat",
				this.GetMediaTypeName(x.Key),
				x.Count().ToString("N0", CultureInfo.CurrentCulture))));
	}

	/// <summary>
	/// メディア種別の表示名を取得します。
	/// </summary>
	/// <param name="mediaType">メディア種別</param>
	/// <returns>表示名</returns>
	private string GetMediaTypeName(MediaType mediaType) {
		return this._stringProvider.GetString(mediaType switch {
			MediaType.Image => "FilterCreator_MediaType_Image",
			MediaType.Video => "FilterCreator_MediaType_Video",
			MediaType.Pdf => "FilterCreator_MediaType_Pdf",
			MediaType.Archive => "FilterCreator_MediaType_Archive",
			MediaType.FolderGroup => "FilterCreator_MediaType_FolderGroup",
			_ => "Details_Summary_OtherMediaType",
		});
	}

	/// <summary>
	/// 評価コントロールの操作結果から、保存する評価を決めます。
	/// </summary>
	/// <remarks>
	/// 評価コントロールは、表示中の値と同じ星を押すと評価なしに戻す。
	/// 評価が混ざっているときは平均を表示しているだけなので、平均と同じ星を押した場合は、その評価にそろえる操作とみなす。
	/// </remarks>
	/// <param name="value">操作後の評価コントロールの値</param>
	/// <returns>保存する評価</returns>
	public double ResolveInputRate(double value) {
		var summary = this._model.RateSummary.Value;
		return value < 1 && summary.IsMixed && double.IsInteger(summary.Average) ? summary.Average : value;
	}

	/// <summary>
	/// 選択されたファイルの内容を表示します。保存していない説明文があれば、表示を切り替える前に元のファイルへ保存します。
	/// </summary>
	/// <remarks>
	/// 入力欄からフォーカスが外れたことは選択が切り替わったあとに通知されるため、
	/// そのときに入力欄の内容を保存すると、切り替わったあとのファイルの説明文で元のファイルを上書きしてしまう。
	/// </remarks>
	private void ApplyTargetFiles() {
		var files = this.TargetFileModels;
		var target = files is [var file] ? file : null;
		// 再検索などで同じファイルが選び直された場合は、入力中の内容を残して編集を続ける
		if (target is null || target.Id != this._descriptionTarget?.Id) {
			this.CommitDescriptionEdit();
		}
		this._descriptionTarget = target;
		this.CustomProperties.SetTargetFiles(files);
		this._model.Refresh(files);
		// 説明文が前のファイルと同じ場合は変更が通知されないため、通知を待たずに表示する
		this.ShowDescription();
	}

	/// <summary>
	/// 選択中のファイルの説明文を表示します。保存していない入力がある場合は、入力を残します。
	/// </summary>
	private void ShowDescription() {
		if (this.HasUnsavedDescription()) {
			return;
		}
		this._savedDescription = this._model.Description.Value;
		this.Description.Value = this._savedDescription;
	}

	/// <summary>
	/// 保存していない説明文の入力があるかどうかを返します。入力欄は改行の種類を書き換えることがあるため、改行の種類の違いは無視します。
	/// </summary>
	/// <returns>保存していない入力がある場合は <c>true</c></returns>
	private bool HasUnsavedDescription() {
		return this._descriptionTarget is not null
			&& (this.Description.Value ?? string.Empty).ReplaceLineEndings() != this._savedDescription.ReplaceLineEndings();
	}

	/// <summary>
	/// 指定した組み込みプロパティの値で検索します。
	/// </summary>
	/// <param name="property">対象のプロパティ。</param>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外して検索する。</param>
	public void SearchByProperty(FileProperty property, SearchConditionRowTarget? addTo = null) {
		ArgumentNullException.ThrowIfNull(property);
		this.ApplySearchConditions(property.CreateSearchConditions?.Invoke(this._searchConfig.DetailDateSearchPrecision.Value), addTo);
	}

	/// <summary>
	/// 指定した内訳行の値で検索します。
	/// </summary>
	/// <param name="item">対象の内訳行。</param>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外して検索する。</param>
	public void SearchByBreakdownItem(FilePropertyBreakdownItem item, SearchConditionRowTarget? addTo = null) {
		ArgumentNullException.ThrowIfNull(item);
		this.ApplySearchConditions(item.CreateSearchConditions?.Invoke(), addTo);
	}

	/// <summary>
	/// 指定したメタデータ項目の値で検索します。
	/// </summary>
	/// <param name="item">対象のメタデータ項目。</param>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外して検索する。</param>
	public void SearchByMetadata(MetadataDetailItem item, SearchConditionRowTarget? addTo = null) {
		ArgumentNullException.ThrowIfNull(item);
		this.ApplySearchConditions(
			DetailSearchConditionFactory.CreateMetadataConditions(
				item.Key,
				item.Value,
				this._searchConfig.DetailDateSearchPrecision.Value),
			addTo);
	}

	/// <summary>
	/// 指定した組み込みプロパティの値を、表示しているとおりにクリップボードへコピーします。
	/// </summary>
	/// <param name="property">対象のプロパティ。</param>
	public void CopyProperty(FileProperty property) {
		ArgumentNullException.ThrowIfNull(property);
		this.CopyText(property.Text);
	}

	/// <summary>
	/// 指定した内訳行の値をクリップボードへコピーします。
	/// </summary>
	/// <param name="item">対象の内訳行。</param>
	public void CopyBreakdownItem(FilePropertyBreakdownItem item) {
		ArgumentNullException.ThrowIfNull(item);
		this.CopyText(item.Label);
	}

	/// <summary>
	/// 指定したメタデータ項目の値をクリップボードへコピーします。一覧で省略しているときも、全文をコピーします。
	/// </summary>
	/// <param name="item">対象のメタデータ項目。</param>
	public void CopyMetadata(MetadataDetailItem item) {
		ArgumentNullException.ThrowIfNull(item);
		this.CopyText(item.Value);
	}

	/// <summary>
	/// 指定したメタデータ項目の全文を表示するダイアログの ViewModel を作ります。
	/// </summary>
	/// <param name="item">対象のメタデータ項目。</param>
	/// <returns>ダイアログの ViewModel。破棄は呼び出し元で行います。</returns>
	public MetadataValueDialogViewModel CreateMetadataValueDialogViewModel(MetadataDetailItem item) {
		ArgumentNullException.ThrowIfNull(item);
		return new MetadataValueDialogViewModel(item.Key, item.Value, this._clipboardService, this._stringProvider);
	}

	/// <summary>
	/// 文字列をクリップボードへコピーします。空の場合は何もしません。
	/// </summary>
	/// <param name="text">コピーする文字列。</param>
	private void CopyText(string? text) {
		if (!string.IsNullOrEmpty(text)) {
			this._clipboardService.SetText(text);
		}
	}

	/// <summary>
	/// 選んだ値の条件を、検索条件に反映します。空の場合は何もしません。
	/// </summary>
	/// <param name="nextConditions">選んだ値の条件。</param>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外して検索する。</param>
	private void ApplySearchConditions(IReadOnlyList<ISearchCondition>? nextConditions, SearchConditionRowTarget? addTo) {
		if (nextConditions is not { Count: > 0 }) {
			return;
		}
		this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(conditions =>
			SearchConditionRows.ApplyValue(conditions, addTo, () => [.. nextConditions.Select(x => x.Copy())]));
	}

	/// <summary>
	/// 入力欄の編集をすべて確定します。保存していない入力があれば、表示しているファイルに保存します。
	/// </summary>
	public void CommitEdits() {
		this.CommitDescriptionEdit();
		this.CustomProperties.CommitEdits();
	}

	/// <summary>
	/// 説明文の編集を確定します。保存していない入力があれば、表示しているファイルに保存します。
	/// 説明文はファイルごとの内容のため、複数選択しているときは保存しません。
	/// </summary>
	/// <remarks>
	/// 保存は呼び出しから戻る前に受け付けられる。タブやアプリを閉じるときは、このあとで書き込みの完了を待てば残る。
	/// </remarks>
	public void CommitDescriptionEdit() {
		if (!this.HasUnsavedDescription() || this._descriptionTarget is not { } target) {
			return;
		}
		this._savedDescription = this.Description.Value ?? string.Empty;
		this._model.UpdateDescriptionAsync(target, this._savedDescription).ReportFailure();
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing && this.DisposeState == DisposeState.NotDisposed) {
			this.CommitDescriptionEdit();
		}
		base.Dispose(disposing);
	}

	/// <summary>
	/// クラウドのみのファイルについての表示用メッセージを作ります。
	/// </summary>
	/// <param name="summary">クラウドのみのファイルの集計結果</param>
	/// <returns>表示用メッセージ。クラウドのみのファイルがない場合は空文字列</returns>
	private string CreateCloudOnlyMessage(CloudOnlySummary summary) {
		if (summary.Count == 0) {
			return string.Empty;
		}
		if (summary.TotalCount > 1) {
			return this._stringProvider.GetPluralString("Details_CloudOnly_MultipleFormat", summary.Count, summary.Count.ToString("N0", CultureInfo.CurrentCulture));
		}
		if (!string.IsNullOrWhiteSpace(summary.ErrorMessage)) {
			return this._stringProvider.GetString("Details_CloudOnly_DownloadFailedFormat", summary.ErrorMessage);
		}
		return this._stringProvider.GetString(summary.IsUnread ? "Details_CloudOnly_Unread" : "Details_CloudOnly_Read");
	}

	/// <summary>
	/// 選択対象のうち読み込みエラー状態のファイルを再解析します。結果は通知ストリーム経由でインプレース反映されます。
	/// </summary>
	private async Task ReanalyzeErrorFilesAsync(CancellationToken ct) {
		var errorTargets = this.TargetFileModels
			.Where(x => x.HealthStatus == FileHealthStatus.ReadError)
			.ToArray();
		await this.ReanalyzeAsync(errorTargets.Length > 0 ? errorTargets : this.TargetFileModels, ct);
	}

	/// <summary>
	/// 指定したファイルを再解析します。クラウドのみのファイルは、ダウンロードしてから解析します。
	/// </summary>
	/// <param name="targets">対象のファイル</param>
	/// <param name="ct">キャンセルトークン</param>
	/// <returns>再解析の完了を表すタスク</returns>
	private async Task ReanalyzeAsync(IMediaItemModel[] targets, CancellationToken ct) {
		if (targets.Length == 0) {
			return;
		}
		this.IsReanalyzing.Value = true;
		try {
			await this._fileReanalyzer.ReanalyzeAsync(targets, ct);
		} finally {
			if (!this.IsReanalyzing.IsCompletedOrDisposed) {
				this.IsReanalyzing.Value = false;
			}
		}
	}
}