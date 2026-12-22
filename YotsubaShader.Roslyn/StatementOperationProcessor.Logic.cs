#region MS-PL License - Copyright (c) 2026 Memphis Yomael Núñez Cruz - Dominican Republic
/*
╔════════════════════════════════════════════════════════════════════════════════════╗
║                                                                                    ║
║  ███╗   ███╗███████╗      ██████╗ ██╗                                              ║
║  ████╗ ████║██╔════╝      ██╔══██╗██║                                              ║
║  ██╔████╔██║███████╗█████╗██████╔╝██║                                              ║
║  ██║╚██╔╝██║╚════██║╚════╝██╔═══╝ ██║                                              ║
║  ██║ ╚═╝ ██║███████║      ██║     ███████╗                                         ║
║  ╚═╝     ╚═╝╚══════╝      ╚═╝     ╚══════╝                                         ║
║                                                                                    ║
╠════════════════════════════════════════════════════════════════════════════════════╣
║  Copyright (c) 2026 Memphis Yomael Núñez Cruz - Dominican Republic                 ║
╠════════════════════════════════════════════════════════════════════════════════════╣
║                                                                                    ║
║  Microsoft Public License (MS-PL)                                                  ║
║                                                                                    ║
║  This license governs use of the accompanying software. If you use the software,   ║
║  you accept this license. If you do not accept the license, do not use the         ║
║  software.                                                                         ║
║                                                                                    ║
║  1. Definitions                                                                    ║
║  The terms "reproduce," "reproduction," "derivative works," and "distribution"     ║
║  have the same meaning here as under U.S. copyright law.                           ║
║  A "contribution" is the original software, to which copyright notices are         ║
║  attached, and any additions or changes to the software.                           ║
║  A "contributor" is any person that distributes its contribution under this        ║
║  license.                                                                          ║
║  "Licensed patents" are a contributor's patent claims that read directly on its    ║
║  contribution.                                                                     ║
║                                                                                    ║
║  2. Grant of Rights                                                                ║
║  (A) Copyright Grant- Subject to the terms of this license, including the license  ║
║  conditions and limitations in section 3, each contributor grants you a non-       ║
║  exclusive, worldwide, royalty-free copyright license to reproduce its             ║
║  contribution, prepare derivative works of its contribution, and distribute its    ║
║  contribution or any derivative works that you create.                             ║
║  (B) Patent Grant- Subject to the terms of this license, including the license     ║
║  conditions and limitations in section 3, each contributor grants you a non-       ║
║  exclusive, worldwide, royalty-free license under its licensed patents to make,    ║
║  have made, use, sell, offer for sale, import, and/or otherwise dispose of its     ║
║  contribution in the software or derivative works of the contribution in the       ║
║  software.                                                                         ║
║                                                                                    ║
║  3. Conditions and Limitations                                                     ║
║  (A) No Trademark License- This license does not grant you rights to use any       ║
║  contributors' name, logo, or trademarks.                                          ║
║  (B) If you bring a patent claim against any contributor over patents that you     ║
║  claim are infringed by the software, your patent license from such contributor    ║
║  to the software ends automatically.                                               ║
║  (C) If you distribute any portion of the software, you must retain all copyright, ║
║  patent, trademark, and attribution notices that are present in the software.      ║
║  (D) If you distribute any portion of the software in source code form, you may do ║
║  so only under this license by including a complete copy of this license with      ║
║  your distribution. If you distribute any portion of the software in compiled or   ║
║  object code form, you may only do so under a license that complies with this      ║
║  license.                                                                          ║
║  (E) The software is licensed "as-is." You bear the risk of using it. The          ║
║  contributors give no express warranties, guarantees or conditions. You may have   ║
║  additional consumer rights under your local laws which this license cannot        ║
║  change. To the extent permitted under your local laws, the contributors exclude   ║
║  the implied warranties of merchantability, fitness for a particular purpose and   ║
║  non-infringement.                                                                 ║
║                                                                                    ║
╚════════════════════════════════════════════════════════════════════════════════════╝
*/
#endregion

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using YotsubaShader.IR.Intermediate;
using YotsubaShader.IR.Intermediate.FunctionBody;
using System.Globalization;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using YotsubaShader.Concepts.Methods;
using YotsubaShader.IR.Intermediate.FunctionBody.Expressions;
using YotsubaShader.IR.Intermediate.FunctionBody.Expressions.AssignmentTargets;
using YotsubaShader.IR.Intermediate.FunctionBody.Expressions.Literals;
using YotsubaShader.IR.Intermediate.ValueConvertions;
using YotsubaShader.Language.Native.Types.Vector;
using YotsubaShader.Language.Native.Types.Vector.Exceptions;
using YotsubaShader.IR.Intermediate.FunctionBody.Expressions.FunctionCalls;
using YotsubaShader.IR.Intermediate.FunctionBody.Statements;
using YotsubaShader.IR.Intermediate.Slot;
using YotsubaShader.Roslyn.Model;
using IRTypes = YotsubaShader.IR.Intermediate.Types;
namespace YotsubaShader.Roslyn;

public partial class StatementOperationProcessor
{
    
    public FunctionsInfo? CurrentFunction { get; init; }
    
    private readonly Dictionary<ISymbol, Storage> _locals =
        new(SymbolEqualityComparer.Default);

    private readonly Dictionary<string, int> _localNameCounts = new();

    private string UniqueLocalName(string name)
    {
        if (!_localNameCounts.TryGetValue(name, out int count))
        {
            _localNameCounts[name] = 1;
            return name;
        }

        _localNameCounts[name] = count + 1;
        return $"{name}_{count}";
    }
    
    private Expression? ProcessExpression(
        IOperation initializerOperationValue, 
        Dictionary<ISymbol, Storage> inputs, 
        Dictionary<ISymbol, Storage> outputs, 
        Compilation compilation, Stage stage)
    {
        // Una constante de C# (const, expresión plegada) es un literal, venga de donde venga.
        if (initializerOperationValue is not ILiteralOperation &&
            initializerOperationValue.ConstantValue is { HasValue: true, Value: not null } &&
            ConstantLiteral(initializerOperationValue) is { } folded)
        {
            return folded;
        }

        switch (initializerOperationValue)
        {
            case ILiteralOperation literalOperation:
                return ProcessLiteral(literalOperation);
            case IDeclarationExpressionOperation { Expression: ILocalReferenceOperation { Local: var declared } }:
            {
                // out var x / out float x: la variable se declara justo antes de la llamada.
                Storage local = CreateLocalStorage(declared, compilation, stage);
                local = local with { HumanName = UniqueLocalName(declared.Name) };
                _locals[declared] = local;
                return new SequenceExpression([new VariableDeclaration(local, null)], new StorageReference(local));
            }
            case ITupleOperation tuple:
                return ProcessTupleExpression(tuple, inputs, outputs, compilation, stage);
            case ISwitchExpressionOperation switchExpression:
                return ProcessSwitchExpression(switchExpression, inputs, outputs, compilation, stage);
            case IDefaultValueOperation { Type: { } defaultType }:
                return new ZeroValue(CreateStorageFor(new StorageSource(defaultType, "default"), compilation, stage));
            case ILocalReferenceOperation localReferenceOperation:
                return new StorageReference(GetStorage(localReferenceOperation.Local, inputs, outputs));
            case IParameterReferenceOperation parameterReferenceOperation:
                return new StorageReference(GetStorage(parameterReferenceOperation.Parameter, inputs, outputs));
            case IFieldReferenceOperation { Instance: IInstanceReferenceOperation } resourceField
                when Globals is not null && Globals.TryGetValue(resourceField.Field, out Storage? resource):
                // Un buffer de elementos (T[], List, StructuredBuffer...) se usa como su array Items.
                return ShaderProcessor.IsElementBuffer(resourceField.Field.Type)
                    ? new StorageStructPropertyReference(new StorageReference(resource), "Items")
                    : new StorageReference(resource);
            case IFieldReferenceOperation { Instance: IInstanceReferenceOperation } interfaceField
                when TryGetInterfaceField(interfaceField.Field, inputs, compilation, stage, out Storage? interfaceStorage):
                return new StorageReference(interfaceStorage);
            // case IFieldReferenceOperation { Instance: null, Field: IFieldSymbol field } fieldReferenceOperationStatic:
            //     
            //     if (field.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax()
            //         is not VariableDeclaratorSyntax { Initializer.Value: var expression })
            //     {
            //         // sin inicializador en el campo (o asignado en un ctor estático): no hay longitud en compilación
            //         return null;
            //     }
            //     
            //     SemanticModel model = ShaderProcessor.Sources.GetSemanticModel(expression.SyntaxTree);
            //
            //     if (model.GetOperation(expression) is not IArrayCreationOperation creation) return null;
            //     int length;
            //     if(creation.Initializer)
            //     IRTypes.Array arrType = new IRTypes.Array(field.Name, StorageKind.PushConstant, null)
            //     {
            //         Length = length,
            //         ElementType = default(IRTypes.Int)
            //     };
            //     List<Literal> elements = new List<Literal>();
            //     return new ArrayLiteral(arrType,elements);
            case IFieldReferenceOperation fieldReferenceOperation:
                return ProcessMemberReference(fieldReferenceOperation.Instance,
                    FieldName(fieldReferenceOperation.Field),
                    inputs,
                    outputs, compilation, stage);
            case IPropertyReferenceOperation { Instance: not null, Property: { Name: "Length", ContainingType.SpecialType: SpecialType.System_Array } } arrayLength:
                return ProcessArrayLength(arrayLength, inputs, outputs, compilation, stage);
            case IPropertyReferenceOperation { Instance: { } wrapperInstance } wrapperAccess
                when ShaderProcessor.IsBufferWrapper(wrapperAccess.Property.ContainingType):
                return ProcessBufferWrapperAccess(wrapperAccess, wrapperInstance, inputs, outputs, compilation, stage);
            case IPropertyReferenceOperation propertyReferenceOperation:
                return ProcessMemberReference(propertyReferenceOperation.Instance, propertyReferenceOperation.Property.Name,
                    inputs, outputs, compilation, stage);
            case IParenthesizedOperation parenthesizedOperation:
                return ProcessExpression(parenthesizedOperation.Operand, inputs, outputs, compilation, stage);
            case IBinaryOperation binaryOperation:
                return ProcessBinaryExpression(
                    binaryOperation, inputs, outputs, compilation, stage);
            case IConversionOperation conversionOperation:
                return ProcessConversionExpression(conversionOperation, inputs, outputs, compilation, stage);
            case IObjectCreationOperation objectCreationOperation: 
                return ProcessObjectCreationExpression(
                    objectCreationOperation, inputs, outputs, compilation, stage);
            case IInvocationOperation invocationOperation:
                return ProcessInvocationExpression(invocationOperation, inputs, outputs, compilation, stage);
            case IUnaryOperation unaryOperation:
                return ProcessUnaryExpression(unaryOperation, inputs, outputs, compilation, stage);
            case IConditionalOperation { WhenFalse: not null } conditionalExpression:
                return ProcessConditionalExpression(conditionalExpression, inputs, outputs, compilation, stage);
            case IIncrementOrDecrementOperation incrementExpression:
                return ProcessIncrementExpression(incrementExpression, inputs, outputs, compilation, stage);
            case IInstanceReferenceOperation:
                return new StorageReference(ThisStorage 
                                            ?? throw new NotSupportedException("'this' solo existe dentro de un constructor."));
            case IArrayElementReferenceOperation arrayElement:
            {
                if (arrayElement.Indices.Length != 1)
                {
                    throw new NotSupportedException("Only single-index array access is supported.");
                }

                var array = ProcessExpression(arrayElement.ArrayReference, inputs, outputs, compilation, stage)
                            ?? throw new NotSupportedException("The array reference did not produce an expression.");
                var index = ProcessExpression(arrayElement.Indices[0], inputs, outputs, compilation, stage)
                            ?? throw new NotSupportedException("The array index did not produce an expression.");

                ValidateArrayIndex(arrayElement.Indices[0], array);

                return new StorageArrayElementReference(array, index);
            }
        }

        throw new NotSupportedException(
            $"Expression operation '{initializerOperationValue.Kind}' is not supported yet.");
    }

    private Expression? ProcessUnaryExpression(IUnaryOperation operation,
        Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs,
        Compilation compilation, Stage stage)
    {
        if (IsComponentwiseOperator(operation.OperatorMethod))
        {
            Expression operandValue = ProcessExpression(operation.Operand, inputs, outputs, compilation, stage)
                                      ?? throw new NotSupportedException("The unary operand did not produce an expression.");
            return BuildComponentwiseUnary(operation.OperatorKind, operation.OperatorMethod!, operandValue,
                operation.Operand.Type!, compilation, stage);
        }

        if (operation.OperatorMethod is { MethodKind: MethodKind.UserDefinedOperator } userOperator)
        {
            var (functionId, arguments) = ProcessMethodCall(
                userOperator, [operation.Operand], inputs, outputs, compilation, stage);

            return new FunctionCallExpression(functionId, arguments);
        }

        var operand = ProcessExpression(operation.Operand, inputs, outputs, compilation, stage)
                      ?? throw new NotSupportedException("The unary operand did not produce an expression.");

        return operation.OperatorKind switch
        {
            UnaryOperatorKind.Minus => new UnaryExpression(UnaryOperator.Negate, operand),
            UnaryOperatorKind.Not   => new UnaryExpression(UnaryOperator.LogicalNot, operand),
            UnaryOperatorKind.BitwiseNegation => new UnaryExpression(UnaryOperator.BitwiseNot, operand),
            UnaryOperatorKind.Plus  => operand,
            _ => throw new NotSupportedException(
                $"The unary operator '{operation.OperatorKind}' is not supported.")
        };
    }
    
    private (
    FunctionId FunctionId,
    IReadOnlyList<Expression> Arguments)
    ProcessInvocation(
        IInvocationOperation operation,
        Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs,
        Compilation compilation,
        Stage stage)
{
    IMethodSymbol method = operation.TargetMethod;

    // Math.Cbrt, Math.Round(x, dígitos)...: se llama a su implementación en C#.
    if (ShaderProcessor.Compilation is { } current && MathPolyfillResolver.Resolve(method, current) is { } polyfill)
    {
        method = polyfill;
    }

    IOperation[] orderedArguments = operation.Arguments
        .OrderBy(argument =>
            argument.Parameter?.Ordinal
            ?? throw new NotSupportedException(
                $"No se pudo resolver un parámetro de " +
                $"'{method.Name}'."))
        .Select(argument => argument.Value)
        .ToArray();

    Expression? instance = null;
    if (IsStructInstanceMethod(method) && operation.Instance is { } instanceOperation)
    {
        instance = ProcessExpression(instanceOperation, inputs, outputs, compilation, stage)
                   ?? throw new NotSupportedException($"La instancia de '{method.Name}' no produjo una expresión.");
    }

    return ProcessMethodCall(method, orderedArguments, inputs, outputs, compilation, stage, instance: instance);
}

    /// <summary>
    /// Buffers envoltorio: <c>Items[i]</c> es el elemento i del array del bloque, <c>Items.Length</c> su longitud
    /// en la GPU y <c>Camera.Value</c> el bloque del uniform.
    /// </summary>
    private Expression ProcessBufferWrapperAccess(IPropertyReferenceOperation access, IOperation instance,
        Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        Expression buffer = ProcessExpression(instance, inputs, outputs, compilation, stage)
                            ?? throw new NotSupportedException($"El buffer de '{access.Property.Name}' no produjo una expresión.");

        if (access.Property.Name == "Value") return buffer;

        var items = buffer as StorageStructPropertyReference is { PropertyName: "Items" } itemsReference
            ? itemsReference
            : new StorageStructPropertyReference(buffer, "Items");
        if (access.Property.IsIndexer)
        {
            IOperation indexOperation = access.Arguments.Single().Value;
            Expression index = ProcessExpression(indexOperation, inputs, outputs, compilation, stage)
                               ?? throw new NotSupportedException("The buffer index did not produce an expression.");
            return new StorageArrayElementReference(items, index);
        }

        if (access.Property.Name is "Length" or "Count") return new RuntimeArrayLength(items);

        throw new NotSupportedException($"'{access.Property.Name}' no está soportado en un buffer.");
    }

    /// <summary>La Storage a la que apunta una expresión de acceso (variable, campo de struct, elemento de array).</summary>
    internal static Storage? ResolveStorage(Expression expression) => expression switch
    {
        StorageReference reference => reference.Storage,
        StorageStructPropertyReference property => ResolveStorage(property.Reference) is IRTypes.CustomStruct structure
            ? structure.Properties.FirstOrDefault(p => p.HumanName == property.PropertyName)
            : null,
        StorageArrayElementReference element => (ResolveStorage(element.ArrayReference) as IRTypes.Array)?.ElementType,
        SequenceExpression sequence => ResolveStorage(sequence.Value),
        _ => null
    };

    /// <summary>Un parámetro array de una función auxiliar, con la longitud que trae el argumento.</summary>
    internal Storage CreateArrayParameter(IParameterSymbol parameter, uint? length, Compilation compilation, Stage stage)
    {
        var array = (IRTypes.Array)CreateStorageFor(new StorageSource(parameter.Type, parameter.Name), compilation, stage);
        return array with { Length = length };
    }

    /// <summary>Un método de instancia de un struct (no del shader): recibe 'this' como parámetro.</summary>
    internal static bool IsStructInstanceMethod(IMethodSymbol method) =>
        method is { IsStatic: false, MethodKind: MethodKind.Ordinary, ContainingType.IsValueType: true };

    internal static bool IsReadOnlyInstance(IMethodSymbol method) => method.IsReadOnly || method.ContainingType.IsReadOnly;

    /// <summary>
    /// Llama a un método del shader (ordinario u operador definido por el usuario) con sus argumentos
    /// ya ordenados por parámetro; lo registra para que se compile como función auxiliar.
    /// </summary>
    private (
    FunctionId FunctionId,
    IReadOnlyList<Expression> Arguments)
    ProcessMethodCall(
        IMethodSymbol targetMethod,
        IReadOnlyList<IOperation> argumentOperations,
        Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs,
        Compilation compilation,
        Stage stage,
        IReadOnlyList<Expression>? preparedArguments = null,
        Expression? instance = null)
{
    if (targetMethod.MethodKind is not (MethodKind.Ordinary or MethodKind.UserDefinedOperator or MethodKind.Constructor or MethodKind.LocalFunction))
    {
        throw new NotSupportedException(
            $"El método '{targetMethod.ToDisplayString()}' no tiene un cuerpo de shader compilable.");
    }

    if (targetMethod.IsGenericMethod)
    {
        throw new NotSupportedException(
            $"El método genérico '{targetMethod.Name}' " +
            "aún no está soportado.");
    }

    if (targetMethod.MethodKind == MethodKind.Constructor && targetMethod.Parameters.Any(parameter =>
            parameter.RefKind != RefKind.None))
    {
        throw new NotSupportedException(
            $"El constructor '{targetMethod.Name}' no puede usar parámetros ref, in u out.");
    }

    if (targetMethod.Parameters.Any(parameter => parameter.IsParams))
    {
        throw new NotSupportedException(
            $"El método '{targetMethod.Name}' no puede usar params todavía.");
    }

    if (targetMethod.GetAttributes().Any(attribute =>
            attribute.AttributeClass?.ToDisplayString() ==
            ShaderDiscovery.ShaderStageAttributeMetadataName))
    {
        throw new NotSupportedException(
            $"No se puede llamar directamente a la etapa " +
            $"'{targetMethod.Name}'.");
    }

    var arguments = new List<Expression>(
        (preparedArguments?.Count ?? argumentOperations.Count) + 1);

    // Los argumentos ya pueden venir convertidos a expresiones (asignación compuesta con operador del usuario).
    if (preparedArguments is not null)
    {
        arguments.AddRange(preparedArguments);
    }
    else
    foreach (IOperation argumentOperation in argumentOperations)
    {
        Expression argument =
            ProcessExpression(
                argumentOperation,
                inputs,
                outputs,
                compilation,
                stage)
            ?? throw new NotSupportedException(
                $"El argumento de '{targetMethod.Name}' " +
                "no produjo una expresión.");

        arguments.Add(argument);
    }

    // Un parámetro array toma la longitud del argumento: hay una versión de la función por longitud.
    var arrayLengths = new Dictionary<int, uint>();
    for (int i = 0; i < targetMethod.Parameters.Length && i < arguments.Count; i++)
    {
        if (targetMethod.Parameters[i].Type is IArrayTypeSymbol &&
            ResolveStorage(arguments[i]) is IRTypes.Array { Length: { } argumentLength })
        {
            arrayLengths[i] = argumentLength;
        }
    }

    if (IsStructInstanceMethod(targetMethod))
    {
        arguments.Insert(0, instance ?? new StorageReference(ThisStorage
            ?? throw new NotSupportedException($"'{targetMethod.Name}' necesita una instancia de '{targetMethod.ContainingType.Name}'.")));
    }

    // Una función local recibe además las variables que captura, por referencia.
    ImmutableArray<CaptureInfo> captures = targetMethod.MethodKind == MethodKind.LocalFunction
        ? CapturesOf(targetMethod)
        : [];
    foreach (CaptureInfo capture in captures)
    {
        arguments.Add(new StorageReference(GetStorage(capture.Symbol, inputs, outputs)));
    }

    var key = SymbolKey.Of(targetMethod);
    if (arrayLengths.Count > 0)
    {
        key = key with { DocId = key.DocId + "[" + string.Join(",", arrayLengths.OrderBy(p => p.Key).Select(p => p.Key + ":" + p.Value)) + "]" };
    }
    if (!ShaderProcessor.functionIds.TryGetValue(
            key,
            out FunctionId functionId))
    {
        
        IMethodSymbol method = ShaderProcessor.Sources.Resolve(targetMethod).Method;
        
        functionId = new FunctionId(
            (uint)ShaderProcessor.functionIds.Count);

        ShaderProcessor.functionIds.Add(
            key,
            functionId);

        var parameters = method.Parameters
            .OrderBy(parameter => parameter.Ordinal)
            .Select(parameter => new ParameterInfo(
                parameter,
                IsField: false))
            .ToImmutableArray();

        var returnType = method.MethodKind == MethodKind.Constructor
            ? method.ContainingType
            : method.ReturnType;

        var functionInfo = new FunctionsInfo(
            method,
            null,
            parameters,
            returnType)
        {
            CalledFrom = CurrentFunction,
            Id = functionId,
            Captures = captures,
            ArrayLengths = arrayLengths.ToImmutableDictionary()
        };

        ShaderProcessor.PendingFunctionsInfos.Add(functionInfo);
    }

    return (functionId, arguments);
}
    private Expression? ProcessInvocationExpression(IInvocationOperation invocationOperation, Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        // float3(x, y, z) y los demás métodos de la clase Constructors de las sintaxis.
        if (IsConstructorMethod(invocationOperation.TargetMethod))
        {
            return BuildVector(invocationOperation.TargetMethod.ReturnType, invocationOperation.TargetMethod,
                OrderedArguments(invocationOperation), inputs, outputs, compilation, stage);
        }

        if (TryProcessIntrinsicCall(invocationOperation, inputs, outputs, compilation, stage, asFloat: false,
                out GPUIntrinsic intrinsic, out var intrinsicArguments, out var intrinsicArgumentTypes,
                out var intrinsicResultType))
        {
            if (invocationOperation.TargetMethod.ReturnsVoid)
            {
                throw new NotSupportedException(
                    $"La intrínseca '{invocationOperation.TargetMethod.Name}' no retorna un valor " +
                    "y no puede usarse como expresión.");
            }

            return BuildIntrinsicExpression(invocationOperation.TargetMethod, intrinsic, intrinsicArguments,
                intrinsicArgumentTypes, intrinsicResultType);
        }

        if (invocationOperation.TargetMethod.ReturnsVoid)
        {
            throw new NotSupportedException(
                $"El método '{invocationOperation.TargetMethod.Name}' " +
                "no retorna un valor y no puede usarse como expresión.");
        }
        
        (FunctionId functionId, IReadOnlyList<Expression> arguments) =
            ProcessInvocation(
                invocationOperation,
                inputs,
                outputs,
                compilation,
                stage);
        
        return new FunctionCallExpression(
            functionId,
            arguments);
    }

    private Expression? ProcessBinaryExpression(IBinaryOperation binaryOperation, Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        // a + b, v * 2.0f, a < b... con los vectores de las sintaxis: componente a componente.
        if (IsComponentwiseOperator(binaryOperation.OperatorMethod))
        {
            Expression leftValue = ProcessExpression(binaryOperation.LeftOperand, inputs, outputs, compilation, stage)
                                   ?? throw new NotSupportedException("The left binary operand did not produce an expression.");
            Expression rightValue = ProcessExpression(binaryOperation.RightOperand, inputs, outputs, compilation, stage)
                                    ?? throw new NotSupportedException("The right binary operand did not produce an expression.");
            return BuildComponentwiseBinary(binaryOperation.OperatorKind, binaryOperation.OperatorMethod!,
                leftValue, binaryOperation.LeftOperand.Type!, rightValue, binaryOperation.RightOperand.Type!, compilation, stage);
        }

        // Un operador definido por el usuario se compila como la función que Roslyn ya resolvió.
        if (binaryOperation.OperatorMethod is { MethodKind: MethodKind.UserDefinedOperator } userOperator)
        {
            var (functionId, arguments) = ProcessMethodCall(
                userOperator,
                [binaryOperation.LeftOperand, binaryOperation.RightOperand],
                inputs, outputs, compilation, stage);

            return new FunctionCallExpression(functionId, arguments);
        }

        var left = ProcessExpression(binaryOperation.LeftOperand, inputs, outputs, compilation, stage)   ?? throw new NotSupportedException(
            "The left binary operand did not produce an expression.");

        var right = ProcessExpression(binaryOperation.RightOperand, inputs, outputs, compilation, stage) ?? throw new NotSupportedException(
            "The right binary operand did not produce an expression.");

        // `a && b` / `a || b` no evalúan b si a decide el resultado. OpLogicalAnd/Or evalúan ambos lados,
        // lo cual solo importa si b tiene efectos secundarios reales (++, --, ?: con ellos): ahí se baja a un If.
        if (binaryOperation.OperatorKind is BinaryOperatorKind.ConditionalAnd or BinaryOperatorKind.ConditionalOr &&
            ContainsSequence(right))
        {
            Storage result = new IRTypes.Bool(UniqueLocalName("__shortcircuit"), StorageKind.Local, null);
            var resultReference = new StorageReference(result);

            Expression runRight = binaryOperation.OperatorKind == BinaryOperatorKind.ConditionalAnd
                ? resultReference
                : new UnaryExpression(UnaryOperator.LogicalNot, resultReference);

            return new SequenceExpression(
                [
                    new VariableDeclaration(result, left),
                    new If(runRight, new Assignment(resultReference, right), null)
                ],
                resultReference);
        }

        BinaryOperator binaryOperator = GetBinaryOperator(
            binaryOperation.OperatorKind,
            binaryOperation.LeftOperand.Type?.SpecialType == SpecialType.System_Boolean);

        return new BinaryExpression(binaryOperator, left, right);
    }

    private Expression? ProcessConversionExpression(IConversionOperation conversionOperation, Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        if (TryProcessFloatMathConversion(conversionOperation, inputs, outputs, compilation, stage) is { } floatMath)
        {
            return floatMath;
        }

        // float f = default: el literal default toma el tipo del destino.
        if (conversionOperation.Operand is IDefaultValueOperation && conversionOperation.Type is { } defaultTarget)
        {
            return new ZeroValue(CreateStorageFor(new StorageSource(defaultTarget, "default"), compilation, stage));
        }

        // short s = 3: una constante que cabe en 16 bits es directamente un literal de 16 bits.
        if (conversionOperation.ConstantValue is { HasValue: true, Value: short or ushort } constant16)
        {
            return constant16.Value is short signed16
                ? new IntLiteral(signed16.ToString(CultureInfo.InvariantCulture), true, 16)
                : new IntLiteral(((ushort)constant16.Value!).ToString(CultureInfo.InvariantCulture), false, 16);
        }

        Expression operand = ProcessExpression(conversionOperation.Operand, inputs, outputs, compilation, stage)
            ?? throw new NotSupportedException(
            "The conversion did not produce an expression.");

        if (conversionOperation.Conversion.IsIdentity) return operand;

        // float4 c = new(1, 2, 3, 4): la conversión de «new» con el tipo inferido no cambia el valor creado.
        if (conversionOperation.Operand is IObjectCreationOperation created &&
            SymbolEqualityComparer.Default.Equals(created.Type, conversionOperation.Type))
        {
            return operand;
        }

        if (!conversionOperation.Conversion.IsNumeric || conversionOperation.Type is null)
        {
            throw new NotSupportedException(
                $"The '{conversionOperation.Conversion}' conversion is not supported.");
        }

        ScalarType targetType = conversionOperation.Type.SpecialType switch
        {
            SpecialType.System_UInt32 => ScalarType.UInt32,
            SpecialType.System_Int32 => ScalarType.Int32,
            SpecialType.System_Int16 => ScalarType.Int16,
            SpecialType.System_UInt16 => ScalarType.UInt16,
            SpecialType.System_Single => ScalarType.Float32,
            SpecialType.System_Double => ScalarType.Float64,
            _ => throw new NotSupportedException(
                $"El destino '{conversionOperation.Type}' no es un escalar soportado.")
        };

        return new NumericConversion(operand, targetType);
    }

    private Expression? ProcessObjectCreationExpression(IObjectCreationOperation objectCreationOperation, Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        if (objectCreationOperation.Type is null)
        {
            throw new NotSupportedException(
                "The object creation does not have a resolved type.");
        }

        var storageType = ShaderProcessor.GetStorage(objectCreationOperation.Type,
            objectCreationOperation.Type.Name,
            null,
            StorageKind.Local,
            compilation, stage);
        
        switch (storageType)
        {
            case IRTypes.CustomStruct or IRTypes.Vector or IRTypes.Matrix:
            {
                IMethodSymbol ctor = objectCreationOperation.Constructor
                                     ?? throw new NotSupportedException($"No se resolvió un constructor para '{objectCreationOperation.Type}'.");

                Expression created;
                if (IsConstructorMethod(ctor))
                {
                    // new float3(x, y, z), new mat3(c0, c1, c2): un constructor de un vector o una matriz de las sintaxis.
                    created = BuildVector(objectCreationOperation.Type, ctor,
                        objectCreationOperation.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray(),
                        inputs, outputs, compilation, stage);
                }
                else if (ctor.IsImplicitlyDeclared)
                {
                    // new T() sin constructor propio es el valor cero; el inicializador asigna después.
                    created = storageType is IRTypes.CustomStruct customStruct
                        ? new CustomStructExpression(customStruct, [])
                        : new ZeroValue(storageType);
                }
                else
                {
                    var ordered = objectCreationOperation.Arguments
                        .OrderBy(a => a.Parameter!.Ordinal)
                        .Select(a => a.Value)
                        .ToArray();
                    var (functionId, arguments) = ProcessMethodCall(ctor, ordered, inputs, outputs, compilation, stage);
                    created = new FunctionCallExpression(functionId, arguments);
                }

                if (objectCreationOperation.Initializer is null) return created;

                // new T(...) { A = 1 }: primero el constructor, luego las asignaciones en orden.
                Storage temp = CreateTemporary(objectCreationOperation.Type, "init", compilation, stage);
                var tempRef = new StorageReference(temp);
                var prelude = new List<Statement> { new VariableDeclaration(temp, created) };

                foreach (IOperation item in objectCreationOperation.Initializer.Initializers)
                {
                    if (item is not ISimpleAssignmentOperation { Target: IFieldReferenceOperation field } assignment)
                        throw new NotSupportedException("El inicializador solo admite 'Campo = valor'.");

                    Expression value = ProcessExpression(assignment.Value, inputs, outputs, compilation, stage)
                                       ?? throw new NotSupportedException($"El inicializador de '{field.Field.Name}' no produjo una expresión.");

                    prelude.Add(new Assignment(
                        new StorageStructPropertyReference(tempRef, FieldName(field.Field)),
                        value));
                }

                return new SequenceExpression(prelude, tempRef);
            }
            default:
                throw new NotSupportedException(
                    $"The creation of '{objectCreationOperation.Type}' is not supported yet.");
        }
    }

    /// <summary>
    /// Un campo de la clase con semántica de interfaz ([POSITION], [COLOR], [Location]...) se lee como
    /// una entrada del stage actual. Se registra al primer uso, así cada función solo declara las
    /// entradas que realmente lee.
    /// </summary>
    private static bool TryGetInterfaceField(
        IFieldSymbol field,
        Dictionary<ISymbol, Storage> inputs,
        Compilation compilation,
        Stage stage,
        [NotNullWhen(true)] out Storage? storage)
    {
        if (inputs.TryGetValue(field, out storage)) return true;

        InterfaceSlot? slot = ShaderProcessor.GetAttributeData(field.GetAttributes(), stage);
        if (slot is null)
        {
            storage = null;
            return false;
        }

        storage = ShaderProcessor.GetStorage(field, null, slot, compilation, stage);
        inputs.Add(field, storage);
        return true;
    }

    private Expression ProcessMemberReference(
        IOperation? instance, 
        string propertyName, 
        Dictionary<ISymbol, Storage> inputs, 
        Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        if (instance is null)
        {
            throw new NotSupportedException(
                $"Static member '{propertyName}' is not supported in shader expressions.");
        }

        var reference = ProcessExpression(instance, inputs, outputs, compilation, stage);

        return reference is null ?
            throw new NotSupportedException("this member assignment is not supported") :
            new StorageStructPropertyReference(reference, propertyName);
    }
    
    /// <summary>El literal de una constante plegada por C#, si su tipo es un escalar de la GPU.</summary>
    private static Expression? ConstantLiteral(IOperation operation) =>
        operation.ConstantValue.Value switch
        {
            short or ushort or int or uint or float or double or bool => LiteralOf(operation.ConstantValue.Value),
            _ => null
        };

    private static Expression LiteralOf(object? value) => value switch
    {
        short v => new IntLiteral(v.ToString(CultureInfo.InvariantCulture), true, 16),
        ushort v => new IntLiteral(v.ToString(CultureInfo.InvariantCulture), false, 16),
        int v => new IntLiteral(v.ToString(CultureInfo.InvariantCulture), true),
        uint v => new IntLiteral(v.ToString(CultureInfo.InvariantCulture), false),
        float v => new FloatLiteral(v),
        double v => new DoubleLiteral(v),
        bool v => new BoolLiteral(v),
        _ => throw new NotSupportedException($"Constant '{value}' is not supported.")
    };

    private Expression ProcessLiteral(
        ILiteralOperation literalOperation)
    {
        var constantValue = literalOperation.ConstantValue;
        if(!constantValue.HasValue) throw new NotSupportedException("A literal without a constant value is not supported.");

        switch (constantValue.Value)
        {
            case short value:
                return new IntLiteral(value.ToString(CultureInfo.InvariantCulture), true, 16);
            case ushort value:
                return new IntLiteral(value.ToString(CultureInfo.InvariantCulture), false, 16);
            case int value:
                return new IntLiteral(value.ToString(CultureInfo.InvariantCulture), true);
            case uint value:
                return new IntLiteral(value.ToString(CultureInfo.InvariantCulture), false);
            case float value:
                return new FloatLiteral(value);
            case double value:
                return new DoubleLiteral(value);
            case bool value:
                return new BoolLiteral(value);
        }
        
        throw new NotSupportedException(
            $"Literal type '{literalOperation.Type?.ToDisplayString()}' is not supported.");
    }
    
    private Storage GetStorage(
            ISymbol symbol,
            Dictionary<ISymbol, Storage> inputs,
            Dictionary<ISymbol, Storage> outputs)
        {
            if (_locals.TryGetValue(symbol, out var local) ||
                inputs.TryGetValue(symbol, out local) ||
                outputs.TryGetValue(symbol, out local))
            {
                return local;
            }
            
            throw new InvalidOperationException(
                $"Storage for symbol '{symbol.ToDisplayString()}' was not found.");
        }
    
    /// <summary>Lo que hace falta de un símbolo para crear su Storage: un tipo y un nombre.</summary>
    private readonly record struct StorageSource(ITypeSymbol Type, string Name, RefKind RefKind = RefKind.None)
    {
        public string ToDisplayString() => Name;
    }

    private Storage CreateLocalStorage(
        ILocalSymbol symbol, 
        Compilation compilation, 
        Stage stage) =>
        CreateStorageFor(new StorageSource(symbol.Type, symbol.Name, symbol.RefKind), compilation, stage);

    /// <summary>Variable temporal con nombre único, del tipo C# indicado (escalar, vector o struct).</summary>
    private Storage CreateTemporary(ITypeSymbol type, string prefix, Compilation compilation, Stage stage)
    {
        Storage storage = CreateStorageFor(new StorageSource(type, UniqueLocalName(prefix)), compilation, stage);

        if (storage is IRTypes.Array)
        {
            throw new NotSupportedException(
                $"An expression of array type '{type.ToDisplayString()}' cannot be used here.");
        }

        return storage;
    }

    private Storage CreateStorageFor(
        StorageSource symbol, 
        Compilation compilation, 
        Stage stage)
    {
        if (symbol.RefKind != RefKind.None)
        {
            throw new NotSupportedException(
                $"Ref local '{symbol.Name}' is not supported.");
        }

        Storage? storage = null;
        var storageKind = StorageKind.Local;
        switch (ShaderProcessor.SpecialOf(symbol.Type))
        {
            case ShaderProcessor.HalfSpecial:
                storage = new IRTypes.Half(symbol.Name, storageKind, null);
                break;
            case SpecialType.System_Int16:
                storage = new IRTypes.Int(symbol.Name, storageKind, null) { Bits = 16, Signed = true };
                break;
            case SpecialType.System_UInt16:
                storage = new IRTypes.Int(symbol.Name, storageKind, null) { Bits = 16, Signed = false };
                break;
            case SpecialType.System_Int32:
                storage = new IRTypes.Int(symbol.Name, storageKind, null)
                {
                    Bits = 32,
                    Signed = true
                };
                break;
            case SpecialType.System_UInt32:
                storage = new IRTypes.Int(symbol.Name, storageKind, null)
                {
                    Bits = 32,
                    Signed = false
                };
                break;
            case SpecialType.System_Double:
                storage = new IRTypes.Double(symbol.Name, storageKind, null)
                {
                };
                break;
            case SpecialType.System_Single:
                storage = new IRTypes.Float(symbol.Name, storageKind, null)
                {
                };
                break;
            case SpecialType.System_Boolean:
                storage = new IRTypes.Bool(symbol.Name, storageKind, null)
                {
                };
                break;
        }

        if(storage is not null)
            return storage;

        if (symbol.Type is IArrayTypeSymbol arrayType)
        {
            if (arrayType.Rank != 1)
            {
                throw new NotSupportedException(
                    $"Multi-dimensional array '{symbol.Name}' is not supported.");
            }

            if (arrayType.ElementType is IArrayTypeSymbol)
            {
                throw new NotSupportedException(
                    $"Array of arrays '{symbol.Name}' is not supported; use a flat array.");
            }

            // Escalares directamente; vectores y structs con el mismo camino que cualquier local.
            Storage element = CreateScalarStorage(arrayType.ElementType, "element", storageKind)
                ?? CreateStorageFor(new StorageSource(arrayType.ElementType, "element"), compilation, stage);

            return new IRTypes.Array(symbol.Name, storageKind, null)
            {
                ElementType = element,
                Length = null
            };
        }
        
        var type = symbol.Type;

       
        if (storage is null)
        {
            var attributes = type.GetAttributes();

            var attribute =
                attributes
                    .FirstOrDefault(x => x.AttributeClass?.ToDisplayString() == typeof(VectorAttribute).FullName);
            if (attribute is not null)
            {
                var members = type.GetMembers();
                
                Dictionary<int, string> components = new Dictionary<int, string>();
                ITypeSymbol? componentsType = null;
                foreach (var memberInfo in members)
                {
                    if (memberInfo.IsStatic || memberInfo.IsImplicitlyDeclared) continue;
                    if (memberInfo is IPropertySymbol { IsIndexer: true }) continue;
                    ITypeSymbol? memberType = memberInfo switch
                    {
                        IFieldSymbol fieldSymbol => fieldSymbol.Type,
                        IPropertySymbol propertySymbol => propertySymbol.Type,
                        _ => null
                    };

                    
                    if(memberType is null) continue;
                    var memberAttributes = memberInfo.GetAttributes()
                        .FirstOrDefault(x => 
                            x.AttributeClass?.ToDisplayString() == typeof(VectorComponentAttribute).FullName);
                    
                    if(memberAttributes is null) continue;
                    if (componentsType == null)
                    {
                        componentsType = memberType;
                    }

                    if (!SymbolEqualityComparer.Default.Equals(componentsType, memberType))
                    {
                        throw new InconsistentVectorComponentTypeException(componentsType.ToDisplayString(), memberType.ToDisplayString());
                    }

                    string value = ShaderProcessor.GetComponentInitialValue(memberInfo, compilation);
                    ShaderProcessor.AddVectorComponent(components, type, memberInfo, (int)memberAttributes.ConstructorArguments[0].Value!, value);
                }

                ShaderProcessor.ValidateVectorComponents(components, type);
                components = components.OrderBy(x => x.Key).ToDictionary();
                
                IRTypes.VectorComponentsType vectorComponentsType = (componentsType is null ? (SpecialType?)null : ShaderProcessor.SpecialOf(componentsType)) switch
                {
                    SpecialType.System_Int32 => IRTypes.VectorComponentsType.Int,
                    SpecialType.System_UInt32 => IRTypes.VectorComponentsType.Uint,
                    SpecialType.System_Single => IRTypes.VectorComponentsType.Float,
                    SpecialType.System_Double => IRTypes.VectorComponentsType.Double,
                    SpecialType.System_Boolean => IRTypes.VectorComponentsType.Bool,
                    ShaderProcessor.HalfSpecial => IRTypes.VectorComponentsType.Half,
                    _ => throw new VectorComponentTypeNotValidException(
                        componentsType?.ToDisplayString() ?? "<missing>")
                };
                
                Expression ComponentValueToExpression(string value)
                {
                    Expression? exp = null;

                    if (!string.IsNullOrWhiteSpace(value))
                        return vectorComponentsType switch
                        {
                            IRTypes.VectorComponentsType.Float =>
                                new FloatLiteral(float.Parse(value, CultureInfo.InvariantCulture)),
                            IRTypes.VectorComponentsType.Int =>
                                new IntLiteral(value, true),
                            IRTypes.VectorComponentsType.Uint =>
                                new IntLiteral(value, false),
                            IRTypes.VectorComponentsType.Double =>
                                new DoubleLiteral(double.Parse(value, CultureInfo.InvariantCulture)),
                            IRTypes.VectorComponentsType.Half =>
                                new HalfLiteral(float.Parse(value, CultureInfo.InvariantCulture)),
                            IRTypes.VectorComponentsType.Bool =>
                                new BoolLiteral(bool.Parse(value)),
                            _ => throw new NotSupportedException(
                                $"Unsupported vector component type '{vectorComponentsType}'.")
                        };

                    return vectorComponentsType switch
                    {
                        IRTypes.VectorComponentsType.Float => new FloatLiteral(0f),
                        IRTypes.VectorComponentsType.Int => new IntLiteral("0", true),
                        IRTypes.VectorComponentsType.Uint => new IntLiteral("0", false),
                        IRTypes.VectorComponentsType.Double => new DoubleLiteral(0d),
                        IRTypes.VectorComponentsType.Half => new HalfLiteral(0f),
                        IRTypes.VectorComponentsType.Bool => new BoolLiteral(false),
                        _ => throw new NotSupportedException(
                            $"Unsupported vector component type '{vectorComponentsType}'.")
                    };
                }
                        
                Storage vector = new IRTypes.Vector(symbol.Name, storageKind, null)
                {
                    ComponentsDefaultValues = [.. components.Select(x => ComponentValueToExpression(x.Value))],
                    ComponentsType = vectorComponentsType,
                    ComponentsLength = components.Count,
                    ComponentNames = ShaderProcessor.GetVectorComponentNames(type)
                };

                storage = vector;
            }    

            storage ??= ShaderProcessor.TryCreateMatrix(type, symbol.Name, storageKind, null);
        }
        
        if (storage is null && type is INamedTypeSymbol { TypeKind: TypeKind.Struct } structType)
        {
            var properties = new List<Storage>();

            foreach (ISymbol member in ShaderProcessor.StructMembers(structType))
            {
                if (member.IsStatic || (member.IsImplicitlyDeclared && !structType.IsTupleType))
                {
                    continue;
                }

                if (member is IPropertySymbol { IsIndexer: true })
                {
                    continue;
                }

                if (member is not IFieldSymbol && member is not IPropertySymbol)
                {
                    continue;
                }

                Storage? strg = null;
                strg = ShaderProcessor.GetStorage(member, strg, null, compilation, stage, true);
                properties.Add(strg);
            }
            
            string typeName = structType.OriginalDefinition.Name;
            if (structType.IsGenericType)
            {
                string genericArgs = string.Join("_",
                    structType.TypeArguments.Select(t => t.Name));

                typeName = $"{typeName}_{genericArgs}";
            }

            typeName = ShaderProcessor.UniqueStructTypeName(structType, typeName);

            storage = new IRTypes.CustomStruct(symbol.Name, storageKind, null)
            {
                Properties = properties,
                TypeName = typeName
            };
        }

        return storage ?? throw new NotSupportedException(
            $"Type '{type.ToDisplayString()}' used by '{symbol.ToDisplayString()}' is not supported as shader local variable.");
    }

        
    private static BinaryOperator GetBinaryOperator(
        BinaryOperatorKind operatorKind,
        bool booleanOperands = false)
    {
        return operatorKind switch
        {
            // En bool, & | ^ son lógicos y evalúan ambos lados (igual que OpLogicalAnd/Or).
            BinaryOperatorKind.And => booleanOperands ? BinaryOperator.LogicalAnd : BinaryOperator.BitwiseAnd,
            BinaryOperatorKind.Or => booleanOperands ? BinaryOperator.LogicalOr : BinaryOperator.BitwiseOr,
            BinaryOperatorKind.ExclusiveOr => booleanOperands ? BinaryOperator.NotEqual : BinaryOperator.BitwiseXor,
            BinaryOperatorKind.LeftShift => BinaryOperator.ShiftLeft,
            BinaryOperatorKind.RightShift => BinaryOperator.ShiftRight,
            BinaryOperatorKind.Add => BinaryOperator.Add,
            BinaryOperatorKind.Subtract => BinaryOperator.Subtract,
            BinaryOperatorKind.Multiply => BinaryOperator.Multiply,
            BinaryOperatorKind.Divide => BinaryOperator.Divide,
            BinaryOperatorKind.Remainder => BinaryOperator.Remainder,
            BinaryOperatorKind.ConditionalAnd => BinaryOperator.LogicalAnd,
            BinaryOperatorKind.ConditionalOr  => BinaryOperator.LogicalOr,
            BinaryOperatorKind.Equals             => BinaryOperator.Equal,
            BinaryOperatorKind.NotEquals          => BinaryOperator.NotEqual,
            BinaryOperatorKind.LessThan           => BinaryOperator.Less,
            BinaryOperatorKind.LessThanOrEqual    => BinaryOperator.LessEqual,
            BinaryOperatorKind.GreaterThan        => BinaryOperator.Greater,
            BinaryOperatorKind.GreaterThanOrEqual => BinaryOperator.GreaterEqual,
            _ => throw new NotSupportedException(
                $"The binary operator '{operatorKind}' is not supported.")
        };
    }
    
    /// <summary>
    /// Procesa el destino de una asignación evaluando una sola vez los índices con efectos secundarios:
    /// `arr[F()] += 1` llama a F una vez, no dos.
    /// </summary>
    private Expression ProcessAssignableTarget(
        IOperation target,
        List<Statement> prelude,
        Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs,
        Compilation compilation,
        Stage stage)
    {
        switch (target)
        {
            case IInstanceReferenceOperation:
                return new StorageReference(ThisStorage
                                            ?? throw new NotSupportedException("'this' solo existe dentro de un constructor."));

            // Un campo del propio shader (buffer, uniform, variable de interfaz) no es un campo de 'this' dentro de un
            // constructor: se resuelve igual que al leerlo. Sin esto, `Buffer[i] += 1` y `Datos.Lista[i].X++` fallaban.
            case IFieldReferenceOperation { Instance: IInstanceReferenceOperation } shaderField when ThisStorage is null:
                return ProcessExpression(shaderField, inputs, outputs, compilation, stage)
                       ?? throw new NotSupportedException("The assignment target did not produce an expression.");

            // StructuredBuffer<T>[i], RWStructuredBuffer<T>[i], List<T>[i]: el elemento del array Items del buffer.
            case IPropertyReferenceOperation { Instance: { } bufferInstance, Property.IsIndexer: true } bufferElement
                when ShaderProcessor.IsBufferWrapper(bufferElement.Property.ContainingType):
            {
                Expression buffer = ProcessAssignableTarget(bufferInstance, prelude, inputs, outputs, compilation, stage);
                Expression items = buffer is StorageStructPropertyReference { PropertyName: "Items" }
                    ? buffer
                    : new StorageStructPropertyReference(buffer, "Items");

                IOperation indexOperation = bufferElement.Arguments.Single().Value;
                return new StorageArrayElementReference(items, StableIndex(indexOperation, prelude, inputs, outputs, compilation, stage));
            }

            case IParenthesizedOperation parenthesized:
                return ProcessAssignableTarget(parenthesized.Operand, prelude, inputs, outputs, compilation, stage);

            case IFieldReferenceOperation { Instance: not null } field:
                return new StorageStructPropertyReference(
                    ProcessAssignableTarget(field.Instance, prelude, inputs, outputs, compilation, stage),
                    FieldName(field.Field));

            case IPropertyReferenceOperation { Instance: not null } property:
                return new StorageStructPropertyReference(
                    ProcessAssignableTarget(property.Instance, prelude, inputs, outputs, compilation, stage),
                    property.Property.Name);

            case IArrayElementReferenceOperation { Indices.Length: 1 } element:
            {
                Expression array = ProcessAssignableTarget(
                    element.ArrayReference, prelude, inputs, outputs, compilation, stage);

                ValidateArrayIndex(element.Indices[0], array);

                return new StorageArrayElementReference(
                    array, StableIndex(element.Indices[0], prelude, inputs, outputs, compilation, stage));
            }

            default:
                return ProcessExpression(target, inputs, outputs, compilation, stage)
                    ?? throw new NotSupportedException("The assignment target did not produce an expression.");
        }
    }

    /// <summary>El índice de un elemento; si tiene efectos secundarios se guarda en un temporal para evaluarlo una sola vez.</summary>
    private Expression StableIndex(
        IOperation indexOperation,
        List<Statement> prelude,
        Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs,
        Compilation compilation,
        Stage stage)
    {
        Expression index = ProcessExpression(indexOperation, inputs, outputs, compilation, stage)
            ?? throw new NotSupportedException("The array index did not produce an expression.");

        if (!HasSideEffects(index))
        {
            return index;
        }

        bool signed = indexOperation.Type?.SpecialType switch
        {
            SpecialType.System_Int32 => true,
            SpecialType.System_UInt32 => false,
            _ => throw new NotSupportedException("Array indices must be int or uint.")
        };

        Storage temporary = new IRTypes.Int(UniqueLocalName("__index"), StorageKind.Local, null)
        {
            Bits = 32,
            Signed = signed
        };

        prelude.Add(new VariableDeclaration(temporary, index));
        return new StorageReference(temporary);
    }

    /// <summary>¿Contiene la expresión sentencias con efectos reales (++, --, ?:)? Las llamadas no cuentan: son puras.</summary>
    private static bool ContainsSequence(Expression expression) => expression switch
    {
        SequenceExpression => true,
        BinaryExpression binary => ContainsSequence(binary.Left) || ContainsSequence(binary.Right),
        UnaryExpression unary => ContainsSequence(unary.Operand),
        NumericConversion conversion => ContainsSequence(conversion.Operand),
        StorageArrayElementReference element => ContainsSequence(element.ArrayReference) || ContainsSequence(element.Index),
        StorageStructPropertyReference property => ContainsSequence(property.Reference),
        FunctionCallExpression call => call.Arguments.Any(ContainsSequence),
        IntrinsicCallExpression intrinsic => intrinsic.Arguments.Any(ContainsSequence),
        VectorExpression vector => vector.Values.Any(ContainsSequence),
        MatrixExpression matrix => matrix.Columns.Any(ContainsSequence),
        _ => false
    };

    private Expression ProcessConditionalExpression(
        IConditionalOperation operation,
        Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs,
        Compilation compilation,
        Stage stage)
    {
        Expression condition = ProcessExpression(operation.Condition, inputs, outputs, compilation, stage)
            ?? throw new NotSupportedException("The condition did not produce an expression.");
        Expression whenTrue = ProcessExpression(operation.WhenTrue, inputs, outputs, compilation, stage)
            ?? throw new NotSupportedException("The true branch did not produce an expression.");
        Expression whenFalse = ProcessExpression(operation.WhenFalse!, inputs, outputs, compilation, stage)
            ?? throw new NotSupportedException("The false branch did not produce an expression.");

        Storage result = CreateTemporary(
            operation.Type ?? throw new NotSupportedException("The conditional expression has no type."),
            "__select", compilation, stage);
        var resultReference = new StorageReference(result);

        // Solo se evalúa la rama elegida, como en C#.
        return new SequenceExpression(
            [
                new VariableDeclaration(result, null),
                new If(
                    condition,
                    new Assignment(resultReference, whenTrue),
                    new Assignment(resultReference, whenFalse))
            ],
            resultReference);
    }

    private Expression BuildIncrementedValue(
        IIncrementOrDecrementOperation operation,
        Expression current,
        Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs,
        Compilation compilation,
        Stage stage)
    {
        // `operator ++` / `operator --` del usuario: se llama a la función que Roslyn resolvió.
        if (operation.OperatorMethod is { MethodKind: MethodKind.UserDefinedOperator } userOperator)
        {
            var (functionId, arguments) = ProcessMethodCall(
                userOperator, [], inputs, outputs, compilation, stage,
                preparedArguments: [current]);

            return new FunctionCallExpression(functionId, arguments);
        }

        Expression one = operation.Target.Type?.SpecialType switch
        {
            SpecialType.System_Int32 => new IntLiteral("1", true),
            SpecialType.System_UInt32 => new IntLiteral("1", false),
            SpecialType.System_Single => new FloatLiteral(1f),
            SpecialType.System_Double => new DoubleLiteral(1d),
            _ => throw new NotSupportedException(
                $"Increment of '{operation.Target.Type}' is not supported.")
        };

        return new BinaryExpression(
            operation.Kind == OperationKind.Increment ? BinaryOperator.Add : BinaryOperator.Subtract,
            current,
            one);
    }

    /// <summary>
    /// `i++` / `++i` usados como valor. El prefijo produce el valor nuevo, el sufijo el anterior;
    /// el destino se evalúa una sola vez.
    /// </summary>
    private Expression ProcessIncrementExpression(
        IIncrementOrDecrementOperation operation,
        Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs,
        Compilation compilation,
        Stage stage)
    {
        var prelude = new List<Statement>();
        Expression target = ProcessAssignableTarget(operation.Target, prelude, inputs, outputs, compilation, stage);

        if (operation.IsPostfix)
        {
            Storage previous = CreateTemporary(
                operation.Target.Type ?? throw new NotSupportedException("The increment target has no type."),
                "__old", compilation, stage);
            var previousReference = new StorageReference(previous);

            prelude.Add(new VariableDeclaration(previous, target));
            prelude.Add(new Assignment(
                target,
                BuildIncrementedValue(operation, previousReference, inputs, outputs, compilation, stage)));

            return new SequenceExpression(prelude, previousReference);
        }

        prelude.Add(new Assignment(
            target,
            BuildIncrementedValue(operation, target, inputs, outputs, compilation, stage)));

        return new SequenceExpression(prelude, target);
    }

    private static bool HasSideEffects(Expression expression) => expression switch
    {
        FunctionCallExpression => true,
        SequenceExpression => true,
        IntrinsicCallExpression intrinsic => intrinsic.Intrinsic.ToString().StartsWith("Atomic") || intrinsic.Arguments.Any(HasSideEffects),
        BinaryExpression binary => HasSideEffects(binary.Left) || HasSideEffects(binary.Right),
        UnaryExpression unary => HasSideEffects(unary.Operand),
        NumericConversion conversion => HasSideEffects(conversion.Operand),
        StorageArrayElementReference element => HasSideEffects(element.ArrayReference) || HasSideEffects(element.Index),
        StorageStructPropertyReference property => HasSideEffects(property.Reference),
        _ => false
    };

    private static ScalarType? TryGetScalarType(ITypeSymbol? type) => type?.SpecialType switch
    {
        SpecialType.System_Int32 => ScalarType.Int32,
        SpecialType.System_UInt32 => ScalarType.UInt32,
        SpecialType.System_Int16 => ScalarType.Int16,
        SpecialType.System_UInt16 => ScalarType.UInt16,
        SpecialType.System_Single => ScalarType.Float32,
        SpecialType.System_Double => ScalarType.Float64,
        _ => null
    };

    /// <summary>Convierte entre escalares numéricos distintos; devuelve la misma expresión si no hace falta.</summary>
    private static Expression ConvertScalar(Expression operand, ITypeSymbol? from, ITypeSymbol? to)
    {
        ScalarType? source = TryGetScalarType(from);
        ScalarType? target = TryGetScalarType(to);

        return source is not null && target is not null && source != target
            ? new NumericConversion(operand, target.Value)
            : operand;
    }

    private static Storage? CreateScalarStorage(ITypeSymbol type, string name, StorageKind kind)
{
    return ShaderProcessor.SpecialOf(type) switch
    {
        ShaderProcessor.HalfSpecial => new IRTypes.Half(name, kind, null),
        SpecialType.System_Int16 => new IRTypes.Int(name, kind, null) { Bits = 16, Signed = true },
        SpecialType.System_UInt16 => new IRTypes.Int(name, kind, null) { Bits = 16, Signed = false },
        SpecialType.System_Int32 => new IRTypes.Int(name, kind, null) { Bits = 32, Signed = true },
        SpecialType.System_UInt32 => new IRTypes.Int(name, kind, null) { Bits = 32, Signed = false },
        SpecialType.System_Single => new IRTypes.Float(name, kind, null),
        SpecialType.System_Double => new IRTypes.Double(name, kind, null),
        SpecialType.System_Boolean => new IRTypes.Bool(name, kind, null),
        _ => null
    };
}

/// <summary>`array.Length` es la longitud fija del array local: se emite como constante entera.</summary>
private Expression ProcessArrayLength(
    IPropertyReferenceOperation operation,
    Dictionary<ISymbol, Storage> inputs,
    Dictionary<ISymbol, Storage> outputs,
    Compilation compilation,
    Stage stage)
{
    Expression array = ProcessExpression(operation.Instance!, inputs, outputs, compilation, stage)
        ?? throw new NotSupportedException("The array reference did not produce an expression.");

    if (ResolveStorage(array) is IRTypes.Array { Length: { } length })
    {
        return new IntLiteral(length.ToString(CultureInfo.InvariantCulture), true);
    }

    // Array sin tamaño de un storage buffer: su longitud se calcula en la GPU.
    if (array is StorageStructPropertyReference runtimeArray && ResolveStorage(array) is IRTypes.Array { Length: null })
    {
        return new RuntimeArrayLength(runtimeArray);
    }

    throw new NotSupportedException("'Length' is only supported on local arrays with a known length.");
}

/// <summary>
/// El índice debe ser int o uint y, si es constante, caer dentro del array: así el error
/// aparece con su nombre y no como un SPIR-V inválido más adelante.
/// </summary>
private static void ValidateArrayIndex(IOperation indexOperation, Expression array)
{
    if (indexOperation.Type?.SpecialType is not (SpecialType.System_Int32 or SpecialType.System_UInt32))
    {
        throw new NotSupportedException("Array indices must be int or uint.");
    }

    if (indexOperation.ConstantValue is not { HasValue: true, Value: { } constant })
    {
        return;
    }

    long value = Convert.ToInt64(constant, CultureInfo.InvariantCulture);

    if (value < 0)
    {
        throw new NotSupportedException($"Array index {value} is negative.");
    }

    if (array is StorageReference { Storage: IRTypes.Array { Length: { } length } } && value >= length)
    {
        throw new NotSupportedException(
            $"Array index {value} is out of range for an array of length {length}.");
    }
}

private void ProcessLocalArrayDeclaration(
    ILocalSymbol symbol,
    IRTypes.Array arrayStorage,
    IVariableInitializerOperation? initializerOperation,
    Dictionary<ISymbol, Storage> inputs,
    Dictionary<ISymbol, Storage> outputs,
    Compilation compilation,
    Stage stage,
    List<Statement> statements)
{
    if (initializerOperation?.Value is not IArrayCreationOperation creation)
    {
        throw new NotSupportedException(
            $"Array '{symbol.Name}' must be initialized with 'new T[N]' or 'new T[] {{ ... }}'.");
    }

    if (creation.DimensionSizes.Length != 1 ||
        creation.DimensionSizes[0].ConstantValue is not { HasValue: true, Value: int size } ||
        size <= 0)
    {
        throw new NotSupportedException(
            $"The length of array '{symbol.Name}' must be a positive compile-time constant.");
    }

    Storage storage = arrayStorage with { Length = (uint)size };
    _locals.Add(symbol, storage);

    // Sin inicializador explícito, el emisor la deja a cero (como C#).
    statements.Add(new VariableDeclaration(storage, null));

    if (creation.Initializer is null)
    {
        return;
    }

    for (int index = 0; index < creation.Initializer.ElementValues.Length; index++)
    {
        Expression value = ProcessExpression(
                               creation.Initializer.ElementValues[index], inputs, outputs, compilation, stage)
                           ?? throw new NotSupportedException("An array element did not produce an expression.");

        statements.Add(new Assignment(
            new StorageArrayElementReference(
                new StorageReference(storage),
                new IntLiteral(index.ToString(CultureInfo.InvariantCulture), true)),
            value));
    }
}

private int _switchDepth;
    private int _switchCounter;

    public void ProcessSwitchOperation(ISwitchOperation operation, Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs, Compilation compilation,
        Stage stage, out Statement? statement)
    {
        ITypeSymbol selectorType = operation.Value.Type
                                   ?? throw new NotSupportedException("The switch value has no type.");
        Expression selector = ProcessExpression(operation.Value, inputs, outputs, compilation, stage)
                              ?? throw new NotSupportedException("The switch value did not produce an expression.");

        var prelude = new List<Statement>();
        var cases = operation.Cases.Select(section => section.Clauses).ToList();

        Expression switchOn;
        var labels = new List<(List<long> Values, bool IsDefault)>();

        if (TryDirectLabels(selectorType, cases.Select(c => c.Cast<IOperation>().ToList()).ToList(), out var direct))
        {
            switchOn = ToSwitchInt(selector, selectorType);
            labels = direct;
        }
        else
        {
            Storage value = DeclareSwitchValue(selectorType, selector, prelude, compilation, stage);
            Storage caseIndex = DeclareCaseIndex(prelude);

            var conditions = new List<(int Section, Expression Condition)>();
            for (int i = 0; i < cases.Count; i++)
            {
                bool isDefault = false;
                Expression? condition = null;
                foreach (ICaseClauseOperation clause in cases[i])
                {
                    if (clause is IDefaultCaseClauseOperation)
                    {
                        isDefault = true;
                        continue;
                    }

                    Expression clauseCondition = ClauseCondition(clause, new StorageReference(value), inputs, outputs, compilation, stage);
                    condition = condition is null ? clauseCondition : new BinaryExpression(BinaryOperator.LogicalOr, condition, clauseCondition);
                }

                if (condition is not null) conditions.Add((i, condition));
                labels.Add((condition is null ? [] : [i], isDefault));
            }

            prelude.Add(BuildCaseSelection(caseIndex, conditions));
            switchOn = new StorageReference(caseIndex);
        }

        var sections = new List<SwitchSection>();
        _switchDepth++;
        try
        {
            for (int i = 0; i < operation.Cases.Length; i++)
            {
                var body = new List<Statement>();
                foreach (IOperation inner in operation.Cases[i].Body)
                {
                    ProcessStatement(inner, inputs, outputs, compilation, stage, out Statement? processed);
                    if (processed is not null) body.Add(processed);
                }

                sections.Add(new SwitchSection(labels[i].Values, labels[i].IsDefault, new Block(body)));
            }
        }
        finally
        {
            _switchDepth--;
        }

        prelude.Add(new Switch(switchOn, sections));
        statement = new Block(prelude);
    }

    /// <summary><c>x switch { 1 => a, &gt; 5 => b, _ => c }</c>: una variable temporal recibe el valor del brazo elegido.</summary>
    private Expression ProcessSwitchExpression(
        ISwitchExpressionOperation operation,
        Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs,
        Compilation compilation,
        Stage stage)
    {
        ITypeSymbol selectorType = operation.Value.Type
                                   ?? throw new NotSupportedException("The switch value has no type.");
        ITypeSymbol resultType = operation.Type
                                 ?? throw new NotSupportedException("The switch expression has no type.");
        Expression selector = ProcessExpression(operation.Value, inputs, outputs, compilation, stage)
                              ?? throw new NotSupportedException("The switch value did not produce an expression.");

        var prelude = new List<Statement>();
        Storage result = CreateTemporary(resultType, "__switch_result", compilation, stage);
        prelude.Add(new VariableDeclaration(result, null));
        var resultReference = new StorageReference(result);

        Storage value = DeclareSwitchValue(selectorType, selector, prelude, compilation, stage);
        Storage caseIndex = DeclareCaseIndex(prelude);

        var conditions = new List<(int Section, Expression Condition)>();
        var sections = new List<SwitchSection>();
        for (int i = 0; i < operation.Arms.Length; i++)
        {
            ISwitchExpressionArmOperation arm = operation.Arms[i];
            bool isDefault = arm.Pattern is IDiscardPatternOperation && arm.Guard is null;

            if (!isDefault)
            {
                Expression condition = PatternCondition(arm.Pattern, new StorageReference(value), inputs, outputs, compilation, stage);
                if (arm.Guard is not null)
                {
                    Expression guard = ProcessExpression(arm.Guard, inputs, outputs, compilation, stage)
                                       ?? throw new NotSupportedException("The 'when' guard did not produce an expression.");
                    condition = new BinaryExpression(BinaryOperator.LogicalAnd, condition, guard);
                }

                conditions.Add((i, condition));
            }

            Expression armValue = ProcessExpression(arm.Value, inputs, outputs, compilation, stage)
                                  ?? throw new NotSupportedException("A switch arm did not produce an expression.");
            sections.Add(new SwitchSection(isDefault ? [] : [i], isDefault,
                new Block([new Assignment(resultReference, armValue), new Break()])));

            if (isDefault) break; // Los brazos después de '_' no se alcanzan nunca.
        }

        prelude.Add(BuildCaseSelection(caseIndex, conditions));
        prelude.Add(new Switch(new StorageReference(caseIndex), sections));
        return new SequenceExpression(prelude, resultReference);
    }

    private Storage DeclareSwitchValue(ITypeSymbol type, Expression selector, List<Statement> prelude, Compilation compilation, Stage stage)
    {
        Storage value = CreateTemporary(type, "__switch_value", compilation, stage);
        prelude.Add(new VariableDeclaration(value, selector));
        return value;
    }

    private Storage DeclareCaseIndex(List<Statement> prelude)
    {
        Storage caseIndex = new IRTypes.Int(UniqueLocalName($"__switch_case_{_switchCounter++}"), StorageKind.Local, null)
        {
            Bits = 32,
            Signed = true
        };
        prelude.Add(new VariableDeclaration(caseIndex, new IntLiteral("-1", true)));
        return caseIndex;
    }

    /// <summary>if (c0) case = 0; else if (c1) case = 1; ... — el primer caso que se cumple gana, como en C#.</summary>
    private static Statement BuildCaseSelection(Storage caseIndex, List<(int Section, Expression Condition)> conditions)
    {
        Statement? chain = null;
        for (int i = conditions.Count - 1; i >= 0; i--)
        {
            var assign = new Assignment(new StorageReference(caseIndex),
                new IntLiteral(conditions[i].Section.ToString(CultureInfo.InvariantCulture), true));
            chain = new If(conditions[i].Condition, assign, chain);
        }

        return chain ?? new Block([]);
    }

    private Expression ClauseCondition(ICaseClauseOperation clause, Expression value,
        Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        switch (clause)
        {
            case ISingleValueCaseClauseOperation single:
            {
                Expression constant = ProcessExpression(single.Value, inputs, outputs, compilation, stage)
                                      ?? throw new NotSupportedException("A case value did not produce an expression.");
                return new BinaryExpression(BinaryOperator.Equal, value, constant);
            }
            case IPatternCaseClauseOperation pattern:
            {
                Expression condition = PatternCondition(pattern.Pattern, value, inputs, outputs, compilation, stage);
                if (pattern.Guard is null) return condition;
                Expression guard = ProcessExpression(pattern.Guard, inputs, outputs, compilation, stage)
                                   ?? throw new NotSupportedException("The 'when' guard did not produce an expression.");
                return new BinaryExpression(BinaryOperator.LogicalAnd, condition, guard);
            }
            default:
                throw new NotSupportedException($"The case clause '{clause.CaseKind}' is not supported.");
        }
    }

    /// <summary>La condición de un patrón: constantes, relacionales, and/or/not y descarte.</summary>
    private Expression PatternCondition(IPatternOperation pattern, Expression value,
        Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        switch (pattern)
        {
            case IDiscardPatternOperation:
                return new BoolLiteral(true);
            case IConstantPatternOperation constant:
                return new BinaryExpression(BinaryOperator.Equal, value,
                    ProcessExpression(constant.Value, inputs, outputs, compilation, stage)
                    ?? throw new NotSupportedException("A pattern constant did not produce an expression."));
            case IRelationalPatternOperation relational:
            {
                BinaryOperator op = relational.OperatorKind switch
                {
                    BinaryOperatorKind.LessThan => BinaryOperator.Less,
                    BinaryOperatorKind.LessThanOrEqual => BinaryOperator.LessEqual,
                    BinaryOperatorKind.GreaterThan => BinaryOperator.Greater,
                    BinaryOperatorKind.GreaterThanOrEqual => BinaryOperator.GreaterEqual,
                    _ => throw new NotSupportedException($"The relational pattern '{relational.OperatorKind}' is not supported.")
                };
                return new BinaryExpression(op, value,
                    ProcessExpression(relational.Value, inputs, outputs, compilation, stage)
                    ?? throw new NotSupportedException("A pattern value did not produce an expression."));
            }
            case IBinaryPatternOperation binary:
                return new BinaryExpression(
                    binary.OperatorKind == BinaryOperatorKind.And ? BinaryOperator.LogicalAnd : BinaryOperator.LogicalOr,
                    PatternCondition(binary.LeftPattern, value, inputs, outputs, compilation, stage),
                    PatternCondition(binary.RightPattern, value, inputs, outputs, compilation, stage));
            case INegatedPatternOperation negated:
                return new UnaryExpression(UnaryOperator.LogicalNot,
                    PatternCondition(negated.Pattern, value, inputs, outputs, compilation, stage));
            default:
                throw new NotSupportedException($"The pattern '{pattern.Kind}' is not supported in a shader.");
        }
    }

    /// <summary>Switch directo: selector entero y todos los casos son constantes (o default).</summary>
    private static bool TryDirectLabels(ITypeSymbol selectorType, List<List<IOperation>> sections,
        out List<(List<long> Values, bool IsDefault)> labels)
    {
        labels = [];
        if (selectorType.SpecialType is not (SpecialType.System_Int32 or SpecialType.System_UInt32 or
            SpecialType.System_Int16 or SpecialType.System_UInt16)) return false;

        foreach (List<IOperation> clauses in sections)
        {
            var values = new List<long>();
            bool isDefault = false;
            foreach (IOperation clause in clauses)
            {
                switch (clause)
                {
                    case IDefaultCaseClauseOperation:
                        isDefault = true;
                        break;
                    case ISingleValueCaseClauseOperation { Value.ConstantValue: { HasValue: true, Value: { } constant } }:
                        values.Add(Convert.ToInt64(constant, CultureInfo.InvariantCulture));
                        break;
                    case IPatternCaseClauseOperation { Guard: null, Pattern: IConstantPatternOperation { Value.ConstantValue: { HasValue: true, Value: { } patternConstant } } }:
                        values.Add(Convert.ToInt64(patternConstant, CultureInfo.InvariantCulture));
                        break;
                    default:
                        return false;
                }
            }

            labels.Add((values, isDefault));
        }

        return true;
    }

    /// <summary>OpSwitch trabaja sobre el entero de 32 bits: short y ushort se amplían.</summary>
    private static Expression ToSwitchInt(Expression selector, ITypeSymbol type) => type.SpecialType switch
    {
        SpecialType.System_Int16 => new NumericConversion(selector, ScalarType.Int32),
        SpecialType.System_UInt16 => new NumericConversion(selector, ScalarType.UInt32),
        _ => selector
    };
    
    
    internal static string FieldName(IFieldSymbol field) => field.CorrespondingTupleField?.Name ?? field.Name;

    private Expression ProcessTupleExpression(ITupleOperation tuple, Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        ITypeSymbol type = tuple.Type ?? throw new NotSupportedException("The tuple has no type.");
        var structure = ShaderProcessor.GetStorage(type, type.Name, null, StorageKind.Local, compilation, stage) as IRTypes.CustomStruct
                        ?? throw new NotSupportedException($"The tuple type '{type}' is not supported.");

        var values = new List<Expression>(tuple.Elements.Length);
        foreach (IOperation element in tuple.Elements)
        {
            values.Add(ProcessExpression(element, inputs, outputs, compilation, stage)
                       ?? throw new NotSupportedException("A tuple element did not produce an expression."));
        }

        return new CustomStructExpression(structure, values);
    }

    public void ProcessDeconstructionAssignmentOperation(IDeconstructionAssignmentOperation operation, Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage, out Statement? statement)
    {
        var statements = new List<Statement>();
        DeconstructionInfo info = ShaderProcessor.Sources
            .GetSemanticModel(operation.Syntax.SyntaxTree)
            .GetDeconstructionInfo((AssignmentExpressionSyntax)operation.Syntax);

        Deconstruct(operation.Target, operation.Value, info, statements, inputs, outputs, compilation, stage);
        statement = new Block(statements);
    }

    private void Deconstruct(IOperation target, IOperation value, DeconstructionInfo info, List<Statement> statements,
        Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        // var (a, b) = ...: la declaración envuelve la tupla de destinos.
        if (target is IDeclarationExpressionOperation declaration) target = declaration.Expression;
        if (target is not ITupleOperation targets)
        {
            throw new NotSupportedException("The deconstruction target is not a tuple.");
        }

        while (value is IConversionOperation { IsImplicit: true } conversion) value = conversion.Operand;

        // 1. Cada componente del valor, ya evaluado en una temporal.
        var elements = new List<(Expression Value, IOperation? Source)>();
        if (value is ITupleOperation tupleValue)
        {
            foreach (IOperation element in tupleValue.Elements)
            {
                ITypeSymbol elementType = element.Type ?? throw new NotSupportedException("A tuple element has no type.");
                Storage temp = CreateTemporary(elementType, "__deconstruct", compilation, stage);
                Expression elementValue = element is ITupleOperation nested
                    ? ProcessTupleExpression(nested, inputs, outputs, compilation, stage)
                    : ProcessExpression(element, inputs, outputs, compilation, stage)
                      ?? throw new NotSupportedException("A tuple element did not produce an expression.");
                statements.Add(new VariableDeclaration(temp, elementValue));
                elements.Add((new StorageReference(temp), element));
            }
        }
        else
        {
            ITypeSymbol valueType = value.Type ?? throw new NotSupportedException("The deconstructed value has no type.");
            Storage whole = CreateTemporary(valueType, "__deconstruct", compilation, stage);
            statements.Add(new VariableDeclaration(whole,
                ProcessExpression(value, inputs, outputs, compilation, stage)
                ?? throw new NotSupportedException("The deconstructed value did not produce an expression.")));

            if (valueType.IsTupleType && valueType is INamedTypeSymbol tupleType)
            {
                for (int i = 0; i < tupleType.TupleElements.Length; i++)
                {
                    elements.Add((new StorageStructPropertyReference(new StorageReference(whole), "Item" + (i + 1)), null));
                }
            }
            else if (info.Method is { } deconstruct)
            {
                // obj.Deconstruct(out a, out b): cada salida en su temporal.
                var outTemps = new List<Storage>();
                var arguments = new List<Expression>();
                foreach (IParameterSymbol parameter in deconstruct.Parameters)
                {
                    Storage temp = CreateTemporary(parameter.Type, "__deconstruct", compilation, stage);
                    statements.Add(new VariableDeclaration(temp, null));
                    outTemps.Add(temp);
                    arguments.Add(new StorageReference(temp));
                }

                if (deconstruct.IsExtensionMethod)
                {
                    throw new NotSupportedException("Deconstruct as an extension method is not supported.");
                }

                var (functionId, processed) = ProcessMethodCall(deconstruct, [], inputs, outputs, compilation, stage,
                    preparedArguments: arguments, instance: new StorageReference(whole));
                statements.Add(new FunctionCallStatement(functionId, processed));
                elements.AddRange(outTemps.Select(t => ((Expression)new StorageReference(t), (IOperation?)null)));
            }
            else
            {
                throw new NotSupportedException($"'{valueType}' cannot be deconstructed.");
            }
        }

        // 2. Las asignaciones, en orden.
        for (int i = 0; i < targets.Elements.Length; i++)
        {
            IOperation element = targets.Elements[i];
            if (element is IDiscardOperation) continue;

            Expression elementValue = elements[i].Value;
            if (element is IDeclarationExpressionOperation { Expression: ITupleOperation } or ITupleOperation)
            {
                // (a, (b, c)) = ...: se deconstruye la parte anidada desde su temporal.
                Storage nestedTemp = CreateTemporary(element.Type!, "__deconstruct", compilation, stage);
                statements.Add(new VariableDeclaration(nestedTemp, elementValue));
                DeconstructFromStorage(element, nestedTemp, info.Nested.Length > i ? info.Nested[i] : default,
                    statements, inputs, outputs, compilation, stage);
                continue;
            }

            statements.Add(AssignTarget(element, elementValue, inputs, outputs, compilation, stage));
        }
    }

    private void DeconstructFromStorage(IOperation target, Storage source, DeconstructionInfo info, List<Statement> statements,
        Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        if (target is IDeclarationExpressionOperation declaration) target = declaration.Expression;
        var targets = (ITupleOperation)target;
        for (int i = 0; i < targets.Elements.Length; i++)
        {
            if (targets.Elements[i] is IDiscardOperation) continue;
            Expression value = new StorageStructPropertyReference(new StorageReference(source), "Item" + (i + 1));
            statements.Add(AssignTarget(targets.Elements[i], value, inputs, outputs, compilation, stage));
        }
    }

    /// <summary>Un destino de la deconstrucción: variable nueva (var x), variable existente, campo o elemento.</summary>
    private Statement AssignTarget(IOperation target, Expression value, Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        if (target is IDeclarationExpressionOperation { Expression: ILocalReferenceOperation declared }) target = declared;

        if (target is ILocalReferenceOperation { IsDeclaration: true, Local: { } local } && !_locals.ContainsKey(local))
        {
            Storage storage = CreateLocalStorage(local, compilation, stage);
            storage = storage with { HumanName = UniqueLocalName(local.Name) };
            _locals.Add(local, storage);
            return new VariableDeclaration(storage, value);
        }

        Expression destination = ProcessExpression(target, inputs, outputs, compilation, stage)
                                 ?? throw new NotSupportedException("A deconstruction target did not produce an expression.");
        return new Assignment(destination, value);
    }
    
    internal static ImmutableArray<CaptureInfo> CapturesOf(IMethodSymbol localFunction) =>
        [.. CollectCaptures(localFunction, new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default))];

    private static List<CaptureInfo> CollectCaptures(IMethodSymbol localFunction, HashSet<IMethodSymbol> visiting)
    {
        var captures = new List<CaptureInfo>();
        if (localFunction.IsStatic || !visiting.Add(localFunction)) return captures;

        SyntaxReference? reference = localFunction.DeclaringSyntaxReferences.FirstOrDefault();
        if (reference is null) return captures;

        SyntaxNode syntax = reference.GetSyntax();
        if (ShaderProcessor.Sources.GetSemanticModel(syntax.SyntaxTree).GetOperation(syntax) is not ILocalFunctionOperation operation)
        {
            return captures;
        }

        void Add(ISymbol symbol, ITypeSymbol type, bool written)
        {
            int index = captures.FindIndex(c => SymbolEqualityComparer.Default.Equals(c.Symbol, symbol));
            if (index < 0) captures.Add(new CaptureInfo(symbol, type, written));
            else if (written && !captures[index].Written) captures[index] = captures[index] with { Written = true };
        }

        foreach (IOperation descendant in operation.Descendants())
        {
            switch (descendant)
            {
                case ILocalReferenceOperation local when !IsDeclaredInside(local.Local, localFunction):
                    Add(local.Local, local.Local.Type, IsWritten(local));
                    break;
                case IParameterReferenceOperation parameter when !IsDeclaredInside(parameter.Parameter, localFunction):
                    Add(parameter.Parameter, parameter.Parameter.Type, IsWritten(parameter));
                    break;
                case IInvocationOperation { TargetMethod.MethodKind: MethodKind.LocalFunction } call:
                    // Lo que captura una función local anidada también tiene que llegar hasta aquí.
                    foreach (CaptureInfo nested in CollectCaptures(call.TargetMethod.OriginalDefinition, visiting))
                    {
                        if (!IsDeclaredInside(nested.Symbol, localFunction)) Add(nested.Symbol, nested.Type, nested.Written);
                    }

                    break;
            }
        }

        visiting.Remove(localFunction);
        return captures;
    }

    /// <summary>¿El símbolo pertenece a la función local (o a algo declarado dentro de ella)?</summary>
    private static bool IsDeclaredInside(ISymbol symbol, IMethodSymbol localFunction)
    {
        for (ISymbol? owner = symbol.ContainingSymbol; owner is not null; owner = owner.ContainingSymbol)
        {
            if (SymbolEqualityComparer.Default.Equals(owner, localFunction)) return true;
            if (owner is IMethodSymbol { MethodKind: not (MethodKind.LocalFunction or MethodKind.AnonymousFunction) }) return false;
        }

        return false;
    }

    private static bool IsWritten(IOperation reference)
    {
        IOperation current = reference;
        while (current.Parent is IFieldReferenceOperation or IPropertyReferenceOperation or IArrayElementReferenceOperation)
        {
            current = current.Parent;
        }

        return current.Parent switch
        {
            ISimpleAssignmentOperation assignment => assignment.Target == current,
            ICompoundAssignmentOperation compound => compound.Target == current,
            IIncrementOrDecrementOperation => true,
            IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } => true,
            IDeconstructionAssignmentOperation => true,
            _ => false
        };
    }
    
    private static readonly string ConstructorAttributeName = typeof(ConstructorMethodAttribute).FullName!;
    private static readonly string ComponentwiseAttributeName = typeof(ComponentwiseOperatorAttribute).FullName!;
    private static readonly string MatrixProductAttributeName = typeof(MatrixProductAttribute).FullName!;

    internal static bool IsConstructorMethod(IMethodSymbol? method) =>
        method is not null && HasAttribute(method.OriginalDefinition, ConstructorAttributeName);

    /// <summary>Un operador de un vector o una matriz de las sintaxis (por componente, o el producto de matrices).</summary>
    internal static bool IsComponentwiseOperator(IMethodSymbol? method) =>
        method is not null && (HasAttribute(method.OriginalDefinition, ComponentwiseAttributeName) ||
                               HasAttribute(method.OriginalDefinition, MatrixProductAttributeName));

    private static bool HasAttribute(ISymbol symbol, string attributeName) =>
        symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == attributeName);

    private static bool IsVectorType(ITypeSymbol? type) =>
        type is not null && type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == typeof(YotsubaShader.Language.Native.Types.Vector.VectorAttribute).FullName);

    private static IRTypes.Vector VectorStorageOf(ITypeSymbol type, Compilation compilation, Stage stage) =>
        ShaderProcessor.GetStorage(type, type.Name, null, StorageKind.Local, compilation, stage) as IRTypes.Vector
        ?? throw new NotSupportedException($"'{type.ToDisplayString()}' is not a vector type.");

    private static IRTypes.VectorComponentsType ScalarKindOf(ITypeSymbol type) => type.SpecialType switch
    {
        SpecialType.System_Single => IRTypes.VectorComponentsType.Float,
        SpecialType.System_Int32 => IRTypes.VectorComponentsType.Int,
        SpecialType.System_UInt32 => IRTypes.VectorComponentsType.Uint,
        SpecialType.System_Double => IRTypes.VectorComponentsType.Double,
        SpecialType.System_Boolean => IRTypes.VectorComponentsType.Bool,
        _ when type.ToDisplayString() == "System.Half" => IRTypes.VectorComponentsType.Half,
        _ => throw new NotSupportedException($"'{type.ToDisplayString()}' cannot be a vector component.")
    };

    /// <summary>
    /// <c>float3(x, y, z)</c>, <c>new float4(xyz, w)</c>, <c>float3(1.0f)</c>, <c>float3(someInt3)</c>: los componentes de
    /// los argumentos, en orden y convertidos al tipo del vector. Un único escalar se repite en todos.
    /// </summary>
    private Expression BuildVector(ITypeSymbol resultType, IMethodSymbol constructor, IReadOnlyList<IOperation> arguments,
        Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        if (IsMatrixType(resultType))
        {
            return BuildMatrix(resultType, IsRowMajor(constructor), arguments, inputs, outputs, compilation, stage);
        }

        IRTypes.Vector vector = VectorStorageOf(resultType, compilation, stage);
        var prelude = new List<Statement>();
        var values = new List<Expression>();

        foreach (IOperation argument in arguments)
        {
            Expression value = ProcessExpression(argument, inputs, outputs, compilation, stage)
                               ?? throw new NotSupportedException("A constructor argument did not produce an expression.");
            ITypeSymbol type = argument.Type
                               ?? throw new NotSupportedException("A constructor argument has no type.");

            foreach ((Expression component, IRTypes.VectorComponentsType kind) in Components(value, type, prelude, compilation, stage))
            {
                values.Add(ConvertComponent(component, kind, vector.ComponentsType));
            }
        }

        if (values.Count == 1 && vector.ComponentsLength > 1)
        {
            Expression single = Stable(values[0], arguments[0].Type!, prelude, compilation, stage);
            values = Enumerable.Repeat(single, vector.ComponentsLength).ToList();
        }

        if (values.Count != vector.ComponentsLength)
        {
            throw new NotSupportedException(
                $"'{resultType.ToDisplayString()}' has {vector.ComponentsLength} components, but the arguments give {values.Count}.");
        }

        Expression built = new VectorExpression(values, vector.ComponentsType);
        return prelude.Count == 0 ? built : new SequenceExpression(prelude, built);
    }

    /// <summary><c>a + b</c>, <c>v * 2.0f</c>, <c>a &lt; b</c>...: la operación escalar en cada par de componentes.</summary>
    private Expression BuildComponentwiseBinary(BinaryOperatorKind operatorKind, IMethodSymbol operatorMethod,
        Expression left, ITypeSymbol leftType, Expression right, ITypeSymbol rightType, Compilation compilation, Stage stage)
    {
        // m * v, v * m, m * n en GLSL, MSL y WGSL: el producto de álgebra lineal.
        if (HasAttribute(operatorMethod.OriginalDefinition, MatrixProductAttributeName))
        {
            return new IntrinsicCallExpression(GPUIntrinsic.MatrixMultiply, [left, right],
                [StorageOf(operatorMethod.Parameters[0].Type, compilation, stage), StorageOf(operatorMethod.Parameters[1].Type, compilation, stage)],
                StorageOf(operatorMethod.ReturnType, compilation, stage));
        }

        if (IsMatrixType(operatorMethod.ReturnType))
        {
            return BuildMatrixBinary(operatorKind, operatorMethod, left, leftType, right, rightType, compilation, stage);
        }

        IRTypes.Vector result = VectorStorageOf(operatorMethod.ReturnType, compilation, stage);
        var prelude = new List<Statement>();
        List<(Expression Value, IRTypes.VectorComponentsType Kind)> a = Spread(left, leftType, result.ComponentsLength, prelude, compilation, stage);
        List<(Expression Value, IRTypes.VectorComponentsType Kind)> b = Spread(right, rightType, result.ComponentsLength, prelude, compilation, stage);

        // Cada lado toma el tipo de componente del parámetro del operador (v * 2 multiplica por 2.0f).
        IRTypes.VectorComponentsType leftKind = KindOf(operatorMethod.Parameters[0].Type, compilation, stage);
        IRTypes.VectorComponentsType rightKind = KindOf(operatorMethod.Parameters[1].Type, compilation, stage);
        BinaryOperator op = GetBinaryOperator(operatorKind, leftKind == IRTypes.VectorComponentsType.Bool);
        var values = new List<Expression>(result.ComponentsLength);
        for (int i = 0; i < result.ComponentsLength; i++)
        {
            values.Add(new BinaryExpression(op,
                ConvertComponent(a[i].Value, a[i].Kind, leftKind),
                ConvertComponent(b[i].Value, b[i].Kind, rightKind)));
        }

        Expression built = new VectorExpression(values, result.ComponentsType);
        return prelude.Count == 0 ? built : new SequenceExpression(prelude, built);
    }

    /// <summary><c>-v</c>, <c>!b</c>, <c>~i</c> en cada componente.</summary>
    private Expression BuildComponentwiseUnary(UnaryOperatorKind operatorKind, IMethodSymbol operatorMethod,
        Expression operand, ITypeSymbol operandType, Compilation compilation, Stage stage)
    {
        if (IsMatrixType(operatorMethod.ReturnType))
        {
            return BuildMatrixUnary(operatorKind, operatorMethod, operand, operandType, compilation, stage);
        }

        IRTypes.Vector result = VectorStorageOf(operatorMethod.ReturnType, compilation, stage);
        var prelude = new List<Statement>();
        List<(Expression Value, IRTypes.VectorComponentsType Kind)> components = Spread(operand, operandType, result.ComponentsLength, prelude, compilation, stage);

        Func<Expression, Expression> apply = operatorKind switch
        {
            UnaryOperatorKind.Minus => value => new UnaryExpression(UnaryOperator.Negate, value),
            UnaryOperatorKind.Not => value => new UnaryExpression(UnaryOperator.LogicalNot, value),
            UnaryOperatorKind.BitwiseNegation => value => new UnaryExpression(UnaryOperator.BitwiseNot, value),
            UnaryOperatorKind.Plus => value => value,
            _ => throw new NotSupportedException($"The unary operator '{operatorKind}' is not supported on vectors.")
        };

        Expression built = new VectorExpression(components.Select(c => apply(c.Value)).ToList(), result.ComponentsType);
        return prelude.Count == 0 ? built : new SequenceExpression(prelude, built);
    }

    private static IRTypes.VectorComponentsType KindOf(ITypeSymbol type, Compilation compilation, Stage stage) =>
        IsVectorType(type) ? VectorStorageOf(type, compilation, stage).ComponentsType : ScalarKindOf(type);

    /// <summary>Los componentes de un operando; un escalar se repite <paramref name="count"/> veces.</summary>
    private List<(Expression Value, IRTypes.VectorComponentsType Kind)> Spread(Expression value, ITypeSymbol type, int count,
        List<Statement> prelude, Compilation compilation, Stage stage)
    {
        if (IsVectorType(type)) return Components(value, type, prelude, compilation, stage);

        Expression scalar = Stable(value, type, prelude, compilation, stage);
        IRTypes.VectorComponentsType kind = ScalarKindOf(type);
        return Enumerable.Repeat((scalar, kind), count).ToList();
    }

    /// <summary>Un escalar tal cual; un vector, una referencia a cada componente (el vector se evalúa una sola vez).</summary>
    private List<(Expression Value, IRTypes.VectorComponentsType Kind)> Components(Expression value, ITypeSymbol type,
        List<Statement> prelude, Compilation compilation, Stage stage)
    {
        if (!IsVectorType(type)) return [(value, ScalarKindOf(type))];

        IRTypes.Vector vector = VectorStorageOf(type, compilation, stage);
        Expression source = Stable(value, type, prelude, compilation, stage);
        IReadOnlyList<string> names = vector.ComponentNames ?? ShaderProcessor.GetVectorComponentNames(type);

        return names
            .Select(name => ((Expression)new StorageStructPropertyReference(source, name), vector.ComponentsType))
            .ToList();
    }

    /// <summary>Si leer la expresión varias veces repetiría trabajo o efectos, se guarda antes en una temporal.</summary>
    private Expression Stable(Expression value, ITypeSymbol type, List<Statement> prelude, Compilation compilation, Stage stage)
    {
        if (value is StorageReference or Literal) return value;

        Storage temporary = CreateTemporary(type, "part", compilation, stage);
        prelude.Add(new VariableDeclaration(temporary, value));
        return new StorageReference(temporary);
    }

    // ------------------------------------------------------------------------------------------------ matrices

    private static bool IsMatrixType(ITypeSymbol? type) =>
        type is not null && type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == typeof(YotsubaShader.Language.Native.Types.Matrix.MatrixAttribute).FullName);

    private static IRTypes.Matrix MatrixStorageOf(ITypeSymbol type, Compilation compilation, Stage stage) =>
        ShaderProcessor.GetStorage(type, type.Name, null, StorageKind.Local, compilation, stage) as IRTypes.Matrix
        ?? throw new NotSupportedException($"'{type.ToDisplayString()}' is not a matrix of float, double or half.");

    private static Storage StorageOf(ITypeSymbol type, Compilation compilation, Stage stage) =>
        ShaderProcessor.GetStorage(type, type.Name, null, StorageKind.Local, compilation, stage);

    private static IRTypes.VectorComponentsType ComponentKindOf(IRTypes.Matrix matrix) => matrix.ComponentsType switch
    {
        IRTypes.MatrixComponentType.Double => IRTypes.VectorComponentsType.Double,
        IRTypes.MatrixComponentType.Half => IRTypes.VectorComponentsType.Half,
        _ => IRTypes.VectorComponentsType.Float
    };

    private static bool IsRowMajor(IMethodSymbol constructor) =>
        constructor.OriginalDefinition.GetAttributes()
            .Where(a => a.AttributeClass?.ToDisplayString() == ConstructorAttributeName)
            .SelectMany(a => a.NamedArguments)
            .Any(argument => argument.Key == nameof(ConstructorMethodAttribute.RowMajor) && argument.Value.Value is true);

    private static Literal Constant(IRTypes.VectorComponentsType kind, int value) => kind switch
    {
        IRTypes.VectorComponentsType.Double => new DoubleLiteral(value),
        IRTypes.VectorComponentsType.Half => new HalfLiteral(value),
        _ => new FloatLiteral(value)
    };

    /// <summary>
    /// Cada elemento de una matriz ya evaluada (<paramref name="source"/> es una referencia estable): por columna, la
    /// lista de sus componentes, como m.C1.Y.
    /// </summary>
    private static List<List<Expression>> MatrixElements(Expression source, ITypeSymbol type, Compilation compilation, Stage stage)
    {
        List<IFieldSymbol> columns = MatrixColumnFields(type);
        var result = new List<List<Expression>>(columns.Count);
        foreach (IFieldSymbol column in columns)
        {
            IRTypes.Vector vector = VectorStorageOf(column.Type, compilation, stage);
            IReadOnlyList<string> names = vector.ComponentNames ?? ShaderProcessor.GetVectorComponentNames(column.Type);
            var columnReference = new StorageStructPropertyReference(source, column.Name);
            result.Add(names.Select(name => (Expression)new StorageStructPropertyReference(columnReference, name)).ToList());
        }

        return result;
    }

    /// <summary>Los campos [MatrixColumn] de una matriz, en orden.</summary>
    private static List<IFieldSymbol> MatrixColumnFields(ITypeSymbol type) =>
        type.GetMembers()
            .OfType<IFieldSymbol>()
            .Select(field => (Field: field, Attribute: field.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == typeof(YotsubaShader.Language.Native.Types.Matrix.MatrixColumnAttribute).FullName)))
            .Where(column => column.Attribute is not null && !column.Field.IsStatic)
            .OrderBy(column => (int)column.Attribute!.ConstructorArguments[0].Value!)
            .Select(column => column.Field)
            .ToList();

    private static Expression WithPrelude(List<Statement> prelude, Expression value) =>
        prelude.Count == 0 ? value : new SequenceExpression(prelude, value);

    private static MatrixExpression MatrixOf(IRTypes.Matrix matrix, Func<int, int, Expression> element)
    {
        IRTypes.VectorComponentsType kind = ComponentKindOf(matrix);
        var columns = new List<Expression>((int)matrix.Columns);
        for (int j = 0; j < matrix.Columns; j++)
        {
            int column = j;
            columns.Add(new VectorExpression(
                Enumerable.Range(0, (int)matrix.Rows).Select(i => element(column, i)).ToList(), kind));
        }

        return new MatrixExpression(matrix, columns);
    }

    /// <summary>
    /// mat3(c0, c1, c2), float2x2(m00, m01, m10, m11), mat3(1.0) (diagonal), mat3(m4) (cortada o completada con la
    /// identidad). Los componentes llenan la matriz por columnas, o por filas si el constructor es RowMajor (HLSL).
    /// </summary>
    private Expression BuildMatrix(ITypeSymbol resultType, bool rowMajor, IReadOnlyList<IOperation> arguments,
        Dictionary<ISymbol, Storage> inputs, Dictionary<ISymbol, Storage> outputs, Compilation compilation, Stage stage)
    {
        IRTypes.Matrix matrix = MatrixStorageOf(resultType, compilation, stage);
        IRTypes.VectorComponentsType kind = ComponentKindOf(matrix);
        var prelude = new List<Statement>();

        var values = new List<(Expression Value, ITypeSymbol Type)>();
        foreach (IOperation argument in arguments)
        {
            values.Add((ProcessExpression(argument, inputs, outputs, compilation, stage)
                        ?? throw new NotSupportedException("A constructor argument did not produce an expression."),
                argument.Type ?? throw new NotSupportedException("A constructor argument has no type.")));
        }

        // Desde otra matriz: lo que no cabe se corta y lo que falta es la identidad.
        if (values.Count == 1 && IsMatrixType(values[0].Type))
        {
            IRTypes.Matrix source = MatrixStorageOf(values[0].Type, compilation, stage);
            IRTypes.VectorComponentsType sourceKind = ComponentKindOf(source);
            Expression stable = Stable(values[0].Value, values[0].Type, prelude, compilation, stage);
            List<List<Expression>> elements = MatrixElements(stable, values[0].Type, compilation, stage);
            List<IFieldSymbol> sourceColumns = MatrixColumnFields(values[0].Type);

            MatrixExpression resized = MatrixOf(matrix, (j, i) =>
                j < source.Columns && i < source.Rows
                    ? ConvertComponent(elements[j][i], sourceKind, kind)
                    : Constant(kind, i == j ? 1 : 0));

            // Una columna que pasa entera y sin convertir se copia tal cual (m[0]) en lugar de componente a componente.
            if (source.Rows == matrix.Rows && sourceKind == kind)
            {
                resized = resized with
                {
                    Columns = resized.Columns
                        .Select((column, j) => j < source.Columns ? new StorageStructPropertyReference(stable, sourceColumns[j].Name) : column)
                        .ToList()
                };
            }

            return WithPrelude(prelude, resized);
        }

        // mat3(c0, c1, c2): cada argumento ya es una columna.
        if (!rowMajor && values.Count == matrix.Columns &&
            values.All(v => IsVectorType(v.Type) &&
                            VectorStorageOf(v.Type, compilation, stage) is { } column &&
                            column.ComponentsLength == matrix.Rows && column.ComponentsType == kind))
        {
            return new MatrixExpression(matrix, values.Select(v => v.Value).ToList());
        }

        // Un escalar: la diagonal, con cero en el resto (mat3(1.0) es la identidad).
        if (values.Count == 1 && !IsVectorType(values[0].Type))
        {
            Expression scalar = ConvertComponent(Stable(values[0].Value, values[0].Type, prelude, compilation, stage),
                ScalarKindOf(values[0].Type), kind);

            return WithPrelude(prelude, MatrixOf(matrix, (j, i) => i == j ? scalar : Constant(kind, 0)));
        }

        // Escalares y vectores: sus componentes en orden, por columnas o por filas.
        var components = new List<Expression>();
        foreach ((Expression value, ITypeSymbol type) in values)
        {
            foreach ((Expression component, IRTypes.VectorComponentsType componentKind) in Components(value, type, prelude, compilation, stage))
            {
                components.Add(ConvertComponent(component, componentKind, kind));
            }
        }

        int rows = (int)matrix.Rows, columns = (int)matrix.Columns;
        if (components.Count != rows * columns)
        {
            throw new NotSupportedException(
                $"'{resultType.ToDisplayString()}' has {rows * columns} components, but the arguments give {components.Count}.");
        }

        return WithPrelude(prelude, MatrixOf(matrix, (j, i) => components[rowMajor ? i * columns + j : j * rows + i]));
    }

    /// <summary>
    /// m + n, m - n, m * 2.0, m / 2.0 y, en HLSL, m * n y m / n por componente. Lo que SPIR-V tiene para matrices
    /// (OpMatrixTimesScalar) se usa directamente; el resto se hace elemento a elemento.
    /// </summary>
    private Expression BuildMatrixBinary(BinaryOperatorKind operatorKind, IMethodSymbol operatorMethod,
        Expression left, ITypeSymbol leftType, Expression right, ITypeSymbol rightType, Compilation compilation, Stage stage)
    {
        IRTypes.Matrix result = MatrixStorageOf(operatorMethod.ReturnType, compilation, stage);
        IRTypes.VectorComponentsType kind = ComponentKindOf(result);
        bool leftMatrix = IsMatrixType(leftType), rightMatrix = IsMatrixType(rightType);

        // m * s, s * m y m / s (como m * (1 / s)) son OpMatrixTimesScalar. SPIR-V no tiene constantes half a mano aquí.
        if (leftMatrix != rightMatrix && kind != IRTypes.VectorComponentsType.Half &&
            (operatorKind == BinaryOperatorKind.Multiply || operatorKind == BinaryOperatorKind.Divide && leftMatrix))
        {
            int scalarIndex = leftMatrix ? 1 : 0;
            Expression scalar = ConvertComponent(leftMatrix ? right : left, ScalarKindOf(leftMatrix ? rightType : leftType), kind);
            if (operatorKind == BinaryOperatorKind.Divide)
            {
                scalar = new BinaryExpression(BinaryOperator.Divide, Constant(kind, 1), scalar);
            }

            return new IntrinsicCallExpression(GPUIntrinsic.MatrixMultiply, [leftMatrix ? left : right, scalar],
                [result, StorageOf(operatorMethod.Parameters[scalarIndex].Type, compilation, stage)], result);
        }

        // HLSL: m * n multiplica elemento a elemento.
        if (operatorKind == BinaryOperatorKind.Multiply && leftMatrix && rightMatrix)
        {
            return new IntrinsicCallExpression(GPUIntrinsic.MatrixComponentMultiply, [left, right], [result, result], result);
        }

        var prelude = new List<Statement>();
        Func<int, int, Expression> a = Operand(left, leftType, leftMatrix, kind, prelude, compilation, stage);
        Func<int, int, Expression> b = Operand(right, rightType, rightMatrix, kind, prelude, compilation, stage);
        BinaryOperator op = GetBinaryOperator(operatorKind);

        return WithPrelude(prelude, MatrixOf(result, (j, i) => new BinaryExpression(op, a(j, i), b(j, i))));
    }

    /// <summary>Un operando de una operación elemento a elemento: un elemento de la matriz, o el escalar en todos.</summary>
    private Func<int, int, Expression> Operand(Expression value, ITypeSymbol type, bool isMatrix, IRTypes.VectorComponentsType kind,
        List<Statement> prelude, Compilation compilation, Stage stage)
    {
        if (isMatrix)
        {
            IRTypes.VectorComponentsType from = ComponentKindOf(MatrixStorageOf(type, compilation, stage));
            List<List<Expression>> elements = MatrixElements(Stable(value, type, prelude, compilation, stage), type, compilation, stage);
            return (j, i) => ConvertComponent(elements[j][i], from, kind);
        }

        Expression scalar = ConvertComponent(Stable(value, type, prelude, compilation, stage), ScalarKindOf(type), kind);
        return (_, _) => scalar;
    }

    /// <summary>-m es m * -1 (OpMatrixTimesScalar); en half, cada elemento se niega.</summary>
    private Expression BuildMatrixUnary(UnaryOperatorKind operatorKind, IMethodSymbol operatorMethod,
        Expression operand, ITypeSymbol operandType, Compilation compilation, Stage stage)
    {
        IRTypes.Matrix result = MatrixStorageOf(operatorMethod.ReturnType, compilation, stage);
        IRTypes.VectorComponentsType kind = ComponentKindOf(result);

        if (operatorKind == UnaryOperatorKind.Plus) return operand;
        if (operatorKind != UnaryOperatorKind.Minus)
        {
            throw new NotSupportedException($"The unary operator '{operatorKind}' is not supported on matrices.");
        }

        if (kind != IRTypes.VectorComponentsType.Half)
        {
            ITypeSymbol scalarType = compilation.GetSpecialType(kind == IRTypes.VectorComponentsType.Double
                ? SpecialType.System_Double
                : SpecialType.System_Single);
            return new IntrinsicCallExpression(GPUIntrinsic.MatrixMultiply, [operand, Constant(kind, -1)],
                [result, StorageOf(scalarType, compilation, stage)], result);
        }

        var prelude = new List<Statement>();
        Func<int, int, Expression> element = Operand(operand, operandType, true, kind, prelude, compilation, stage);
        return WithPrelude(prelude, MatrixOf(result, (j, i) => new UnaryExpression(UnaryOperator.Negate, element(j, i))));
    }

    private static Expression ConvertComponent(Expression value, IRTypes.VectorComponentsType from, IRTypes.VectorComponentsType to)
    {
        if (from == to) return value;

        if (from is IRTypes.VectorComponentsType.Bool or IRTypes.VectorComponentsType.Half)
        {
            throw new NotSupportedException($"A {from} component cannot be converted to {to}.");
        }

        ScalarType target = to switch
        {
            IRTypes.VectorComponentsType.Float => ScalarType.Float32,
            IRTypes.VectorComponentsType.Int => ScalarType.Int32,
            IRTypes.VectorComponentsType.Uint => ScalarType.UInt32,
            IRTypes.VectorComponentsType.Double => ScalarType.Float64,
            _ => throw new NotSupportedException($"A {from} component cannot be converted to {to}.")
        };

        return new NumericConversion(value, target);
    }
    
    private static readonly string IntrinsicAttributeName = typeof(IntrinsicMethodAttribute).FullName!;

    /// <summary>La intrínseca que implementa <paramref name="method"/>, si es una.</summary>
    internal static bool TryGetIntrinsic(IMethodSymbol method, out GPUIntrinsic intrinsic)
    {
        intrinsic = default;
        method = method.OriginalDefinition;

        foreach (AttributeData attribute in method.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() != IntrinsicAttributeName) continue;

            string name = ((Intrinsic)(int)attribute.ConstructorArguments[0].Value!).ToString();
            return Enum.TryParse(name, out intrinsic);
        }

        string key = $"{method.ContainingType.ToDisplayString()}.{method.Name}";
        if (!CSharpIntrinsicToIntrinsicGPU.Map.TryGetValue(key, out Intrinsic mapped)) return false;

        // Math.Round redondea al par (banker's rounding): es RoundEven, no el Round "sin especificar" de GLSL.
        // Math.Round(x, digits) o con MidpointRounding no tienen equivalente en la GPU.
        if (mapped == Intrinsic.Round && method.Parameters.Length != 1) return false;
        if (mapped == Intrinsic.Round) mapped = Intrinsic.RoundEven;

        return Enum.TryParse(mapped.ToString(), out intrinsic);
    }

    private static bool IsSystemMath(IMethodSymbol method) =>
        method.ContainingType.ToDisplayString() is "System.Math" or "System.MathF";

    private static Storage? StorageOfType(ITypeSymbol type, string name, Compilation compilation, Stage stage)
    {
        StorageKind kind = StorageKind.Local;
        foreach (AttributeData attribute in type.GetAttributes())
        {
            string? attributeName = attribute.AttributeClass?.Name;
            if (attributeName is "TextureAttribute") { kind = StorageKind.Texture; break; }
            if (attributeName is "SamplerAttribute") kind = StorageKind.Sampler;
        }

        try
        {
            return ShaderProcessor.GetStorage(type, name, null, kind, compilation, stage);
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    private IOperation[] OrderedArguments(IInvocationOperation operation) =>
        operation.Arguments
            .OrderBy(argument => argument.Parameter?.Ordinal
                                 ?? throw new NotSupportedException(
                                     $"No se pudo resolver un parámetro de '{operation.TargetMethod.Name}'."))
            .Select(argument => argument.Value)
            .ToArray();

    /// <summary>
    /// Convierte la llamada en una intrínseca si lo es. <paramref name="asFloat"/> reduce una llamada de
    /// <c>Math</c> (que trabaja en double) a float cuando sus argumentos son floats ensanchados: el idioma
    /// <c>(float)Math.Sin(x)</c>.
    /// </summary>
    private bool TryProcessIntrinsicCall(
        IInvocationOperation operation,
        Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs,
        Compilation compilation,
        Stage stage,
        bool asFloat,
        out GPUIntrinsic intrinsic,
        out List<Expression> arguments,
        out List<Storage?> argumentTypes,
        out Storage? resultType)
    {
        arguments = [];
        argumentTypes = [];
        resultType = null;

        IMethodSymbol method = operation.TargetMethod;
        if (!TryGetIntrinsic(method, out intrinsic)) return false;

        IOperation[] orderedArguments = OrderedArguments(operation);
        Storage? floatType = null;

        if (asFloat)
        {
            floatType = new IRTypes.Float("float", StorageKind.Local, null);
        }

        // new level(x), new bias(x), new gradient2d(dx, dy)...: se sustituyen por sus argumentos.
        var ordered = new List<(IOperation Value, ITypeSymbol Type)>();
        for (int i = 0; i < orderedArguments.Length; i++)
        {
            IOperation candidate = orderedArguments[i];
            while (candidate is IConversionOperation { IsImplicit: true } implicitConversion)
            {
                candidate = implicitConversion.Operand;
            }

            if (candidate is IObjectCreationOperation creation &&
                creation.Type!.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == typeof(IntrinsicOptionAttribute).FullName))
            {
                foreach (IArgumentOperation inner in creation.Arguments.OrderBy(a => a.Parameter!.Ordinal))
                {
                    ordered.Add((inner.Value, inner.Parameter!.Type));
                }
            }
            else
            {
                ordered.Add((orderedArguments[i], method.Parameters[i].Type));
            }
        }

        for (int i = 0; i < ordered.Count; i++)
        {
            IOperation value = ordered[i].Value;
            Expression argument;

            if (asFloat)
            {
                // Quita el ensanchamiento float -> double o baja la constante a float.
                if (value is IConversionOperation { Operand.Type.SpecialType: SpecialType.System_Single } widening)
                {
                    value = widening.Operand;
                }

                argument = value.ConstantValue is { HasValue: true, Value: IConvertible constant } &&
                           value.Type?.SpecialType != SpecialType.System_Single
                    ? new FloatLiteral(Convert.ToSingle(constant, System.Globalization.CultureInfo.InvariantCulture))
                    : ProcessExpression(value, inputs, outputs, compilation, stage)
                      ?? throw new NotSupportedException($"El argumento de '{method.Name}' no produjo una expresión.");
                argumentTypes.Add(floatType);
            }
            else
            {
                argument = ProcessExpression(value, inputs, outputs, compilation, stage)
                           ?? throw new NotSupportedException($"El argumento de '{method.Name}' no produjo una expresión.");
                argumentTypes.Add(StorageOfType(ordered[i].Type, "arg" + i, compilation, stage));
            }

            arguments.Add(argument);
        }

        // CalculateLevelOfDetailUnclamped comparte intrínseca con la versión con clamp: el LOD sin clamp es la
        // segunda componente de OpImageQueryLod, que se indica con un literal final.
        if (method.Name.EndsWith("Unclamped") && intrinsic.ToString().StartsWith("QueryLod"))
        {
            arguments.Add(new IntLiteral("1", true));
            argumentTypes.Add(new IRTypes.Int("component", StorageKind.Local, null) { Bits = 32, Signed = true });
        }

        // MSL no distingue el acceso en el tipo del stub (texture2d<T>): si la textura se lee o escribe como
        // imagen, pasa a ser de almacenamiento.
        string intrinsicName = intrinsic.ToString();
        if ((intrinsicName.StartsWith("ImageLoad") || intrinsicName.StartsWith("ImageStore")) &&
            arguments.Count > 0 && arguments[0] is StorageReference { Storage: IRTypes.Texture { Usage: IRTypes.TextureUsage.Sampled } sampledTexture })
        {
            sampledTexture.Usage = IRTypes.TextureUsage.Storage;
        }

        if (!method.ReturnsVoid)
        {
            resultType = asFloat
                ? floatType
                : StorageOfType(method.ReturnType, "__result", compilation, stage);
        }

        return true;
    }

    /// <summary>El caso de `(float)Math.X(...)` con argumentos float: se resuelve en float y sin ida y vuelta por double.</summary>
    private Expression? TryProcessFloatMathConversion(
        IConversionOperation conversion,
        Dictionary<ISymbol, Storage> inputs,
        Dictionary<ISymbol, Storage> outputs,
        Compilation compilation,
        Stage stage)
    {
        if (conversion.Type?.SpecialType != SpecialType.System_Single) return null;
        if (conversion.Operand is not IInvocationOperation invocation) return null;
        if (!IsSystemMath(invocation.TargetMethod) ||
            invocation.TargetMethod.ReturnType.SpecialType != SpecialType.System_Double) return null;
        if (!invocation.Arguments.All(argument => argument.Parameter?.Type.SpecialType == SpecialType.System_Double))
            return null;

        bool allFloat = invocation.Arguments.All(argument =>
            argument.Value is IConversionOperation { Operand.Type.SpecialType: SpecialType.System_Single } ||
            argument.Value.ConstantValue.HasValue);
        if (!allFloat) return null;

        if (!TryProcessIntrinsicCall(invocation, inputs, outputs, compilation, stage, asFloat: true,
                out GPUIntrinsic intrinsic, out var arguments, out var argumentTypes, out var resultType))
        {
            return null;
        }

        return BuildIntrinsicExpression(invocation.TargetMethod, intrinsic, arguments, argumentTypes, resultType);
    }

    private static Expression BuildIntrinsicExpression(
        IMethodSymbol method,
        GPUIntrinsic intrinsic,
        List<Expression> arguments,
        List<Storage?> argumentTypes,
        Storage? resultType)
    {
        // Math.Log(x, newBase) = ln(x) / ln(newBase)
        if (intrinsic == GPUIntrinsic.Log && arguments.Count == 2 && IsSystemMath(method))
        {
            var left = new IntrinsicCallExpression(GPUIntrinsic.Log, [arguments[0]], [argumentTypes[0]], resultType);
            var right = new IntrinsicCallExpression(GPUIntrinsic.Log, [arguments[1]], [argumentTypes[1]], resultType);
            return new BinaryExpression(BinaryOperator.Divide, left, right);
        }

        return new IntrinsicCallExpression(intrinsic, arguments, argumentTypes, resultType);
    }
}