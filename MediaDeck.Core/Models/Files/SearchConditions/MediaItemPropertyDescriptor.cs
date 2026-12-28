using System.Linq.Expressions;

using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// <see cref="MediaItem"/> のプロパティ記述子。プロパティ毎にサポートする比較演算子と、
/// 文字列リテラルから <see cref="Expression{TDelegate}"/> を組み立てる関数を保持する。
/// </summary>
public sealed class MediaItemPropertyDescriptor {
	private readonly Func<SearchTypeComparison, string, Expression<Func<MediaItem, bool>>?> _build;

	/// <summary>
	/// <see cref="MediaItemPropertyDescriptor"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="name">プロパティ名。</param>
	/// <param name="valueType">値の CLR 型。</param>
	/// <param name="supportedOperators">使用可能な比較演算子。</param>
	/// <param name="build">式ツリー生成関数。</param>
	/// <param name="inputKind">入力形式（省略時は <paramref name="valueType"/> から自動判定）。</param>
	public MediaItemPropertyDescriptor(
		string name,
		Type valueType,
		IReadOnlyList<SearchTypeComparison> supportedOperators,
		Func<SearchTypeComparison, string, Expression<Func<MediaItem, bool>>?> build,
		MediaItemPropertyInputKind? inputKind = null) {
		this.Name = name;
		this.ValueType = valueType;
		this.InputKind = inputKind ?? ResolveInputKind(valueType);
		this.SupportedOperators = supportedOperators;
		this._build = build;
	}

	/// <summary>プロパティ名（<see cref="MediaItem"/>のメンバ名と一致）</summary>
	public string Name {
		get;
	}

	/// <summary>値の CLR 型</summary>
	public Type ValueType {
		get;
	}

	/// <summary>
	/// ダイアログ入力・表示整形に使用する入力形式を取得します。
	/// </summary>
	public MediaItemPropertyInputKind InputKind {
		get;
	}

	/// <summary>このプロパティで使用可能な比較演算子</summary>
	public IReadOnlyList<SearchTypeComparison> SupportedOperators {
		get;
	}

	/// <summary>
	/// 比較演算子と文字列リテラルから <c>WherePredicate</c> 用の式ツリーを生成する。
	/// パースに失敗した場合は <c>null</c> を返す。
	/// </summary>
	public Expression<Func<MediaItem, bool>>? Build(SearchTypeComparison op, string rawValue) {
		return this._build(op, rawValue);
	}

	private static MediaItemPropertyInputKind ResolveInputKind(Type valueType) {
		var underlying = Nullable.GetUnderlyingType(valueType) ?? valueType;
		if (underlying.IsEnum) {
			return MediaItemPropertyInputKind.Enum;
		}
		if (underlying == typeof(bool)) {
			return MediaItemPropertyInputKind.Boolean;
		}
		if (underlying == typeof(DateTime)) {
			return MediaItemPropertyInputKind.DateTime;
		}
		if (underlying == typeof(byte) || underlying == typeof(sbyte) ||
			underlying == typeof(short) || underlying == typeof(ushort) ||
			underlying == typeof(int) || underlying == typeof(uint) ||
			underlying == typeof(long) || underlying == typeof(ulong) ||
			underlying == typeof(float) || underlying == typeof(double) ||
			underlying == typeof(decimal)) {
			return MediaItemPropertyInputKind.Number;
		}
		return MediaItemPropertyInputKind.Text;
	}
}