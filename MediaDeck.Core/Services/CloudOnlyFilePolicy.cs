using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;

namespace MediaDeck.Core.Services;

/// <summary>
/// クラウドにしかないファイル（OneDrive の「オンラインのみ」など）を、裏の処理で読んでよいかどうかを、設定に従って決めるクラスです。
/// </summary>
/// <remarks>
/// クラウドにしかないファイルは、中身を読むだけでダウンロードが始まります。利用者が開いたときなどを除き、中身を読む前に必ずここで確かめます。
/// </remarks>
/// <param name="config">設定モデル</param>
[Inject(InjectServiceLifetime.Singleton)]
public class CloudOnlyFilePolicy(ConfigModel config) {
	private readonly ConfigModel _config = config;

	/// <summary>
	/// クラウドにしかないかどうかを判定する処理（テストで差し替えるため）。
	/// </summary>
	internal Func<string, bool> Detector {
		private get;
		init;
	} = CloudOnlyFileUtility.IsCloudOnly;

	/// <summary>
	/// ダウンロードする処理（テストで差し替えるため）。
	/// </summary>
	internal Func<string, CancellationToken, Task> Downloader {
		private get;
		init;
	} = CloudOnlyFileUtility.DownloadAsync;

	/// <summary>
	/// クラウドにしかないファイルをスキャンでどう扱うか
	/// </summary>
	public CloudOnlyFileScanMode ScanMode {
		get {
			return this._config.ScanConfig.CloudOnlyFileScanMode.Value;
		}
	}

	/// <summary>
	/// 裏の処理で、クラウドにしかないファイルをダウンロードしてよいかどうか
	/// </summary>
	public bool CanDownloadInBackground {
		get {
			return this.ScanMode == CloudOnlyFileScanMode.Download;
		}
	}

	/// <summary>
	/// 指定したファイルの中身がクラウドにしかないかどうかを判定します。ダウンロードは起きません。
	/// </summary>
	/// <param name="filePath">ファイルのパス</param>
	/// <returns>中身がクラウドにしかない場合は <c>true</c></returns>
	public bool IsCloudOnly(string filePath) {
		return this.Detector(filePath);
	}

	/// <summary>
	/// 指定したファイルの中身を、裏の処理で読んでよいかどうかを判定します。
	/// </summary>
	/// <param name="filePath">ファイルのパス</param>
	/// <returns>PC にあるファイルか、ダウンロードしてよい設定の場合は <c>true</c></returns>
	public bool CanReadInBackground(string filePath) {
		return this.CanDownloadInBackground || !this.IsCloudOnly(filePath);
	}

	/// <summary>
	/// クラウドにしかないファイルの中身をダウンロードします。PC にあるファイルの場合は何もしません。
	/// </summary>
	/// <param name="filePath">ファイルのパス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <exception cref="IOException">ダウンロードできなかった場合</exception>
	public Task DownloadIfCloudOnlyAsync(string filePath, CancellationToken cancellationToken = default) {
		return this.IsCloudOnly(filePath) ? this.Downloader(filePath, cancellationToken) : Task.CompletedTask;
	}
}