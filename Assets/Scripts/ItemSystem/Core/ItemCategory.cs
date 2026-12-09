using System;

/// <summary>
/// Broad categories used to decide which inventory line an item belongs to.
/// Values are flags so a character can allow several categories in one group.
/// </summary>
[Flags]
public enum ItemCategory
{
    None = 0,
    Primary = 1 << 0,
    Support = 1 << 1,
    Sidearm = 1 << 2,
    Utility = 1 << 3,
    Equipment = 1 << 4,
}

/// <summary>
/// The four inventory lines that surround the character in the cross UI.
/// </summary>
public enum InventoryGroup
{
    MainHand = 0,
    AltHand = 1,
    Equipment1 = 2,
    Equipment2 = 3,
}
