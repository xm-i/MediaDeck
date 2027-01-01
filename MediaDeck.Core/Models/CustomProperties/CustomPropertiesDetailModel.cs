using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.NotificationDispatcher;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// 詳細ペインに表示する、選択中のファイルのカスタムプロパティの値を読み込むモデル。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class CustomPropertiesDetailModel : ModelBase {
	private readonly CustomPropertiesManager _manager;
	private readonly CustomPropertyValueEditor _editor;
	private readonly ILogger<CustomPropertiesDetailModel> _logger;
	private readonly ReactiveProperty<CustomPropertiesDetail> _detail;
	private readonly Subject<Unit> _loadRequested;
	private long[] _mediaItemIds = [];
	private MediaType[] _mediaTypes = [];

	/// <summary>
	/// <see cref="CustomPropertiesDetailModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="manager">カスタムプロパティの設定の管理</param>
	/// <param name="editor">値を読み書きするクラス</param>
	/// <param name="logger">ロガー</param>
	public CustomPropertiesDetailModel(CustomPropertiesManager manager, CustomPropertyValueEditor editor, ILogger<CustomPropertiesDetailModel> logger) {
		this._manager = manager;
		this._editor = editor;
		this._logger = logger;
		this._detail = new ReactiveProperty<CustomPropertiesDetail>(CustomPropertiesDetail.Empty).AddTo(this.CompositeDisposable);
		this.Detail = this._detail;
		this._loadRequested = new Subject<Unit>().AddTo(this.CompositeDisposable);

		// 読み込みの途中で選択や値が変わったら、前の読み込みを取り消して新しい内容だけを表示する
		this._loadRequested
			.SubscribeAwait(async (_, ct) => await this.LoadAsync(ct), AwaitOperation.Switch)
			.AddTo(this.CompositeDisposable);
		manager.Definitions
			.Skip(1)
			.Subscribe(_ => this._loadRequested.OnNext(Unit.Default))
			.AddTo(this.CompositeDisposable);
		FileNotifications.CustomPropertiesUpdated
			.Where(x => this._mediaItemIds.Any(x.ContainsKey))
			.Subscribe(_ => this._loadRequested.OnNext(Unit.Default))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 選択中のファイルの値の集計。読み込みが終わるたびに、新しい集計に置き換わる
	/// </summary>
	public ReadOnlyReactiveProperty<CustomPropertiesDetail> Detail {
		get;
	}

	/// <summary>
	/// 選択中のファイルの値を読み込みます。
	/// </summary>
	/// <param name="files">選択中のファイル</param>
	public void Refresh(IReadOnlyList<IMediaItemModel> files) {
		this._mediaItemIds = [.. files.Select(x => x.Id)];
		this._mediaTypes = [.. files.Select(x => x.MediaType).Distinct()];
		this._loadRequested.OnNext(Unit.Default);
	}

	/// <summary>
	/// 選択中のファイルの値を読み込んで集計します。
	/// </summary>
	/// <param name="cancellationToken">選択が変わったときに取り消されるトークン</param>
	/// <returns>読み込みの完了を表すタスク</returns>
	private async Task LoadAsync(CancellationToken cancellationToken) {
		var mediaItemIds = this._mediaItemIds;
		var mediaTypes = this._mediaTypes;
		if (mediaItemIds.Length == 0 || this._manager.Definitions.CurrentValue.Count == 0) {
			this._detail.Value = new(mediaItemIds, []);
			return;
		}
		Dictionary<long, CustomPropertyValueSet> values;
		try {
			values = await this._editor.ReadAsync(mediaItemIds, cancellationToken);
		} catch (Exception ex) {
			if (cancellationToken.IsCancellationRequested) {
				return;
			}
			this._logger.LogError(ex, "カスタムプロパティの値の読み込みに失敗しました。");
			// 前に選択していたファイルの値を残すと、違うファイルの値を編集してしまう
			this._detail.Value = new(mediaItemIds, []);
			return;
		}
		if (cancellationToken.IsCancellationRequested) {
			return;
		}
		CustomPropertyValueSet[] valueSets = [.. mediaItemIds.Select(x => values.GetValueOrDefault(x, CustomPropertyValueSet.Empty))];
		this._detail.Value = new(mediaItemIds, [.. this._manager.Definitions.CurrentValue.Select(x => CustomPropertyDetail.Create(x, valueSets, mediaTypes))]);
	}
}