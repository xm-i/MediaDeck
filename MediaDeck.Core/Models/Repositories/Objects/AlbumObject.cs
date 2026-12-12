using System.Collections.ObjectModel;
using System.ComponentModel;
using MediaDeck.Core.Primitives;

namespace MediaDeck.Core.Models.Repositories.Objects;

/// <summary>
/// アルバム階層ノード。仮想 Path を '/' で分割して階層を表現する。
/// </summary>
public partial class AlbumObject : IExpandableTreeNode {
	public const char Separator = '/';

	private bool _isExpanded;
	private long _fileCount;

	public string AlbumPath {
		get;
		set;
	}

	public AlbumObject? Parent {
		get;
		set;
	}

	/// <summary>
	/// 子ノードを取得します。ツリーを再読み込みしても TreeView が作り直されないよう、<see cref="MergeFrom"/> で差分更新します。
	/// </summary>
	public ObservableCollection<AlbumObject> ChildAlbums {
		get;
	}

	public string AlbumName {
		get;
		set;
	}

	/// <summary>
	/// 配下を含むファイル数を取得または設定します。
	/// </summary>
	public long FileCount {
		get {
			return this._fileCount;
		}
		set {
			if (this._fileCount == value) {
				return;
			}
			this._fileCount = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(this.FileCount)));
		}
	}

	/// <summary>
	/// ツリー上で展開されているかどうかを取得または設定します。
	/// </summary>
	public bool IsExpanded {
		get {
			return this._isExpanded;
		}
		set {
			if (this._isExpanded == value) {
				return;
			}
			this._isExpanded = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(this.IsExpanded)));
		}
	}

	/// <inheritdoc />
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <inheritdoc />
	string IExpandableTreeNode.NodePath {
		get {
			return this.AlbumPath;
		}
	}

	/// <inheritdoc />
	IEnumerable<IExpandableTreeNode> IExpandableTreeNode.ChildNodes {
		get {
			return this.ChildAlbums;
		}
	}

	/// <summary>
	/// このアルバムを削除可能かどうか（子アルバムを持たない単アルバムかどうか）を取得します。
	/// </summary>
	public bool CanDelete {
		get {
			return this.ChildAlbums.Count == 0;
		}
	}

	public AlbumObject(AlbumObject? parent, string currentPath, ValueCountPair<string>[] albumPaths) {
		this.Parent = parent;
		this.AlbumPath = currentPath;

		var children = new List<AlbumObject>();
		foreach (var album in albumPaths) {
			if (album.Value == this.AlbumPath) {
				continue;
			}
			if (children.Any(x => album.Value.StartsWith($"{x.AlbumPath}{Separator}"))) {
				continue;
			}
			children.Add(new(this, album.Value,
				albumPaths.Where(x => $"{x.Value}{Separator}".StartsWith($"{album.Value}{Separator}")).ToArray()));
		}
		this.ChildAlbums = [.. children];
		// 差分更新で子アルバムが増減したとき、削除可否の表示を更新する
		this.ChildAlbums.CollectionChanged += (_, _) => this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(this.CanDelete)));

		if (parent == null) {
			this.AlbumName = "Albums";
		} else if (string.IsNullOrWhiteSpace(parent.AlbumPath)) {
			this.AlbumName = this.AlbumPath;
		} else {
			this.AlbumName = this.AlbumPath.Replace($"{parent.AlbumPath}{Separator}", "");
		}
		this.FileCount = albumPaths.Sum(x => x.Count);
	}

	/// <summary>
	/// 別に構築したツリーの内容を、このノードとその配下へ差分で反映します。
	/// 同じパスのノードは使い続けるため、TreeView の展開状態・選択状態・スクロール位置が保たれます。
	/// </summary>
	/// <param name="source">最新の内容で構築したノード（このノードと同じパス）。</param>
	public void MergeFrom(AlbumObject source) {
		this.FileCount = source.FileCount;
		var existing = this.ChildAlbums.ToDictionary(x => x.AlbumPath, StringComparer.Ordinal);
		for (var i = 0; i < source.ChildAlbums.Count; i++) {
			var sourceChild = source.ChildAlbums[i];
			AlbumObject target;
			if (existing.TryGetValue(sourceChild.AlbumPath, out var current)) {
				current.MergeFrom(sourceChild);
				target = current;
			} else {
				sourceChild.Parent = this;
				target = sourceChild;
			}
			var index = this.ChildAlbums.IndexOf(target);
			if (index == i) {
				continue;
			}
			if (index >= 0) {
				this.ChildAlbums.Move(index, i);
			} else {
				this.ChildAlbums.Insert(i, target);
			}
		}
		while (this.ChildAlbums.Count > source.ChildAlbums.Count) {
			this.ChildAlbums.RemoveAt(this.ChildAlbums.Count - 1);
		}
	}
}