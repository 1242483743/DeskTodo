using System;
using System.Collections.Generic;
using System.Linq;

namespace DesktopTodo
{
    internal sealed class SnapTarget
    {
        internal double Value;
        internal string Name, Hint;
        internal int Edge;
    }
    internal sealed class SnapAxis
    {
        internal const double CaptureDistance = 6, ReleaseDistance = 22;
        internal const long HoldMilliseconds = 180;
        internal SnapTarget Target;
        double previous;
        long since;
        internal SnapAxis(double start) { previous = start; }
        internal double Resolve(double raw, long now, bool bypass, IEnumerable<SnapTarget> choices)
        {
            double before = previous; previous = raw;
            if (bypass) { Target = null; return raw; }
            var targets = choices.ToArray();
            if (Target != null)
            {
                double distance = Math.Abs(raw - Target.Value);
                bool available = targets.Any(t => t.Value == Target.Value && t.Name == Target.Name && t.Hint == Target.Hint);
                if (available && (distance <= ReleaseDistance || (now - since < HoldMilliseconds && distance <= 80))) return Target.Value;
                Target = null;
            }
            var nearest = targets.OrderBy(t => Math.Abs(t.Value - raw)).FirstOrDefault();
            if (nearest == null) return raw;
            double delta = Math.Abs(nearest.Value - raw);
            bool crossed = (before < nearest.Value && raw > nearest.Value) || (before > nearest.Value && raw < nearest.Value);
            if (delta <= CaptureDistance || (crossed && delta <= ReleaseDistance)) { Target = nearest; since = now; return Target.Value; }
            return raw;
        }
    }
}
