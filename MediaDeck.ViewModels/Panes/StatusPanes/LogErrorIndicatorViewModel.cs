using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;

namespace MediaDeck.ViewModels.Panes.StatusPanes;

/// <summary>
/// ステータスバーに表示するエラー件数バッジのViewModel。
/// クリックするとログコンソールを開く。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class LogErrorIndicatorViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="LogErrorIndicatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="logBuffer">アプリ内ログバッファ</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public LogErrorIndicatorViewModel(IAppLogBuffer logBuffer, IStringProvider stringProvider) {
		var errorCount = logBuffer.ErrorCount.AsObservable();
		// エラーはどのスレッドからも記録されるため、表示の更新は UI スレッドで行う
		if (SynchronizationContext.Current != null) {
			errorCount = errorCount.ObserveOnCurrentSynchronizationContext();
		}

		this.ErrorCount = errorCount
			.ToBindableReactiveProperty(logBuffer.ErrorCount.CurrentValue)
			.AddTo(this.CompositeDisposable);
		this.HasErrors = this.ErrorCount
			.Select(count => count > 0)
			.ToBindableReactiveProperty(this.ErrorCount.Value > 0)
			.AddTo(this.CompositeDisposable);
		this.ErrorCountText = this.ErrorCount
			.Select(FormatCount)
			.ToBindableReactiveProperty(FormatCount(this.ErrorCount.Value))
			.AddTo(this.CompositeDisposable);
		this.ToolTip = this.ErrorCount
			.Select(count => stringProvider.GetPluralString("StatusBar_LogErrors_ToolTipFormat", count))
			.ToBindableReactiveProperty(stringProvider.GetPluralString("StatusBar_LogErrors_ToolTipFormat", this.ErrorCount.Value))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 保持しているログのうち、エラー以上のものの件数
	/// </summary>
	public BindableReactiveProperty<int> ErrorCount {
		get;
	}

	/// <summary>
	/// エラーが 1 件以上あるかどうか（バッジの表示に使う）
	/// </summary>
	public BindableReactiveProperty<bool> HasErrors {
		get;
	}

	/// <summary>
	/// バッジに表示する件数の文字列（100 件以上は「99+」）
	/// </summary>
	public BindableReactiveProperty<string> ErrorCountText {
		get;
	}

	/// <summary>
	/// バッジのツールチップ
	/// </summary>
	public BindableReactiveProperty<string> ToolTip {
		get;
	}

	/// <summary>
	/// バッジに表示する件数の文字列を作ります。
	/// </summary>
	/// <param name="count">エラーの件数</param>
	/// <returns>表示用の文字列</returns>
	internal static string FormatCount(int count) {
		return count > 99 ? "99+" : count.ToString(System.Globalization.CultureInfo.InvariantCulture);
	}
}