using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// LAN 内 Web ビューアのサーバーを操作するウィンドウの ViewModel
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class WebViewerWindowViewModel : ViewModelBase {
	/// <summary>
	/// 証明書として選べるファイルの拡張子
	/// </summary>
	private static readonly string[] CertificateFileTypes = [".pfx", ".p12", ".pem", ".crt", ".cer"];

	/// <summary>
	/// 秘密鍵として選べるファイルの拡張子
	/// </summary>
	private static readonly string[] PrivateKeyFileTypes = [".key", ".pem"];

	private readonly WebViewerConfigModel _config;
	private readonly IWebViewerService _webViewerService;
	private readonly IFilePickerService _filePickerService;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<WebViewerWindowViewModel> _logger;

	/// <summary>
	/// MediaDeck の起動時にサーバーを開始するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> StartOnLaunch {
		get;
	}

	/// <summary>
	/// 待ち受けポート番号
	/// </summary>
	public BindableReactiveProperty<int> Port {
		get;
	}

	/// <summary>
	/// 閲覧に PIN を必須にするかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsPinRequired {
		get;
	}

	/// <summary>
	/// 端末から閲覧している間、PC を自動でスリープさせないかどうか
	/// </summary>
	public BindableReactiveProperty<bool> KeepAwakeWhileViewing {
		get;
	}

	/// <summary>
	/// HTTPS で待ち受けるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> UseHttps {
		get;
	}

	/// <summary>
	/// 入力中のドメイン名。正しい場合だけ設定に反映する
	/// </summary>
	public BindableReactiveProperty<string> HostName {
		get;
	}

	/// <summary>
	/// ドメイン名の入力が正しくない場合の説明。正しい場合は空文字
	/// </summary>
	public BindableReactiveProperty<string> HostNameError {
		get;
	}

	/// <summary>
	/// 設定したドメイン名がこの PC を指していない可能性がある場合の注意。問題がない場合は空文字
	/// </summary>
	public BindableReactiveProperty<string> HostNameWarning {
		get;
	}

	/// <summary>
	/// 設定したドメイン名がこの PC を指していることを確認できた場合の表示。確認できていない場合は空文字
	/// </summary>
	public BindableReactiveProperty<string> HostNameVerified {
		get;
	}

	/// <summary>
	/// サーバーの稼働状態の表示文字列
	/// </summary>
	public BindableReactiveProperty<string> StatusText {
		get;
	}

	/// <summary>
	/// 開始に失敗した理由。失敗していない場合は空文字
	/// </summary>
	public BindableReactiveProperty<string> ErrorMessage {
		get;
	}

	/// <summary>
	/// 稼働中で接続情報があるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsRunning {
		get;
	}

	/// <summary>
	/// 稼働中だが接続先のホストが見つからないかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsLanAddressMissing {
		get;
	}

	/// <summary>
	/// QR コードに使うホストの候補（設定したドメイン名、LAN 内 IP アドレスの順）
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<string>> QrCodeHosts {
		get;
	}

	/// <summary>
	/// QR コードに使うホスト
	/// </summary>
	public BindableReactiveProperty<string?> SelectedQrCodeHost {
		get;
	}

	/// <summary>
	/// 接続先 URL（複数のホストがある場合は改行区切り）
	/// </summary>
	public BindableReactiveProperty<string> Urls {
		get;
	}

	/// <summary>
	/// 稼働中のサーバーが PIN を必須にしているかどうか（PIN と再発行の表示に使う）
	/// </summary>
	public BindableReactiveProperty<bool> IsPinShown {
		get;
	}

	/// <summary>
	/// 手入力で接続する場合の PIN
	/// </summary>
	public BindableReactiveProperty<string> Pin {
		get;
	}

	/// <summary>
	/// QR コードの PNG 画像。ホストが見つからない場合は <c>null</c>
	/// </summary>
	public BindableReactiveProperty<byte[]?> QrCodePng {
		get;
	}

	/// <summary>
	/// HTTPS で、QR コードのホストが証明書の対象に含まれていないかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsCertificateHostMismatch {
		get;
	}

	/// <summary>
	/// HTTPS の証明書が設定されているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasCertificate {
		get;
	}

	/// <summary>
	/// 証明書の対象（ドメイン名と IP アドレス、改行区切り）
	/// </summary>
	public BindableReactiveProperty<string> CertificateNames {
		get;
	}

	/// <summary>
	/// 証明書の有効期間の表示文字列
	/// </summary>
	public BindableReactiveProperty<string> CertificateValidity {
		get;
	}

	/// <summary>
	/// 証明書が自己署名証明書かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsCertificateSelfSigned {
		get;
	}

	/// <summary>
	/// 証明書の有効期限が切れているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsCertificateExpired {
		get;
	}

	/// <summary>
	/// 読み込む証明書のファイルのパスワード
	/// </summary>
	public BindableReactiveProperty<string> CertificatePassword {
		get;
	}

	/// <summary>
	/// 証明書の作成・読み込みの結果（成功・失敗）の表示文字列。ない場合は空文字
	/// </summary>
	public BindableReactiveProperty<string> CertificateMessage {
		get;
	}

	/// <summary>
	/// <see cref="CertificateMessage"/> が失敗を表すかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsCertificateMessageError {
		get;
	}

	/// <summary>
	/// 証明書の作成・読み込み中かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsCertificateBusy {
		get;
	}

	/// <summary>
	/// 閲覧した端末の一覧（最後のアクセスが新しい順）
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<WebViewerDeviceItem>> Devices {
		get;
	}

	/// <summary>
	/// 閲覧した端末があるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasDevices {
		get;
	}

	/// <summary>
	/// 端末を切断するコマンド
	/// </summary>
	public ReactiveCommand<Guid> DisconnectDeviceCommand {
		get;
	}

	/// <summary>
	/// サーバーを開始するコマンド
	/// </summary>
	public ReactiveCommand StartCommand {
		get;
	}

	/// <summary>
	/// サーバーを停止するコマンド
	/// </summary>
	public ReactiveCommand StopCommand {
		get;
	}

	/// <summary>
	/// QR コードのホストの URL をクリップボードにコピーするコマンド
	/// </summary>
	public ReactiveCommand CopyUrlCommand {
		get;
	}

	/// <summary>
	/// アクセストークンと PIN を再発行するコマンド
	/// </summary>
	public ReactiveCommand RegenerateCredentialsCommand {
		get;
	}

	/// <summary>
	/// 自己署名証明書を作成するコマンド
	/// </summary>
	public ReactiveCommand GenerateCertificateCommand {
		get;
	}

	/// <summary>
	/// 証明書のファイルを読み込むコマンド
	/// </summary>
	public ReactiveCommand ImportCertificateCommand {
		get;
	}

	/// <summary>
	/// <see cref="WebViewerWindowViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="config">Web ビューア設定モデル</param>
	/// <param name="webViewerService">Web ビューアのサービス</param>
	/// <param name="clipboardService">クリップボードサービス</param>
	/// <param name="filePickerService">ファイル選択サービス</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="logger">ロガー</param>
	public WebViewerWindowViewModel(
		WebViewerConfigModel config,
		IWebViewerService webViewerService,
		IClipboardService clipboardService,
		IFilePickerService filePickerService,
		IStringProvider stringProvider,
		ILogger<WebViewerWindowViewModel> logger) {
		this._config = config;
		this._webViewerService = webViewerService;
		this._filePickerService = filePickerService;
		this._stringProvider = stringProvider;
		this._logger = logger;

		this.StartOnLaunch = config.StartOnLaunch.ToTwoWayBindableReactiveProperty(config.StartOnLaunch.Value, this.CompositeDisposable);
		this.Port = config.Port.ToTwoWayBindableReactiveProperty(config.Port.Value, this.CompositeDisposable);
		this.IsPinRequired = config.IsPinRequired.ToTwoWayBindableReactiveProperty(config.IsPinRequired.Value, this.CompositeDisposable);
		this.KeepAwakeWhileViewing = config.KeepAwakeWhileViewing.ToTwoWayBindableReactiveProperty(config.KeepAwakeWhileViewing.Value, this.CompositeDisposable);
		this.UseHttps = config.UseHttps.ToTwoWayBindableReactiveProperty(config.UseHttps.Value, this.CompositeDisposable);

		this.HostName = new BindableReactiveProperty<string>(config.HostName.Value).AddTo(this.CompositeDisposable);
		this.HostNameError = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HostNameWarning = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HostNameVerified = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HostName
			.Subscribe(this.ApplyHostName)
			.AddTo(this.CompositeDisposable);
		// 設定したドメイン名をこの PC から名前解決して確認する（入力し直した場合は前の確認を打ち切る）
		config.HostName
			.SubscribeAwait(async (hostName, ct) => await this.CheckHostNameAsync(hostName, ct), AwaitOperation.Switch)
			.AddTo(this.CompositeDisposable);

		this.StatusText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.ErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.IsRunning = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsLanAddressMissing = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.QrCodeHosts = new BindableReactiveProperty<IReadOnlyList<string>>([]).AddTo(this.CompositeDisposable);
		this.SelectedQrCodeHost = new BindableReactiveProperty<string?>(null).AddTo(this.CompositeDisposable);
		this.Urls = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.IsPinShown = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.Pin = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.QrCodePng = new BindableReactiveProperty<byte[]?>(null).AddTo(this.CompositeDisposable);
		this.IsCertificateHostMismatch = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		this.HasCertificate = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.CertificateNames = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.CertificateValidity = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.IsCertificateSelfSigned = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsCertificateExpired = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.CertificatePassword = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.CertificateMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.IsCertificateMessageError = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsCertificateBusy = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		this.Devices = new BindableReactiveProperty<IReadOnlyList<WebViewerDeviceItem>>([]).AddTo(this.CompositeDisposable);
		this.HasDevices = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.DisconnectDeviceCommand = new ReactiveCommand<Guid>().AddTo(this.CompositeDisposable);
		this.DisconnectDeviceCommand
			.Subscribe(webViewerService.DisconnectDevice)
			.AddTo(this.CompositeDisposable);

		// 画面で選んだホストを設定に反映する（候補の入れ替えで選択が外れた場合の null は無視する）
		this.SelectedQrCodeHost
			.Where(x => !string.IsNullOrEmpty(x))
			.Subscribe(x => config.QrCodeHost.Value = x!)
			.AddTo(this.CompositeDisposable);

		// サーバーの状態はバックグラウンドのスレッドで変わるため、画面のスレッドで反映する
		var stateObservable = webViewerService.State.AsObservable()
			.CombineLatest(
				webViewerService.AccessInfo.AsObservable(),
				webViewerService.ErrorMessage.AsObservable(),
				(state, accessInfo, errorMessage) => (State: state, AccessInfo: accessInfo, ErrorMessage: errorMessage));
		var certificateObservable = webViewerService.Certificate.AsObservable();
		var devicesObservable = webViewerService.Devices.AsObservable();
		if (SynchronizationContext.Current != null) {
			stateObservable = stateObservable.ObserveOnCurrentSynchronizationContext();
			certificateObservable = certificateObservable.ObserveOnCurrentSynchronizationContext();
			devicesObservable = devicesObservable.ObserveOnCurrentSynchronizationContext();
		}
		stateObservable
			.Subscribe(x => this.ApplyServerState(x.State, x.AccessInfo, x.ErrorMessage))
			.AddTo(this.CompositeDisposable);
		certificateObservable
			.Subscribe(this.ApplyCertificate)
			.AddTo(this.CompositeDisposable);
		devicesObservable
			.Subscribe(this.ApplyDevices)
			.AddTo(this.CompositeDisposable);

		var canStart = webViewerService.State.AsObservable().Select(x => x is WebViewerServerState.Stopped or WebViewerServerState.Failed);
		var canStop = webViewerService.State.AsObservable().Select(x => x is WebViewerServerState.Running or WebViewerServerState.Failed);
		if (SynchronizationContext.Current != null) {
			canStart = canStart.ObserveOnCurrentSynchronizationContext();
			canStop = canStop.ObserveOnCurrentSynchronizationContext();
		}

		this.StartCommand = canStart.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.StartCommand
			.SubscribeAwait(async (_, _) => await webViewerService.StartAsync(), AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);

		this.StopCommand = canStop.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.StopCommand
			.SubscribeAwait(async (_, _) => await webViewerService.StopAsync(), AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);

		this.CopyUrlCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.CopyUrlCommand
			.Subscribe(_ => {
				if (GetQrCodeHostUrl(webViewerService.AccessInfo.CurrentValue) is { } url) {
					clipboardService.SetText(url);
				}
			})
			.AddTo(this.CompositeDisposable);

		this.RegenerateCredentialsCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RegenerateCredentialsCommand
			.Subscribe(_ => webViewerService.RegenerateCredentials())
			.AddTo(this.CompositeDisposable);

		var canEditCertificate = this.IsCertificateBusy.Select(x => !x);
		this.GenerateCertificateCommand = canEditCertificate.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.GenerateCertificateCommand
			.SubscribeAwait(async (_, _) => await this.RunCertificateOperationAsync(() => webViewerService.GenerateCertificateAsync(), "WebViewerWindow_CertificateGenerated"), AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);

		this.ImportCertificateCommand = canEditCertificate.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.ImportCertificateCommand
			.SubscribeAwait(async (_, _) => await this.ImportCertificateAsync(), AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 入力されたドメイン名が正しければ設定に反映し、正しくなければ説明を表示します。
	/// </summary>
	/// <param name="value">入力されたドメイン名</param>
	private void ApplyHostName(string value) {
		if (WebViewerConfigModel.TryNormalizeHostName(value, out var hostName)) {
			this.HostNameError.Value = string.Empty;
			this._config.HostName.Value = hostName;
		} else {
			this.HostNameError.Value = this._stringProvider.GetString("WebViewerWindow_HostNameInvalid");
		}
	}

	/// <summary>
	/// 証明書のファイル（必要に応じて秘密鍵のファイル）を選んで読み込みます。
	/// </summary>
	/// <returns>処理を表すタスク</returns>
	private async Task ImportCertificateAsync() {
		string? certificatePath;
		string? privateKeyPath = null;
		try {
			certificatePath = await this._filePickerService.PickFileAsync(CertificateFileTypes);
			if (certificatePath == null) {
				return;
			}
			if (this._webViewerService.RequiresPrivateKeyFile(certificatePath)) {
				privateKeyPath = await this._filePickerService.PickFileAsync(PrivateKeyFileTypes);
				if (privateKeyPath == null) {
					return;
				}
			}
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "Web ビューアの証明書のファイルを選択できませんでした。");
			this.ShowCertificateMessage(this._stringProvider.GetString("WebViewerWindow_CertificateFailed", this._stringProvider.GetErrorMessage(ex)), true);
			return;
		}

		var password = this.CertificatePassword.Value;
		var selectedKeyPath = privateKeyPath;
		await this.RunCertificateOperationAsync(() => this._webViewerService.ImportCertificateAsync(certificatePath, selectedKeyPath, password), "WebViewerWindow_CertificateImported");
		if (!this.IsCertificateMessageError.Value) {
			// パスワードを画面に残さない
			this.CertificatePassword.Value = string.Empty;
		}
	}

	/// <summary>
	/// 証明書の作成・読み込みを実行し、結果を表示します。
	/// </summary>
	/// <param name="operation">実行する処理</param>
	/// <param name="successKey">成功したときの文言のリソースキー</param>
	/// <returns>処理を表すタスク</returns>
	private async Task RunCertificateOperationAsync(Func<Task<WebViewerCertificateInfo>> operation, string successKey) {
		this.IsCertificateBusy.Value = true;
		this.ShowCertificateMessage(string.Empty, false);
		try {
			await operation();
			this.ShowCertificateMessage(this._stringProvider.GetString(successKey), false);
		} catch (Exception ex) {
			// サービスは表示用に翻訳したメッセージを付けて送出する。それ以外のよくある例外は表示言語の文言にする
			this._logger.LogWarning(ex, "Web ビューアの証明書を設定できませんでした。");
			this.ShowCertificateMessage(this._stringProvider.GetString("WebViewerWindow_CertificateFailed", this._stringProvider.GetErrorMessage(ex)), true);
		} finally {
			this.IsCertificateBusy.Value = false;
		}
	}

	/// <summary>
	/// 証明書の作成・読み込みの結果を表示します。
	/// </summary>
	/// <param name="message">表示する文字列</param>
	/// <param name="isError">失敗を表すかどうか</param>
	private void ShowCertificateMessage(string message, bool isError) {
		this.CertificateMessage.Value = message;
		this.IsCertificateMessageError.Value = isError;
	}

	/// <summary>
	/// ドメイン名を確認し、結果を注意の表示に反映します。
	/// </summary>
	/// <param name="hostName">設定したドメイン名</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>処理を表すタスク</returns>
	private async Task CheckHostNameAsync(string hostName, CancellationToken cancellationToken) {
		// 確認中は前の結果を表示しない
		this.HostNameWarning.Value = string.Empty;
		this.HostNameVerified.Value = string.Empty;
		var result = await this._webViewerService.CheckHostNameAsync(hostName, cancellationToken);
		if (!cancellationToken.IsCancellationRequested) {
			this.HostNameWarning.Value = CreateHostNameWarning(result, this._stringProvider);
			this.HostNameVerified.Value = CreateHostNameVerifiedMessage(result, this._stringProvider);
		}
	}

	/// <summary>
	/// ドメイン名の確認の結果から、表示する注意を作ります。
	/// </summary>
	/// <param name="result">確認の結果</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>表示する注意。問題がない場合は空文字</returns>
	internal static string CreateHostNameWarning(WebViewerHostNameCheckResult result, IStringProvider stringProvider) {
		return result.Status switch {
			WebViewerHostNameCheckStatus.NotResolved => stringProvider.GetString("WebViewerWindow_HostNameNotResolved"),
			WebViewerHostNameCheckStatus.Mismatched => stringProvider.GetString("WebViewerWindow_HostNameMismatch", string.Join(", ", result.ResolvedAddresses)),
			_ => string.Empty,
		};
	}

	/// <summary>
	/// ドメイン名の確認の結果から、この PC を指していることを確認できた場合の表示を作ります。
	/// </summary>
	/// <param name="result">確認の結果</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>表示する文言。確認できていない場合は空文字</returns>
	internal static string CreateHostNameVerifiedMessage(WebViewerHostNameCheckResult result, IStringProvider stringProvider) {
		return result.Status == WebViewerHostNameCheckStatus.Matched
			? stringProvider.GetString("WebViewerWindow_HostNameVerified", string.Join(", ", result.ResolvedAddresses))
			: string.Empty;
	}

	/// <summary>
	/// 閲覧した端末の一覧を画面の表示に反映します。
	/// </summary>
	/// <param name="devices">端末の一覧</param>
	private void ApplyDevices(IReadOnlyList<WebViewerDevice> devices) {
		this.Devices.Value = [.. devices.Select(x => new WebViewerDeviceItem(
			x.Id,
			x.Name.Length > 0 ? x.Name : this._stringProvider.GetString("WebViewerWindow_UnknownDevice"),
			this.CreateDeviceDetail(x),
			x.CanDisconnect,
			this.DisconnectDeviceCommand))];
		this.HasDevices.Value = devices.Count > 0;
	}

	/// <summary>
	/// 端末の IP アドレスと、最後にアクセスした日時の表示文字列を作ります。
	/// </summary>
	/// <param name="device">端末</param>
	/// <returns>表示文字列。IP アドレスが分からない場合は、最後にアクセスした日時だけ</returns>
	private string CreateDeviceDetail(WebViewerDevice device) {
		var lastAccess = this._stringProvider.GetString("WebViewerWindow_DeviceLastAccess", device.LastAccessedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture));
		return device.Address.Length > 0 ? $"{device.Address} · {lastAccess}" : lastAccess;
	}

	/// <summary>
	/// サーバーの状態を画面の表示に反映します。
	/// </summary>
	/// <param name="state">稼働状態</param>
	/// <param name="accessInfo">接続情報</param>
	/// <param name="errorMessage">開始に失敗した理由</param>
	private void ApplyServerState(WebViewerServerState state, WebViewerAccessInfo? accessInfo, string? errorMessage) {
		this.StatusText.Value = this._stringProvider.GetString(state switch {
			WebViewerServerState.Starting => "WebViewer_Status_Starting",
			WebViewerServerState.Running => "WebViewer_Status_Running",
			WebViewerServerState.Failed => "WebViewer_Status_Failed",
			_ => "WebViewer_Status_Stopped"
		});
		this.ErrorMessage.Value = errorMessage ?? string.Empty;

		var isRunning = state == WebViewerServerState.Running && accessInfo != null;
		this.IsRunning.Value = isRunning;
		this.IsLanAddressMissing.Value = isRunning && accessInfo!.Hosts.Count == 0;
		var hosts = accessInfo?.Hosts ?? [];
		if (!hosts.SequenceEqual(this.QrCodeHosts.Value)) {
			// 候補を入れ替えると画面側の選択が外れるため、入れ替えた後で選択し直す
			this.QrCodeHosts.Value = hosts;
		}
		this.SelectedQrCodeHost.Value = accessInfo?.QrCodeHost;
		this.Urls.Value = accessInfo == null ? string.Empty : string.Join(Environment.NewLine, accessInfo.BaseUrls);
		this.IsPinShown.Value = accessInfo?.IsPinRequired ?? false;
		this.Pin.Value = accessInfo?.Pin ?? string.Empty;
		this.QrCodePng.Value = accessInfo?.QrCodePng;
		this.IsCertificateHostMismatch.Value = accessInfo is { UseHttps: true, IsQrCodeHostCoveredByCertificate: false };
	}

	/// <summary>
	/// 証明書の情報を画面の表示に反映します。
	/// </summary>
	/// <param name="certificate">証明書の情報。設定されていない場合は <c>null</c></param>
	private void ApplyCertificate(WebViewerCertificateInfo? certificate) {
		this.HasCertificate.Value = certificate != null;
		this.CertificateNames.Value = certificate == null
			? string.Empty
			: string.Join(Environment.NewLine, certificate.DnsNames.Concat(certificate.IpAddresses));
		this.CertificateValidity.Value = certificate == null
			? string.Empty
			: this._stringProvider.GetString(
				"WebViewerWindow_CertificateValidityFormat",
				certificate.NotBefore.ToLocalTime().ToString("d", CultureInfo.CurrentCulture),
				certificate.NotAfter.ToLocalTime().ToString("d", CultureInfo.CurrentCulture));
		this.IsCertificateSelfSigned.Value = certificate?.IsSelfSigned ?? false;
		this.IsCertificateExpired.Value = certificate != null && certificate.NotAfter < DateTimeOffset.Now;
	}

	/// <summary>
	/// QR コードのホストの接続先 URL を取得します。
	/// </summary>
	/// <param name="accessInfo">接続情報</param>
	/// <returns>URL。稼働していない、またはホストがない場合は <c>null</c></returns>
	internal static string? GetQrCodeHostUrl(WebViewerAccessInfo? accessInfo) {
		if (accessInfo?.QrCodeHost is not { } host) {
			return null;
		}
		var index = accessInfo.Hosts.ToList().IndexOf(host);
		return index >= 0 && index < accessInfo.BaseUrls.Count ? accessInfo.BaseUrls[index] : null;
	}
}