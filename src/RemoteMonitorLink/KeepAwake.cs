using System;
using System.Runtime.InteropServices;

namespace RemoteMonitorLink
{
    // An unattended PC that falls asleep stops answering. The request belongs to the calling thread until that thread
    // withdraws it or ends. It does not stop display-off, a screen saver, a lock or a sleep the user starts.
    internal static class KeepAwake
    {
        private const uint Continuous = 0x80000000, SystemRequired = 0x00000001; // ES_CONTINUOUS, ES_SYSTEM_REQUIRED

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint flags);

        // Returns whether this thread had asked before; best effort, a refusal never stops an operation.
        internal static bool Set(bool awake)
        {
            return (SetThreadExecutionState(awake ? Continuous | SystemRequired : Continuous) & SystemRequired) != 0;
        }

        internal static void SelfTest()
        {
            Set(false);
            if (Set(true) || !Set(false) || Set(false))
                throw new InvalidOperationException("Keep-awake request was not set and withdrawn.");
        }
    }
}
