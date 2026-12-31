using System;
using System.IO;
using System.Threading;

namespace Buckle.Utilities;

internal static class IOUtilities {
    internal static bool TryIOOperation(Action action, int maxAttempts = 3) {
        for (var j = 1; j < maxAttempts + 1; j++) {
            try {
                action();
                return true;
            } catch (IOException) {
                if (j < maxAttempts)
                    Thread.Sleep(j * 10);
            }
        }

        return false;
    }
}
