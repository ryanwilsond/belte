using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.CodeGeneration;
using Buckle.CodeAnalysis.Symbols;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Diagnostics;
using Buckle.Libraries;
using Buckle.Utilities;
using Microsoft.CodeAnalysis.PooledObjects;
using static Buckle.CodeAnalysis.Binding.BoundFactory;

namespace Buckle.CodeAnalysis.Lowering;

/// <summary>
/// Lowers statements to be simpler and use less language features.
/// This lowerer directly can only lower simple expressions that do not reference a child more than one.
/// In a case where a child must be used more than once, the Expander should handle that node instead to create a temp.
/// Nodes may be visited multiple times.
/// </summary>
internal sealed class Lowerer : BoundTreeRewriterWithStackGuard {
    private readonly BelteDiagnosticQueue _diagnostics;
    private readonly SharedExpander _expander;
    private readonly bool _transpiling;
    private readonly MethodCompiler _methodCompiler;
    private readonly MethodSymbol _method;
    private readonly Compilation _compilation;

    private bool _sawCompileTimeExpression;
    private bool _sawNonTypeTemplate;
    private bool _sawLambda;
    private bool _sawLocalFunction;

    private Lowerer(
        Compilation compilation,
        BelteDiagnosticQueue diagnostics,
        MethodCompiler methodCompiler,
        MethodSymbol container) {
        _compilation = compilation;
        _diagnostics = diagnostics;
        _methodCompiler = methodCompiler;
        _expander = methodCompiler.transpiling
            ? new SharedExpander(_compilation, container)
            : new Expander(_compilation, container);
        _method = container;
        _transpiling = methodCompiler.transpiling;
    }

    internal static BoundBlockStatement Lower(
        Compilation compilation,
        BelteDiagnosticQueue diagnostics,
        MethodCompiler methodCompiler,
        OptimizationLevel optimizationLevel,
        MethodSymbol method,
        BoundBlockStatement statement,
        out bool sawCompileTimeExpression,
        out bool sawNonTypeTemplate,
        out bool sawLambda,
        out bool sawLocalFunction) {
        var lowerer = new Lowerer(compilation, diagnostics, methodCompiler, method);
        var optimize = optimizationLevel == OptimizationLevel.Release && !methodCompiler.transpiling;

        var rewrittenStatement = statement;

        sawCompileTimeExpression = false;

        if (optimize) {
            rewrittenStatement = (BoundBlockStatement)Optimizer.Optimize(
                compilation,
                rewrittenStatement,
                out var createdCompileTimeExpression,
                performPureMethodInlining: true
            );

            sawCompileTimeExpression |= createdCompileTimeExpression;
        }

        if (methodCompiler.transpiling) {
            rewrittenStatement = SharedFlowLowerer.Lower(compilation, method, rewrittenStatement);
            rewrittenStatement = lowerer._expander.Expand(rewrittenStatement);
            rewrittenStatement = (BoundBlockStatement)lowerer.Visit(rewrittenStatement);
        } else {
            rewrittenStatement = FlowLowerer.Lower(compilation, method, rewrittenStatement);
            rewrittenStatement = lowerer._expander.Expand(rewrittenStatement);
            rewrittenStatement = (BoundBlockStatement)lowerer.Visit(rewrittenStatement);
            rewrittenStatement = Flatten(method, rewrittenStatement);
        }

        if (optimize) {
            rewrittenStatement = (BoundBlockStatement)Optimizer.Optimize(
                compilation,
                rewrittenStatement,
                out var createdCompileTimeExpression,
                performPureMethodInlining: false
            );

            sawCompileTimeExpression |= createdCompileTimeExpression;
        }

#if DEBUG
        DebugBoundTreeVisitor.EnsureNoReusedLocals(rewrittenStatement);
#endif

        sawCompileTimeExpression |= lowerer._sawCompileTimeExpression;
        sawNonTypeTemplate = lowerer._sawNonTypeTemplate || TemplateExpander.IsNonTypeTemplateMethod(method);
        sawLambda = lowerer._sawLambda;
        sawLocalFunction = lowerer._sawLocalFunction;

        return rewrittenStatement;
    }

    internal override BoundNode Visit(BoundNode node) {
        if (node is null)
            return null;

        if (node is BoundExpression e && e.constantValue is not null) {
            // TODO Need to report Code type?
            _ = VisitType(e.type, null);
            return VisitConstant(_compilation, e);
        }

        return base.Visit(node);
    }

    internal override BoundNode VisitErrorExpression(BoundErrorExpression node) {
        // There shouldn't be a case where we need to lower an error expression
        // Either a diagnostic should have been reported, or in rarer cases declaration errors cover why the error node
        // was created
        Debug.Assert(false);
        return base.VisitErrorExpression(node);
    }

    internal override BoundNode VisitErrorStatement(BoundErrorStatement node) {
        Debug.Assert(false);
        return base.VisitErrorStatement(node);
    }

    internal override TypeSymbol VisitType(TypeSymbol type, TextLocation location) {
        if (type is not null) {
            if (TemplateExpander.ContainsTemplateTypeNeedingExpansion(type))
                _sawNonTypeTemplate = true;

            type.VisitType(
                // TODO VisitTypeNoteUsedAssemblies: I don't like this being here
                Compilation.VisitTypeNoteUsedAssembliesAndReportCode,
                (_compilation, location, _diagnostics),
                canDigThroughNullable: true
            );
        }

        return base.VisitType(type);
    }

    internal override BoundNode VisitCompileTimeExpression(BoundCompileTimeExpression node) {
        _sawCompileTimeExpression = true;
        return base.VisitCompileTimeExpression(node);
    }

    internal override BoundNode VisitLambda(BoundLambda node) {
        _sawLambda = true;
        return base.VisitLambda(node);
    }

    internal override BoundNode VisitLocalFunctionStatement(BoundLocalFunctionStatement node) {
        _sawLocalFunction = true;
        _ = VisitType(node.symbol.returnType, node.symbol.ExtractReturnTypeSyntax().location);
        return base.VisitLocalFunctionStatement(node);
    }

    internal override BoundNode VisitBindsExpression(BoundBindsExpression node) {
        return new BoundLiteralExpression(
            node.syntax,
            new ConstantValue(node.tentativeResult, node.type.specialType),
            node.type
        );
    }

    internal override BoundNode VisitGotoStatement(BoundGotoStatement node) {
        return node.Update(node.label, null);
    }

    internal override BoundNode VisitBlockStatement(BoundBlockStatement node) {
        var block = (BoundBlockStatement)base.VisitBlockStatement(node);

        var builder = ArrayBuilder<BoundStatement>.GetInstance();

        for (var i = block.statements.Length - 1; i >= 0; i--) {
            var statement = block.statements[i];

            if (statement is BoundLocalDeclarationStatement ld && ld.isScoped) {
                var syntax = ld.syntax;
                var declaration = ld.declaration;
                var tryBody = builder.Reverse().ToImmutableArray();
                builder = ArrayBuilder<BoundStatement>.GetInstance();

                builder.Add(_expander.CreateScopedTry(ld.syntax, tryBody, declaration.dataContainer, ld.disposeMethod));
                builder.Add(new BoundLocalDeclarationStatement(syntax, declaration));
            } else if (statement is BoundDeferStatement firstDefer) {
                var defers = ArrayBuilder<BoundStatement>.GetInstance();

                for (var j = i; j >= 0; j--, i--) {
                    var possibleDefer = block.statements[j];

                    if (possibleDefer.kind == BoundKind.DeferStatement) {
                        defers.Add(possibleDefer);
                    } else {
                        i++;
                        break;
                    }
                }

                var syntax = firstDefer.syntax;
                var tryBody = builder.Reverse().ToImmutableArray();
                builder = ArrayBuilder<BoundStatement>.GetInstance();

                for (var j = 0; j < defers.Count; j++)
                    defers[j] = (defers[j] as BoundDeferStatement).statement;

                builder.Add(new BoundTryStatement(
                    syntax,
                    new BoundBlockStatement(syntax, tryBody, [], []),
                    null,
                    new BoundBlockStatement(syntax, defers.ToImmutableAndFree(), [], [])
                ));
            } else {
                builder.Add(statement);
            }
        }

        return block.Update(builder.Reverse().ToImmutableArray(), block.locals, block.localFunctions);
    }

    internal override BoundNode VisitBinaryOperator(BoundBinaryOperator node) {
        /*

        TODO Is there any case where these cases aren't caught by constant folding?

        <left> <op> <right>

        ----> (float64)0.0 / (float64)0.0

        Float64.NaN

        ----> (float64)>0 / (float64)0.0

        Float64.PositiveInfinity

        ----> (float64)<0 / (float64)0.0

        Float64.NegativeInfinity

        ----> (float32)0.0 / (float32)0.0

        Float32.NaN

        ----> (float32)>0 / (float32)0.0

        Float32.PositiveInfinity

        ----> (float32)<0 / (float32)0.0

        Float32.NegativeInfinity

        */
        var syntax = node.syntax;
        var left = node.left.constantValue;
        var right = node.right.constantValue;

        if (left?.value is null || right?.value is null)
            return base.VisitBinaryOperator(node);
        if (node.operatorKind == BinaryOperatorKind.Float64Division) {
            if ((double)right.value == 0) {
                if ((double)left.value == 0) {
                    Debug.Assert(false);
                    var constant = ((FieldSymbol)_compilation.standardLibrary.Float64.GetMembers("NaN")[0]).constantValue;
                    return Literal(_compilation, syntax, constant, node.type);
                } else if ((double)left.value > 0) {
                    Debug.Assert(false);
                    var constant = ((FieldSymbol)_compilation.standardLibrary.Float64.GetMembers("PositiveInfinity")[0]).constantValue;
                    return Literal(_compilation, syntax, constant, node.type);
                } else if ((double)left.value < 0) {
                    Debug.Assert(false);
                    var constant = ((FieldSymbol)_compilation.standardLibrary.Float64.GetMembers("NegativeInfinity")[0]).constantValue;
                    return Literal(_compilation, syntax, constant, node.type);
                }
            }
        } else if (node.operatorKind == BinaryOperatorKind.Float32Division) {
            if ((float)right.value == 0) {
                if ((float)left.value == 0) {
                    Debug.Assert(false);
                    var constant = ((FieldSymbol)_compilation.standardLibrary.Float32.GetMembers("NaN")[0]).constantValue;
                    return Literal(_compilation, syntax, constant, node.type);
                } else if ((float)left.value > 0) {
                    Debug.Assert(false);
                    var constant = ((FieldSymbol)_compilation.standardLibrary.Float32.GetMembers("PositiveInfinity")[0]).constantValue;
                    return Literal(_compilation, syntax, constant, node.type);
                } else if ((float)left.value < 0) {
                    Debug.Assert(false);
                    var constant = ((FieldSymbol)_compilation.standardLibrary.Float32.GetMembers("NegativeInfinity")[0]).constantValue;
                    return Literal(_compilation, syntax, constant, node.type);
                }
            }
        }

        return base.VisitBinaryOperator(node);
    }

    internal override BoundNode VisitClampOperator(BoundClampOperator node) {
        /*

        <left> >< [<lower>, <upper>]

        ---->

        Math.Clamp(<left>, <lower>, <upper>)

        */
        var specialType = CodeGenerator.NormalizeNumericType(node.type.StrippedType().specialType);

        return Visit(Call(node.syntax,
            _compilation.standardLibrary.GetClampMethod(node.type.IsNullableType(), specialType),
            [node.left, node.lower, node.upper]
        ));
    }

    internal override BoundNode VisitLocalDeclarationStatement(BoundLocalDeclarationStatement statement) {
        /*

        <type> <localSymbol> = <initializer>

        ----> <localSymbol> is nullable and <initializer> is not nullable

        <type> <localSymbol> = new Nullable(<initializer>);

        */
        var declaration = statement.declaration;
        var initializer = declaration.initializer;

        var isConstExpr = declaration.dataContainer.isConstExpr;
        var typeErrorLocation = isConstExpr
            ? null
            : (declaration.dataContainer as SourceDataContainerSymbol)?.typeLocation;

        // To find templates, note used assemblies, and report on Code type
        VisitType(declaration.dataContainer.type, typeErrorLocation);

        // We also rewrite on the case of constant values because them being in constructor form is beneficial for code gen
        // because it can see the constructor and try and do it in place

        if (declaration.dataContainer.type.IsNullableType() &&
            initializer is not null &&
            (!initializer.Type().IsNullableType() || initializer.constantValue?.value is not null) &&
            initializer.Type().isValueType) {
            var syntax = statement.syntax;

            return VisitLocalDeclarationStatement(new BoundLocalDeclarationStatement(syntax,
                new BoundDataContainerDeclaration(syntax,
                    declaration.dataContainer,
                    CreateNullable(
                        _compilation,
                        syntax,
                        initializer,
                        _compilation.corLibrary.GetOrCreateNullableType(initializer.Type())
                    )
                ),
                statement.isScoped,
                statement.disposeMethod
            ));
        }

        return base.VisitLocalDeclarationStatement(statement);
    }

    internal override BoundNode VisitPropertyAccessExpression(BoundPropertyAccessExpression node) {
        return VisitPropertyAccessCore(node, isLeftOfAssignment: false);
    }

    private BoundNode VisitPropertyAccessCore(BoundPropertyAccessExpression node, bool isLeftOfAssignment) {
        /*

        <receiver>.<property>

        ----> isLeftOfAssignment

        <receiver>.set_Property(value)

        ---->

        <receiver>.get_Property()

        */
        var syntax = node.syntax;

        if (isLeftOfAssignment && node.property.refKind == RefKind.None) {
            // AssignmentOperator will rewrite
            return node;
        } else {
            var getMethod = node.property.GetOwnOrInheritedGetMethod();
            Debug.Assert(getMethod.parameterCount == 0);
            return Visit(InstanceCall(syntax, node.receiver, getMethod, []));
        }
    }

    internal override BoundNode VisitAssignmentOperator(BoundAssignmentOperator expression) {
        /*

        <left> = <right>

        ----> <left> is nullable and <right> is not nullable

        <left> = new Nullable(<right>)

        ----> <left> is discard

        <right>

        ----> <left> is Array

        <left>.Set(<index>, <right>)

        ----> <left> is property

        <left>.set_(<right>)

        ----> <left> is ref property

        <left>.get_Property() = <right>

        */
        if (expression.left.Type().IsNullableType() &&
            (!expression.right.Type().IsNullableType() || expression.right.constantValue?.value is not null) &&
            expression.right.Type().isValueType) {
            Debug.Assert(expression.left.kind != BoundKind.PropertyAccessExpression);

            var syntax = expression.syntax;

            return VisitAssignmentOperator(
                Assignment(
                    syntax,
                    expression.left,
                    CreateNullable(_compilation, syntax, expression.right, expression.left.Type()),
                    expression.isRef,
                    expression.Type()
                )
            );
        }

        if (expression.left.kind == BoundKind.DiscardExpression && !_transpiling)
            return Visit(expression.right);

        if (expression.left.kind == BoundKind.IndexerAccessExpression) {
            var indexer = (BoundIndexerAccessExpression)expression.left;
            var namedType = (NamedTypeSymbol)indexer.receiver.StrippedType();

            if (namedType.originalDefinition.specialType == SpecialType.ArrayT) {
                var method = _compilation.GetWellKnownMethod(WellKnownMember.Array_Set).AsMember(namedType);

                return Visit(InstanceCall(expression.syntax,
                    indexer.receiver,
                    method,
                    [indexer.index, expression.right]
                ));
            }
        }

        if (expression.left.kind == BoundKind.PropertyAccessExpression) {
            var syntax = expression.syntax;
            var access = (BoundPropertyAccessExpression)expression.left;

            var rewritten = (BoundExpression)VisitPropertyAccessCore(access, isLeftOfAssignment: true);

            if (access.property.refKind == RefKind.None) {
                var rewrittenAccess = rewritten as BoundPropertyAccessExpression;
                Debug.Assert(rewrittenAccess is not null);
                var property = rewrittenAccess.property;
                var setMethod = property.GetOwnOrInheritedSetMethod();

                if (setMethod is null) {
                    var autoProperty = (SourcePropertySymbolBase)property.originalDefinition;
                    Debug.Assert(autoProperty.isAutoPropertyOrUsesFieldKeyword);
                    Debug.Assert(_method.IsConstructor());
                    Debug.Assert(autoProperty.Equals(property));
                    Debug.Assert(property.refKind == RefKind.None);

                    var backingField = autoProperty.backingField;
                    Debug.Assert(backingField.type.Equals(expression.right.type));

                    return Visit(Assignment(syntax,
                        new BoundFieldAccessExpression(syntax, rewrittenAccess.receiver, backingField, null, backingField.type),
                        expression.right,
                        isRef: false,
                        backingField.type
                    ));
                }

                Debug.Assert(setMethod.parameterCount == 1);
                return Visit(InstanceCall(syntax, rewrittenAccess.receiver, setMethod, [expression.right]));
            } else {
#if DEBUG
                var setMethod = access.property.GetOwnOrInheritedSetMethod();
                Debug.Assert(setMethod is null);
#endif

                return Assignment(syntax,
                    rewritten,
                    (BoundExpression)Visit(expression.right),
                    isRef: false,
                    rewritten.type
                );
            }
        }

        return base.VisitAssignmentOperator(expression);
    }

    internal override BoundNode VisitFieldAccessExpression(BoundFieldAccessExpression node) {
        /*

        <receiver>.<field>

        ----> <field> is fixed

        &(<receiver>.<field>)

        ----> <field> is of anonymous union

        <receiver>.<Union>.<field>

        ----> <receiver> is of enum

        (<receiver> & <field>) != 0

        ----> <field> is virtual tuple field

        <receiver>.<field.underlying>

        */
        var syntax = node.syntax;
        var field = node.field;

        if (field.isAnonymousUnionMember) {
            var containingType = (SourceNamedTypeSymbol)field.containingType;
            var union = containingType.anonymousUnionTypes[field];
            var unionField = containingType.anonymousUnionFields[union];
            var receiver = (BoundExpression)Visit(node.receiver);

            return new BoundFieldAccessExpression(syntax,
                new BoundFieldAccessExpression(syntax,
                    receiver,
                    unionField,
                    null,
                    union
                ),
                field,
                null,
                node.type
            );
        }

        if (field.isVirtualTupleField)
            return Visit(node.Update(node.receiver, field.tupleUnderlyingField, node.constantValue, node.type));

        var result = (BoundFieldAccessExpression)base.VisitFieldAccessExpression(node);

        if (field.isFixedSizeBuffer)
            return Visit(new BoundAddressOfOperator(syntax, result, true, node.type));

        if (field.isStatic && field.containingType.IsEnumType()) {
            var enumUnderlyingType = field.containingType.enumUnderlyingType;

            return Visit(Binary(syntax,
                Binary(syntax,
                    result.receiver,
                    BinaryOperatorKind.And | Binder.RelationalOperatorType(enumUnderlyingType),
                    Literal(_compilation, syntax, result.field.constantValue, enumUnderlyingType),
                    enumUnderlyingType
                ),
                BinaryOperatorKind.Equal | Binder.RelationalOperatorType(enumUnderlyingType),
                Literal(
                    _compilation,
                    syntax,
                    result.field.constantValue,
                    enumUnderlyingType
                ),
                _compilation.GetSpecialType(SpecialType.Bool)
            ));
        }

        return result;
    }

    internal override BoundNode VisitAddressOfOperator(BoundAddressOfOperator node) {
        if (node.isLoweredFixedField)
            return node;

        return base.VisitAddressOfOperator(node);
    }

    internal override BoundNode VisitStackAllocExpression(BoundStackAllocExpression node) {
        /*

        stackalloc <type>[<count>]

        ----> <count> is 0

        nullptr

        */
        var syntax = node.syntax;
        var type = node.type;

        if (node.count.constantValue is not null && (int)node.count.constantValue.value == 0)
            return new BoundLiteralExpression(node.syntax, new ConstantValue(null, SpecialType.None), type);

        var elementType = node.elementType;
        var rewrittenCount = (BoundExpression)Visit(node.count);

        if (type.typeKind == TypeKind.Pointer) {
            var stackSize = RewriteStackAllocCountToSize(syntax, rewrittenCount, elementType);
            return new BoundConvertedStackAllocExpression(syntax, elementType, stackSize, type);
        } else {
            throw ExceptionUtilities.UnexpectedValue(type);
        }
    }

    private BoundExpression RewriteStackAllocCountToSize(
        SyntaxNode syntax,
        BoundExpression countExpression,
        TypeSymbol elementType) {
        var uint32 = _compilation.GetSpecialType(SpecialType.UInt32);
        var int32 = _compilation.GetSpecialType(SpecialType.Int32);
        var uintptr = _compilation.GetSpecialType(SpecialType.UIntPtr);

        var sizeInBytes = elementType.specialType.SizeInBytes();
        var sizeOfConstant = sizeInBytes > 0 ? new ConstantValue(sizeInBytes, SpecialType.Int32) : null;

        var sizeOf = new BoundSizeOfOperator(syntax,
            new BoundTypeExpression(syntax, new TypeWithAnnotations(elementType), null, elementType),
            sizeOfConstant,
            int32
        );

        var sizeConst = sizeOf.constantValue;

        if (sizeConst is not null) {
            var size = (int)sizeConst.value;

            var countConst = countExpression.constantValue;

            if (countConst is not null) {
                var count = (int)countConst.value;
                var folded = unchecked((uint)count * size);

                if (folded < uint.MaxValue) {
                    return new BoundCastExpression(syntax,
                        Literal(_compilation, syntax, (uint)folded, uint32),
                        Conversion.ExplicitIntegerToPointer,
                        isChecked: false,
                        null,
                        uintptr
                    );
                }
            }
        }

        var convertedCount = new BoundCastExpression(syntax,
            countExpression,
            Conversion.ExplicitNumeric,
            isChecked: false,
            null,
            uint32
        );

        convertedCount = new BoundCastExpression(syntax,
            convertedCount,
            Conversion.ExplicitIntegerToPointer,
            isChecked: false,
            null,
            uintptr
        );

        if ((int?)sizeConst?.value == 1)
            return convertedCount;

        return Binary(syntax,
            convertedCount,
            BinaryOperatorKind.UInt64Multiplication,
            sizeOf,
            uintptr
        );
    }

    internal override BoundNode VisitConditionalOperator(BoundConditionalOperator expression) {
        /*

        <condition> ? <trueExpr> : <falseExpr>

        ----> <condition> is nullable

        <condition>! ? <trueExpr> : <falseExpr>

        */
        if (!_transpiling) {
            var condition = (BoundExpression)Visit(expression.condition);

            if (condition.constantValue is null && condition.Type().IsNullableType()) {
                var syntax = expression.syntax;

                return VisitConditionalOperator(
                    expression.Update(
                        RewriteNull(_compilation, syntax, condition),
                        expression.isRef,
                        expression.trueExpression,
                        expression.falseExpression,
                        expression.constantValue,
                        expression.type
                    )
                );
            }
        }

        return base.VisitConditionalOperator(expression);
    }

    internal override BoundNode VisitConditionalGotoStatement(BoundConditionalGotoStatement statement) {
        /*

        goto <label> if <condition>

        ----> <condition> is conditional operator 'C' and C.falseExpr is <null>

        goto <label> if (<C.condition> ? <C.trueExpr>! : LowLevel.ThrowNullConditionException())

        ----> <condition> is nullable

        goto <label> if <condition>.get_Value()

        */
        var condition = (BoundExpression)Visit(statement.condition);

        if (condition.constantValue is null &&
            condition.Type().IsNullableType()) {
            var syntax = statement.syntax;

            if (condition is BoundConditionalOperator conditional) {
                condition = Conditional(
                    syntax,
                    conditional.condition,
                    RewriteNull(_compilation, syntax, conditional.trueExpression),
                    RewriteNull(_compilation, syntax, conditional.falseExpression),
                    _compilation.GetSpecialType(SpecialType.Bool)
                );
            }

            return VisitConditionalGotoStatement(
                new BoundConditionalGotoStatement(
                    syntax,
                    statement.label,
                    RewriteNull(_compilation, syntax, condition),
                    statement.jumpIfTrue
                )
            );
        }

        return base.VisitConditionalGotoStatement(statement);
    }

    internal override BoundNode VisitIndexerAccessExpression(BoundIndexerAccessExpression node) {
        /*

        <receiver>[<index>]

        ----> node has a method attached

        <method>(<receiver>, <index>)

        */
        var syntax = node.syntax;

        if (node.method is not null) {
            if (node.method.isStatic)
                return Visit(Call(syntax, node.method, node.receiver, node.index));
            else
                return Visit(InstanceCall(syntax, node.receiver, node.method, node.index));
        }

        return base.VisitIndexerAccessExpression(node);
    }

    internal override BoundNode VisitBitCastExpression(BoundBitCastExpression node) {
        /*

        (<type>&)<operand>

        ---->

        LowLevel.BitCast< <operand.type>, <type> >(<operand>)

        */
        var fromType = node.fromType;
        var toType = node.type;
        var method = _compilation.standardLibrary.GetWellKnownMember(STLWellKnownMembers.LowLevel_BitCast)
            .Construct([new TypeOrConstant(fromType), new TypeOrConstant(toType)]);

        return Visit(Call(node.syntax, method, node.operand));
    }

    internal override BoundNode VisitPointerIndexAccessExpression(BoundPointerIndexAccessExpression node) {
        /*

        <operand>[<index>]

        ---->

        ( *((<type>*)((<nuint>)<operand> + (<nuint>)<index> * (<nuint>)sizeof(<type>))) )

        ----> <index> is 0

        ( *<operand> )

        ! *technically* sizeof(UIntPtr) does not definitionally equal C/C++ size_t, but it is accurate for nearly all architectures

        */
        var syntax = node.syntax;
        var ptrType = (PointerTypeSymbol)node.receiver.Type();
        var resultType = node.type;

        if (node.index.constantValue is not null && Convert.ToInt32(node.index.constantValue.value) == 0) {
            return Visit(
                new BoundPointerIndirectionOperator(syntax,
                    node.receiver,
                    node.refersToLocation,
                    resultType
                )
            );
        }

        var int32 = _compilation.GetSpecialType(SpecialType.Int32);
        var sizeInBytes = resultType.specialType.SizeInBytes();
        var constantValue = sizeInBytes > 0 ? new ConstantValue(sizeInBytes, SpecialType.Int32) : null;

        var binaryType = UIntPtr.Size switch {
            4 => _compilation.GetSpecialType(SpecialType.UInt32),
            8 => _compilation.GetSpecialType(SpecialType.UInt64),
            _ => throw ExceptionUtilities.UnexpectedValue(UIntPtr.Size)
        };

        return Visit(
            new BoundPointerIndirectionOperator(syntax,
                Cast(syntax,
                    ptrType,
                    Binary(syntax,
                        Cast(syntax,
                            binaryType,
                            node.receiver,
                            Conversion.ExplicitPointerToInteger,
                            null
                        ),
                        BinaryOperatorKind.UInt64Addition,
                        Binary(syntax,
                            Cast(syntax,
                                binaryType,
                                node.index,
                                Conversion.ImplicitNumeric,
                                null
                            ),
                            BinaryOperatorKind.UInt64Multiplication,
                            Cast(syntax,
                                binaryType,
                                new BoundSizeOfOperator(syntax,
                                    new BoundTypeExpression(syntax,
                                        new TypeWithAnnotations(resultType),
                                        null,
                                        resultType
                                    ),
                                    constantValue,
                                    int32
                                ),
                                Conversion.ImplicitNumeric,
                                null
                            ),
                            binaryType
                        ),
                        binaryType
                    ),
                    Conversion.ExplicitIntegerToPointer,
                    null
                ),
                node.refersToLocation,
                resultType
            )
        );
    }

    internal override BoundNode VisitArrayAccessExpression(BoundArrayAccessExpression expression) {
        /*

        <receiver>[<index>]

        ----> <index> is nullable

        <receiver>[<index>!]

        */
        var syntax = expression.syntax;

        if (expression.index.Type().IsNullableType()) {
            return Visit(expression.Update(
                expression.receiver,
                RewriteNull(_compilation, syntax, expression.index),
                expression.constantValue,
                expression.type
            ));
        }

        return base.VisitArrayAccessExpression(expression);
    }

    internal override BoundNode VisitInitializerList(BoundInitializerList expression) {
        /*

        <list>

        ---->

        new Array() <list>

        */
        var syntax = expression.syntax;
        var sizeType = _compilation.GetSpecialType(SpecialType.Int);

        return VisitArrayCreationExpression(
            new BoundArrayCreationExpression(
                syntax,
                [Literal(_compilation, syntax, (long)expression.items.Length, sizeType)],
                VisitNonIsolatedList(expression),
                expression.Type()
            )
        );
    }

    private BoundInitializerList VisitNonIsolatedList(BoundInitializerList expression) {
        var syntax = expression.syntax;
        var type = expression.StrippedType();
        var (_, elementType) = Binder.GetArrayRankAndElementType(type);
        ArrayBuilder<BoundExpression>? newList = null;

        for (var i = 0; i < expression.items.Length; i++) {
            var item = expression.items[i];
            var visited = VisitListItem(item);

            if (newList is null && item != visited) {
                newList = ArrayBuilder<BoundExpression>.GetInstance();

                if (i > 0)
                    newList.AddRange(expression.items, i);
            }

            if (newList is not null && visited is not null)
                newList.Add((BoundExpression)visited);
        }

        if (newList is not null)
            return new BoundInitializerList(syntax, newList.ToImmutableAndFree(), expression.Type());

        return expression;

        BoundNode VisitListItem(BoundExpression item) {
            if (ShouldBeTreatedAsNullable(elementType) &&
                !item.Type().IsNullableType()) {
                if (item.constantValue is null) {
                    return Visit(CreateNullable(_compilation, syntax, item, elementType));
                } else {
                    return VisitConstant(
                        _compilation,
                        Literal(_compilation, syntax, item.constantValue.value, elementType)
                    );
                }
            }

            return Visit(item);
        }
    }

    internal override BoundNode VisitArrayCreationExpression(BoundArrayCreationExpression expression) {
        /*

        new <element>[<sizes>]

        ----> <element> has no default value

        new Array<<element>>(<sizes>)

        */
        if (expression.type.StrippedType() is ArrayTypeSymbol) {
            var sizes = VisitList(expression.sizes);

            var initializer = expression.initializer is null
                ? null
                : VisitNonIsolatedList(expression.initializer);

            // TODO Need to report Code type?
            var type = VisitType(expression.Type(), null);
            return expression.Update(sizes, initializer, type);
        }

        var arrayType = (NamedTypeSymbol)expression.type.StrippedType();

        if (expression.initializer is null) {
            var ctor = _compilation.GetWellKnownMethod(WellKnownMember.Array_ctor_1).AsMember(arrayType);
            Debug.Assert(expression.sizes.Length == 1);

            return Visit(new BoundObjectCreationExpression(
                expression.syntax,
                ctor,
                [expression.sizes[0]],
                [],
                [],
                default,
                false,
                arrayType
            ));
        } else {
            var ctor = _compilation.GetWellKnownMethod(WellKnownMember.Array_ctor_2).AsMember(arrayType);
            var rawType = ArrayTypeSymbol.FromFatArray(_compilation.assembly, arrayType);

            return Visit(new BoundObjectCreationExpression(
                expression.syntax,
                ctor,
                [expression.sizes[0], expression.Update(expression.sizes, expression.initializer, rawType)],
                [],
                [],
                default,
                false,
                arrayType
            ));
        }
    }

    internal override BoundNode VisitIsOperator(BoundIsOperator expression) {
        /*

        <left> is <right>

        ----> <right> is null

        <left>.get_HasValue()

        */
        var syntax = expression.syntax;

        if (expression.right.IsLiteralNull()) {
            if (ShouldBeTreatedAsNullable(expression.left.Type())) {
                var call = InstanceCall(
                    syntax,
                    expression.left,
                    CreateNullableGetHasValueSymbol(_compilation, expression.left.Type().GetNullableUnderlyingType())
                );

                if (expression.isNot)
                    return Visit(call);

                return Visit(Unary(syntax, UnaryOperatorKind.BoolLogicalNegation, call, call.Type()));
            }

            var left = (BoundExpression)Visit(expression.left);

            return new BoundIsOperator(
                syntax,
                left,
                expression.right,
                expression.isNot,
                expression.constantValue,
                expression.type
            );
        }

        Debug.Assert(!expression.right.type.IsErrorType());

        return base.VisitIsOperator(expression);
    }

    internal override BoundNode VisitNullAssertOperator(BoundNullAssertOperator expression) {
        /*

        <operand>!

        ---->

        <operand>.get_Value

        */
        if (ShouldBeTreatedAsNullable(expression.operand.Type())) {
            if (expression.throwIfNull) {
                return Visit(
                    CreateNullableGetValueCall(
                        _compilation,
                        expression.syntax,
                        expression.operand,
                        expression.Type()
                    )
                );
            } else {
                return Visit(
                    CreateNullableGetValueOrDefaultCall(
                        _compilation,
                        expression.syntax,
                        expression.operand,
                        expression.Type()
                    )
                );
            }
        }

        return base.VisitNullAssertOperator(expression);
    }

    internal override BoundNode VisitDefaultExpression(BoundDefaultExpression node) {
        /*

        default

        ----> <type> is pointer

        nullptr

        */
        var syntax = node.syntax;
        var type = node.type;

        if (type.IsPointerOrFunctionPointer() || type.specialType is SpecialType.IntPtr or SpecialType.UIntPtr) {
            return Visit(Cast(syntax,
                type,
                Literal(_compilation, syntax, null, type),
                Conversion.ImplicitNullToPointer,
                null
            ));
        }

        return base.VisitDefaultExpression(node);
    }

    internal override BoundNode VisitTupleLiteral(BoundTupleLiteral node) {
        throw ExceptionUtilities.Unreachable();
    }

    internal override BoundNode VisitConvertedTupleLiteral(BoundConvertedTupleLiteral node) {
        /*

        (<args>)

        ---->

        new <type>(<args>)

        */
        var syntax = node.syntax;
        var type = (NamedTypeSymbol)node.type;

        var arguments = VisitList(node.arguments);

        var underlyingTupleTypeChain = ArrayBuilder<NamedTypeSymbol>.GetInstance();
        NamedTypeSymbol.GetUnderlyingTypeChain(type, underlyingTupleTypeChain);

        try {
            var smallestType = underlyingTupleTypeChain.Pop();
            var smallestCtorArguments = ImmutableArray.Create(
                arguments,
                underlyingTupleTypeChain.Count * (NamedTypeSymbol.ValueTupleRestPosition - 1),
                smallestType.arity
            );

            var smallestCtor = _compilation.GetWellKnownMethod(NamedTypeSymbol.GetTupleCtor(smallestType.arity))
                .AsMember(smallestType);

            var currentCreation = new BoundObjectCreationExpression(
                syntax,
                smallestCtor,
                smallestCtorArguments,
                [],
                [],
                default,
                false,
                smallestType
            );

            if (underlyingTupleTypeChain.Count > 0) {
                var tuple8Type = underlyingTupleTypeChain.Peek();
                var tuple8Ctor = _compilation.GetWellKnownMethod(
                    NamedTypeSymbol.GetTupleCtor(NamedTypeSymbol.ValueTupleRestPosition)
                );

                do {
                    var ctorArguments = ImmutableArray.Create(
                        arguments,
                        (underlyingTupleTypeChain.Count - 1) * (NamedTypeSymbol.ValueTupleRestPosition - 1),
                        NamedTypeSymbol.ValueTupleRestPosition - 1)
                        .Add(currentCreation);

                    var constructor = tuple8Ctor.AsMember(underlyingTupleTypeChain.Pop());
                    currentCreation = new BoundObjectCreationExpression(
                        syntax,
                        constructor,
                        ctorArguments,
                        [],
                        [],
                        default,
                        false,
                        tuple8Type
                    );
                } while (underlyingTupleTypeChain.Count > 0);
            }

            currentCreation = currentCreation.Update(
                currentCreation.constructor,
                currentCreation.arguments,
                currentCreation.argumentRefKinds,
                currentCreation.argsToParams,
                currentCreation.defaultArguments,
                currentCreation.wasTargetTyped,
                type
            );

            return currentCreation;
        } finally {
            underlyingTupleTypeChain.Free();
        }
    }

    internal override BoundNode VisitExpressionStatement(BoundExpressionStatement node) {
        if (node.expression is BoundCallExpression call &&
            (call.method.CallsAreOmitted(call.syntax?.syntaxTree) || call.method.shouldExpand)) {
            return null;
        }

        return base.VisitExpressionStatement(node);
    }

    internal override BoundNode VisitInsertStatement(BoundInsertStatement node) {
        throw ExceptionUtilities.Unreachable();
    }

    internal override BoundNode VisitUnconvertedLateIdentifierName(BoundUnconvertedLateIdentifierName node) {
        throw ExceptionUtilities.Unreachable();
    }

    internal override BoundNode VisitLateIdentifierName(BoundLateIdentifierName node) {
        throw ExceptionUtilities.Unreachable();
    }

    internal static BoundExpression CreateNullableGetValueCall(
        Compilation compilation,
        SyntaxNode syntax,
        BoundExpression operand,
        TypeSymbol genericType) {
        return InstanceCall(
            syntax,
            operand,
            CreateNullableGetValueSymbol(compilation, genericType)
        );
    }

    private static MethodSymbol CreateNullableGetValueSymbol(Compilation compilation, TypeSymbol genericType) {
        return CreateMethodAsMemberOfNullable(
            compilation,
            compilation.corLibrary.GetWellKnownMethod(WellKnownMember.Nullable_getValue),
            genericType
        );
    }

    internal static BoundExpression CreateNullableGetValueOrDefaultCall(
        Compilation compilation,
        SyntaxNode syntax,
        BoundExpression operand,
        TypeSymbol genericType) {
        return InstanceCall(
            syntax,
            operand,
            CreateNullableGetValueOrDefaultSymbol(compilation, genericType)
        );
    }

    internal static BoundExpression CreateNullableGetValueOrDefaultTCall(
        Compilation compilation,
        SyntaxNode syntax,
        BoundExpression operand,
        BoundExpression argument,
        TypeSymbol genericType) {
        return InstanceCall(
            syntax,
            operand,
            CreateNullableGetValueOrDefaultTSymbol(compilation, genericType),
            [argument]
        );
    }

    private static MethodSymbol CreateNullableGetValueOrDefaultSymbol(Compilation compilation, TypeSymbol genericType) {
        return CreateMethodAsMemberOfNullable(
            compilation,
            compilation.corLibrary.GetWellKnownMethod(WellKnownMember.Nullable_GetValueOrDefault),
            genericType
        );
    }

    private static MethodSymbol CreateNullableGetValueOrDefaultTSymbol(Compilation compilation, TypeSymbol genericType) {
        return CreateMethodAsMemberOfNullable(
            compilation,
            compilation.corLibrary.GetWellKnownMethod(WellKnownMember.Nullable_GetValueOrDefault_T),
            genericType
        );
    }

    private static MethodSymbol CreateNullableGetHasValueSymbol(Compilation compilation, TypeSymbol genericType) {
        return CreateMethodAsMemberOfNullable(
            compilation,
            compilation.corLibrary.GetWellKnownMethod(WellKnownMember.Nullable_getHasValue),
            genericType
        );
    }

    private static MethodSymbol CreateNullableCtorSymbol(Compilation compilation, TypeSymbol genericType) {
        return CreateMethodAsMemberOfNullable(
            compilation,
            compilation.corLibrary.GetWellKnownMethod(WellKnownMember.Nullable_ctor),
            genericType
        );
    }

    private static MethodSymbol CreateMethodAsMemberOfNullable(
        Compilation compilation,
        MethodSymbol method,
        TypeSymbol genericType) {
        return (MethodSymbol)method.SymbolAsMember(
            compilation.corLibrary.GetSpecialType(SpecialType.Nullable).Construct([new TypeOrConstant(genericType)])
        );
    }

    internal override BoundNode VisitCastExpression(BoundCastExpression node) {
        switch (node.conversion.kind) {
            case ConversionKind.ImplicitNullToPointer:
                return node;
            case ConversionKind.ObjectCreation:
            case ConversionKind.ConditionalExpression:
            case ConversionKind.ImplicitWellKnown:
                return Visit(node.operand);
            case ConversionKind.ImplicitThrow:
                var operand = (BoundThrowExpression)node.operand;
                return Visit(new BoundThrowExpression(operand.syntax, operand.expression, node.type));
            default:
                return base.VisitCastExpression(node);
        }
    }

    internal override BoundNode VisitThisExpression(BoundThisExpression node) {
        if (node.type.IsEnumType()) {
            var parameter = _methodCompiler.GetEnumMethod(_method.containingType, _method).parameters[0];
            return Parameter(node.syntax, parameter);
        }

        return base.VisitThisExpression(node);
    }

    internal override BoundNode VisitObjectCreationExpression(BoundObjectCreationExpression node) {
        /*

        new <type>(<args>)

        ----> <type> is struct and uses the default parameterless constructor

        default(<type>)

        */
        var type = node.type;

        if (type.IsStructType() && node.constructor is SynthesizedInstanceConstructorSymbol)
            return new BoundDefaultExpression(node.syntax, false, null, null, type);

        return base.VisitObjectCreationExpression(node);
    }

    internal override BoundNode VisitNewT(BoundNewT node) {
        /*

        new T()

        ---->

        Activator.CreateInstance<T>()

        */
        // TODO Could alternatively add a LowLevel builtin, not sure what approach to prefer
        if (!_methodCompiler.evaluating) {
            var createInstanceMethod = _compilation.GetWellKnownMethod(WellKnownMember.System_Activator_CreateInstance);
            var method = createInstanceMethod.Construct([new TypeOrConstant(node.type)]);
            method.CheckConstraints(_compilation.conversions, node.syntax.location, [], default, _diagnostics);

            return Call(node.syntax, method);
        }

        return base.VisitNewT(node);
    }

    internal override BoundNode VisitCallExpression(BoundCallExpression expression) {
        /*

        <receiver>.<method>(<args>)

        ----> <receiver> is of enum type

        <method>(<receiver>,<args>)

        */
        var method = expression.method;

        // TODO I don't like this being here
        // This *should* be the only node that needs this check, things like object creation and function pointers
        // hold the containing type in the node types already
        if (!method.IsFromCompilation(_compilation))
            _compilation.NoteUsedAssemblyFromSymbol(method);

        if (!_sawCompileTimeExpression) {
            foreach (var parameter in method.parameters) {
                if (parameter.hasExpressionDefaultValue) {
                    _sawCompileTimeExpression = true;
                    break;
                }
            }
        }

        if (method.methodKind == MethodKind.LocalFunction)
            _sawLocalFunction = true;

        if (method.containingType?.IsEnumType() == true) {
            var newArguments = ArrayBuilder<BoundExpression>.GetInstance();
            var newArgumentRefKinds = ArrayBuilder<RefKind>.GetInstance();

            if (!method.isStatic) {
                var thisArgument = (BoundExpression)Visit(expression.receiver);

                if (thisArgument.type.IsNullableType()) {
                    thisArgument = (BoundExpression)Visit(
                        Value(thisArgument.syntax, thisArgument, thisArgument.StrippedType())
                    );
                }

                newArguments.Add(thisArgument);
                newArgumentRefKinds.Add(RefKind.None);
            }

            for (var i = 0; i < expression.arguments.Length; i++) {
                newArguments.Add((BoundExpression)Visit(expression.arguments[i]));
                newArgumentRefKinds.Add(expression.argumentRefKinds[i]);
            }

            var newMethod = _methodCompiler.GetEnumMethod(method.containingType, method);

            return base.VisitCallExpression(
                new BoundCallExpression(
                    expression.syntax,
                    null,
                    newMethod,
                    newArguments.ToImmutableAndFree(),
                    newArgumentRefKinds.ToImmutableAndFree(),
                    expression.defaultArguments, // TODO We don't use this but if we decide to it needs to be updated
                    expression.resultKind,
                    expression.type
                )
            );
        }

        ArrayBuilder<BoundExpression> builder = null;

        for (var i = 0; i < expression.arguments.Length; i++) {
            var oldArgument = expression.arguments[i];
            var newArgument = (BoundExpression)Visit(oldArgument);

            if (newArgument != oldArgument) {
                if (builder is null) {
                    builder = ArrayBuilder<BoundExpression>.GetInstance(expression.arguments.Length);

                    for (var j = 0; j < i; j++)
                        builder.Add(expression.arguments[j]);
                }
            }

            builder?.Add(newArgument);
        }

        var arguments = builder is null ? expression.arguments : builder.ToImmutableAndFree();

        return base.VisitCallExpression(
            expression.Update(
                expression.receiver,
                method,
                arguments,
                expression.argumentRefKinds,
                expression.defaultArguments,
                expression.resultKind,
                expression.type
            )
        );
    }

    internal static BoundBlockStatement Flatten(MethodSymbol method, BoundBlockStatement statement) {
        return FlattenBlock(method, statement, true);
    }

    private static BoundBlockStatement FlattenBlock(MethodSymbol method, BoundBlockStatement block, bool needsReturn) {
        var syntax = block.syntax;
        var statementsBuilder = ArrayBuilder<BoundStatement>.GetInstance();
        var localsBuilder = new HashSet<DataContainerSymbol>();
        var functionsBuilder = new HashSet<LocalFunctionSymbol>();

        var stack = new Stack<BoundStatement>();
        stack.Push(block);

        while (stack.Count > 0) {
            var current = stack.Pop();

            if (current is BoundBlockStatement blockStatement) {
                localsBuilder.AddAll(blockStatement.locals);
                functionsBuilder.AddAll(blockStatement.localFunctions);

                foreach (var s in blockStatement.statements.Reverse())
                    stack.Push(s);
            } else if (current is BoundTryStatement tryStatement) {
                var hasCatch = tryStatement.catchBody is not null;
                var hasFinally = tryStatement.finallyBody is not null;

                statementsBuilder.Add(tryStatement.Update(
                    FlattenBlock(method, tryStatement.body, false),
                    hasCatch
                        ? tryStatement.catchBody.Update(
                            tryStatement.catchBody.locals,
                            tryStatement.catchBody.exceptionSource,
                            tryStatement.catchBody.exceptionType,
                            FlattenBlock(method, tryStatement.catchBody.body, false)
                         )
                        : null,
                    hasFinally ? FlattenBlock(method, tryStatement.finallyBody, false) : null
                ));
            } else {
                statementsBuilder.Add(current);
            }
        }

        if (method.returnsVoid && needsReturn) {
            if (statementsBuilder.Count == 0 || CanFallThrough(statementsBuilder.Last()))
                statementsBuilder.Add(new BoundReturnStatement(syntax, RefKind.None, null));
        }

        return new BoundBlockStatement(
            syntax,
            statementsBuilder.ToImmutableAndFree(),
            localsBuilder.ToImmutableArray(),
            functionsBuilder.ToImmutableArray()
        );
    }

    internal static bool CanFallThrough(BoundStatement boundStatement) {
        return boundStatement.kind != BoundKind.ReturnStatement &&
            boundStatement.kind != BoundKind.GotoStatement;
    }

    internal static bool ShouldBeTreatedAsNullable(TypeSymbol type) {
        return type.IsNullableType() && type.GetNullableUnderlyingType().isValueType;
    }

    internal static BoundExpression CreateNullable(
        Compilation compilation,
        SyntaxNode syntax,
        BoundExpression expression,
        TypeSymbol nullableType) {
        if (!ShouldBeTreatedAsNullable(nullableType))
            return expression;

        if (expression is BoundObjectCreationExpression creation &&
            creation.type.specialType == SpecialType.Nullable) {
            return expression;
        }

        if (expression.type.IsNullableType()) {
            if (expression.constantValue is not null) {
                Debug.Assert(expression.constantValue.value is not null);
                expression = Literal(compilation, syntax, expression.constantValue.value, expression.type.StrippedType());
            } else {
                return expression;
            }
        }

        return new BoundObjectCreationExpression(
            syntax,
            CreateNullableCtorSymbol(compilation, nullableType.GetNullableUnderlyingType()),
            [expression],
            default,
            default,
            default,
            false,
            nullableType
        );
    }

    internal static BoundExpression VisitConstant(Compilation compilation, BoundExpression expression) {
        var syntax = expression.syntax;
        var type = expression.Type();

        if (expression.constantValue.value is null)
            type = compilation.corLibrary.GetOrCreateNullableType(type);

        return new BoundLiteralExpression(
            syntax,
            expression.constantValue,
            ShouldBeTreatedAsNullable(type) ? type : type.StrippedType()
        );
    }

    internal static BoundExpression RewriteNull(
        Compilation compilation,
        SyntaxNode syntax,
        BoundExpression expression) {
        if (ConstantValue.IsNull(expression.constantValue)) {
            return Call(
                syntax,
                compilation.standardLibrary.GetWellKnownMember(STLWellKnownMembers.LowLevel_ThrowNullConditionException),
                []
            );
        }

        if (expression is BoundObjectCreationExpression creation &&
            creation.type.specialType == SpecialType.Nullable) {
            return RewriteNull(compilation, syntax, creation.arguments[0]);
        }

        if (expression is BoundBinaryOperator binary && binary.operatorKind.IsConditional()) {
            return Binary(
                syntax,
                RewriteNull(compilation, syntax, binary.left),
                binary.operatorKind,
                RewriteNull(compilation, syntax, binary.right),
                binary.StrippedType()
            );
        }

        if (expression.Type().IsNullableType())
            return Value(syntax, expression, expression.Type().GetNullableUnderlyingType());

        return expression;
    }

    internal static BoundExpression DeNull(BoundExpression expression) {
        if (expression.constantValue is null)
            return expression;

        return new BoundLiteralExpression(expression.syntax, expression.constantValue, expression.StrippedType());
    }
}
