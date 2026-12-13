using UnityEngine;
using System;
/// <summary>
/// Contains an enum for the Anatomy placement, and a list of Gameobjects to add to that area
/// </summary>
[System.Serializable]
public class AnatomyArea
{
    public AnatomyPart VFXArea;
    public GameObject AreaObject;
    public Transform AreaTransform => AreaObject.transform; // holds a target area or an area to add

    /// <summary>
    /// Creates one entry per <see cref="AnatomyPart"/> value, in enum order,
    /// so the array index always matches the body part's integer value.
    /// </summary>
    public static AnatomyArea[] CreateDefaultBodyParts()
    {
        int count = (int)AnatomyPart.Count;
        AnatomyArea[] parts = new AnatomyArea[count];
        for (int i = 0; i < count; i++)
            parts[i] = new AnatomyArea { VFXArea = (AnatomyPart)i };
        return parts;
    }
}