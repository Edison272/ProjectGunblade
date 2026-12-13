using UnityEngine;
using System;

/// <summary>
/// Base type for a single behavior that makes up a status effect.
/// Concrete components must be [Serializable] classes so they can be stored
/// polymorphically in StatusEffectSO.Components through SerializeReference.
/// </summary>
public interface StatusComponent
{
    public StatusComponent Duplicate();
    public void ApplyComponent(Character target);
    public void StopComponent();
    public void UpdateComponent();
    public bool IsExpired();
}
