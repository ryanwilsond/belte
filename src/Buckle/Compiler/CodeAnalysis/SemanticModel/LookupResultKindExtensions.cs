using System.Diagnostics;
using Buckle.CodeAnalysis.Binding;
using Buckle.Utilities;

namespace Buckle.CodeAnalysis;

internal static class LookupResultKindExtensions {
    internal static CandidateReason ToCandidateReason(this LookupResultKind resultKind) {
        switch (resultKind) {
            case LookupResultKind.Empty: return CandidateReason.None;
            case LookupResultKind.NotATypeOrNamespace: return CandidateReason.NotATypeOrNamespace;
            case LookupResultKind.NotAnAttributeType: return CandidateReason.NotAnAttributeType;
            case LookupResultKind.WrongTemplate: return CandidateReason.WrongArity;
            case LookupResultKind.Inaccessible: return CandidateReason.Inaccessible;
            case LookupResultKind.NotCreatable: return CandidateReason.NotCreatable;
            case LookupResultKind.NotReferencable: return CandidateReason.NotReferencable;
            case LookupResultKind.NotAValue: return CandidateReason.NotAValue;
            case LookupResultKind.NotADataContainer: return CandidateReason.NotAVariable;
            case LookupResultKind.NotInvocable: return CandidateReason.NotInvocable;
            case LookupResultKind.StaticInstanceMismatch: return CandidateReason.StaticInstanceMismatch;
            case LookupResultKind.OverloadResolutionFailure: return CandidateReason.OverloadResolutionFailure;
            case LookupResultKind.Ambiguous: return CandidateReason.Ambiguous;
            case LookupResultKind.MemberGroup: return CandidateReason.MemberGroup;
            case LookupResultKind.Viable:
                Debug.Assert(false, "Should not call this on LookupResultKind.Viable");
                return CandidateReason.None;
            default:
                throw ExceptionUtilities.UnexpectedValue(resultKind);
        }
    }
}
