using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Controls;

/// <summary>
/// 数字キーで付けた評価を、ビューアの下中央に短い時間だけ出す表示。
/// 続けて呼ばれたら、順番待ちせずにすぐ新しい内容へ替えます。
/// </summary>
public sealed partial class RateFeedbackOverlay : UserControl {
	/// <summary>
	/// スクリーンリーダーが同じ種類の通知をまとめるための識別子。
	/// </summary>
	private const string AnnouncementActivityId = "MediaDeck.RateFeedback";

	private static readonly TimeSpan DisplayDuration = TimeSpan.FromSeconds(1);

	/// <summary>
	/// 補足の文があるときの表示時間。文を読む時間が要るため、評価だけのときより長くする。
	/// </summary>
	private static readonly TimeSpan DisplayDurationWithNote = TimeSpan.FromSeconds(2);

	private readonly DispatcherTimer _hideTimer = new();

	/// <summary>
	/// <see cref="RateFeedbackOverlay"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public RateFeedbackOverlay() {
		this.InitializeComponent();
		this._hideTimer.Tick += (_, _) => this.Hide();
		this.Unloaded += (_, _) => this.Hide();
	}

	/// <summary>
	/// 結果を表示し、スクリーンリーダーに読み上げさせます。しばらくすると自動で消えます。
	/// </summary>
	/// <param name="feedback">表示する結果。</param>
	public void Show(RateFeedback feedback) {
		ArgumentNullException.ThrowIfNull(feedback);
		this.FeedbackText.Text = feedback.Text;
		this.NoteText.Text = feedback.Note ?? string.Empty;
		this.NoteText.Visibility = feedback.Note is null ? Visibility.Collapsed : Visibility.Visible;
		this.Visibility = Visibility.Visible;

		this._hideTimer.Stop();
		this._hideTimer.Interval = feedback.Note is null ? DisplayDuration : DisplayDurationWithNote;
		this._hideTimer.Start();

		this.Announce(feedback.Announcement);
	}

	/// <summary>
	/// 表示を消します。
	/// </summary>
	private void Hide() {
		this._hideTimer.Stop();
		this.Visibility = Visibility.Collapsed;
	}

	/// <summary>
	/// スクリーンリーダーに読み上げさせます。続けて呼ばれた場合は、最後の内容だけが読み上げられます。
	/// </summary>
	/// <param name="text">読み上げる文。</param>
	private void Announce(string text) {
		var peer = FrameworkElementAutomationPeer.FromElement(this.FeedbackText)
			?? FrameworkElementAutomationPeer.CreatePeerForElement(this.FeedbackText);
		peer?.RaiseNotificationEvent(
			AutomationNotificationKind.ActionCompleted,
			AutomationNotificationProcessing.MostRecent,
			text,
			AnnouncementActivityId);
	}
}