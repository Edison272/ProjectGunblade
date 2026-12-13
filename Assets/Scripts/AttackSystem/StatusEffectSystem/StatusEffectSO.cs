using System;
using System.Collections;
using UnityEngine;
/// <summary>
/// ScriptableObject for status effects that contains the VFX, Components, and application instructions
/// </summary>
[CreateAssetMenu(fileName = "StatusEffect", menuName = "ScriptableObjects/StatusEffects", order = 1)]
public class StatusEffectSO : ScriptableObject
{
    [SerializeReference] public StatusComponent[] Components = new StatusComponent[0];
    public AnatomyArea[] VFX = new AnatomyArea[0];
    public string StatusEffectName;

    // get an instance of a status effect
    public StatusEffect GetStatusEffect(Character target)
    {
        return new StatusEffect(this, target);
    }
}