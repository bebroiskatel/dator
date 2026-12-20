using System.Collections.Generic;

namespace Logic.Model
{
    public enum CardReorderMode { Disabled, Swap, Shift }

    internal static class CardRowOrder
    {
        internal static bool CanMove(int fromSlot, int toSlot, int count, CardReorderMode mode) =>
            fromSlot != toSlot && (uint)fromSlot < (uint)count && (uint)toSlot < (uint)count &&
            mode is CardReorderMode.Swap or CardReorderMode.Shift;

        internal static void Move<T>(IList<T> slots, int fromSlot, int toSlot, CardReorderMode mode)
        {
            var card = slots[fromSlot];
            if (mode == CardReorderMode.Swap)
                slots[fromSlot] = slots[toSlot];
            else
            {
                var direction = fromSlot < toSlot ? 1 : -1;
                for (var slot = fromSlot; slot != toSlot; slot += direction)
                    slots[slot] = slots[slot + direction];
            }
            slots[toSlot] = card;
        }

        internal static int GetDestinationSlot(int slot, int fromSlot, int toSlot, CardReorderMode mode)
        {
            if (slot == fromSlot)
                return toSlot;
            if (mode == CardReorderMode.Swap)
                return slot == toSlot ? fromSlot : slot;
            if (fromSlot < slot && slot <= toSlot)
                return slot - 1;
            if (toSlot <= slot && slot < fromSlot)
                return slot + 1;
            return slot;
        }
    }
}
