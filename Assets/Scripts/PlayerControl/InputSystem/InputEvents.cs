using System;
using UnityEngine;

/*
WHEN ADDING NEW EVENTS, MAKE SURE TO UPDATE:
- InputEventSelector.cs
- EventTypeContainer.cs

WITH THE NEW EVENTS! THIS IS CRUCIAL FOR MAKING TS WORK!!!
*/

public enum GlobalEvent
{
    Update, 
}
public enum InterfaceEvent
{
    Scroll,
}
public enum CharacterEvent
{
    MoveStart,
    MoveEnd,
    
    // Main is generally LMB
    MainStart, 
    MainUpdate,
    MainEnd, 

    // Alt is same as main but RMB
    AltStart, 
    AltUpdate,
    AltEnd,

    LookPos,
    Interact,
    InventorySelect,
    DamageTaken,

    // Inventory cross input
    CycleMain,
    CycleAlt,
    CycleEquip1,
    CycleEquip2,
    Equipment1Activate,
    Equipment2Activate,
}

public enum UsableEvent
{
    Equip,
    Unequip,

    Used, // called when an item is "used" via input calls
    ResetStart, 
    ResetEnd, 
    EffectTriggered, // called when an item is successfully used, and it's output effect is triggered
    Activate,
}