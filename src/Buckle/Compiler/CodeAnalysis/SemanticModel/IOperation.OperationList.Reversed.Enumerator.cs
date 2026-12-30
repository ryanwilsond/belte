using System.Diagnostics;

namespace Buckle.CodeAnalysis;

public partial interface IOperation {
    public readonly partial struct OperationList {
        public readonly partial struct Reversed {
            public struct Enumerator {
                private readonly Operation _operation;
                private int _currentSlot;
                private int _currentIndex;

                internal Enumerator(Operation operation) {
                    _operation = operation;
                    _currentSlot = int.MaxValue;
                    _currentIndex = int.MaxValue;
                }

                public IOperation Current {
                    get {
                        Debug.Assert(_operation is not null && _currentSlot is >= 0 and not int.MaxValue && _currentIndex is >= 0 and not int.MaxValue);
                        return _operation.GetCurrent(_currentSlot, _currentIndex);
                    }
                }

                public bool MoveNext() {
                    Debug.Assert(_currentSlot == int.MaxValue == (_currentIndex == int.MaxValue));

                    (var result, _currentSlot, _currentIndex) = _operation.MoveNextReversed(
                        _currentSlot,
                        _currentIndex
                    );

                    return result;
                }

                public void Reset() {
                    _currentIndex = int.MaxValue;
                    _currentSlot = int.MaxValue;
                }
            }
        }
    }
}
