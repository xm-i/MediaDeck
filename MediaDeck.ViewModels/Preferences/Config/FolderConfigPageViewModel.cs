using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Utils;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// フォルダ設定ページの ViewModel。アプリが使う FFmpeg のフォルダを設定します。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class FolderConfigPageViewModel : ViewModelBase, IConfigPageViewModel {
	private readonly IFilePickerService _filePickerService;
	private readonly ILogger<FolderConfigPageViewModel> _logger;

	/// <summary>
	/// 画面を開いた時点の FFmpeg フォルダ設定。再起動案内の判定に使う。
	/// </summary>
	private readonly string _initialFFMpegFolderPath;

	/// <inheritdoc />
	public string PageName {
		get;
	}

	/// <inheritdoc />
	public string PageIconGlyph {
		get;
	} = "\uE8B7";

	/// <inheritdoc />
	public string PageDescription {
		get;
	}

	/// <summary>
	/// FFmpeg フォルダの設定値。空欄のときはアプリに付属の FFmpeg を使う。
	/// </summary>
	public BindableReactiveProperty<string> FFMpegFolderPath {
		get;
	}

	/// <summary>
	/// アプリに付属の FFmpeg のフォルダ。空欄のときの案内として表示する。
	/// </summary>
	public string DefaultFFMpegFolderPath {
		get;
	}

	/// <summary>
	/// 指定したフォルダに FFmpeg が見つからず、付属の FFmpeg を代わりに使う状態かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsFFMpegFolderMissing {
		get;
	}

	/// <summary>
	/// 足りない FFmpeg のファイルを知らせる文。警告の本文に表示する。
	/// </summary>
	public BindableReactiveProperty<string> FFMpegMissingFilesMessage {
		get;
	}

	/// <summary>
	/// 画面を開いたときから FFmpeg フォルダが変わり、再起動が必要かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsRestartRequired {
		get;
	}

	/// <summary>
	/// フォルダ選択ダイアログで FFmpeg フォルダを選ぶコマンド
	/// </summary>
	public ReactiveCommand BrowseFFMpegFolderCommand {
		get;
	}

	/// <summary>
	/// FFmpeg フォルダを既定（付属の FFmpeg）に戻すコマンド
	/// </summary>
	public ReactiveCommand ResetFFMpegFolderCommand {
		get;
	}

	/// <summary>
	/// <see cref="FolderConfigPageViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="pathConfig">パス設定モデル。</param>
	/// <param name="filePickerService">フォルダ選択サービス。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="logger">ロガー。</param>
	public FolderConfigPageViewModel(
		PathConfigModel pathConfig,
		IFilePickerService filePickerService,
		IStringProvider stringProvider,
		ILogger<FolderConfigPageViewModel> logger)
		: this(pathConfig, filePickerService, stringProvider, logger, FFMpegFolderPathResolver.DefaultFolderPath, FFMpegFolderPathResolver.GetMissingFiles) {
	}

	/// <summary>
	/// 既定のフォルダと FFmpeg の有無の判定方法を指定して、<see cref="FolderConfigPageViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="pathConfig">パス設定モデル。</param>
	/// <param name="filePickerService">フォルダ選択サービス。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="logger">ロガー。</param>
	/// <param name="defaultFFMpegFolderPath">付属の FFmpeg のフォルダ。</param>
	/// <param name="getMissingFiles">フォルダに足りない FFmpeg のファイルを調べる関数。</param>
	internal FolderConfigPageViewModel(
		PathConfigModel pathConfig,
		IFilePickerService filePickerService,
		IStringProvider stringProvider,
		ILogger<FolderConfigPageViewModel> logger,
		string defaultFFMpegFolderPath,
		Func<string, IReadOnlyList<string>> getMissingFiles) {
		this._filePickerService = filePickerService;
		this._logger = logger;
		this.PageName = stringProvider.GetString("Config_Folder_Name");
		this.PageDescription = stringProvider.GetString("Config_Folder_Description");
		this.DefaultFFMpegFolderPath = defaultFFMpegFolderPath;

		this._initialFFMpegFolderPath = pathConfig.FFMpegFolderPath.Value;
		this.FFMpegFolderPath = new BindableReactiveProperty<string>(this._initialFFMpegFolderPath).AddTo(this.CompositeDisposable);
		this.IsFFMpegFolderMissing = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.FFMpegMissingFilesMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.IsRestartRequired = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.BrowseFFMpegFolderCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ResetFFMpegFolderCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);

		// 入力を設定へ反映し、画面を開いたときから変わっていれば再起動を案内する
		this.FFMpegFolderPath
			.Subscribe(value => {
				var normalized = value?.Trim() ?? string.Empty;
				pathConfig.FFMpegFolderPath.Value = normalized;
				this.IsRestartRequired.Value = !string.Equals(normalized, this._initialFFMpegFolderPath, StringComparison.OrdinalIgnoreCase);
			})
			.AddTo(this.CompositeDisposable);

		// ネットワーク上のパスでは確認に時間がかかることがあるため、UI スレッドを止めないようにバックグラウンドで確認する
		this.FFMpegFolderPath
			.SubscribeAwait(async (value, ct) => {
				var path = value?.Trim() ?? string.Empty;
				IReadOnlyList<string> missing = path.Length > 0 ? await Task.Run(() => getMissingFiles(path), ct) : [];
				this.FFMpegMissingFilesMessage.Value = missing.Count > 0
					? stringProvider.GetString("FolderConfigPage_FFMpegMissingMessage", string.Join(", ", missing))
					: string.Empty;
				this.IsFFMpegFolderMissing.Value = missing.Count > 0;
			}, AwaitOperation.Switch)
			.AddTo(this.CompositeDisposable);

		this.BrowseFFMpegFolderCommand
			.SubscribeAwait(async (_, _) => await this.BrowseFFMpegFolderAsync(), AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);

		this.ResetFFMpegFolderCommand
			.Subscribe(_ => this.FFMpegFolderPath.Value = string.Empty)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// フォルダ選択ダイアログを開き、選ばれたフォルダを FFmpeg フォルダに設定します。
	/// </summary>
	/// <returns>非同期処理を表すタスク。</returns>
	private async Task BrowseFFMpegFolderAsync() {
		try {
			var selected = await this._filePickerService.PickFolderAsync();
			if (!string.IsNullOrEmpty(selected)) {
				this.FFMpegFolderPath.Value = selected;
			}
		} catch (Exception ex) {
			// ダイアログを開けなかった場合でも設定画面は使い続けられるよう、ログに残して終える
			this._logger.LogWarning(ex, "FFmpeg フォルダの選択に失敗しました。");
		}
	}
}