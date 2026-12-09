using UnityEngine;
using System;
using System.Collections;

using Random = UnityEngine.Random;

/// <summary>
/// Constant counter will constantly call the activation function
/// Only when the constant counter is in a "started" state will it then allow for another thing to be called.
/// </summary>
[Serializable]
public class ShieldOutput : ItemOutput
{
    public int ShieldDurability;

    public ShieldOutput()
    {
        itemOutputType = ItemOutputType.Shield;
    }
    public ShieldOutput(ItemOutput copiedOutput, Item baseItem) : base(copiedOutput, baseItem)
    {
        itemOutputType = ItemOutputType.Shield;
    }
    public override ItemOutput GetCopy(Item baseItem)
    {
        return new ShieldOutput(this, baseItem);
    }

    public override ItemOutput SetInputRelay(InputEventRelay inputRelay)
    {
        base.SetInputRelay(inputRelay);
        inputRelay.ConnectEvent(OutputEvent.InputEvent, InputEffect);
        inputRelay.ConnectEvent(GlobalEvent.Update, SetShieldDirection);
        return this;
    }

    public virtual void SetShieldDirection()
    {
        
    }

    public override bool NeedsReset()
    {
        throw new NotImplementedException();
    }
    protected override void OutputEffect()
    {
        throw new NotImplementedException();
    }
    private void BlockEvent()
    {
        
    }
}
