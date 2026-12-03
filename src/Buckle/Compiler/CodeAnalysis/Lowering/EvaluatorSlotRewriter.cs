using System.Collections.Generic;
using System.Collections.Immutable;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.CodeGeneration;
using Buckle.CodeAnalysis.Symbols;
using Buckle.Utilities;
using static Buckle.CodeAnalysis.Binding.BoundFactory;

namespace Buckle.CodeAnalysis.Lowering;

internal sealed class EvaluatorSlotRewriter : BoundTreeRewriterWithStackGuard {
    private readonly Compilation _compilation;
    private readonly ImmutableDictionary<NamedTypeSymbol, EvaluatorSlotManager>.Builder _typeLayouts;
    private readonly BoundProgram _previous;

    private int _lateTempCount;

    internal readonly EvaluatorSlotManager localSlotManager;

    private EvaluatorSlotRewriter(
        Compilation compilation,
        MethodSymbol method,
        ImmutableDictionary<NamedTypeSymbol, EvaluatorSlotManager>.Builder typeLayouts,
        BoundProgram previous) {
        _compilation = compilation;
        _typeLayouts = typeLayouts;
        _previous = previous;
        localSlotManager = new EvaluatorSlotManager(method);
    }

    internal static BoundBlockStatement Rewrite(
        Compilation compilation,
        MethodSymbol method,
        BoundStatement statement,
        ImmutableDictionary<NamedTypeSymbol, EvaluatorSlotManager>.Builder typeLayouts,
        BoundProgram previous,
        out EvaluatorSlotManager slotManager) {
        var rewriter = new EvaluatorSlotRewriter(compilation, method, typeLayouts, previous);
        rewriter.AssignParameterSlots(method);
        var rewrittenBlock = (BoundBlockStatement)rewriter.Visit(statement);

        slotManager = rewriter.localSlotManager;
        slotManager.lateTempCount = rewriter._lateTempCount;
        return rewrittenBlock;
    }

    private void AssignParameterSlots(MethodSymbol method) {
        if (!method.isStatic)
            localSlotManager.AllocateSlot(method.thisParameter.type, LocalSlotConstraints.None);
        else
            // The type here doesn't actually matter beyond the fact that it is something
            localSlotManager.AllocateSlot(method.returnType, LocalSlotConstraints.None);

        if (method.arity > 0) {
            foreach (var templateParameter in method.templateParameters) {
                localSlotManager.DeclareLocal(
                    templateParameter.underlyingType.type,
                    templateParameter,
                    templateParameter.name,
                    SynthesizedLocalKind.UserDefined,
                    LocalSlotConstraints.None,
                    false
                );
            }
        }

        for (var i = 0; i < method.parameterCount; i++) {
            var parameter = method.parameters[i];
            var constraints = (!method.parameterRefKinds.IsDefault && method.parameterRefKinds[i] != RefKind.None)
                ? LocalSlotConstraints.ByRef
                : LocalSlotConstraints.None;

            localSlotManager.DeclareLocal(
                parameter.type,
                parameter,
                parameter.name,
                SynthesizedLocalKind.UserDefined,
                constraints,
                false
            );
        }
    }

    internal override BoundNode VisitLocalDeclarationStatement(BoundLocalDeclarationStatement node) {
        var local = node.declaration.dataContainer;
        var syntax = node.syntax;

        if (!local.isGlobal) {
            localSlotManager.DeclareLocal(
                local.type,
                local,
                local.name,
                local.synthesizedKind,
                local.isRef ? LocalSlotConstraints.ByRef : LocalSlotConstraints.None,
                false
            );
        }

        if (local.isRef && (node.declaration.initializer is null || node.declaration.initializer.IsLiteralNull()))
            _lateTempCount++;

        if (node.declaration.initializer is null)
            return Nop();

        return Visit(new BoundExpressionStatement(syntax,
            Assignment(node.syntax,
                new BoundDataContainerExpression(syntax, local, null, local.type),
                node.declaration.initializer,
                local.isRef,
                local.type
            )
        ));
    }

    internal override BoundNode VisitCatchBlockStatement(BoundCatchBlockStatement node) {
        if (node.exceptionSource is not null) {
            var local = ((BoundDataContainerExpression)node.exceptionSource).dataContainer;

            if (!local.isGlobal) {
                localSlotManager.DeclareLocal(
                    local.type,
                    local,
                    local.name,
                    local.synthesizedKind,
                    local.isRef ? LocalSlotConstraints.ByRef : LocalSlotConstraints.None,
                    false
                );
            }
        }

        var exceptionSource = (BoundExpression)Visit(node.exceptionSource);
        var body = (BoundBlockStatement)Visit(node.body);
        var exceptionType = VisitType(node.exceptionType);
        return node.Update(node.locals, exceptionSource, exceptionType, body);
    }

    internal override BoundNode VisitStackSlotExpression(BoundStackSlotExpression node) {
        // This can happen when creating a layout for a synthesized template
        // If the new template has less template parameters, then the slots will be shifted accordingly
        // If this does happen, the local declarations are lost by now so we need to add to the layout late
        if (node.symbol is DataContainerSymbol) {
            var local = ((BoundDataContainerExpression)node.original).dataContainer;

            if (!localSlotManager.TryGetLocal(local, out _)) {
                localSlotManager.DeclareLocal(
                    local.type,
                    local,
                    local.name,
                    local.synthesizedKind,
                    local.isRef ? LocalSlotConstraints.ByRef : LocalSlotConstraints.None,
                    false
                );
            }
        }

        return Visit(node.original);
    }

    internal override BoundNode VisitFieldSlotExpression(BoundFieldSlotExpression node) {
        return Visit(node.original);
    }

    internal override BoundNode VisitDataContainerExpression(BoundDataContainerExpression node) {
        var local = node.dataContainer;

        if (!local.isGlobal) {
            var slot = localSlotManager.GetLocal(local).slot;
            return new BoundStackSlotExpression(node.syntax, node, local, slot, node.Type());
        }

        return node;
    }

    internal override BoundNode VisitParameterExpression(BoundParameterExpression node) {
        var parameter = node.parameter;
        var slot = localSlotManager.GetLocal(parameter).slot;
        return new BoundStackSlotExpression(node.syntax, node, parameter, slot, node.Type());
    }

    internal override BoundNode VisitFieldAccessExpression(BoundFieldAccessExpression node) {
        var field = node.field;
        var receiver = (BoundExpression)Visit(node.receiver);
        var receiverType = (receiver?.StrippedType() ?? field.containingType).originalDefinition;

        if (!_typeLayouts.TryGetValue((NamedTypeSymbol)receiverType, out var layout)) {
            if (!_previous.TryGetTypeLayoutIncludingParents((NamedTypeSymbol)receiverType, out layout))
                throw ExceptionUtilities.Unreachable();
        }

        var slot = layout.GetLocal(field).slot;
        return new BoundFieldSlotExpression(node.syntax, node, receiver, field, slot, node.Type());
    }

    internal override BoundNode VisitObjectCreationExpression(BoundObjectCreationExpression node) {
        _lateTempCount++;
        return base.VisitObjectCreationExpression(node);
    }

    internal override BoundNode VisitNewT(BoundNewT node) {
        _lateTempCount++;
        return base.VisitNewT(node);
    }

    internal override BoundNode VisitArrayCreationExpression(BoundArrayCreationExpression node) {
        _lateTempCount++;
        return base.VisitArrayCreationExpression(node);
    }

    internal override BoundNode VisitSwitchDispatch(BoundSwitchDispatch node) {
        _lateTempCount++;
        return base.VisitSwitchDispatch(node);
    }

    internal override BoundNode VisitValuePlaceholder(BoundValuePlaceholder node) {
        _lateTempCount++;
        return base.VisitValuePlaceholder(node);
    }

    internal override BoundNode VisitCompileTimeExpression(BoundCompileTimeExpression node) {
        var tempStack = new Stack<TypeSymbol>();

        if (node.Type().IsStructType() || node.Type().IsArray())
            tempStack.Push(node.Type());

        while (tempStack.Count > 0) {
            _lateTempCount++;
            var type = tempStack.Pop();

            foreach (var member in type.GetMembers()) {
                if (member is FieldSymbol f && (f.type.IsStructType() || f.type.IsArray()))
                    tempStack.Push(f.type);
            }
        }

        return base.VisitCompileTimeExpression(node);
    }

    internal override BoundNode VisitCallExpression(BoundCallExpression node) {
        var method = node.method;

        if (!localSlotManager.symbol.declaringCompilation.options.noStdLib) {
            if (method.containingType?.Equals(_compilation.graphicsLibrary.Graphics) == true &&
                _compilation.graphicsLibrary.MethodProducesTemp(method)) {
                _lateTempCount++;
            }
        }

        if (node.receiver is not null && node.receiver.type.isValueType)
            _lateTempCount++;
        else if (node.method.returnType.isValueType)
            _lateTempCount++;

        return base.VisitCallExpression(node);
    }
}
