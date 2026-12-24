using System.Linq.Expressions;
using GenJsonConfig.Attributes;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Maps;

namespace MediaDeck.Core.Models.Files.SearchConditions;

[GenerateJsonConfigDto]
[JsonConfigDerivedType("address")]
[Inject(InjectServiceLifetime.Transient)]
public class AddressSearchCondition : IExcludableSearchCondition {
	public AddressSearchCondition() {
	}

	/// <summary>
	/// 一致するものを除外する条件かどうか
	/// </summary>
	public bool IsExcluded {
		get;
		set;
	}

	public Address Address {
		get {
			return field ?? throw new InvalidOperationException($"{nameof(this.Address)} is not initialized.");
		}
		set {
			field = value;
		}
	}

	public bool IncludeSubDirectories {
		get;
		set;
	}

	public string DisplayText {
		get {
			return $"{(this.IsExcluded ? "NOT " : string.Empty)}Address={this.Address.Name}";
		}
	}

	public Expression<Func<MediaItem, bool>>? WherePredicate {
		get {
			Expression<Func<MediaItem, bool>> exp1 = MediaItem => true;
			var exp = exp1.Body;
			var visitor = new ParameterVisitor(exp1.Parameters);

			if (!this.Address.IsFailure && !this.Address.IsYet) {
				var current = this.Address;
				while (current is { } c && c.Type != null) {
					Expression<Func<MediaItem, bool>> exp2 = MediaItem =>
						MediaItem.Position!.Addresses!.Any(a => a.Type == c.Type && a.Name == c.Name);
					exp = Expression.AndAlso(exp, visitor.Visit(exp2.Body));
					current = current.Parent;
				}
			} else {
				Expression<Func<MediaItem, bool>> exp2 = MediaItem =>
					MediaItem.Latitude != null && MediaItem.Position!.IsAcquired != this.Address.IsYet && !MediaItem.Position.Addresses!.Any();
				exp = Expression.AndAlso(exp, visitor.Visit(exp2.Body));
			}
			return Expression.Lambda<Func<MediaItem, bool>>(exp,
				visitor.Parameters);
		}
	}

	public bool IsMatchForSuggest(string searchWord) {
		return SearchTextNormalizer.Contains(this.Address.Name, searchWord);
	}

	/// <inheritdoc />
	public IExcludableSearchCondition WithExcluded(bool isExcluded) {
		return new AddressSearchCondition { Address = this.Address, IncludeSubDirectories = this.IncludeSubDirectories, IsExcluded = isExcluded };
	}
}