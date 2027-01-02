using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Core.Tests.Services.AnnotationImport;

/// <summary>
/// ファイルの ID ごとに決めた内容を返すスタブ。
/// </summary>
internal sealed class StubAnnotationReader : IFileAnnotationReader {
	private readonly Dictionary<string, FileAnnotations?> _annotations = [];

	/// <summary>
	/// 読み取るたびに呼び出す処理
	/// </summary>
	public Action? OnRead {
		get;
		set;
	}

	/// <summary>
	/// 読み取った回数
	/// </summary>
	public int ReadCount {
		get;
		private set;
	}

	/// <summary>
	/// ファイルに書かれている内容を決めます。
	/// </summary>
	/// <param name="id">ファイルの ID</param>
	/// <param name="rate">評価</param>
	/// <param name="keywords">キーワード。階層は「親&gt;子」の形で書く</param>
	public void Set(long id, int? rate, params string[] keywords) {
		this._annotations[TestMediaItems.Create(id).FilePath] = new(rate, [.. keywords.Select(x => KeywordPath.Create(x.Split('>'))!)]);
	}

	/// <summary>
	/// 読み取りに失敗するようにします。
	/// </summary>
	/// <param name="id">ファイルの ID</param>
	public void SetFailure(long id) {
		this._annotations[TestMediaItems.Create(id).FilePath] = null;
	}

	/// <inheritdoc />
	public FileAnnotations Read(string filePath, MediaType mediaType) {
		this.ReadCount++;
		this.OnRead?.Invoke();
		return this._annotations.GetValueOrDefault(filePath, FileAnnotations.Empty) ?? throw new IOException();
	}
}