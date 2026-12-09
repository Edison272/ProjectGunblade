using UnityEngine;
using System.Collections.Generic;
using Unity.Mathematics;
using System;

[CreateAssetMenu(fileName = "Character", menuName = "ScriptableObjects/Entities/Character", order = 1)]
public class CharacterSO : ScriptableObject
{
    //id
    public string CharacterName = "Entity";
    public Sprite character_image;
    public string description = "bleh";

    //stats
    [field: Header("Health Data")]
    public HealthComponent Health;

    [field: Header("Movement Data")]
    public MovementComponent Movement;

    [field: Header("Aiming")]
    public float AimStrength;



    public float range = 4;
    public float close_range = 3; // entering close range forces character to retarget
    public float interaction_range = 1;

    public GameObject char_prefab;

    public LayerMask detection_mask;

    /// <summary>
    /// Configuration for one of the character's four inventory lines.
    /// Capacity and allowed item categories are authored per character.
    /// </summary>
    [Serializable]
    public class InventoryGroupConfig
    {
        public InventoryGroup group = InventoryGroup.MainHand;
        [Min(0)] public int capacity = 2;
        public ItemCategory allowedCategories = ItemCategory.None;
        public ItemSO[] startingItems = new ItemSO[0];
    }

    [field: Header("Inventory Data")]
    [Tooltip("One entry per inventory line. Missing lines fall back to sensible defaults.")]
    public InventoryGroupConfig[] InventoryGroups = new InventoryGroupConfig[0];

    [field: Header("AI Data")]
    public float DetectionRange;
    public Character Spawn(Vector2 spawnPos, int setFactionID)
    {
        if (char_prefab.TryGetComponent<Character>(out Character base_char))
        {
            return base_char.NewCharacter(spawnPos, setFactionID, this);
        }
        return null;
    }
}
