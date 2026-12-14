using System.Collections;
using System.Collections.Generic;
using UnityEngine;


public class BlockManager : Singleton<BlockManager>
{
    private readonly Dictionary<(Material source, Color tint), Material> terrainTints =
        new Dictionary<(Material source, Color tint), Material>();

    [Header("Material Darkening Value")]
    public float materialDarkeningValue = 0.25f;

    [Header("Darkening Text Colors")]
    public Color cheap_TextColor;
    public Color expensive_TextColor;

    internal Material GetTerrainTint(Material source, int colorProperty, Color tint)
    {
        var key = (source, tint);
        if (terrainTints.TryGetValue(key, out Material material))
            return material;

        material = new Material(source);
        material.SetColor(colorProperty, tint);
        terrainTints.Add(key, material);
        return material;
    }

    private void OnDestroy()
    {
        foreach (Material material in terrainTints.Values)
            Destroy(material);
    }
}

public enum BlockType
{
    None,

    Cube,
    Slab,
    Stair,
    Slope,

    Fence,
}

public enum BlockElement
{
    None,

    Grass,
    Wood,
    Sand,
    Sandstone,

    Stone,
    Lava,
    Quicksand,
    Mud,
    SwampWater,

    Rock,
    Clay,
    Brick,
    SwampGrass,
    ColdWood,

    Brass,
    Gold,
    Metal,

    Wood_SwampWater,
    Wood_Jungle,

    Ice,
    Snow,
    Ice_Grass,

    Water,

    DarkStone,

    Root,
    Pipe,

    Quartz,
    PurpleGrass,
    MushroomCircle,
    Bush,
    Temple,

    GlueplantStand,
    AbilityStand,
    Tablet
}
