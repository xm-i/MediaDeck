using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 詳細ビューアで一定の時間表示したファイルを、開いたものとして履歴に記録するクラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class DetailViewHistoryRecorder {
	/// <summary>
	/// 開いたものとして記録するまでの表示時間。次々に切り替えて通り過ぎただけのファイルを記録しないようにします。
	/// </summary>
	public static readonly TimeSpan Delay = TimeSpan.FromSeconds(3);

	private readonly IMediaViewHistoryService _viewHistoryService;
	private readonly TimeProvider _timeProvider;

	/// <summary>
	/// <see cref="DetailViewHistoryRecorder"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewHistoryService">ファイルを開いた履歴を記録するサービス。</param>
	/// <param name="timeProvider">表示時間を測るための時計。省略した場合はシステムの時計。</param>
	public DetailViewHistoryRecorder(IMediaViewHistoryService viewHistoryService, TimeProvider? timeProvider = null) {
		this._viewHistoryService = viewHistoryService;
		this._timeProvider = timeProvider ?? TimeProvider.System;
	}

	/// <summary>
	/// 記録を始めます。検索し直してモデルが作り直されても、同じファイルを表示し続けている間は 1 回だけ記録します。
	/// </summary>
	/// <param name="displayedFile">表示中のファイル。表示していない場合は <c>null</c> を流します。</param>
	/// <returns>記録を止める <see cref="IDisposable"/>。</returns>
	public IDisposable Start(Observable<IMediaItemViewModel?> displayedFile) {
		IMediaItemViewModel? current = null;
		long? recordedId = null;
		return displayedFile
			// タブが閉じられると表示中のファイルの通知も終わる
			.Do(onNext: file => current = file, onCompleted: _ => current = null)
			.Select(file => file is null
				? Observable.Empty<IMediaItemViewModel>()
				: Observable.Timer(Delay, this._timeProvider).Select(_ => file))
			.Switch()
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(file => {
				// 通知が UI スレッドに届くまでの間に、別のファイルに切り替わることがある
				if (!ReferenceEquals(current, file) || recordedId == file.FileModel.Id) {
					return;
				}
				recordedId = file.FileModel.Id;
				this._viewHistoryService.Record(file.FileModel, MediaViewSource.DetailViewer);
			});
	}
}