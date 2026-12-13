using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;

// An in-runtime status effect that is created to apply a status effect to a target
[System.Serializable]
public struct StatusEffect
{
    private StatusEffectSO _baseData;
    private GameObject[] _vfxUsed;
    private Character _target;
    private StatusComponent[] _components;
    public StatusEffect(StatusEffectSO baseData, Character target)
    {
        _baseData = baseData;
        _vfxUsed = new GameObject[baseData.VFX.Length];
        _target = target;
        _components = new StatusComponent[baseData.Components.Length];
        StartEffect();
    }
    #region Start/Stop
    private void StartEffect()
    {
        // create the vfx
        for(int i = 0; i < _baseData.Components.Length; i++)
        {
            AnatomyArea area = _baseData.VFX[i];
            Transform assignArea = _target.Anatomy.GetBodyPart(area.VFXArea);
            if (area.AreaObject == null || assignArea == null)
                continue;
            _vfxUsed[i] = MonoBehaviour.Instantiate(area.AreaObject, assignArea);
        }
        // initialize components
        for(int i = 0; i < _baseData.Components.Length; i++)
        {
            _components[i] = _baseData.Components[i].Duplicate();
            _components[i].ApplyComponent(_target);
        }
    }
    private void StopEffect()
    {
        // remove vfx
        for(int i = 0; i < _vfxUsed.Length; i++)
        {
            MonoBehaviour.Destroy(_vfxUsed[i]);
        }
        // foreach(StatusComponent component in _components)
        // {
        //     component.RemoveComponent();
        // }
    }
    #endregion

    #region Lifetime effects
    public void UpdateEffect()
    {
        foreach(StatusComponent component in _components)
        {
            component.UpdateComponent();
        }
    }
    // checks if the conditions are met to remove this status effect, them removes it if met
    public bool CheckExpired()
    {
        bool isExpired = false;
        if (isExpired) {
            StopEffect();
        }
        return isExpired;
    }
    #endregion
}