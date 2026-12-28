using System;
using System.Diagnostics;

namespace FanToggle
{
    /// <summary>
    /// About 15 seconds after the background part of Omen Gaming Hub starts, it sends the BIOS its own mode.
    /// This notices the start, so that the user's choice can be sent once more after that.
    /// </summary>
    public sealed class HubWatch
    {
        public static readonly TimeSpan Every = TimeSpan.FromSeconds(10), HubNeeds = TimeSpan.FromSeconds(30);
        readonly Func<int?> _find;
        int? _seen;

        public HubWatch(Func<int?> find) { _find = find; }

        /// <summary>True once for each start of the Hub.</summary>
        public bool Started()
        {
            int? now = _find();
            bool started = now != null && now != _seen;
            _seen = now;
            return started;
        }

        public static int? Find()
        {
            int? id = null;
            foreach (Process p in Process.GetProcessesByName("OmenCommandCenterBackground")) using (p) id = p.Id;
            return id;
        }
    }
}
