using System.Diagnostics.CodeAnalysis;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 検索条件マネージャの ViewModel。
/// 適用中の検索条件一覧およびサジェスト候補の管理とディスパッチを行います。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class SearchConditionManagerViewModel : ViewModelBase {
	/// <summary>適用中の検索条件ごとに生成した ViewModel（条件が外されたら破棄する）</summary>
	private readonly List<SearchConditionViewModel> _conditionViewModels = [];

	/// <summary>多言語リソースプロバイダー（検索条件の表示文言の生成に使う）</summary>
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="SearchConditionManagerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="mediaContentLibrary">メディアコンテンツライブラリ。</param>
	/// <param name="searchConditionNotificationDispatcher">検索条件通知ディスパッチャ。</param>
	/// <param name="tagsManager">タグマネージャー。</param>
	/// <param name="navigationHistory">このタブの戻る・進むの履歴。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	public SearchConditionManagerViewModel(
		MediaContentLibrary mediaContentLibrary,
		ISearchConditionNotificationDispatcher searchConditionNotificationDispatcher,
		ITagsManager tagsManager,
		SearchNavigationHistory navigationHistory,
		IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this.SearchConditions =
			mediaContentLibrary
				.SearchConditions
				.ToWritableNotifyCollectionChanged(this.CreateConditionViewModel,
					(SearchConditionViewModel scvm, ISearchCondition sc, ref bool setValue) => scvm.SearchCondition,
					SynchronizationContextCollectionEventDispatcher.Current)
				.AddTo(this.CompositeDisposable);

		// 検索条件が外されたら、その ViewModel を破棄する（以前は CompositeDisposable に積み続け、タブを閉じるまで残っていた）
		mediaContentLibrary.SearchConditions.ObserveChanged()
			.Subscribe(_ => this.DisposeRemovedConditionViewModels(mediaContentLibrary.SearchConditions))
			.AddTo(this.CompositeDisposable);
		Disposable.Create(() => {
			foreach (var vm in this._conditionViewModels) {
				vm.Dispose();
			}
			this._conditionViewModels.Clear();
		}).AddTo(this.CompositeDisposable);

		this.SearchConditionCandidates = mediaContentLibrary.SearchConditionCandidates
			.CreateViewWithDisposal(x => new SearchConditionViewModel(x, this._stringProvider))
			.AddTo(this.CompositeDisposable);
		this.FilteredSearchConditionCandidates = this.SearchConditionCandidates
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);
		this.SearchConditionNotificationDispatcher = searchConditionNotificationDispatcher;

		this.GoBackCommand = navigationHistory.CanGoBack.ToReactiveCommand(navigationHistory.CanGoBack.CurrentValue).AddTo(this.CompositeDisposable);
		this.GoBackCommand.Subscribe(_ => navigationHistory.GoBack()).AddTo(this.CompositeDisposable);
		this.GoForwardCommand = navigationHistory.CanGoForward.ToReactiveCommand(navigationHistory.CanGoForward.CurrentValue).AddTo(this.CompositeDisposable);
		this.GoForwardCommand.Subscribe(_ => navigationHistory.GoForward()).AddTo(this.CompositeDisposable);

		this.RefreshCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RefreshCommand.Subscribe(_ => this.Reload()).AddTo(this.CompositeDisposable);

		var conditions = mediaContentLibrary.SearchConditions;
		this.HasRemovableConditions = conditions.ObserveChanged()
			.Select(_ => HasRemovableCondition(conditions))
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(HasRemovableCondition(conditions))
			.AddTo(this.CompositeDisposable);
		this.ClearConditionsCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ClearConditionsCommand
			.Subscribe(_ => {
				foreach (var condition in conditions.Where(IsRemovableCondition).ToArray()) {
					this.RemoveCondition(condition);
				}
			})
			.AddTo(this.CompositeDisposable);

		tagsManager.TagChanged?
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(tag => {
				RefreshTagDisplayTexts(this.SearchConditions, tag.TagId);
				RefreshTagDisplayTexts(this.SearchConditionCandidates.Unfiltered.Select(x => x.View), tag.TagId);
			})
			.AddTo(this.CompositeDisposable);

		tagsManager.Tags.ObserveChanged()
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(_ => RefreshTagDisplayTexts(this.SearchConditions))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>適用中の検索条件一覧を取得します。</summary>
	public INotifyCollectionChangedSynchronizedViewList<SearchConditionViewModel> SearchConditions {
		get;
	}

	/// <summary>検索条件の候補ビューを取得します。</summary>
	public ISynchronizedView<ISearchCondition, SearchConditionViewModel> SearchConditionCandidates {
		get;
	}

	/// <summary>フィルタリングされた検索条件の候補一覧を取得します。</summary>
	public INotifyCollectionChangedSynchronizedViewList<SearchConditionViewModel> FilteredSearchConditionCandidates {
		get;
	}

	/// <summary>検索条件通知ディスパッチャを取得します。</summary>
	public ISearchConditionNotificationDispatcher SearchConditionNotificationDispatcher {
		get;
	}

	/// <summary>
	/// 適用中の検索条件の ViewModel を生成し、破棄の対象として記録します。
	/// </summary>
	/// <param name="condition">検索条件。</param>
	/// <returns>生成した ViewModel。</returns>
	private SearchConditionViewModel CreateConditionViewModel(ISearchCondition condition) {
		var vm = new SearchConditionViewModel(condition, this._stringProvider);
		this._conditionViewModels.Add(vm);
		return vm;
	}

	/// <summary>
	/// 適用中の検索条件から外された条件の ViewModel を破棄します。
	/// </summary>
	/// <param name="current">現在の検索条件一覧。</param>
	private void DisposeRemovedConditionViewModels(IEnumerable<ISearchCondition> current) {
		var remaining = current.ToHashSet<ISearchCondition>(ReferenceEqualityComparer.Instance);
		for (var i = this._conditionViewModels.Count - 1; i >= 0; i--) {
			var vm = this._conditionViewModels[i];
			if (!remaining.Contains(vm.SearchCondition)) {
				this._conditionViewModels.RemoveAt(i);
				vm.Dispose();
			}
		}
	}

	/// <summary>
	/// 入力文字列に基づいてサジェスト候補を絞り込みます。
	/// </summary>
	/// <param name="word">フィルタリング単語。</param>
	public void RefreshSearchTokenCandidates(string word) {
		this.SearchConditionCandidates.AttachFilter((model, vm) => {
			// プロパティは内部名（prop.Rate など）に加えて、表示名（評価など）でも探せるようにする
			var matched = model.IsMatchForSuggest(word)
				|| (model is PropertySearchCondition property
					&& SearchConditionDisplayHelper.GetPropertyDisplayName(property.PropertyName, this._stringProvider).Contains(word, StringComparison.CurrentCultureIgnoreCase));
			vm.RefreshDisplayText();
			return matched;
		});
	}

	/// <summary>
	/// 指定した一覧内のタグ検索条件の表示テキストを最新化します。
	/// </summary>
	/// <param name="viewModels">更新対象の ViewModel 列挙。</param>
	/// <param name="targetTagId">対象タグID（全タグ更新時は null）。</param>
	private static void RefreshTagDisplayTexts(IEnumerable<SearchConditionViewModel> viewModels, int? targetTagId = null) {
		foreach (var vm in viewModels) {
			if (vm.SearchCondition is TagSearchCondition tagCondition && (targetTagId == null || tagCondition.TagId == targetTagId.Value)) {
				vm.RefreshDisplayText();
			}
		}
	}

	/// <summary>手動リロードを実行する（Dispatcher 経由で検索を発火する）。</summary>
	public void Reload() {
		this.SearchConditionNotificationDispatcher.ReloadRequested.OnNext(Unit.Default);
	}

	/// <summary>
	/// 単語検索条件を追加します。
	/// </summary>
	/// <param name="word">検索する単語。</param>
	public void AddWordCondition(string word) {
		if (!string.IsNullOrWhiteSpace(word)) {
			this.SearchConditionNotificationDispatcher.AddRequest.OnNext(new WordSearchCondition { Word = word });
		}
	}

	/// <summary>
	/// 指定した検索条件を削除します。
	/// </summary>
	/// <param name="condition">削除対象の検索条件 ViewModel。</param>
	public void RemoveCondition(SearchConditionViewModel condition) {
		this.SearchConditionNotificationDispatcher.RemoveRequest.OnNext(condition.SearchCondition);
	}

	/// <summary>
	/// 指定した検索条件を削除します。
	/// </summary>
	/// <param name="condition">削除対象の検索条件。</param>
	public void RemoveCondition(ISearchCondition condition) {
		this.SearchConditionNotificationDispatcher.RemoveRequest.OnNext(condition);
	}

	/// <summary>
	/// 未確定のプロパティ検索条件スタブを、確定したプロパティ検索条件に置換します。
	/// </summary>
	/// <param name="stub">置換対象の未確定スタブ。</param>
	/// <param name="propertyName">プロパティ名。</param>
	/// <param name="op">比較演算子。</param>
	/// <param name="rawValue">入力値の文字列表現。</param>
	public void ConfigurePropertyCondition(ISearchCondition stub, string propertyName, SearchTypeComparison op, string rawValue) {
		var condition = new PropertySearchCondition {
			PropertyName = propertyName,
			Operator = op,
			Value = rawValue,
			IsConfigured = true,
		};
		this.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(list => {
			var index = list.IndexOf(stub);
			if (index >= 0) {
				list.RemoveAt(index);
				list.Insert(index, condition);
			}
		});
	}

	/// <summary>
	/// 指定されたアイテムが未確定のプロパティ検索条件スタブである場合、対応するプロパティ記述情報を取得します。
	/// </summary>
	/// <param name="item">判定対象のアイテム。</param>
	/// <param name="stub">未確定のプロパティ検索条件スタブ。</param>
	/// <param name="descriptor">プロパティ記述情報。</param>
	/// <returns>未確定のプロパティ検索条件スタブであり、記述子が存在する場合は <c>true</c>。</returns>
	public bool TryGetUnconfiguredPropertyDescriptor(
		object? item,
		[NotNullWhen(true)] out ISearchCondition? stub,
		[NotNullWhen(true)] out MediaItemPropertyDescriptor? descriptor) {
		if (item is SearchConditionViewModel { SearchCondition: PropertySearchCondition { IsConfigured: false } propertyStub }) {
			descriptor = MediaItemPropertyCatalog.Find(propertyStub.PropertyName);
			if (descriptor != null) {
				stub = propertyStub;
				return true;
			}
			this.RemoveCondition(propertyStub);
		}
		stub = null;
		descriptor = null;
		return false;
	}

	/// <summary>
	/// 検索条件の変更を通知します。
	/// </summary>
	public void NotifySearchConditionChanged() {
		this.SearchConditionNotificationDispatcher.SearchConditionChanged.OnNext(Unit.Default);
	}

	/// <summary>
	/// 1 つ前の検索条件に戻るコマンドを取得します（戻れないときは実行できない）。
	/// </summary>
	public ReactiveCommand GoBackCommand {
		get;
	}

	/// <summary>
	/// 1 つ先の検索条件に進むコマンドを取得します（進めないときは実行できない）。
	/// </summary>
	public ReactiveCommand GoForwardCommand {
		get;
	}

	/// <summary>
	/// リロードを実行するコマンドを取得します。
	/// </summary>
	public ReactiveCommand RefreshCommand {
		get;
	}

	/// <summary>
	/// フォルダ・アルバムの選択以外の検索条件（単語・タグ・プロパティなど）が適用されているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasRemovableConditions {
		get;
	}

	/// <summary>
	/// フォルダ・アルバムの選択を残して、それ以外の検索条件をすべて外すコマンドを取得します。
	/// </summary>
	public ReactiveCommand ClearConditionsCommand {
		get;
	}

	/// <summary>
	/// 一括クリアの対象となる検索条件かどうかを判定します。
	/// </summary>
	/// <remarks>フォルダ・アルバムの選択は左ペインで行うものなので、クリアの対象外とする。</remarks>
	/// <param name="condition">検索条件。</param>
	/// <returns>クリアの対象であれば true。</returns>
	private static bool IsRemovableCondition(ISearchCondition condition) {
		return condition is not IRepositorySearchCondition;
	}

	/// <summary>
	/// 一括クリアの対象となる検索条件が含まれているかどうかを判定します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <returns>対象が 1 件以上あれば true。</returns>
	private static bool HasRemovableCondition(IEnumerable<ISearchCondition> conditions) {
		return conditions.Any(IsRemovableCondition);
	}
}