using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The character's inventory. It is split into four independent lines:
/// MainHand (left), AltHand (right), Equipment1 (up) and Equipment2 (down).
///
/// Main-hand and alt-hand items are equipped simultaneously unless the main-hand
/// item is two-handed, in which case the alt-hand item is unequipped (but kept
/// selected) until a one-handed main item is chosen again.
/// </summary>
[Serializable]
public class InventoryComponent
{
    public const int GroupCount = 4;

    [NonSerialized] private Character _character;
    [NonSerialized] private InventoryGroupState[] _groups;

    /// <summary>Raised after the selected item of a group changes.</summary>
    public event Action<InventoryGroup> OnGroupChanged;

    /// <summary>Raised after equip state changes (two-handed, blocked hands, etc.).</summary>
    public event Action OnEquipStateChanged;

    #region Initializer
    public InventoryComponent(CharacterSO baseData, Character character)
    {
        _character = character;
        SetupInventory(baseData);
    }

    private void SetupInventory(CharacterSO baseData)
    {
        CharacterSO.InventoryGroupConfig[] configs = baseData != null ? baseData.InventoryGroups : null;
        _groups = new InventoryGroupState[GroupCount];

        for (int i = 0; i < GroupCount; i++)
        {
            InventoryGroup group = (InventoryGroup)i;
            CharacterSO.InventoryGroupConfig config = FindConfig(configs, group);

            int capacity = config != null && config.capacity > 0 ? config.capacity : 2;
            ItemCategory allowed = config != null && config.allowedCategories != ItemCategory.None
                ? config.allowedCategories
                : DefaultAllowed(group);
            _groups[i] = new InventoryGroupState(group, capacity, allowed);
        }

        // Spawn the starting items for each group.
        for (int i = 0; i < GroupCount; i++)
        {
            InventoryGroup group = (InventoryGroup)i;
            CharacterSO.InventoryGroupConfig config = FindConfig(configs, group);
            if (config == null || config.startingItems == null)
                continue;

            foreach (ItemSO itemBase in config.startingItems)
            {
                if (itemBase == null)
                    continue;

                Item item = CreateItem(itemBase, group);
                if (item != null)
                    _groups[i].TryAdd(item);
            }
        }

        RefreshEquipState();
    }

    private static CharacterSO.InventoryGroupConfig FindConfig(CharacterSO.InventoryGroupConfig[] configs, InventoryGroup group)
    {
        if (configs == null)
            return null;

        foreach (CharacterSO.InventoryGroupConfig config in configs)
        {
            if (config != null && config.group == group)
                return config;
        }

        return null;
    }

    private static ItemCategory DefaultAllowed(InventoryGroup group)
    {
        switch (group)
        {
            case InventoryGroup.MainHand:
                return ItemCategory.Primary | ItemCategory.Support | ItemCategory.Sidearm;
            case InventoryGroup.AltHand:
                return ItemCategory.Sidearm | ItemCategory.Utility;
            default:
                return ItemCategory.Equipment;
        }
    }
    #endregion

    #region Updates
    public void Update()
    {
        // Equipment / hand switching is handled immediately. This hook is kept
        // because Character calls it every frame.
    }
    #endregion

    #region Group Access
    /// <summary>
    /// Returns the runtime state for the given inventory group, or null if the inventory
    /// hasn't been initialized or the group index is out of range.
    /// </summary>
    public InventoryGroupState GetGroup(InventoryGroup group)
    {
        if (_groups == null)
            return null;

        int index = (int)group;
        if (index < 0 || index >= _groups.Length)
            return null;

        return _groups[index];
    }

    /// <summary>Returns the currently selected item in the given group, or null.</summary>
    public Item GetSelected(InventoryGroup group) => GetGroup(group)?.Selected;
    /// <summary>Returns the read-only list of all items in the given group.</summary>
    public IReadOnlyList<Item> GetItems(InventoryGroup group) => GetGroup(group)?.Items;
    /// <summary>Returns the capacity of the given group.</summary>
    public int GetCapacity(InventoryGroup group) => GetGroup(group)?.Capacity ?? 0;
    /// <summary>Returns whether the given group is blocked (e.g. alt hand blocked by a two-handed main).</summary>
    public bool IsBlocked(InventoryGroup group) => GetGroup(group)?.IsBlocked ?? false;
    /// <summary>Returns whether the given group currently has an equipped item.</summary>
    public bool IsEquipped(InventoryGroup group) => GetGroup(group)?.IsEquipped ?? false;
    #endregion

    #region Equip / Unequip
    /// <summary>Advance the selected item in a single group.</summary>
    public void CycleGroup(InventoryGroup group)
    {
        InventoryGroupState state = GetGroup(group);
        if (state == null || state.Items.Count == 0)
            return;

        int previous = state.SelectedIndex;
        state.Cycle(1);
        if (previous == state.SelectedIndex)
            return;

        RefreshEquipState();
        OnGroupChanged?.Invoke(group);
    }

    /// <summary>Select a specific item index inside a group.</summary>
    public void SelectInGroup(InventoryGroup group, int index)
    {
        InventoryGroupState state = GetGroup(group);
        if (state == null)
            return;

        int previous = state.SelectedIndex;
        state.Select(index);
        if (previous == state.SelectedIndex)
            return;

        RefreshEquipState();
        OnGroupChanged?.Invoke(group);
    }

    /// <summary>
    /// Re-evaluate which items are equipped.
    /// Call after any selection or inventory change.
    /// </summary>
    public void RefreshEquipState()
    {
        if (_groups == null)
            return;

        InventoryGroupState main = GetGroup(InventoryGroup.MainHand);
        InventoryGroupState alt = GetGroup(InventoryGroup.AltHand);
        InventoryGroupState equip1 = GetGroup(InventoryGroup.Equipment1);
        InventoryGroupState equip2 = GetGroup(InventoryGroup.Equipment2);

        bool mainTwoHanded = IsTwoHanded(main?.Selected);
        bool altCanEquip = alt?.Selected != null && !mainTwoHanded;

        // Apply equip state to each group.
        EquipGroup(main, main?.Selected != null);
        EquipGroup(alt, altCanEquip);
        EquipGroup(equip1, equip1?.Selected != null);
        EquipGroup(equip2, equip2?.Selected != null);

        if (alt != null)
            alt.IsBlocked = mainTwoHanded && alt.Selected != null;

        if (_character != null && _character.Anatomy != null)
            _character.Anatomy.SetAimStyle(altCanEquip);

        OnEquipStateChanged?.Invoke();
    }

    /// <summary>
    /// Sets the equipped flag on every item in a group. Only the selected item is equipped
    /// when <paramref name="shouldEquip"/> is true; all others are unequipped.
    /// Equipping an item activates its input events so it can respond to input.
    /// </summary>
    private static void EquipGroup(InventoryGroupState state, bool shouldEquip)
    {
        if (state == null)
            return;

        Item selected = state.Selected;
        foreach (Item item in state.Items)
            item.SetEquipped(shouldEquip && item == selected);

        state.IsEquipped = shouldEquip && selected != null;
    }

    /// <summary>
    /// Returns true when the given item is two-handed. Two-handed main-hand items block
    /// the alt hand and can be triggered by either mouse button.
    /// </summary>
    private static bool IsTwoHanded(Item item)
    {
        return item != null && item.ItemBaseData != null && item.ItemBaseData.TwoHanded;
    }
    #endregion

    #region Creating Items
    /// <summary>
    /// Spawns an item instance from an ItemSO, parents it to the appropriate hand/body holder,
    /// assigns its inventory group, and links it to the character's input relay.
    /// Equipment items have their visuals hidden since they are carried on the body.
    /// </summary>
    private Item CreateItem(ItemSO itemBase, InventoryGroup group)
    {
        if (itemBase == null || _character == null)
            return null;

        Item item = itemBase.GenerateItem(GetHolder(group));
        if (item == null)
            return null;

        item.transform.localPosition = Vector3.zero;
        float scale = item.transform.localScale.x;
        item.transform.localScale = new Vector3(Mathf.Abs(scale), Mathf.Abs(scale), Mathf.Abs(scale));
        item.SetInventoryGroup(group);
        item.NewUser(_character.characterRelay, _character);

        if (IsEquipmentGroup(group))
            HideItemVisuals(item);

        return item;
    }

    /// <summary>
    /// Returns the transform an item of the given group should be parented to:
    /// the left or right hand for MainHand/AltHand, or the body hitbox for equipment.
    /// </summary>
    private Transform GetHolder(InventoryGroup group)
    {
        if (_character == null || _character.Anatomy == null)
            return null;

        switch (group)
        {
            case InventoryGroup.MainHand:
                return _character.Anatomy.GetHand(true);
            case InventoryGroup.AltHand:
                return _character.Anatomy.GetHand(false);
            default:
                // Equipment is carried on the body, not in a hand.
                return _character.Anatomy.GetBodyPart(CharacterBodyPart.Hitbox);
        }
    }

    private static void HideItemVisuals(Item item)
    {
        if (item == null)
            return;
        foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>(true))
            renderer.enabled = false;
    }

    private static void ShowItemVisuals(Item item)
    {
        if (item == null)
            return;
        foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>(true))
            renderer.enabled = true;
    }

    private static bool IsEquipmentGroup(InventoryGroup group)
    {
        return group == InventoryGroup.Equipment1 || group == InventoryGroup.Equipment2;
    }
    #endregion

    #region Pickup / Drop
    /// <summary>
    /// Add an item to the inventory. When <paramref name="preferredGroup"/> is null
    /// the first compatible group with space is used. If every compatible group is
    /// full, the selected item of the first compatible group is swapped out.
    /// </summary>
    public Item PickupItem(Item newItem, InventoryGroup? preferredGroup = null)
    {
        if (newItem == null)
            return null;

        InventoryGroupState target = null;

        if (preferredGroup.HasValue)
        {
            InventoryGroupState preferred = GetGroup(preferredGroup.Value);
            if (preferred != null && preferred.CanAccept(newItem) && preferred.HasSpace)
                target = preferred;
        }

        if (target == null)
            target = FindGroupForItem(newItem, true); // compatible + space
        if (target == null)
            target = FindGroupForItem(newItem, false); // compatible but full

        if (target == null)
            return newItem; // nowhere to put it

        Item switchedOut = null;
        if (!target.HasSpace)
        {
            switchedOut = target.Selected;
            if (switchedOut == null)
                return newItem;

            target.Remove(switchedOut);
            switchedOut.SetEquipped(false);
            switchedOut.transform.SetParent(null, true);
            ShowItemVisuals(switchedOut);
        }

        newItem.transform.SetParent(GetHolder(target.Group), false);
        newItem.transform.localPosition = Vector3.zero;
        float scale = newItem.transform.localScale.x;
        newItem.transform.localScale = new Vector3(Mathf.Abs(scale), Mathf.Abs(scale), Mathf.Abs(scale));
        newItem.SetInventoryGroup(target.Group);
        newItem.NewUser(_character.characterRelay, _character);

        if (IsEquipmentGroup(target.Group))
            HideItemVisuals(newItem);

        target.TryAdd(newItem);
        target.Select(target.Items.IndexOf(newItem));

        RefreshEquipState();
        OnGroupChanged?.Invoke(target.Group);
        return switchedOut;
    }

    /// <summary>
    /// Finds a group that can accept the item. When <paramref name="requireSpace"/> is true,
    /// only groups with free space are considered; otherwise any compatible group is returned
    /// (even if full, so the selected item can be swapped out).
    /// </summary>
    private InventoryGroupState FindGroupForItem(Item item, bool requireSpace)
    {
        for (int i = 0; i < GroupCount; i++)
        {
            InventoryGroupState state = _groups[i];
            if (state == null || !state.CanAccept(item))
                continue;

            if (requireSpace)
            {
                if (state.HasSpace)
                    return state;
            }
            else
            {
                if (!state.HasSpace)
                    return state;
            }
        }

        return null;
    }

    /// <summary>
    /// Removes an item from the inventory, unequips it, detaches it from its holder, and
    /// refreshes equip state. Returns silently if the item isn't in any group.
    /// </summary>
    public void DropItem(Item dropItem)
    {
        if (dropItem == null)
            return;

        InventoryGroupState state = GetGroup(dropItem.Group);
        if (state == null || !state.Remove(dropItem))
            return;

        dropItem.SetEquipped(false);
        dropItem.transform.SetParent(null, true);
        ShowItemVisuals(dropItem);
        RefreshEquipState();
        OnGroupChanged?.Invoke(state.Group);
    }
    #endregion

    #region Equipment Abilities
    /// <summary>
    /// Triggers the activate event on the selected item of an equipment group (Equipment1 or Equipment2).
    /// Does nothing for hand groups or when no item is selected.
    /// </summary>
    public void ActivateEquipment(InventoryGroup group)
    {
        if (group != InventoryGroup.Equipment1 && group != InventoryGroup.Equipment2)
            return;

        GetGroup(group)?.Selected?.Activate();
    }
    #endregion

    #region Getting Data (AI / UI compatibility)
    /// <summary>Readiness score of the currently selected main-hand item.</summary>
    public float GetActiveSlotReadiness() => GetGroup(InventoryGroup.MainHand)?.Selected?.ReadinessScore ?? 0;
    /// <summary>Whether the currently selected main-hand item needs a reset.</summary>
    public bool GetActiveSlotNeedsReset() => GetGroup(InventoryGroup.MainHand)?.Selected?.NeedsReset ?? false;
    /// <summary>Alias for <see cref="GetActiveSlotReadiness"/>.</summary>
    public float GetHighestReadinessSlot() => GetActiveSlotReadiness();
    /// <summary>Returns the currently selected main-hand item.</summary>
    public Item GetCurrentSlotItem() => GetSelected(InventoryGroup.MainHand);
    /// <summary>Attack range of the currently selected main-hand item.</summary>
    public float GetItemRange() => GetGroup(InventoryGroup.MainHand)?.Selected?.GetAttackRange() ?? 0;
    #endregion
}

