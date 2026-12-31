using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.ViewModels.Tags;

/// <summary>
/// タグを別のタグに統合するダイアログ用 ViewModel クラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class TagMergeDialogViewModel : ViewModelBase {
	private readonly ITagsManager _tagsManager;
	private readonly IStringProvider _stringProvider;
	private ITagModel? _source;
	private ITagModel? _target;

	/// <summary>
	/// 統合が終わるのを待っている間かどうか。待っている間に統合ボタンをもう一度押せるため、2 回目を受け付けないようにする。
	/// </summary>
	private bool _isMerging;

	/// <summary>
	/// <see cref="TagMergeDialogViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public TagMergeDialogViewModel(ITagsManager tagsManager, IStringProvider stringProvider) {
		this._tagsManager = tagsManager;
		this._stringProvider = stringProvider;

		this.DialogTitle = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.Comparison = new BindableReactiveProperty<TagMergeComparison?>().AddTo(this.CompositeDisposable);
		this.CanMerge = this.Comparison
			.Select(x => x != null)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// ダイアログのタイトルを取得します。
	/// </summary>
	public BindableReactiveProperty<string> DialogTitle {
		get;
	}

	/// <summary>
	/// 統合後のイメージを取得します。統合先のタグを選んでいない場合は null。
	/// </summary>
	public BindableReactiveProperty<TagMergeComparison?> Comparison {
		get;
	}

	/// <summary>
	/// 統合できるかどうかを取得します。統合後のイメージを見せるまでは統合できません。
	/// </summary>
	public BindableReactiveProperty<bool> CanMerge {
		get;
	}

	/// <summary>
	/// 統合が終わったときの、統合先のタグを取得します。統合していない場合は null。
	/// </summary>
	public ITagModel? MergedTarget {
		get;
		private set;
	}

	/// <summary>
	/// 統合されて消えるタグを設定します。
	/// </summary>
	/// <param name="source">統合されて消えるタグ</param>
	public void Initialize(ITagModel source) {
		ArgumentNullException.ThrowIfNull(source);
		this._source = source;
		this._target = null;
		this.MergedTarget = null;
		this.Comparison.Value = null;
		this.DialogTitle.Value = this._stringProvider.GetString("TagMergeDialog_TitleFormat", source.TagName);
	}

	/// <summary>
	/// 統合先の候補として、入力した文字に一致するタグを取得します。
	/// </summary>
	/// <param name="text">絞り込み文字列</param>
	/// <returns>候補のタグ</returns>
	public IReadOnlyList<TagCandidate> GetTargetCandidates(string? text) {
		return TagCandidate.Find(this._tagsManager, text, x => x != this._source);
	}

	/// <summary>
	/// 入力した文字が、選んだ統合先のタグの名前かどうかを取得します。
	/// </summary>
	/// <param name="text">入力した文字</param>
	/// <returns>選んだ統合先のタグの名前の場合は true。まだ選んでいない場合は false</returns>
	public bool IsTargetName(string text) {
		return this._target != null && text.Trim() == this._target.TagName;
	}

	/// <summary>
	/// 統合先のタグを選び、統合後のイメージを作ります。
	/// </summary>
	/// <param name="target">統合先のタグ。選ぶ前に戻す場合は null</param>
	/// <returns>統合後のイメージができるまで待機するタスク</returns>
	public async Task SelectTargetAsync(ITagModel? target) {
		if (target == this._target && this.Comparison.Value != null) {
			return;
		}
		this._target = target;
		// 数え終わるまでの間に、前に選んだタグのイメージを見たまま統合できないようにする
		this.Comparison.Value = null;
		if (this._source is not { } source || target == null) {
			return;
		}
		var preview = await this._tagsManager.CreateMergePreviewAsync(source, target);
		// 待っている間に別のタグを選んだり、ダイアログを閉じたりした場合は使わない
		if (this._target == target && this.DisposeState == DisposeState.NotDisposed && preview != null) {
			this.Comparison.Value = TagMergeComparison.Create(preview, this._tagsManager, this._stringProvider);
		}
	}

	/// <summary>
	/// 選んだ統合先のタグに統合します。
	/// </summary>
	/// <returns>統合した場合は true。統合後のイメージがまだない場合と、前の統合がまだ終わっていない場合は false</returns>
	public async Task<bool> MergeAsync() {
		if (this._source is not { } source || this._target is not { } target || !this.CanMerge.Value || this._isMerging) {
			return false;
		}

		this._isMerging = true;
		try {
			if (!await this._tagsManager.MergeTagAsync(source, target)) {
				return false;
			}
			this.MergedTarget = target;
			return true;
		} finally {
			this._isMerging = false;
		}
	}
}