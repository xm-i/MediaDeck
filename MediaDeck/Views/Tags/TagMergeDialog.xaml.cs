using System.Threading.Tasks;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Tags;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Tags;

/// <summary>
/// タグを別のタグに統合するダイアログ。統合先を選ぶと、消えるタグと統合後の統合先を並べて見せる。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class TagMergeDialog : ContentDialog {
	private readonly CompositeDisposable _disposable = new();
	private bool _isOpened;

	/// <summary>
	/// <see cref="TagMergeDialog"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">タグを統合するダイアログの ViewModel</param>
	/// <param name="configStore">設定ストア</param>
	public TagMergeDialog(TagMergeDialogViewModel viewModel, IConfigStore configStore) {
		this.ViewModel = viewModel.AddTo(this._disposable);
		this.InitializeComponent();

		ThemeHelper.BindTheme(this, configStore, this._disposable);
		this.Closed += (_, _) => this._disposable.Dispose();
	}

	/// <summary>
	/// タグを統合するダイアログの ViewModel を取得します。
	/// </summary>
	public TagMergeDialogViewModel ViewModel {
		get;
	}

	private void ContentDialog_Opened(ContentDialog sender, ContentDialogOpenedEventArgs args) {
		// 開いた直後はフォーカスが移っている途中で、候補を出してもすぐに閉じることがあるため、落ち着いてから出す
		this.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => {
			this._isOpened = true;
			this.TargetTagSuggestBox.Focus(FocusState.Programmatic);
			this.OpenTargetCandidates();
		});
	}

	private async void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) {
		var deferral = args.GetDeferral();
		try {
			var merged = false;
			// 失敗時はダイアログを開いたままにして、再試行またはキャンセルできるようにする
			await UiActionHelper.RunSafelyAsync(async () => merged = await this.ViewModel.MergeAsync(), "タグの統合");
			if (!merged) {
				args.Cancel = true;
			}
		} finally {
			deferral.Complete();
		}
	}

	private void TargetTagSuggestBox_GotFocus(object sender, RoutedEventArgs e) {
		// ダイアログが開く動きの途中で候補を出すと、欄からずれた位置に出るため、開き終わってから出す
		if (this._isOpened) {
			this.OpenTargetCandidates();
		}
	}

	/// <summary>
	/// 入力前でも候補を出し、どのタグに統合できるかを見せます。
	/// </summary>
	private void OpenTargetCandidates() {
		var text = this.TargetTagSuggestBox.Text;
		if (this.ViewModel.IsTargetName(text)) {
			// 選んだあとは、ほかのウィンドウから戻っただけで候補が開いて、統合後のイメージを隠さないようにする
			return;
		}
		this.TargetTagSuggestBox.ItemsSource = this.ViewModel.GetTargetCandidates(text);
		// 閉じているのに開いたことになっている場合があるため、一度閉じてから開く
		this.TargetTagSuggestBox.IsSuggestionListOpen = false;
		this.TargetTagSuggestBox.IsSuggestionListOpen = true;
	}

	private async void TargetTagSuggestBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) {
		// 入力の通知は遅れて届くため、続けて Enter を押すと、統合先を選んだあとに届く。選んだタグの名前のままなら何もしない
		if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput || this.ViewModel.IsTargetName(sender.Text)) {
			return;
		}
		sender.ItemsSource = this.ViewModel.GetTargetCandidates(sender.Text);
		// 欄の文字と違うタグに統合してしまわないよう、入力を変えたら選び直してもらう
		await this.SelectTargetAsync(null);
	}

	private async void TargetTagSuggestBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args) {
		if (args.SelectedItem is TagCandidate candidate) {
			sender.Text = candidate.TagName;
			await this.SelectTargetAsync(candidate.Model);
		}
	}

	private async void TargetTagSuggestBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) {
		// 候補を選ばずに Enter した場合は、入力と同じ名前の候補を使う
		var candidate = args.ChosenSuggestion as TagCandidate
			?? this.ViewModel.GetTargetCandidates(args.QueryText).FirstOrDefault(x => x.TagName == args.QueryText.Trim());
		if (candidate != null) {
			// 遅れて届く入力の通知のあとに候補が開き直して、統合後のイメージを隠さないように、候補を空にしておく
			sender.ItemsSource = null;
			await this.SelectTargetAsync(candidate.Model);
		}
	}

	private Task<bool> SelectTargetAsync(ITagModel? target) {
		return UiActionHelper.RunSafelyAsync(() => this.ViewModel.SelectTargetAsync(target), "統合後のイメージの表示");
	}
}