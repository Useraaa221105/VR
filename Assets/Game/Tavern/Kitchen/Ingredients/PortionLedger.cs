using System.Collections.Generic;

namespace Podz
{
    // One ledger per issued ingredient. Slot numbers stay local to that portion.
    // A split replaces a live slot and appends one, so missing pieces never free capacity.
    public sealed class PortionLedger
    {
        public const int Limit = 15;
        readonly Dictionary<int, int> accepted = new Dictionary<int, int>(2);
        int unavailable;
        public int Total { get; private set; } = 1;
        public int Remaining { get; private set; } = 1;
        public int Required => (4 * Total + 4) / 5;
        public bool Locked { get; private set; }
        public bool Complete { get; private set; }
        public bool Lost { get; private set; }
        public bool Closed => Complete || Lost;
        public int Count(int pot) => accepted.TryGetValue(pot, out var value) ? value : 0;
        public bool Live(int slot) => !Closed && slot >= 0 && slot < Total && (unavailable & (1 << slot)) == 0;
        public bool CanSplit(int slot) => !Locked && Total < Limit && Live(slot);

        public int Split(int slot)
        {
            if (!CanSplit(slot)) return -1;
            Remaining++;
            return Total++;
        }

        public bool Accept(int slot, int pot)
        {
            if (!Take(slot)) return false;
            Locked = true;
            accepted[pot] = Count(pot) + 1;
            Complete = Count(pot) >= Required;
            CheckLoss();
            return true;
        }

        public void Discard(int slot)
        {
            if (Take(slot)) CheckLoss();
        }

        public void Drain(int pot)
        {
            if (!Closed && accepted.Remove(pot)) CheckLoss();
        }

        bool Take(int slot)
        {
            if (!Live(slot)) return false;
            unavailable |= 1 << slot;
            Remaining--;
            return true;
        }

        void CheckLoss()
        {
            if (Closed) return;
            int best = 0;
            foreach (int value in accepted.Values)
                if (value > best) best = value;
            // Before the first landing the remaining food can still be divided.
            int extra = Locked || Remaining == 0 ? 0 : Limit - Total;
            Lost = 5 * (best + Remaining + extra) < 4 * (Total + extra);
        }
    }
}
