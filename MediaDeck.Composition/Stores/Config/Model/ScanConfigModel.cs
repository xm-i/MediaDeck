using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using Microsoft.Extensions.DependencyInjection;

namespace MediaDeck.Composition.Stores.Config.Model;

[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class ScanConfigModel {
	private readonly IServiceProvider _serviceProvider;

	public ScanConfigModel(IServiceProvider serviceProvider) {
		this._serviceProvider = serviceProvider;
		// 新規インストール時の既定値。ここに足した拡張子は、既存利用者の設定には自動で追加しない
		(string, MediaType)[] extensions = [
			(".jpg", MediaType.Image),
			(".jpeg", MediaType.Image),
			(".png", MediaType.Image),
			(".gif", MediaType.Image),
			(".bmp", MediaType.Image),
			(".tiff", MediaType.Image),
			(".tif", MediaType.Image),
			(".heif", MediaType.Image),
			(".heic", MediaType.Image),
			(".webp", MediaType.Image),
			(".psd", MediaType.Image),
			// カメラの RAW
			(".arw", MediaType.Image),
			(".cr2", MediaType.Image),
			(".cr3", MediaType.Image),
			(".dng", MediaType.Image),
			(".nef", MediaType.Image),
			(".orf", MediaType.Image),
			(".pef", MediaType.Image),
			(".raf", MediaType.Image),
			(".rw2", MediaType.Image),
			(".avi", MediaType.Video),
			(".mp4", MediaType.Video),
			(".m4a", MediaType.Video),
			(".mov", MediaType.Video),
			(".qt", MediaType.Video),
			(".m2ts", MediaType.Video),
			(".ts", MediaType.Video),
			(".mpeg", MediaType.Video),
			(".mpg", MediaType.Video),
			(".mkv", MediaType.Video),
			(".wmv", MediaType.Video),
			(".asf", MediaType.Video),
			(".flv", MediaType.Video),
			(".f4v", MediaType.Video),
			(".webm", MediaType.Video),
			(".ogm", MediaType.Video),
			(".pdf", MediaType.Pdf),
			(".zip", MediaType.Archive),
			(".7z", MediaType.Archive),
			(".rar", MediaType.Archive)
		];
		this.TargetExtensions = [
			.. extensions.Select(x => {
				var model = this._serviceProvider.GetRequiredService<ExtensionObjectModel>();
				model.Extension.Value = x.Item1;
				model.MediaType.Value = x.Item2;
				return model;
			})
		];
	}

	public void AddTargetExtension() {
		var config = this._serviceProvider.GetRequiredService<ExtensionObjectModel>();
		this.TargetExtensions.Add(config);
	}

	/// <summary>
	/// 拡張子とメディアタイプを指定してスキャン対象拡張子を追加します。
	/// </summary>
	/// <param name="extension">正規化済みの拡張子（先頭にドットを含む）。</param>
	/// <param name="mediaType">対応するメディアタイプ。</param>
	/// <returns>追加された拡張子設定モデル。</returns>
	public ExtensionObjectModel AddTargetExtension(string extension, MediaType mediaType) {
		var config = this._serviceProvider.GetRequiredService<ExtensionObjectModel>();
		config.Extension.Value = extension;
		config.MediaType.Value = mediaType;
		this.TargetExtensions.Add(config);
		return config;
	}

	public void RemoveTargetExtension(ExtensionObjectModel config) {
		this.TargetExtensions.Remove(config);
	}

	/// <summary>
	/// 拡張子とメディアタイプが同じ設定が複数あるときに、最初の 1 つだけを残します。大文字と小文字は区別しません。
	/// 以前の既定値の重複が、保存済みの設定に残っていることがあるため、読み込んだあとに呼び出します。
	/// </summary>
	public void RemoveDuplicateExtensions() {
		var seen = new HashSet<(string?, MediaType)>();
		var duplicates = this.TargetExtensions
			.Where(x => !seen.Add((x.Extension.Value?.ToLowerInvariant(), x.MediaType.Value)))
			.ToArray();
		foreach (var duplicate in duplicates) {
			this.TargetExtensions.Remove(duplicate);
		}
	}

	/// <summary>
	/// 対象拡張子
	/// </summary>
	public ObservableList<ExtensionObjectModel> TargetExtensions {
		get;
	}

	/// <summary>
	/// クラウドにしかないファイルをスキャンでどう扱うか
	/// </summary>
	public ReactiveProperty<CloudOnlyFileScanMode> CloudOnlyFileScanMode {
		get;
	} = new(Enum.CloudOnlyFileScanMode.RegisterWithoutDownload);
}