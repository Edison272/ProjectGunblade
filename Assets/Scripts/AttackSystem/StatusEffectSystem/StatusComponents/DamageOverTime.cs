using UnityEngine;
using System;
using System.Collections;

// gives the target movement speed changes
[Serializable]
public class DamageOverTime : StatusComponent
{
    public float duration;
    public int damage;

    public StatusComponent Duplicate()
    {
        throw new NotImplementedException();
    }
    public void ApplyComponent(Character target)
    {
        throw new NotImplementedException();
    }
    public void StopComponent()
    {
        
    }
    public bool IsExpired()
    {
        throw new NotImplementedException();
    }

    public void UpdateComponent()
    {
        throw new NotImplementedException();
    }
}