using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace MediaDeck.Analyzers {
	[DiagnosticAnalyzer(LanguageNames.CSharp)]
	public class RequireAddToAnalyzer : DiagnosticAnalyzer {
		public const string DiagnosticId = "MD0001";
		private static readonly LocalizableString Title = "IDisposable requires AddTo or Using/Dispose";
		private static readonly LocalizableString MessageFormat = "The returned IDisposable must be disposed or added to CompositeDisposable using AddTo(...)";
		private static readonly LocalizableString Description = "Ensure that objects like ReactiveProperty, ReactiveCommand, ObservableList, and methods like Subscribe/SubscribeAwait are either disposed or added to CompositeDisposable so memory leaks do not occur.";
		private const string Category = "Usage";

		private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
			DiagnosticId,
			Title,
			MessageFormat,
			Category,
			DiagnosticSeverity.Warning,
			isEnabledByDefault: true,
			description: Description);

		public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics {
			get {
				return ImmutableArray.Create(Rule);
			}
		}

		public override void Initialize(AnalysisContext context) {
			context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
			context.EnableConcurrentExecution();

			context.RegisterSyntaxNodeAction(AnalyzeExpression, SyntaxKind.InvocationExpression, SyntaxKind.ObjectCreationExpression);
		}

		private static void AnalyzeExpression(SyntaxNodeAnalysisContext context) {
			var expression = (ExpressionSyntax)context.Node;
			CheckIsDisposedOrAdded(context, expression);
		}


		private static void CheckIsDisposedOrAdded(SyntaxNodeAnalysisContext context, ExpressionSyntax node) {
			if (IsAddToInvocation(node)) {
				return;
			}

			if (IsIgnoredInvocation(node, context.SemanticModel, context.CancellationToken)) {
				return;
			}

			if (HasCompositeDisposableArgument(node, context.SemanticModel, context.CancellationToken)) {
				return;
			}

			// If it's part of a Chained .AddTo(...) call, it's handled.
			if (HasChainedAddTo(node)) {
				return;
			}

			// 戻り値・引数・using・破棄管理された代入など、式の置かれた文脈で破棄が引き継がれているかを確認する
			if (IsHandledByContext(node, context.SemanticModel, context.CancellationToken)) {
				return;
			}

			// A more robust check using semantic model to see if it returns `IDisposable`.
			var typeInfo = context.SemanticModel.GetTypeInfo(node, context.CancellationToken);
			ITypeSymbol? type = typeInfo.Type;

			if (type == null) {
				var symbolInfo = context.SemanticModel.GetSymbolInfo(node, context.CancellationToken);
				if (symbolInfo.Symbol is IMethodSymbol methodSymbol) {
					type = methodSymbol.ReturnType;
				}
			}

			if (type != null && ImplementsIDisposable(type)) {
				// If not handled and missing AddTo, report it.
				var diagnostic = Diagnostic.Create(Rule, node.GetLocation());
				context.ReportDiagnostic(diagnostic);
			}
		}

		/// <summary>
		/// 式の置かれた文脈によって、破棄の責任が引き継がれているかを判定します。
		/// </summary>
		/// <remarks>
		/// 親をたどる範囲は、式を含む文またはラムダ式までに限定する。
		/// 以前は祖先全体を探していたため、引数として渡したラムダ式の中で破棄されずに捨てられる Subscribe なども見逃していた。
		/// </remarks>
		/// <param name="node">判定対象の式</param>
		/// <param name="semanticModel">セマンティックモデル</param>
		/// <param name="cancellationToken">キャンセレーショントークン</param>
		/// <returns>破棄の責任が引き継がれている場合 true</returns>
		private static bool IsHandledByContext(ExpressionSyntax node, SemanticModel semanticModel, CancellationToken cancellationToken) {
			SyntaxNode current = node;
			while (current.Parent is { } parent) {
				switch (parent) {
					case ReturnStatementSyntax:
					case YieldStatementSyntax:
					case ArgumentSyntax:
					case UsingStatementSyntax:
						return true;
					case EqualsValueClauseSyntax equalsValue:
						return IsHandledInitializer(equalsValue, semanticModel, cancellationToken);
					case ArrowExpressionClauseSyntax arrow:
						// 式形式のメンバーは戻り値として返す場合のみ。void のメソッドでは結果が捨てられる
						return !ReturnsVoid(semanticModel.GetDeclaredSymbol(arrow.Parent!, cancellationToken));
					case AnonymousFunctionExpressionSyntax lambda:
						// 式形式のラムダ式の戻り値として返す場合のみ。Action などの void のラムダ式では結果が捨てられる
						return lambda.ExpressionBody == current &&
							!ReturnsVoid(semanticModel.GetSymbolInfo(lambda, cancellationToken).Symbol);
					case AssignmentExpressionSyntax when IsHandledAssignment(parent, semanticModel, cancellationToken):
						return true;
					case StatementSyntax:
					case MemberDeclarationSyntax:
						return false;
				}
				current = parent;
			}
			return false;
		}

		/// <summary>
		/// 初期化子による初期化が破棄管理されているかを判定します。
		/// </summary>
		/// <remarks>
		/// フィールド・プロパティの初期化子は、コンストラクターなどで AddTo する書き方が一般的なため許可する。
		/// using 宣言のローカル変数は許可し、using のないローカル変数は、その後どこかで参照されている場合のみ許可する
		/// （一度も参照されないローカル変数に受けた IDisposable は、確実に破棄されないため）。
		/// </remarks>
		/// <param name="equalsValue">初期化子</param>
		/// <param name="semanticModel">セマンティックモデル</param>
		/// <param name="cancellationToken">キャンセレーショントークン</param>
		/// <returns>破棄管理されている場合 true</returns>
		private static bool IsHandledInitializer(EqualsValueClauseSyntax equalsValue, SemanticModel semanticModel, CancellationToken cancellationToken) {
			if (equalsValue.Parent is not VariableDeclaratorSyntax declarator ||
				declarator.Parent?.Parent is not LocalDeclarationStatementSyntax localDeclaration) {
				return true;
			}

			if (localDeclaration.UsingKeyword.IsKind(SyntaxKind.UsingKeyword)) {
				return true;
			}

			var localSymbol = semanticModel.GetDeclaredSymbol(declarator, cancellationToken);
			var scope = localDeclaration.Parent;
			if (localSymbol == null || scope == null) {
				return true;
			}

			var name = declarator.Identifier.Text;
			return scope.DescendantNodes()
				.OfType<IdentifierNameSyntax>()
				.Where(x => x.Identifier.Text == name)
				.Any(x => SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(x, cancellationToken).Symbol, localSymbol));
		}

		/// <summary>
		/// シンボルが戻り値のないメソッド（またはラムダ式）かどうかを判定します。
		/// </summary>
		/// <param name="symbol">判定対象のシンボル</param>
		/// <returns>void を返すメソッドの場合 true</returns>
		private static bool ReturnsVoid(ISymbol? symbol) {
			return symbol is IMethodSymbol { ReturnsVoid: true };
		}

		private static bool HasChainedAddTo(SyntaxNode node) {
			var current = node;
			while (current?.Parent is MemberAccessExpressionSyntax ma) {
				if (ma.Name.Identifier.Text == "AddTo") {
					return true;
				}

				current = ma.Parent; // ma.Parent is InvocationExpression (e.g. `.Subscribe(...)`), which becomes the new `current` to check its parent in the next iteration.
			}
			return false;
		}

		private static bool IsAddToInvocation(SyntaxNode node) {
			if (node is InvocationExpressionSyntax inv && inv.Expression is MemberAccessExpressionSyntax ma) {
				return ma.Name.Identifier.Text == "AddTo";
			}
			return false;
		}

		/// <summary>
		/// 代入式が破棄管理されている（SerialDisposable.Disposable や ProtectedCursor への代入、静的メンバへの代入、Dispose メソッド内で破棄されるメンバへの代入など）かどうかを判定します。
		/// </summary>
		/// <param name="n">判定対象の構文ノード</param>
		/// <param name="semanticModel">セマンティックモデル</param>
		/// <param name="cancellationToken">キャンセレーショントークン</param>
		/// <returns>破棄管理された代入式の場合 true</returns>
		private static bool IsHandledAssignment(SyntaxNode n, SemanticModel semanticModel, CancellationToken cancellationToken) {
			if (n is AssignmentExpressionSyntax assignment) {
				// SerialDisposable.Disposable = ... のような Disposable プロパティへの代入は破棄管理されているため許可する
				if (assignment.Left is MemberAccessExpressionSyntax ma && ma.Name.Identifier.Text == "Disposable") {
					return true;
				}

				var leftSymbol = semanticModel.GetSymbolInfo(assignment.Left, cancellationToken).Symbol;

				// WinUI の UIElement.ProtectedCursor 等はフレームワーク側でライフサイクル管理されるため許可する
				if (leftSymbol is IPropertySymbol { Name: "ProtectedCursor" } prop &&
					prop.ContainingType?.ToDisplayString() == "Microsoft.UI.Xaml.UIElement") {
					return true;
				}

				// 静的メンバ（例: Log.Logger）への代入は CompositeDisposable に追加できないため許可する
				if (leftSymbol?.IsStatic == true) {
					return true;
				}

				// 同じ型内の Dispose メソッドで明示的に破棄されるフィールドまたはプロパティへの代入は許可する
				if (leftSymbol is IFieldSymbol or IPropertySymbol &&
					IsDisposedInTypeDispose(leftSymbol, assignment, semanticModel, cancellationToken)) {
					return true;
				}

				return false;
			}
			return false;
		}

		/// <summary>
		/// 指定されたメンバーシンボルが、同じ型宣言内の Dispose メソッドで .Dispose() 呼び出しにより破棄されているかを判定します。
		/// </summary>
		/// <param name="memberSymbol">判定対象のメンバーシンボル</param>
		/// <param name="node">代入式ノード</param>
		/// <param name="semanticModel">セマンティックモデル</param>
		/// <param name="cancellationToken">キャンセレーショントークン</param>
		/// <returns>Dispose メソッド内で破棄されている場合 true</returns>
		private static bool IsDisposedInTypeDispose(ISymbol memberSymbol, SyntaxNode node, SemanticModel semanticModel, CancellationToken cancellationToken) {
			var typeDecl = node.FirstAncestorOrSelf<TypeDeclarationSyntax>();
			if (typeDecl == null) {
				return false;
			}

			foreach (var method in typeDecl.DescendantNodes().OfType<MethodDeclarationSyntax>()) {
				if (method.Identifier.Text != "Dispose") {
					continue;
				}

				foreach (var invocation in method.DescendantNodes().OfType<InvocationExpressionSyntax>()) {
					ExpressionSyntax? targetExpr = null;
					string? invokedName = null;

					if (invocation.Expression is MemberAccessExpressionSyntax memberAccess) {
						invokedName = memberAccess.Name.Identifier.Text;
						targetExpr = memberAccess.Expression;
					} else if (invocation.Expression is MemberBindingExpressionSyntax memberBinding &&
						invocation.Parent is ConditionalAccessExpressionSyntax conditionalAccess) {
						invokedName = memberBinding.Name.Identifier.Text;
						targetExpr = conditionalAccess.Expression;
					}

					if (invokedName != "Dispose" || targetExpr == null) {
						continue;
					}

					var targetSymbol = semanticModel.GetSymbolInfo(targetExpr, cancellationToken).Symbol;
					if (SymbolEqualityComparer.Default.Equals(targetSymbol, memberSymbol)) {
						return true;
					}
				}
			}

			return false;
		}

		/// <summary>
		/// メソッド呼び出しの引数に null 以外の CompositeDisposable が渡されているかを判定します。
		/// </summary>
		/// <param name="node">判定対象の式</param>
		/// <param name="semanticModel">セマンティックモデル</param>
		/// <param name="cancellationToken">キャンセレーショントークン</param>
		/// <returns>CompositeDisposable を引数として渡している場合 true</returns>
		private static bool HasCompositeDisposableArgument(ExpressionSyntax node, SemanticModel semanticModel, CancellationToken cancellationToken) {
			if (node is not InvocationExpressionSyntax inv) {
				return false;
			}

			foreach (var arg in inv.ArgumentList.Arguments) {
				if (arg.Expression.IsKind(SyntaxKind.NullLiteralExpression) ||
					arg.Expression.IsKind(SyntaxKind.DefaultLiteralExpression)) {
					continue;
				}

				var argType = semanticModel.GetTypeInfo(arg.Expression, cancellationToken).Type;
				if (argType?.Name == "CompositeDisposable") {
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// メソッド呼び出しが解析対象から除外すべき呼び出し（DI コンテナからのサービス取得や既存要素取得の LINQ など）かどうかを判定します。
		/// </summary>
		/// <param name="node">判定対象の式</param>
		/// <param name="semanticModel">セマンティックモデル</param>
		/// <param name="cancellationToken">キャンセレーショントークン</param>
		/// <returns>除外すべき呼び出しの場合 true</returns>
		private static bool IsIgnoredInvocation(ExpressionSyntax node, SemanticModel semanticModel, CancellationToken cancellationToken) {
			// a.M() だけでなく a?.M() （MemberBinding）の呼び出しも同じ規則で判定する
			var memberName = node is InvocationExpressionSyntax invocation
				? invocation.Expression switch {
					MemberAccessExpressionSyntax access => access.Name,
					MemberBindingExpressionSyntax binding => binding.Name,
					_ => null
				}
				: null;
			if (node is InvocationExpressionSyntax inv && memberName != null) {
				var name = memberName.Identifier.Text;
				// DI コンテナからのサービス取得はコンテナがライフサイクルを管理するため除外する
				if (name is "GetRequiredService" or "GetService" or "CreateScope") {
					return true;
				}

				// EF Core の実行中トランザクションの取得は既存のオブジェクトを参照するだけで、破棄の責任は DbContext 側にあるため除外する
				if (name is "GetDbTransaction") {
					return true;
				}

				// 既存コレクションから要素参照を取得する LINQ メソッドは新規生成ではないため除外する
				if (name is "First" or "FirstOrDefault" or "Last" or "LastOrDefault" or "Single" or "SingleOrDefault" or "ElementAt" or "ElementAtOrDefault") {
					var symbol = semanticModel.GetSymbolInfo(inv, cancellationToken).Symbol as IMethodSymbol;
					var containingType = symbol?.ContainingType?.ToDisplayString();
					if (containingType is "System.Linq.Enumerable" or "System.Linq.Queryable") {
						return true;
					}
				}
			}
			return false;
		}

		private static bool ImplementsIDisposable(ITypeSymbol type) {
			if (type == null)
				return false;

			// Exclude Task and ValueTask from being flagged, as they are rarely disposed manually.
			if (type.Name.Contains("Task")) {
				return false;
			}

			if (type.Name == "IDisposable" && type.ContainingNamespace.Name == "System")
				return true;

			foreach (var iface in type.AllInterfaces) {
				if (iface.Name == "IDisposable" && iface.ContainingNamespace.Name == "System") {
					return true;
				}
			}
			return false;
		}
	}
}