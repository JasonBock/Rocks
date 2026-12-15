using Microsoft.CodeAnalysis;
using Rocks.Analysis.Diagnostics;
using Rocks.Analysis.Discovery;
using Rocks.Analysis.Extensions;
using System.Collections.Immutable;

namespace Rocks.Analysis.Models;

internal sealed record MockModel
{
	internal static MockModel Create(SyntaxNode node, ITypeSymbol typeToMock, ITypeSymbol? expectationsInformationSource,
		ModelContext modelContext, BuildType buildType, CodeAccessibility codeVisibility, bool shouldResolveShims)
	{
		var compilation = modelContext.SemanticModel.Compilation;

		// Do all the work to see if this is a type to mock.
		var diagnostics = new List<Diagnostic>();

		if (typeToMock.SpecialType == SpecialType.System_Delegate ||
			typeToMock.SpecialType == SpecialType.System_MulticastDelegate ||
			typeToMock.SpecialType == SpecialType.System_Enum ||
			typeToMock.SpecialType == SpecialType.System_ValueType)
		{
			diagnostics.Add(CannotMockSpecialTypesDiagnostic.Create(node, typeToMock));
		}

		if (typeToMock.IsSealed)
		{
			diagnostics.Add(CannotMockSealedTypeDiagnostic.Create(node, typeToMock));
		}

		var namedTypeToMock = typeToMock as INamedTypeSymbol;

		if (namedTypeToMock is not null && namedTypeToMock.IsGenericType && !namedTypeToMock.IsOpenGeneric())
		{
			diagnostics.Add(TypeIsClosedGenericDiagnostic.Create(node, typeToMock));
		}

		var attributes = typeToMock.GetAttributes();

		var obsoleteAttribute = compilation.GetTypeByMetadataName(typeof(ObsoleteAttribute).FullName)!;

		if (attributes.Any(_ => _.AttributeClass!.Equals(obsoleteAttribute, SymbolEqualityComparer.Default) &&
			_.ConstructorArguments.Any(_ => _.Value is bool error && error)))
		{
			diagnostics.Add(CannotMockObsoleteTypeDiagnostic.Create(node, typeToMock));
		}

		var memberIdentifier = 0u;
		var shims = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
		var containingAssembly = compilation.Assembly;
		var hiddenSymbols = MockModel.GetHiddenSymbols(typeToMock);

		var constructors = new MockableConstructorDiscovery(typeToMock, containingAssembly, obsoleteAttribute, compilation).Constructors;
		var methods = new MockableMethodDiscovery(typeToMock, compilation.Assembly, hiddenSymbols, shims, compilation, ref memberIdentifier).Methods;
		var methodMemberCount = methods.Results.Length;

		var properties = new MockablePropertyDiscovery(typeToMock, containingAssembly, hiddenSymbols, shims, ref memberIdentifier, compilation).Properties;
		var propertyMemberCount = (int)memberIdentifier - methodMemberCount;
		var events = new MockableEventDiscovery(typeToMock, containingAssembly, hiddenSymbols, compilation).Events;

		foreach (var constructor in constructors)
		{
			var diagnostic = constructor.GetObsoleteDiagnostic(node, obsoleteAttribute);

			if (diagnostic is not null)
			{
				diagnostics.Add(diagnostic);
			}
		}

		foreach (var method in methods.Results)
		{
			var diagnostic = method.Value.GetObsoleteDiagnostic(node, obsoleteAttribute);

			if (diagnostic is not null)
			{
				diagnostics.Add(diagnostic);
			}
		}

		foreach (var property in properties.Results)
		{
			var diagnostic = property.Value.GetObsoleteDiagnostic(node, obsoleteAttribute);

			if (diagnostic is not null)
			{
				diagnostics.Add(diagnostic);
			}
		}

		foreach (var @event in events.Results)
		{
			var diagnostic = @event.Value.GetObsoleteDiagnostic(node, obsoleteAttribute);

			if (diagnostic is not null)
			{
				diagnostics.Add(diagnostic);
			}
		}

		if (methods.HasInaccessibleAbstractMembers || properties.HasInaccessibleAbstractMembers ||
			events.HasInaccessibleAbstractMembers || typeToMock.HasInaccessibleAstractMembersWithInvalidIdentifiers(containingAssembly, compilation))
		{
			diagnostics.Add(TypeHasInaccessibleAbstractMembersDiagnostic.Create(node, typeToMock));
		}

		if (methods.HasStaticAbstractMembers || properties.HasStaticAbstractMembers)
		{
			diagnostics.Add(InterfaceHasStaticAbstractMembersDiagnostic.Create(node, typeToMock));
		}

		if (buildType == BuildType.Create && methods.Results.Length == 0 && properties.Results.Length == 0)
		{
			diagnostics.Add(TypeHasNoMockableMembersDiagnostic.Create(node, typeToMock));
		}

		if (typeToMock.TypeKind == TypeKind.Class && constructors.Length == 0)
		{
			diagnostics.Add(TypeHasNoAccessibleConstructorsDiagnostic.Create(node, typeToMock));
		}

		if (namedTypeToMock is not null && namedTypeToMock.TypeKind == TypeKind.Interface &&
			namedTypeToMock.TypeParameters.Length > 0)
		{
			var allowsRefStructParameters = namedTypeToMock.TypeParameters.Where(
				parameter =>
				{
					var constraints = parameter.GetConstraints(compilation);
					return constraints?.Values.Any(constraint => constraint.Contains("allows ref struct")) ?? false;
				}).ToArray();

			if (allowsRefStructParameters.Length > 0)
			{
				foreach (var method in methods.Results)
				{
					if ((method.Value.ReturnsByRef || method.Value.ReturnsByRefReadonly) &&
						allowsRefStructParameters.Any(parameter => parameter.Name == method.Value.ReturnType.Name))
					{
						diagnostics.Add(InterfaceAllowsRefStructAsRefOrRefReadonlyReturnDiagnostic.Create(node, typeToMock));
					}
				}

				foreach (var property in properties.Results)
				{
					if (property.Value.GetMethod is not null &&
						(property.Value.GetMethod.ReturnsByRef || property.Value.GetMethod.ReturnsByRefReadonly) &&
						allowsRefStructParameters.Any(parameter => parameter.Name == property.Value.GetMethod.ReturnType.Name))
					{
						diagnostics.Add(InterfaceAllowsRefStructAsRefOrRefReadonlyReturnDiagnostic.Create(node, typeToMock));
					}
				}
			}
		}

		var isMockable = !diagnostics.Any(_ => _.Severity == DiagnosticSeverity.Error);

		return new(
			!isMockable ? null :
				new MockModelInformation(
					new TypeMockModel(node, typeToMock, expectationsInformationSource, modelContext,
						constructors, methods, properties, events,
						shims, new TypeMockModelMemberCount(methodMemberCount, propertyMemberCount), shouldResolveShims, buildType, codeVisibility),
					buildType),
			[.. diagnostics]);
	}

	private static ImmutableList<ISymbol> GetHiddenSymbols(ITypeSymbol typeSymbol)
	{
		var hiddenSymbols = new List<ISymbol>();
		var symbols = new List<ISymbol>();

		foreach (var hierarchyType in typeSymbol.GetInheritanceHierarchy())
		{
			// We eliminate fields and constructors from this search
			foreach (var hierarchySymbol in hierarchyType.GetMembers().Where(
				member => !(member.Kind == SymbolKind.Field || (member is IMethodSymbol method && method.MethodKind == MethodKind.Constructor))))
			{
				var hiddenSymbolsToRemove = symbols.Where(
					symbol => symbol.Name == hierarchySymbol.Name &&
						symbol.Kind != hierarchySymbol.Kind).ToArray();

				hiddenSymbols.AddRange(hiddenSymbolsToRemove);

				foreach (var hiddenSymbol in hiddenSymbolsToRemove)
				{
					symbols.Remove(hiddenSymbol);
				}

				symbols.Add(hierarchySymbol);
			}
		}

		return [.. hiddenSymbols];
	}

	private MockModel(MockModelInformation? information, EquatableArray<Diagnostic> diagnostics) =>
		(this.Information, this.Diagnostics) =
			(information, diagnostics);

	internal MockModelInformation? Information { get; }
	internal EquatableArray<Diagnostic> Diagnostics { get; }
}