using System.Collections.Concurrent;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services;

namespace MediaDeck.Core.Tests;

/// <summary>
/// 中身がクラウドにしかないファイルの代わりです。
/// 実物は OneDrive などが付ける属性で見分けるため、テストでは、指定したパスをクラウドにしかないものとして扱います。
/// </summary>
internal sealed class TestCloudOnlyFiles {
	private readonly ConcurrentDictionary<string, byte> _paths = new();
	private readonly ConcurrentQueue<string> _downloaded = new();

	/// <summary>
	/// <see cref="TestCloudOnlyFiles"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="paths">クラウドにしかないファイルのパス。</param>
	public TestCloudOnlyFiles(params string[] paths) {
		foreach (var path in paths) {
			this.Add(path);
		}
	}

	/// <summary>
	/// ダウンロードしたファイルのパス（ダウンロードした順）。
	/// </summary>
	public string[] Downloaded {
		get {
			return [.. this._downloaded];
		}
	}

	/// <summary>
	/// ダウンロードしようとしたときに起きる例外。<c>null</c> の場合はダウンロードできる。
	/// </summary>
	public Exception? DownloadError {
		get;
		set;
	}

	/// <summary>
	/// ファイルの中身を、クラウドにしかない状態にします。
	/// </summary>
	/// <param name="path">ファイルのパス。</param>
	public void Add(string path) {
		this._paths[path] = 0;
	}

	/// <summary>
	/// ファイルの中身を、PC にある状態にします。
	/// </summary>
	/// <param name="path">ファイルのパス。</param>
	public void Remove(string path) {
		this._paths.TryRemove(path, out _);
	}

	/// <summary>
	/// この状態をもとに判定する <see cref="CloudOnlyFilePolicy"/> を作ります。
	/// </summary>
	/// <param name="config">設定モデル。</param>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	/// <returns>作成した <see cref="CloudOnlyFilePolicy"/>。</returns>
	public CloudOnlyFilePolicy CreatePolicy(ConfigModel config, CloudOnlyFileScanMode scanMode = CloudOnlyFileScanMode.RegisterWithoutDownload) {
		config.ScanConfig.CloudOnlyFileScanMode.Value = scanMode;
		return new CloudOnlyFilePolicy(config) {
			Detector = this._paths.ContainsKey,
			Downloader = (path, _) => {
				if (this.DownloadError is { } error) {
					return Task.FromException(error);
				}
				this.Remove(path);
				this._downloaded.Enqueue(path);
				return Task.CompletedTask;
			}
		};
	}
}