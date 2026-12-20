using System.Collections.Generic;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Dialogs;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Dialogs;

/// <summary>
/// ファイルの移動先を、登録済みフォルダのツリーから選ぶダイアログ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class MoveFilesDialog : ContentDialog {
	private readonly CompositeDisposable _disposable = new();
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="MoveFilesDialog"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="configStore">設定ストア。</param>
	/// <param name="stringProvider">ローカライズ文字列プロバイダ。</param>
	public MoveFilesDialog(IConfigStore configStore, IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this.InitializeComponent();
		ThemeHelper.BindTheme(this, configStore, this._disposable);
		this.Closed += (_, _) => this._disposable.Dispose();
	}

	/// <summary>
	/// ツリーのルート（登録済みフォルダ）を取得します。
	/// </summary>
	public IReadOnlyList<MoveDestinationFolderNode> Roots {
		get;
		private set;
	} = [];

	/// <summary>
	/// 選ばれた移動先フォルダのパスを取得します。未選択の場合は <c>null</c>。
	/// </summary>
	public string? SelectedFolderPath {
		get {
			return (this.FolderTree.SelectedItem as MoveDestinationFolderNode)?.FolderPath;
		}
	}

	/// <summary>
	/// 登録済みフォルダと移動するファイル数を指定してダイアログを初期化します。
	/// </summary>
	/// <param name="registeredFolders">登録済みフォルダのパス一覧。</param>
	/// <param name="fileCount">移動するファイル数。</param>
	public void Initialize(IEnumerable<string> registeredFolders, int fileCount) {
		this.Roots = MoveDestinationFolderNode.CreateRoots(registeredFolders);
		this.FolderTree.ItemsSource = this.Roots;
		this.DescriptionTextBlock.Text = this._stringProvider.GetPluralString("MoveFilesDialog_Description", fileCount);
	}

	/// <summary>
	/// フォルダを開いたときに子フォルダを読み込みます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void FolderTree_Expanding(TreeView sender, TreeViewExpandingEventArgs args) {
		if (args.Item is not MoveDestinationFolderNode node) {
			return;
		}
		node.LoadChildren();
		if (sender.ContainerFromItem(node) is TreeViewItem container) {
			container.HasUnrealizedChildren = false;
		}
	}

	/// <summary>
	/// 移動先が選ばれているときだけ移動ボタンを押せるようにします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void FolderTree_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args) {
		this.IsPrimaryButtonEnabled = this.SelectedFolderPath is not null;
	}
}