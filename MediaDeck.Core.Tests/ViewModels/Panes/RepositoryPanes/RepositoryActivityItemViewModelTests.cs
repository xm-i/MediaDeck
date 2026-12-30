using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// <see cref="RepositoryActivityItemViewModel"/>（左端のアイコンの列の 1 項目）のテストクラス。
/// </summary>
public sealed class RepositoryActivityItemViewModelTests : IDisposable {
	private readonly TabStateModel _tabState = new(new Mock<IServiceProvider>().Object, new SearchStateModel(), new ViewerStateModel());
	private readonly CompositeDisposable _disposables = new();
	private readonly RepositoryActivityItemViewModel _folder;
	private readonly RepositoryActivityItemViewModel _tag;

	/// <summary>
	/// <see cref="RepositoryActivityItemViewModelTests"/> クラスの新しいインスタンスを初期化し、「フォルダ」と「タグ」の項目を用意します。
	/// </summary>
	public RepositoryActivityItemViewModelTests() {
		var strings = new Mock<IStringProvider>();
		strings.Setup(x => x.GetString("Repository_HidePaneToolTipFormat", It.IsAny<object?[]>()))
			.Returns((string _, object?[] args) => $"{args[0]}を隠す");
		var folder = new RepositoryViewModelBase(RepositoryType.Folder, "フォルダ", null!).AddTo(this._disposables);
		var tag = new RepositoryViewModelBase(RepositoryType.Tag, "タグ", null!).AddTo(this._disposables);
		var selected = this._tabState.ActiveRepository.Select(x => x == RepositoryType.Tag ? tag : folder);
		this._folder = new RepositoryActivityItemViewModel(folder, selected, this._tabState, strings.Object).AddTo(this._disposables);
		this._tag = new RepositoryActivityItemViewModel(tag, selected, this._tabState, strings.Object).AddTo(this._disposables);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._disposables.Dispose();
	}

	/// <summary>
	/// 開いていない項目を押すと、左ペインを開いたまま、中身だけが切り替わることを検証します。
	/// </summary>
	[Fact]
	public void Toggle_OtherItemWhilePaneIsOpen_SwitchesRepository() {
		this._folder.IsOpen.Value.ShouldBeTrue();
		this._tag.IsOpen.Value.ShouldBeFalse();

		this._tag.ToggleCommand.Execute(Unit.Default);

		this._tabState.ActiveRepository.Value.ShouldBe(RepositoryType.Tag);
		this._tabState.IsLeftPaneOpen.Value.ShouldBeTrue();
		this._folder.IsOpen.Value.ShouldBeFalse();
		this._tag.IsOpen.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 開いている項目を押すと左ペインが閉じ、もう一度押すと同じ中身で開くことを検証します。
	/// </summary>
	[Fact]
	public void Toggle_OpenItem_ClosesAndReopensPane() {
		this._folder.ToggleCommand.Execute(Unit.Default);

		this._tabState.IsLeftPaneOpen.Value.ShouldBeFalse();
		this._tabState.ActiveRepository.Value.ShouldBe(RepositoryType.Folder);
		this._folder.IsOpen.Value.ShouldBeFalse();

		this._folder.ToggleCommand.Execute(Unit.Default);

		this._tabState.IsLeftPaneOpen.Value.ShouldBeTrue();
		this._folder.IsOpen.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 左ペインを閉じているときに別の項目を押すと、中身を切り替えてから開くことを検証します。
	/// </summary>
	[Fact]
	public void Toggle_OtherItemWhilePaneIsClosed_SwitchesRepositoryBeforeOpening() {
		this._tabState.IsLeftPaneOpen.Value = false;
		RepositoryType? openedRepository = null;
		using var subscription = this._tabState.IsLeftPaneOpen
			.Where(x => x)
			.Subscribe(_ => openedRepository = this._tabState.ActiveRepository.Value);

		this._tag.ToggleCommand.Execute(Unit.Default);

		openedRepository.ShouldBe(RepositoryType.Tag);
		this._tag.IsOpen.Value.ShouldBeTrue();
		this._folder.IsOpen.Value.ShouldBeFalse();
	}

	/// <summary>
	/// ショートカットキーなどで左ペインの開閉が変わったときも、印とツールチップが追従することを検証します。
	/// ツールチップは、開いている項目だけが、押すと隠れることを伝えます。
	/// </summary>
	[Fact]
	public void PaneVisibilityChangedElsewhere_UpdatesStateAndToolTip() {
		this._folder.ToolTip.Value.ShouldBe("フォルダを隠す");
		this._tag.ToolTip.Value.ShouldBe("タグ");

		this._tabState.IsLeftPaneOpen.Value = false;

		this._folder.IsOpen.Value.ShouldBeFalse();
		this._folder.ToolTip.Value.ShouldBe("フォルダ");

		this._tabState.IsLeftPaneOpen.Value = true;

		this._folder.IsOpen.Value.ShouldBeTrue();
		this._folder.ToolTip.Value.ShouldBe("フォルダを隠す");
	}
}