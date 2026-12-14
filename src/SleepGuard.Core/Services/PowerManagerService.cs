using System.Runtime.InteropServices;

namespace SleepGuard.Core.Services;

public sealed class PowerManagerService : IDisposable
{
    [Flags]
    private enum ExecutionState : uint
    {
        SystemRequired = 0x00000001,
        DisplayRequired = 0x00000002,
        Continuous = 0x80000000
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint SetThreadExecutionState(uint esFlags);

    private bool _isPreventingSleep;

    public bool IsPreventingSleep => _isPreventingSleep;

    public void ApplyState(bool preventSleep, bool keepDisplayOn)
    {
        if (preventSleep)
        {
            var flags = (uint)(ExecutionState.Continuous | ExecutionState.SystemRequired);
            if (keepDisplayOn)
            {
                flags |= (uint)ExecutionState.DisplayRequired;
            }

            SetThreadExecutionState(flags);
            _isPreventingSleep = true;
        }
        else if (_isPreventingSleep)
        {
            SetThreadExecutionState((uint)ExecutionState.Continuous);
            _isPreventingSleep = false;
        }
    }

    public void Dispose()
    {
        if (_isPreventingSleep)
        {
            try
            {
                SetThreadExecutionState((uint)ExecutionState.Continuous);
            }
            catch
            {
            }
            _isPreventingSleep = false;
        }
    }
}
