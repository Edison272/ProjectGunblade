using UnityEngine;
using System;
using System.Collections;

// gives the target movement speed changes
[Serializable]
public struct MovementStatus : StatusComponent
{
    public float SpeedIncrement;
    public float Duration;
    private float _startTime;
    private IMovement _target;
    private float _appliedIncrement;

    public MovementStatus(float speedInc, float duration)
    {
        SpeedIncrement = speedInc;
        Duration = duration;
        _startTime = 0;
        _target = null;
        _appliedIncrement = 0;
    }
    public  StatusComponent Duplicate()
    {
        return new MovementStatus(SpeedIncrement, Duration);
    }

    public void ApplyComponent(Character target)
    {
        _target = target;
        _startTime = Time.time;

        MovementComponent targMove = _target.Movement;
        _appliedIncrement = Mathf.Max(SpeedIncrement, targMove.MinSpeedScale - targMove.SpeedScale);
        targMove.ChangeSpeed(_appliedIncrement);
    }
    public void StopComponent()
    {
        _target.Movement.ChangeSpeed(-_appliedIncrement);
        _target = null;
    }

    public bool IsExpired()
    {
        return Time.time > _startTime + Duration;
    }

    public void UpdateComponent()
    {
        if (_target != null && Time.time > _startTime + Duration)
        {
            StopComponent();
        }
    }
}