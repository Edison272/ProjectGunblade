using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class StatusEffectHandler
{
    IHealth health;
    IMovement movement;
    Character character;
    private readonly List<StatusEffect> activeStatuses = new List<StatusEffect>();

    public float SpeedMultiplier { get; private set; } = 1f;

    public StatusEffectHandler(Character character)
    {
        this.character = character;
    }

    public void ApplyStatusEffect(StatusEffect newStatus)
    {
        activeStatuses.Add(newStatus);
    }

    public void Update()
    {   
        for(int i = activeStatuses.Count-1; i >= 0; i--)
        {
            activeStatuses[i].UpdateEffect();
            if (activeStatuses[i].CheckExpired()) // check expired will auto-stop the status effect if it is expired
            {
                activeStatuses.RemoveAt(i);
            }
        }
    }
}