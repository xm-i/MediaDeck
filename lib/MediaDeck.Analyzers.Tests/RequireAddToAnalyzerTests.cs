using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Shouldly;

namespace MediaDeck.Analyzers.Tests;

/// <summary>
/// <see cref="RequireAddToAnalyzer"/>（MD0001）の単体テスト。
/// </summary>
public sealed class RequireAddToAnalyzerTests {
	/// <summary>
	/// テスト対象コードが参照する、R3 を模した最小限の型定義。
	/// </summary>
	private const string Prelude = """
		using System;
		using System.Collections.Generic;

		public sealed class CompositeDisposable : IDisposable {
			public void Dispose() { }
		}

		public sealed class SerialDisposable : IDisposable {
			public IDisposable? Disposable { get; set; }
			public void Dispose() { }
		}

		public static class DisposableExtensions {
			public static T AddTo<T>(this T disposable, CompositeDisposable composite) where T : IDisposable {
				return disposable;
			}
		}

		public sealed class Subject : IDisposable {
			public IDisposable Subscribe(Action action) {
				return this;
			}
			public void Dispose() { }
		}

		""";

	[Fact]
	public async Task DiscardedSubscribe_IsReported() {
		var diagnostics = await AnalyzeAsync("""
			class C {
				void M(Subject s) {
					s.Subscribe(() => { });
				}
			}
			""");
		diagnostics.Length.ShouldBe(1);
	}

	[Fact]
	public async Task SubscribeWithAddTo_IsNotReported() {
		var diagnostics = await AnalyzeAsync("""
			class C {
				readonly CompositeDisposable _cd = new();
				void M(Subject s) {
					s.Subscribe(() => { }).AddTo(this._cd);
				}
			}
			""");
		diagnostics.ShouldBeEmpty();
	}

	[Fact]
	public async Task UsingDeclarationAndReturnAndArgument_AreNotReported() {
		var diagnostics = await AnalyzeAsync("""
			class C {
				IDisposable Create(Subject s) {
					return s.Subscribe(() => { });
				}
				void M(Subject s, List<IDisposable> list) {
					using var d = s.Subscribe(() => { });
					list.Add(s.Subscribe(() => { }));
				}
			}
			""");
		diagnostics.ShouldBeEmpty();
	}

	/// <summary>
	/// 引数として渡したラムダ式の中で捨てられる Subscribe を、外側の引数の位置にあるからといって見逃さないことを確認します。
	/// </summary>
	[Fact]
	public async Task SubscribeDiscardedInsideLambdaArgument_IsReported() {
		var diagnostics = await AnalyzeAsync("""
			class C {
				void Run(Action action) { }
				void M(Subject s) {
					this.Run(() => {
						s.Subscribe(() => { });
					});
					this.Run(() => s.Subscribe(() => { }));
				}
			}
			""");
		diagnostics.Length.ShouldBe(2);
	}

	[Fact]
	public async Task SubscribeReturnedFromExpressionLambda_IsNotReported() {
		var diagnostics = await AnalyzeAsync("""
			class C {
				void Run(Func<IDisposable> factory) { }
				void M(Subject s) {
					this.Run(() => s.Subscribe(() => { }));
				}
			}
			""");
		diagnostics.ShouldBeEmpty();
	}

	/// <summary>
	/// using のないローカル変数に受けて一度も使わない場合は報告し、後で AddTo する場合は報告しないことを確認します。
	/// </summary>
	[Fact]
	public async Task LocalVariable_IsReportedOnlyWhenNeverUsed() {
		var diagnostics = await AnalyzeAsync("""
			class C {
				readonly CompositeDisposable _cd = new();
				void Unused(Subject s) {
					var d = s.Subscribe(() => { });
				}
				void Used(Subject s) {
					var d = s.Subscribe(() => { });
					d.AddTo(this._cd);
				}
			}
			""");
		diagnostics.Length.ShouldBe(1);
		diagnostics[0].Location.GetLineSpan().StartLinePosition.Line.ShouldBe(PreludeLineCount + 3);
	}

	[Fact]
	public async Task ExpressionBodiedVoidMethod_IsReported() {
		var diagnostics = await AnalyzeAsync("""
			class C {
				void M(Subject s) => s.Subscribe(() => { });
				IDisposable N(Subject s) => s.Subscribe(() => { });
			}
			""");
		diagnostics.Length.ShouldBe(1);
	}

	[Fact]
	public async Task HandledAssignments_AreNotReported() {
		var diagnostics = await AnalyzeAsync("""
			class C : IDisposable {
				readonly SerialDisposable _serial = new();
				IDisposable? _subscription;
				void M(Subject s) {
					this._serial.Disposable = s.Subscribe(() => { });
					this._subscription = s.Subscribe(() => { });
				}
				public void Dispose() {
					this._subscription?.Dispose();
				}
			}
			""");
		diagnostics.ShouldBeEmpty();
	}

	[Fact]
	public async Task AssignmentToFieldNeverDisposed_IsReported() {
		var diagnostics = await AnalyzeAsync("""
			class C {
				IDisposable? _subscription;
				void M(Subject s) {
					this._subscription = s.Subscribe(() => { });
				}
			}
			""");
		diagnostics.Length.ShouldBe(1);
	}

	[Fact]
	public async Task IgnoredInvocationThroughConditionalAccess_IsNotReported() {
		var diagnostics = await AnalyzeAsync("""
			class Transaction : IDisposable {
				public Transaction GetDbTransaction() => this;
				public void Dispose() { }
			}
			class Command {
				public Transaction? Transaction { get; set; }
			}
			class C {
				void M(Command cmd, Transaction? current) {
					cmd.Transaction = current?.GetDbTransaction();
				}
			}
			""");
		diagnostics.ShouldBeEmpty();
	}

	private static readonly int PreludeLineCount = Prelude.Split('\n').Length - 1;

	/// <summary>
	/// 指定したコードをコンパイルし、MD0001 の診断を取得します。
	/// </summary>
	/// <param name="source">テスト対象のコード</param>
	/// <returns>MD0001 の診断</returns>
	private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source) {
		var syntaxTree = CSharpSyntaxTree.ParseText(Prelude + source, new CSharpParseOptions(LanguageVersion.Preview));
		var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
			.Split(Path.PathSeparator)
			.Select(path => MetadataReference.CreateFromFile(path));
		var compilation = CSharpCompilation.Create(
			"AnalyzerTest",
			[syntaxTree],
			references,
			new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

		var compileErrors = compilation.GetDiagnostics().Where(x => x.Severity == DiagnosticSeverity.Error).ToArray();
		compileErrors.ShouldBeEmpty();

		var diagnostics = await compilation
			.WithAnalyzers([new RequireAddToAnalyzer()])
			.GetAnalyzerDiagnosticsAsync();
		return [.. diagnostics.Where(x => x.Id == RequireAddToAnalyzer.DiagnosticId)];
	}
}