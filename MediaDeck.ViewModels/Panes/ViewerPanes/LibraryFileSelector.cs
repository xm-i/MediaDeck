using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.Files.Loaders;
using MediaDeck.Core.Models.NotificationDispatcher;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// カレンダーの日や閲覧履歴など、一覧の外で選んだファイルを、ライブラリの選択中のファイル（詳細ペインの対象）にするクラス。
/// </summary>
/// <remarks>
/// 検索結果の一覧は条件に合うファイルを先頭から決まった件数までしか読み込まないため、選んだファイルが一覧にないことがあります。
/// 一覧にあるファイルはその ViewModel をそのまま使い、ないものだけをこのクラスで作って、選択を外すときに破棄します。
/// </remarks>
[Inject(InjectServiceLifetime.Transient)]
public class LibraryFileSelector : ViewModelBase {
	private readonly MediaContentLibraryViewModel _library;
	private readonly FilesLoader _filesLoader;
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly SearchConfigModel _searchConfig;
	private readonly ILogger<LibraryFileSelector> _logger;

	/// <summary>選択するファイルを読み込む処理の通知（<c>null</c> は選択の解除）</summary>
	private readonly Subject<Func<CancellationToken, Task<List<IMediaItemModel>>>?> _requested = new();

	/// <summary>一覧にないためにこのクラスで作ったファイル</summary>
	private readonly SerialDisposable _ownedFiles = new();

	/// <summary>一覧にないためにこのクラスで作った、選択中のファイルのモデル</summary>
	private IReadOnlyList<IMediaItemModel> _ownedModels = [];

	/// <summary>このクラスで設定した選択。設定していない場合は <c>null</c></summary>
	private IMediaItemViewModel[]? _selection;

	/// <summary>
	/// <see cref="LibraryFileSelector"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="library">メディアライブラリ ViewModel。</param>
	/// <param name="filesLoader">ファイルの読み込みに使うローダー。</param>
	/// <param name="mediaItemTypeService">ファイルの ViewModel を作るサービス。</param>
	/// <param name="searchConfig">検索設定（読み込む件数の上限）。</param>
	/// <param name="logger">ロガー。</param>
	public LibraryFileSelector(MediaContentLibraryViewModel library, FilesLoader filesLoader, IMediaItemTypeService mediaItemTypeService, SearchConfigModel searchConfig, ILogger<LibraryFileSelector> logger) {
		this._library = library;
		this._filesLoader = filesLoader;
		this._mediaItemTypeService = mediaItemTypeService;
		this._searchConfig = searchConfig;
		this._logger = logger;
		this._ownedFiles.AddTo(this.CompositeDisposable);
		this._requested.AddTo(this.CompositeDisposable);
		this._requested
			.SubscribeAwait(async (read, ct) => await this.ApplyAsync(read, ct), AwaitOperation.Switch)
			.AddTo(this.CompositeDisposable);
		// 一覧にあるファイルの値は MediaContentLibrary が書き換える
		FileNotifications.CustomPropertiesUpdated
			.Subscribe(this.ApplyCustomPropertyValues)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 条件に一致するファイルを選択します。前の読み込みが終わっていなければ取りやめます。
	/// </summary>
	/// <param name="conditions">選択するファイルの条件。</param>
	public void Select(IReadOnlyList<ISearchCondition> conditions) {
		this._requested.OnNext(ct => this.ReadAsync(conditions, ct));
	}

	/// <summary>
	/// 指定したファイルを選択します。前の読み込みが終わっていなければ取りやめます。登録が削除されていれば、選択を外します。
	/// </summary>
	/// <param name="mediaItemId">選択するファイルの ID。</param>
	public void Select(long mediaItemId) {
		// 一覧にあれば、一覧の中でも選択された状態にする
		if (this._library.Files.FirstOrDefault(x => x.FileModel.Id == mediaItemId) is { } loadedFile) {
			this.Clear();
			this._library.SelectedFiles.Value = [loadedFile];
			this._library.SelectedFile.Value = loadedFile;
			return;
		}
		this._requested.OnNext(async ct => await this._filesLoader.GetFileAsync(mediaItemId, ct).ConfigureAwait(false) is { } file ? [file] : []);
	}

	/// <summary>
	/// このクラスで設定した選択を外します。
	/// </summary>
	public void Clear() {
		this._requested.OnNext(null);
	}

	/// <summary>
	/// ファイルを読み込んで選択します。
	/// </summary>
	/// <param name="read">選択するファイルを読み込む処理。選択を外す場合は <c>null</c>。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	private async ValueTask ApplyAsync(Func<CancellationToken, Task<List<IMediaItemModel>>>? read, CancellationToken cancellationToken) {
		if (read is null) {
			this.ReplaceSelection(null, []);
			return;
		}
		try {
			// 一覧の検索を始めるときに選択が外れるため、検索が終わるのを待ってから選択する
			await this._library.IsSearching.Where(x => !x).FirstAsync(cancellationToken);
			var models = await Task.Run(() => read(cancellationToken), cancellationToken);
			if (cancellationToken.IsCancellationRequested || this.DisposeState != DisposeState.NotDisposed) {
				DisposeAll(models);
				return;
			}
			this.SelectModels(models);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			// 別のファイルが選ばれた、またはタブが閉じられた
		} catch (Exception ex) {
			this._logger.LogError(ex, "選んだファイルの読み込みに失敗しました。");
		}
	}

	/// <summary>
	/// 条件に一致するファイルのモデルを読み込みます。
	/// </summary>
	/// <param name="conditions">検索条件。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ファイルのモデル。破棄の責任は呼び出し元にあります。</returns>
	private async Task<List<IMediaItemModel>> ReadAsync(IReadOnlyList<ISearchCondition> conditions, CancellationToken cancellationToken) {
		var models = new List<IMediaItemModel>();
		try {
			await foreach (var model in this._filesLoader.GetFilesStreamAsync(conditions, take: this._searchConfig.MaxLoadCount.Value, cancellationToken: cancellationToken).ConfigureAwait(false)) {
				models.Add(model);
			}
			return models;
		} catch {
			DisposeAll(models);
			throw;
		}
	}

	/// <summary>
	/// 読み込んだファイルを選択します。一覧に同じファイルがあれば、一覧のほうを使います（評価やタグの変更が一覧にも反映されるようにするため）。
	/// </summary>
	/// <param name="models">読み込んだファイルのモデル。</param>
	private void SelectModels(List<IMediaItemModel> models) {
		var loadedFiles = this._library.Files.ToDictionary(x => x.FileModel.Id);
		var owned = new List<IDisposable>();
		var ownedModels = new List<IMediaItemModel>();
		var selection = new List<IMediaItemViewModel>(models.Count);
		foreach (var model in models) {
			if (loadedFiles.TryGetValue(model.Id, out var loadedFile)) {
				selection.Add(loadedFile);
				model.Dispose();
				continue;
			}
			var file = this._mediaItemTypeService.CreateMediaItemViewModel(model);
			selection.Add(file);
			// ViewModel はモデルを参照するため、ViewModel を先に破棄する
			if (file is IDisposable disposable) {
				owned.Add(disposable);
			}
			owned.Add(model);
			ownedModels.Add(model);
		}
		this.ReplaceSelection([.. selection], owned);
		this._ownedModels = ownedModels;
	}

	/// <summary>
	/// 変わったカスタムプロパティの値を、このクラスで作ったファイルのうち、値を読み込んでいるものに反映します。
	/// </summary>
	/// <param name="values">変わったファイルの ID と、新しい値すべて。</param>
	private void ApplyCustomPropertyValues(IReadOnlyDictionary<long, CustomPropertyValueSet> values) {
		foreach (var model in this._ownedModels) {
			if (model.CustomPropertyValues is not null && values.TryGetValue(model.Id, out var value)) {
				model.CustomPropertyValues = value;
				model.NotifyChanged();
			}
		}
	}

	/// <summary>
	/// 選択を置き換え、前の選択のために作ったファイルを破棄します。
	/// </summary>
	/// <param name="selection">新しい選択。選択を外す場合は <c>null</c>。</param>
	/// <param name="owned">新しい選択のために作った、後で破棄するもの。</param>
	private void ReplaceSelection(IMediaItemViewModel[]? selection, List<IDisposable> owned) {
		if (selection is not null) {
			this._library.SelectedFile.Value = null;
			this._library.SelectedFiles.Value = selection;
		} else if (this._selection is not null && ReferenceEquals(this._library.SelectedFiles.Value, this._selection)) {
			// 他のビューアなどで選び直されていれば、そのままにする
			this._library.SelectedFiles.Value = [];
		}
		this._selection = selection;
		this._ownedModels = [];
		// 表示を終えてから破棄する
		this._ownedFiles.Disposable = owned.Count == 0 ? null : Disposable.Create(owned, DisposeAll);
	}

	/// <summary>
	/// まとめて破棄します。
	/// </summary>
	/// <param name="items">破棄するもの。</param>
	private static void DisposeAll(IEnumerable<IDisposable> items) {
		foreach (var item in items) {
			item.Dispose();
		}
	}
}