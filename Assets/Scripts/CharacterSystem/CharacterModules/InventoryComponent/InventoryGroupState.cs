using System;
using System.Collections.Generic;

/// <summary>
/// Runtime state for one of a character's four inventory lines.
/// A group owns an ordered list of items and remembers which one is selected.
/// </summary>
public class InventoryGroupState
{
    public InventoryGroup Group { get; }
    public int Capacity { get; }
    public ItemCategory AllowedCategories { get; }
    public List<Item> Items { get; } = new List<Item>();

    public int SelectedIndex { get; private set; } = -1;
    public Item Selected => SelectedIndex >= 0 && SelectedIndex < Items.Count ? Items[SelectedIndex] : null;

    public bool IsEquipped { get; set; }
    public bool IsBlocked { get; set; }
    public bool IsEquipment => Group == InventoryGroup.Equipment1 || Group == InventoryGroup.Equipment2;
    public bool HasSpace => Items.Count < Capacity;

    /// <summary>
    /// Creates the runtime state for one inventory line.
    /// </summary>
    /// <param name="group">Which inventory line this state belongs to (MainHand, AltHand, Equipment1, Equipment2).</param>
    /// <param name="capacity">Maximum number of items this group can hold.</param>
    /// <param name="allowedCategories">Item categories permitted in this group. Items with category None are always accepted.</param>
    public InventoryGroupState(InventoryGroup group, int capacity, ItemCategory allowedCategories)
    {
        Group = group;
        Capacity = Math.Max(0, capacity);
        AllowedCategories = allowedCategories;
    }

    /// <summary>
    /// True when this group is allowed to hold the item.
    /// Items with no category are accepted everywhere so old content keeps working.
    /// </summary>
    public bool CanAccept(Item item)
    {
        if (item == null || item.ItemBaseData == null)
            return false;

        ItemCategory category = item.ItemBaseData.Category;
        if (category == ItemCategory.None)
            return true;

        return (AllowedCategories & category) != 0;
    }

    /// <summary>
    /// Adds an item to this group if there is space and it isn't already present.
    /// If this is the first item in the group, it becomes the selected item.
    /// </summary>
    public bool TryAdd(Item item)
    {
        if (item == null || !HasSpace || Items.Contains(item))
            return false;

        Items.Add(item);
        if (SelectedIndex < 0)
            SelectedIndex = 0;
        return true;
    }

    /// <summary>
    /// Removes an item from this group and adjusts the selected index so it stays
    /// valid (clamped to the remaining items, or -1 if the group is now empty).
    /// </summary>
    public bool Remove(Item item)
    {
        int index = Items.IndexOf(item);
        if (index < 0)
            return false;

        Items.RemoveAt(index);
        if (Items.Count == 0)
        {
            SelectedIndex = -1;
        }
        else if (SelectedIndex >= Items.Count)
        {
            SelectedIndex = Items.Count - 1;
        }
        else if (index < SelectedIndex)
        {
            SelectedIndex--;
        }

        return true;
    }

    /// <summary>
    /// Sets the selected item by index. Clamped to valid range; sets -1 if the group is empty.
    /// Callers should invoke RefreshEquipState() on the inventory after the selection changes.
    /// </summary>
    public void Select(int index)
    {
        if (Items.Count == 0)
        {
            SelectedIndex = -1;
            return;
        }

        SelectedIndex = Math.Clamp(index, 0, Items.Count - 1);
    }

    /// <summary>
    /// Moves the selection by <paramref name="direction"/> slots, wrapping around.
    /// Positive values cycle forward; negative values cycle backward.
    /// Callers should invoke RefreshEquipState() on the inventory after the selection changes.
    /// </summary>
    public void Cycle(int direction)
    {
        if (Items.Count == 0)
        {
            SelectedIndex = -1;
            return;
        }

        int count = Items.Count;
        SelectedIndex = ((SelectedIndex + direction) % count + count) % count;
    }
}
