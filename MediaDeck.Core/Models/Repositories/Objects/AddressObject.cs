using System.Collections.ObjectModel;
using System.ComponentModel;
using MediaDeck.Core.Models.Maps;

namespace MediaDeck.Core.Models.Repositories.Objects;

/// <summary>
/// 場所（住所）リポジトリツリーの 1 ノードを表します。
/// </summary>
public sealed class AddressObject : IExpandableTreeNode {
	/// <summary>
	/// 住所未取得ノードの固定パス。
	/// </summary>
	public const string UnacquiredNodePath = "$unacquired";

	/// <summary>
	/// 住所取得不可ノードの固定パス。
	/// </summary>
	public const string UnavailableNodePath = "$unavailable";

	private const string NormalIconGlyph = "\uE707";
	private const string UnacquiredIconGlyph = "\uE9CE";
	private const string UnavailableIconGlyph = "\uE7BA";

	private bool _isExpanded;
	private long _fileCount;

	/// <summary>
	/// <see cref="AddressObject"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="parent">親ノード（ルートの場合は <see langword="null"/>）。</param>
	/// <param name="nodePath">展開状態の永続化・差分更新に使用する一意パス。</param>
	/// <param name="address">検索条件に使用する階層付き <see cref="Maps.Address"/>。</param>
	/// <param name="displayName">画面に表示する名称。</param>
	/// <param name="fileCount">配下を含むメディアファイル件数。</param>
	/// <param name="children">子ノード一覧。</param>
	public AddressObject(
		AddressObject? parent,
		string nodePath,
		Address address,
		string displayName,
		long fileCount,
		IEnumerable<AddressObject> children) {
		this.Parent = parent;
		this.NodePath = nodePath;
		this.Address = address;
		this.DisplayName = displayName;
		this._fileCount = fileCount;
		this.ChildAddresses = new ObservableCollection<AddressObject>(children);
		foreach (var child in this.ChildAddresses) {
			child.Parent = this;
		}
	}

	/// <summary>
	/// 親ノードを取得または設定します。
	/// </summary>
	public AddressObject? Parent {
		get;
		set;
	}

	/// <summary>
	/// 展開状態の永続化・差分更新に使用する一意パスを取得します。
	/// </summary>
	public string NodePath {
		get;
	}

	/// <summary>
	/// 検索条件に使用する階層付き <see cref="Maps.Address"/> を取得します。
	/// </summary>
	public Address Address {
		get;
	}

	/// <summary>
	/// 画面に表示する名称を取得します。
	/// </summary>
	public string DisplayName {
		get;
	}

	/// <summary>
	/// ルートから自身までの表示名を結合したツールチップ文字列を取得します。
	/// </summary>
	public string ToolTipText {
		get {
			return this.BuildToolTipText();
		}
	}

	/// <summary>
	/// 住所未取得ノードかどうかを取得します。
	/// </summary>
	public bool IsYet {
		get {
			return this.Address.IsYet;
		}
	}

	/// <summary>
	/// 住所取得不可ノードかどうかを取得します。
	/// </summary>
	public bool IsFailure {
		get {
			return this.Address.IsFailure;
		}
	}

	/// <summary>
	/// 特殊ノード（未取得または取得不可）かどうかを取得します。
	/// </summary>
	public bool IsSpecialNode {
		get {
			return this.IsYet || this.IsFailure;
		}
	}

	/// <summary>
	/// ノードの種類に対応するアイコン（Segoe Fluent Icons のグリフ文字）を取得します。
	/// </summary>
	public string IconGlyph {
		get {
			if (this.IsYet) {
				return UnacquiredIconGlyph;
			}
			if (this.IsFailure) {
				return UnavailableIconGlyph;
			}
			return NormalIconGlyph;
		}
	}

	/// <summary>
	/// 子ノード一覧を取得します。ツリー再読み込み時は <see cref="MergeFrom"/> で差分更新します。
	/// </summary>
	public ObservableCollection<AddressObject> ChildAddresses {
		get;
	}

	/// <summary>
	/// 配下を含むメディアファイル件数を取得または設定します。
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
			return this.NodePath;
		}
	}

	/// <inheritdoc />
	IEnumerable<IExpandableTreeNode> IExpandableTreeNode.ChildNodes {
		get {
			return this.ChildAddresses;
		}
	}

	/// <summary>
	/// 通常住所ノードの衝突しない一意パスを作成します。
	/// </summary>
	/// <param name="parentPath">親ノードのパス（ルート直下の場合は空文字）。</param>
	/// <param name="type">行政区画の種別。</param>
	/// <param name="name">名称。</param>
	/// <returns>エスケープ済みの一意パス。</returns>
	public static string BuildNormalNodePath(string parentPath, string type, string name) {
		var segment = $"{EscapeSegment(type)}:{EscapeSegment(name)}";
		return string.IsNullOrEmpty(parentPath) ? segment : $"{parentPath}/{segment}";
	}

	/// <summary>
	/// 別に構築したツリーの内容を、このノードとその配下へ差分で反映します。
	/// 同じパスのノードは使い続けるため、TreeView の展開状態・選択状態・スクロール位置が保たれます。
	/// </summary>
	/// <param name="source">最新の内容で構築したノード（このノードと同じパス）。</param>
	public void MergeFrom(AddressObject source) {
		this.FileCount = source.FileCount;
		var existing = this.ChildAddresses.ToDictionary(x => x.NodePath, StringComparer.Ordinal);
		for (var i = 0; i < source.ChildAddresses.Count; i++) {
			var sourceChild = source.ChildAddresses[i];
			AddressObject target;
			if (existing.TryGetValue(sourceChild.NodePath, out var current)) {
				current.MergeFrom(sourceChild);
				target = current;
			} else {
				sourceChild.Parent = this;
				target = sourceChild;
			}

			var index = this.ChildAddresses.IndexOf(target);
			if (index == i) {
				continue;
			}
			if (index >= 0) {
				// WinUI 3 の TreeViewNode は NotifyCollectionChangedAction.Move を無視するため、
				// RemoveAt + Insert で並び替えを通知する
				this.ChildAddresses.RemoveAt(index);
				this.ChildAddresses.Insert(i, target);
			} else {
				this.ChildAddresses.Insert(i, target);
			}
		}

		while (this.ChildAddresses.Count > source.ChildAddresses.Count) {
			this.ChildAddresses.RemoveAt(this.ChildAddresses.Count - 1);
		}
	}

	/// <summary>
	/// 区切り文字（<c>\</c>, <c>/</c>, <c>:</c>）をエスケープします。
	/// </summary>
	private static string EscapeSegment(string value) {
		return value
			.Replace("\\", "\\\\", StringComparison.Ordinal)
			.Replace("/", "\\/", StringComparison.Ordinal)
			.Replace(":", "\\:", StringComparison.Ordinal);
	}

	/// <summary>
	/// ルートを除く自身までの表示名を <c>" / "</c> で結合します。
	/// </summary>
	private string BuildToolTipText() {
		if (this.Parent is null) {
			return string.Empty;
		}
		var parts = new List<string>();
		var current = this;
		while (current is not null && current.Parent is not null) {
			if (!string.IsNullOrEmpty(current.DisplayName)) {
				parts.Add(current.DisplayName);
			}
			current = current.Parent;
		}
		parts.Reverse();
		return string.Join(" / ", parts);
	}
}