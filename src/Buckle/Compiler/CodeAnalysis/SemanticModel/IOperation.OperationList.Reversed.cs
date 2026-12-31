using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Buckle.CodeAnalysis;

public partial interface IOperation {
    public readonly partial struct OperationList {
        public readonly partial struct Reversed : IReadOnlyCollection<IOperation> {
            private readonly Operation _operation;

            internal Reversed(Operation operation) {
                _operation = operation;
            }

            public int Count => _operation.childOperationsCount;

            public Enumerator GetEnumerator() => new Enumerator(_operation);

            public ImmutableArray<IOperation> ToImmutableArray() {
                var enumerator = GetEnumerator();

                switch (_operation) {
                    case { childOperationsCount: 0 }:
                        return [];
                    // case NoneOperation { Children: var children }:
                    //     return reverseArray(children);
                    // case InvalidOperation { Children: var children }:
                    //     return reverseArray(children);
                    default:
                        var builder = ArrayBuilder2<IOperation>.GetInstance(Count);

                        foreach (var child in this)
                            builder.Add(child);

                        return builder.ToImmutableAndFree();
                }

                // static ImmutableArray<IOperation> ReverseArray(ImmutableArray<IOperation> input) {
                //     var builder = ArrayBuilder2<IOperation>.GetInstance(input.Length);

                //     for (var i = input.Length - 1; i >= 0; i--)
                //         builder.Add(input[i]);

                //     return builder.ToImmutableAndFree();
                // }
            }

            IEnumerator<IOperation> IEnumerable<IOperation>.GetEnumerator() {
                if (Count == 0)
                    return SpecializedCollections.EmptyEnumerator<IOperation>();

                return new EnumeratorImpl(new Enumerator(_operation));
            }

            IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<IOperation>)this).GetEnumerator();
        }
    }
}
