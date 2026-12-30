
namespace Buckle.CodeAnalysis.Binding;

internal static class BoundExpressionExtensions {
    internal static Conversion GetConversion(this BoundExpression boundNode) {
        switch (boundNode.kind) {
            case BoundKind.CastExpression:
                var conversionNode = (BoundCastExpression)boundNode;
                return conversionNode.conversion;
            default:
                return Conversion.Identity;
        }
    }
}
