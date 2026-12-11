using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;

public class ItemPickup : MonoBehaviour, IInteractable
{
    public ItemSO new_item;
    public Item used_item;
    [Header("Interaction Prompt")]
    public GameObject InteractionUI;
    SpriteRenderer this_sprite;

    [Header("Inventory Target")]
    [Tooltip("If true, the item is placed in the first compatible group with space.")]
    public bool AutoAssignGroup = true;
    public InventoryGroup TargetGroup = InventoryGroup.MainHand;

    // Legacy field kept so existing scenes do not lose their setting.
    [HideInInspector] public bool EquipToAltHand = false;

    public void SetItem(ItemSO set_new)
    {
        new_item = set_new;
    }

    public void Awake()
    {
        if (this_sprite == null)
        {
            this_sprite = this.GetComponent<SpriteRenderer>();
        }
    }
    public void Start()
    {
        
        if (new_item)
        {
            this_sprite.sprite = new_item.ui_image;
            //InteractionUI.SetActive(false);
        }

    }
    public void Interact(Character character)
    {        
        Debug.Log(character);
        // Generate an item instance from this pickup's ItemSO (or reuse a previously used item).
        Item item_pickup = used_item ? used_item : new_item.GenerateItem(transform.position);
        // When AutoAssignGroup is on, let the character pick the first compatible group;
        // otherwise use the explicitly assigned TargetGroup.
        InventoryGroup? targetGroup = AutoAssignGroup ? (InventoryGroup?)null : TargetGroup;
        used_item = character.PickupItem(item_pickup, targetGroup);
        if (used_item)
        {        
            this_sprite.enabled = true;
            this_sprite.sprite = used_item.ItemBaseData.ui_image;

            used_item.transform.SetParent(transform, false);
        }
        else
        {
            this_sprite.enabled = false;
        }
    }

    public void ToggleInteractPrompt(bool is_enabled)
    {
        InteractionUI.SetActive(is_enabled);
    }

    public string GetPromptText()
    {
        return "pick up item";
    }

    public void OnValidate()
    {
        if (this_sprite == null)
        {
            this_sprite = this.GetComponent<SpriteRenderer>();
        }

        if (new_item && this_sprite.sprite != new_item.ui_image)
        {
            this_sprite.sprite = new_item.ui_image;
        }
    }
}