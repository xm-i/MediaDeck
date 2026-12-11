using System.Collections;
using System.Reflection;
using R3;

namespace MediaDeck.Core.Tests;

/// <summary>
/// 状態モデルの <see cref="ReactiveProperty{T}"/> をリフレクションで列挙・操作するテスト用ヘルパー。
/// 状態プロパティを追加したときに、コピーや同期の処理を一緒に更新し忘れたことをテストで検出するために使用する。
/// </summary>
internal static class ReactiveStateReflection {
	/// <summary>
	/// 指定された型の公開インスタンスプロパティのうち、<see cref="ReactiveProperty{T}"/> 型のものを名前順に取得します。
	/// </summary>
	/// <param name="type">対象の型</param>
	/// <param name="excludedNames">対象外とするプロパティ名</param>
	/// <returns>ReactiveProperty 型のプロパティ一覧</returns>
	public static IReadOnlyList<PropertyInfo> GetReactiveProperties(Type type, params string[] excludedNames) {
		return type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
			.Where(p => GetValueTypeOrNull(p.PropertyType) != null && !excludedNames.Contains(p.Name))
			.OrderBy(p => p.Name, StringComparer.Ordinal)
			.ToList();
	}

	/// <summary>
	/// ReactiveProperty の値を取得します。
	/// </summary>
	/// <param name="owner">プロパティを持つオブジェクト</param>
	/// <param name="property">ReactiveProperty 型のプロパティ</param>
	/// <returns>現在の値</returns>
	public static object? GetValue(object owner, PropertyInfo property) {
		return GetValueProperty(property).GetValue(property.GetValue(owner));
	}

	/// <summary>
	/// ReactiveProperty に値を設定します。
	/// </summary>
	/// <param name="owner">プロパティを持つオブジェクト</param>
	/// <param name="property">ReactiveProperty 型のプロパティ</param>
	/// <param name="value">設定する値</param>
	public static void SetValue(object owner, PropertyInfo property, object? value) {
		GetValueProperty(property).SetValue(property.GetValue(owner), value);
	}

	/// <summary>
	/// 現在の値と異なる値を生成します。
	/// </summary>
	/// <param name="property">ReactiveProperty 型のプロパティ</param>
	/// <param name="current">現在の値</param>
	/// <returns>現在の値と異なる値</returns>
	/// <exception cref="NotSupportedException">値の型に対応していない場合。新しい型の状態を追加したときはここに生成方法を追加すること。</exception>
	public static object CreateDifferentValue(PropertyInfo property, object? current) {
		var valueType = GetValueTypeOrNull(property.PropertyType)!;
		var underlying = Nullable.GetUnderlyingType(valueType) ?? valueType;
		if (underlying == typeof(bool)) {
			return !(current as bool? ?? false);
		}
		if (underlying == typeof(int)) {
			return (current as int? ?? 0) + 17;
		}
		if (underlying == typeof(double)) {
			return (current as double? ?? 0) + 17.5;
		}
		if (underlying == typeof(string)) {
			return (current as string ?? string.Empty) + "_changed";
		}
		if (underlying == typeof(Guid)) {
			return Guid.NewGuid();
		}
		if (underlying == typeof(Guid[])) {
			return new[] { Guid.NewGuid() };
		}
		if (underlying.IsEnum) {
			return Enum.GetValues(underlying).Cast<object>().First(v => !v.Equals(current));
		}
		throw new NotSupportedException($"{property.DeclaringType?.Name}.{property.Name} の型 {valueType} の値の生成に対応していません。テストヘルパーに追加してください。");
	}

	/// <summary>
	/// 2 つの値が等しいかどうかを判定します。配列などのシーケンスは要素ごとに比較します。
	/// </summary>
	/// <param name="left">左辺</param>
	/// <param name="right">右辺</param>
	/// <returns>等しい場合は <c>true</c></returns>
	public static bool ValueEquals(object? left, object? right) {
		if (left is IEnumerable leftItems && right is IEnumerable rightItems && left is not string) {
			return leftItems.Cast<object?>().SequenceEqual(rightItems.Cast<object?>());
		}
		return Equals(left, right);
	}

	private static PropertyInfo GetValueProperty(PropertyInfo property) {
		var valueType = GetValueTypeOrNull(property.PropertyType)!;
		return typeof(ReactiveProperty<>).MakeGenericType(valueType).GetProperty(nameof(ReactiveProperty<int>.Value))!;
	}

	private static Type? GetValueTypeOrNull(Type type) {
		for (var current = type; current != null; current = current.BaseType) {
			if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(ReactiveProperty<>)) {
				return current.GetGenericArguments()[0];
			}
		}
		return null;
	}
}